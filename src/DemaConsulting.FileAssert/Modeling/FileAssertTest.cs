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

using System.Text;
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
    /// <param name="description">The optional description of this test, or null when it has none.</param>
    /// <param name="tags">The tags associated with this test for filtering.</param>
    /// <param name="files">The file assertions to perform in this test.</param>
    private FileAssertTest(
        string name,
        string? description,
        IReadOnlyList<string> tags,
        IReadOnlyList<FileAssertFile> files)
    {
        // Store all validated properties for use during execution and filtering
        Name = name;
        Description = description;
        Tags = tags;
        Files = files;
    }

    /// <summary>
    ///     Gets the name of this test.
    /// </summary>
    internal string Name { get; }

    /// <summary>
    ///     Gets the description of this test as written (trimmed at both ends), or null when it has none.
    /// </summary>
    /// <remarks>
    ///     The description is shown in the failure header when the test fails; see <see cref="Run"/>.
    /// </remarks>
    internal string? Description { get; }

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
    ///     Thrown when the test name is not specified or holds a line break or another control character, the
    ///     description is blank, the test declares no entry under
    ///     <c>files:</c> or an empty one, or a tag is null or blank.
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

        // Reject a name with a line break or another control character: it would break the single-line failure
        // header and the results (a configuration file is already rejected for it with the position of the name)
        if (data.Name.Any(FileAssertConfigSchema.IsLineBreakOrControl))
        {
            throw new InvalidOperationException(
                "Test name must be a single line without control characters");
        }

        // Reject a blank description: it would add nothing to the failure header (an absent one is null)
        var shownName = MessageText.Sanitize(data.Name);
        if (data.Description != null && string.IsNullOrWhiteSpace(data.Description))
        {
            throw new InvalidOperationException(
                $"Test '{shownName}' has an empty description - give it a value or remove it");
        }

        // Require at least one file assertion; a test with no files would pass without checking anything
        if (data.Files is not { Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Test '{shownName}' must specify at least one entry under 'files:'");
        }

        // Reject a null or blank tag: it has no meaning and no filter can select it
        var tagList = data.Tags ?? [];
        var emptyTagIndex = tagList.FindIndex(string.IsNullOrWhiteSpace);
        if (emptyTagIndex >= 0)
        {
            throw new InvalidOperationException(
                $"Test '{shownName}' has an empty tag at index {emptyTagIndex} of 'tags:' - give it a value or remove it");
        }

        // Reject a null entry under 'files:' with a clear message instead of failing inside the entry factory
        if (data.Files.Contains(null!))
        {
            throw new InvalidOperationException(
                $"Test '{shownName}' has an empty entry under 'files:' - add a pattern or remove it");
        }

        // Build the list of file assertions from the YAML data, naming this test in their messages
        var files = data.Files
            .Select(f => FileAssertFile.Create(f, data.Name, limits))
            .ToList();

        // Capture the validated tags
        var tags = tagList.AsReadOnly();

        // Return the fully constructed test
        return new FileAssertTest(data.Name, data.Description?.Trim(), tags, files.AsReadOnly());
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
    ///     A test that fails reports one failure header through <see cref="IContext.WriteErrorNote"/> before its first
    ///     error line: <c>Test '{name}' failed</c> when the test has no description, and
    ///     <c>Test '{name}' failed - description: {description}</c> when it has one (see
    ///     <see cref="FormatFailureHeader"/>). The header is written once per failed test, is not an error, and is
    ///     never written for a passing test (nor even formatted: it is built when the first error arrives); every
    ///     error line is reported exactly as it would be without it.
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

        // Report through a context that introduces the first error of this test with the failure header; the header
        // is formatted only when that first error arrives, so a passing test never pays for it
        var reporter = new FailureHeaderContext(context, FormatFailureHeader);

        // Wrap the base directory in a container to provide uniform file-access semantics
        using var container = new DirectoryFileContainer(basePath);

        // Execute each file assertion in sequence
        foreach (var file in Files)
        {
            try
            {
                file.Run(reporter, container);
            }
            // Generic catch is justified here: this is the last safety net of the failure containment. An
            // exception that escaped every narrower handler is reported through WriteUnexpectedError (the same output
            // as an ordinary error), so it is visible as a defect, and fails only this test; the remaining file
            // assertions still run.
            catch (Exception ex)
            {
                reporter.WriteUnexpectedError(
                    $"Test '{MessageText.Sanitize(Name)}' pattern '{MessageText.Sanitize(file.Pattern)}' " +
                    $"{FileAssertFile.UnexpectedFailureMarker}: " +
                    FileAssertFile.Describe(ex));
            }
        }
    }

    /// <summary>
    ///     Builds the single-line header that introduces the error lines of this test when it fails.
    /// </summary>
    /// <returns>
    ///     <c>Test '{name}' failed</c> when the test has no description; otherwise
    ///     <c>Test '{name}' failed - description: {description}</c>, with every run of whitespace in the description
    ///     (including the line breaks of a multi-line one) collapsed to one space. Any other control character, line
    ///     or paragraph separator, or bidirectional control in the name or the description is escaped, and the name
    ///     and the folded one-line description are each cut at <see cref="MessageText.MaxTextLength"/> characters
    ///     (followed by <c>...</c>) by <see cref="MessageText.Sanitize"/>, so the header is always one bounded line
    ///     that is safe for a terminal or a log. Only the displayed text is bounded; the name and the description
    ///     keep their full value for matching and for the results. Only a bounded prefix of the description is folded
    ///     (see <see cref="FoldPrefix"/>), so the work does not grow with the length of the description.
    /// </returns>
    private string FormatFailureHeader()
    {
        // Without a description the header names only the test, with no separator or placeholder
        var shownName = MessageText.Sanitize(Name);
        if (Description == null)
        {
            return $"Test '{shownName}' failed";
        }

        // Collapse every run of whitespace so a multi-line description stays on one line, then escape what remains
        // that could disguise or forge output (an escape sequence, a bidirectional control) and bound the folded text
        var oneLine = FoldPrefix(Description, MessageText.MaxTextLength);
        return $"Test '{shownName}' failed - description: {MessageText.Sanitize(oneLine)}";
    }

    /// <summary>
    ///     Collapses every run of whitespace in a text to one space, and stops reading once the folded text is
    ///     certain to be cut by <see cref="MessageText.Sanitize"/>.
    /// </summary>
    /// <remarks>
    ///     The folded prefix is read up to <paramref name="limit"/> plus two characters. Escaping never shortens a
    ///     character, so the escaped prefix is longer than <paramref name="limit"/> and is cut at the same place as the
    ///     escaped full text; the extra characters ensure that a surrogate pair that ends at the cut is never
    ///     half-read in a way that changes the shown text. A text that is shorter is folded completely. Leading and
    ///     trailing whitespace is dropped, like the split-and-join that this replaces. Pure function.
    /// </remarks>
    /// <param name="text">The text to fold.</param>
    /// <param name="limit">The length bound that the caller applies to the folded text.</param>
    /// <returns>The folded text, or a prefix of it that is longer than <paramref name="limit"/>.</returns>
    private static string FoldPrefix(string text, int limit)
    {
        var readLimit = limit + 2;
        var folded = new StringBuilder(Math.Min(text.Length, readLimit));
        var pendingSpace = false;
        foreach (var c in text)
        {
            // A whitespace character only marks a gap; the gap becomes one space before the next other character
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = folded.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                folded.Append(' ');
                pendingSpace = false;
            }

            folded.Append(c);
            if (folded.Length >= readLimit)
            {
                break;
            }
        }

        return folded.ToString();
    }

    /// <summary>
    ///     A context that forwards to another context and writes a failure header before the first error.
    /// </summary>
    /// <remarks>
    ///     The test cannot know that it has failed before its first error is reported, so the header is written
    ///     lazily, once, by the first <see cref="WriteError"/> or <see cref="WriteUnexpectedError"/>. Everything
    ///     else is forwarded unchanged. The header is written with <see cref="IContext.WriteErrorNote"/>, so it is
    ///     not an error. The wrapper holds no resource.
    /// </remarks>
    private sealed class FailureHeaderContext : IContext
    {
        /// <summary>
        ///     The context that receives everything written through this one.
        /// </summary>
        private readonly IContext _inner;

        /// <summary>
        ///     Builds the header to write before the first error; called at most once.
        /// </summary>
        private readonly Func<string> _formatHeader;

        /// <summary>
        ///     Indicates whether the header has been written.
        /// </summary>
        private bool _headerWritten;

        /// <summary>
        ///     Initializes a new instance of the <see cref="FailureHeaderContext"/> class.
        /// </summary>
        /// <param name="inner">The context that receives everything written through this one.</param>
        /// <param name="formatHeader">Builds the header to write before the first error.</param>
        internal FailureHeaderContext(IContext inner, Func<string> formatHeader)
        {
            _inner = inner;
            _formatHeader = formatHeader;
        }

        /// <inheritdoc />
        public void WriteLine(string message) => _inner.WriteLine(message);

        /// <inheritdoc />
        public void WriteError(string message)
        {
            WriteHeaderOnce();
            _inner.WriteError(message);
        }

        /// <inheritdoc />
        public void WriteUnexpectedError(string message)
        {
            WriteHeaderOnce();
            _inner.WriteUnexpectedError(message);
        }

        /// <inheritdoc />
        public void WriteErrorNote(string message) => _inner.WriteErrorNote(message);

        /// <inheritdoc />
        public void WriteWarning(string message) => _inner.WriteWarning(message);

        /// <summary>
        ///     Writes the header the first time it is called and does nothing afterwards.
        /// </summary>
        private void WriteHeaderOnce()
        {
            if (_headerWritten)
            {
                return;
            }

            _headerWritten = true;
            _inner.WriteErrorNote(_formatHeader());
        }
    }
}
