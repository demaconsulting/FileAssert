// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Represents a named test containing file assertions that can be filtered by name or tag.
/// </summary>
internal sealed class FileAssertTest
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertTest"/> class.
    /// </summary>
    /// <param name="name">The name of this test.</param>
    /// <param name="tags">The tags associated with this test for filtering.</param>
    /// <param name="files">The file assertions to perform in this test.</param>
    private FileAssertTest(string name, IReadOnlyList<string> tags, IReadOnlyList<FileAssertFile> files)
    {
        // Store all validated properties for use during execution and filtering
        Name = name;
        Tags = tags;
        Files = files;
    }

    /// <summary>
    ///     Gets the name of this test.
    /// </summary>
    internal string Name { get; }

    /// <summary>
    ///     Gets the tags associated with this test.
    /// </summary>
    internal IReadOnlyList<string> Tags { get; }

    /// <summary>
    ///     Gets the file assertions defined in this test.
    /// </summary>
    internal IReadOnlyList<FileAssertFile> Files { get; }

    /// <summary>
    ///     Creates a new <see cref="FileAssertTest"/> from the provided YAML data.
    /// </summary>
    /// <param name="data">The test data deserialized from YAML configuration.</param>
    /// <param name="limits">
    ///     The fixed limits applied to every file entry of the test, or null for <see cref="InputLimits.Default"/>.
    ///     Production code never passes a value; it exists so that tests and the fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertTest"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the test name is not specified, the test declares no entry under <c>files:</c> or an
    ///     empty one, or a tag is null or blank.
    /// </exception>
    internal static FileAssertTest Create(FileAssertTestData data, InputLimits? limits = null)
    {
        // Validate that data was provided
        ArgumentNullException.ThrowIfNull(data);

        // Validate that a test name was specified
        if (string.IsNullOrWhiteSpace(data.Name))
        {
            throw new InvalidOperationException("Test must specify a name");
        }

        // Require at least one file assertion; a test with no files would pass without checking anything
        if (data.Files is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Test '{data.Name}' must specify at least one entry under 'files:'");
        }

        // Reject a null or blank tag: it has no meaning and no filter can select it
        var tagList = data.Tags ?? [];
        var emptyTagIndex = tagList.FindIndex(string.IsNullOrWhiteSpace);
        if (emptyTagIndex >= 0)
        {
            throw new InvalidOperationException(
                $"Test '{data.Name}' has an empty tag at index {emptyTagIndex} of 'tags:' - give it a value or remove it");
        }

        // Reject a null entry under 'files:' with a clear message instead of failing inside the entry factory
        if (data.Files.Contains(null!))
        {
            throw new InvalidOperationException(
                $"Test '{data.Name}' has an empty entry under 'files:' - add a pattern or remove it");
        }

        // Build the list of file assertions from the YAML data, naming this test in their messages
        var files = data.Files
            .Select(f => FileAssertFile.Create(f, data.Name, limits))
            .ToList();

        // Capture the validated tags
        var tags = tagList.AsReadOnly();

        // Return the fully constructed test
        return new FileAssertTest(data.Name, tags, files.AsReadOnly());
    }

    /// <summary>
    ///     Determines whether this test matches any of the provided filters.
    /// </summary>
    /// <param name="filters">
    ///     A collection of filter strings to match against the test name and tags.
    ///     An empty collection matches all tests.
    /// </param>
    /// <returns>
    ///     <c>true</c> if <paramref name="filters"/> is empty or contains the test name or any tag
    ///     (case-insensitive); otherwise <c>false</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="filters"/> is null.</exception>
    internal bool MatchesFilter(IEnumerable<string> filters)
    {
        // Validate required parameter
        ArgumentNullException.ThrowIfNull(filters);

        // Materialize to avoid multiple enumeration
        var filterList = filters.ToList();

        // An empty filter collection matches all tests
        if (filterList.Count == 0)
        {
            return true;
        }

        // Return true if any filter matches the test name or any tag (case-insensitive); the static comparison
        // tolerates a null filter or tag instead of dereferencing it
        return filterList.Any(f =>
            string.Equals(Name, f, StringComparison.OrdinalIgnoreCase) ||
            Tags.Any(t => string.Equals(t, f, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    ///     Executes all file assertions in this test against the specified base directory.
    /// </summary>
    /// <remarks>
    ///     The base directory is wrapped in a <see cref="DirectoryFileContainer"/> to provide
    ///     a uniform file-access abstraction. This allows all file assertions to work identically
    ///     whether they are applied to a directory or (when called recursively) to a zip archive.
    ///     Each file assertion runs inside a guard, the outermost tier of the failure containment: an exception
    ///     that escapes it is written as <c>Test '{name}' pattern '{pattern}' failed unexpectedly: {Type}: {Message}</c>
    ///     (see <see cref="FileAssertFile.UnexpectedFailureMarker"/>), which fails this test, and the next file
    ///     assertion still runs, so a defect while checking one file can never end the run.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="basePath">The base directory path against which file patterns are evaluated.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="basePath"/> is null.</exception>
    internal void Run(IContext context, string basePath)
    {
        // Validate required parameters
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(basePath);

        // Wrap the base directory in a container to provide uniform file-access semantics
        using var container = new DirectoryFileContainer(basePath);

        // Execute each file assertion in sequence
        foreach (var file in Files)
        {
            try
            {
                file.Run(context, container);
            }
            // Generic catch is justified here: this is the last safety net of the failure containment. An
            // exception that escaped every narrower handler is reported through WriteUnexpectedError (the same output
            // as an ordinary error), so it is visible as a defect, and fails only this test; the remaining file
            // assertions still run.
            catch (Exception ex)
            {
                context.WriteUnexpectedError(
                    $"Test '{Name}' pattern '{file.Pattern}' {FileAssertFile.UnexpectedFailureMarker}: " +
                    FileAssertFile.Describe(ex));
            }
        }
    }
}
