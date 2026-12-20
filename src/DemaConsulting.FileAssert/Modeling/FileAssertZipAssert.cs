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

using System.IO.Compression;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Validates zip archive contents by running the full file assertion suite against each
///     matching entry. Invoked by <see cref="FileAssertFile"/> when a <c>zip:</c> assertion
///     block is declared in the YAML configuration.
/// </summary>
/// <remarks>
///     This unit opens the zip entry as a <see cref="ZipFileContainer"/> and runs each
///     <see cref="FileAssertFile"/> assertion against the virtual file system exposed by the
///     archive. This enables the full assertion suite — text, XML, HTML, YAML, JSON, PDF,
///     and recursively nested zip — to be applied to zip entries without any asserter needing
///     to know whether the file lives on disk or inside an archive.
/// </remarks>
internal sealed class FileAssertZipAssert
{
    /// <summary>
    ///     The list of file assertions to apply to the zip archive contents.
    /// </summary>
    private readonly IReadOnlyList<FileAssertFile> _files;

    /// <summary>
    ///     The fixed limits applied to every archive this unit opens.
    /// </summary>
    private readonly InputLimits _limits;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertZipAssert"/> class.
    /// </summary>
    /// <param name="files">The list of file assertions to apply to the zip archive.</param>
    /// <param name="limits">The fixed limits applied to every archive this unit opens.</param>
    private FileAssertZipAssert(IReadOnlyList<FileAssertFile> files, InputLimits limits)
    {
        _files = files;
        _limits = limits;
    }

    /// <summary>
    ///     Gets the list of file assertions applied to the zip archive.
    /// </summary>
    internal IReadOnlyList<FileAssertFile> Files => _files;

    /// <summary>
    ///     Creates a new <see cref="FileAssertZipAssert"/> from the provided YAML data.
    /// </summary>
    /// <param name="data">The zip assertion block data deserialized from YAML configuration.</param>
    /// <param name="testName">
    ///     The name of the owning test, forwarded to every entry so its messages can name the test;
    ///     null omits the test name from those messages.
    /// </param>
    /// <param name="limits">
    ///     The fixed limits applied to the archive and passed on to every nested entry, or null for
    ///     <see cref="InputLimits.Default"/>. Production code never passes a value; it exists so that tests and
    ///     the fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertZipAssert"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the <c>files:</c> list is null or empty, or when <see cref="FileAssertFile.Create"/> rejects
    ///     an entry (no pattern, an absolute or UNC pattern, more than one assertion key, or an empty assertion
    ///     block).
    /// </exception>
    internal static FileAssertZipAssert Create(
        FileAssertZipData data, string? testName = null, InputLimits? limits = null)
    {
        // Validate that data was provided
        ArgumentNullException.ThrowIfNull(data);

        // Require at least one file assertion; a zip: block with no files: list is always a
        // misconfiguration — it would silently pass every zip without checking any content.
        if (data.Files is not { Count: > 0 })
        {
            throw new InvalidOperationException("Zip assertion must specify at least one entry under 'files:'");
        }

        // Convert each entry DTO into a FileAssertFile domain object using the shared factory; the same limits
        // apply to every level of nesting
        var effective = limits ?? InputLimits.Default;
        var files = data.Files
            .Select(f => FileAssertFile.Create(f, testName, effective))
            .ToList();

        return new FileAssertZipAssert(files.AsReadOnly(), effective);
    }

    /// <summary>
    ///     Opens the zip entry identified by <paramref name="entryPath"/> inside
    ///     <paramref name="container"/>, wraps its contents in a <see cref="ZipFileContainer"/>,
    ///     and runs all configured file assertions against it.
    /// </summary>
    /// <remarks>
    ///     Each file assertion is run with the display path of this archive, so every error that it writes
    ///     for an entry of the archive names the archive (and, for nested archives, the whole breadcrumb of
    ///     archives that lead to it).
    ///     If the entry cannot be opened or parsed as a zip archive, a single error is written
    ///     and no further assertions are evaluated. An archive that exceeds a fixed limit (see
    ///     <see cref="InputLimits"/>: too many entries, or a nested archive too large to buffer) fails the same way,
    ///     with the limit named in the message. The byte budget of an archive is charged as its entries are read:
    ///     the check that passes the budget fails with the limit named, and so does every later read from that archive.
    ///     When the archive holds several entries under
    ///     one name (the same name stored twice, or names that differ only in the separator), a warning
    ///     names the archive and the name; every such entry is still counted and checked.
    /// </remarks>
    /// <param name="context">The context used for reporting errors. Must not be null.</param>
    /// <param name="container">The container from which the zip entry is opened. Must not be null.</param>
    /// <param name="entryPath">The relative path of the zip entry inside the container. Must not be null.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="context"/>, <paramref name="container"/>, or
    ///     <paramref name="entryPath"/> is null.
    /// </exception>
    internal void Run(IContext context, IFileContainer container, string entryPath)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(entryPath);

        // Compute the display path for error messages and context scoping
        var displayPath = container.GetDisplayPath(entryPath);

        // Attempt to open the entry and wrap it as a ZipFileContainer
        // The stream must be disposed on ZipArchive constructor failure to avoid file locks
        ZipFileContainer zipContainer;
        try
        {
            var stream = container.OpenEntry(entryPath);
            try
            {
                zipContainer = new ZipFileContainer(stream, displayPath, _limits);
            }
            catch
            {
                // Ensure the stream is released even if ZipFileContainer construction fails
                stream.Dispose();
                throw;
            }
        }
        catch (InputLimitException ex)
        {
            // A fixed limit (entry count, nested archive size, expanded bytes) fails the archive, and the message
            // names the limit and its value
            context.WriteError(
                $"File '{displayPath}' could not be read as a zip archive: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.WriteError($"File '{displayPath}' could not be read as a zip archive");
            return;
        }
        catch (InvalidDataException ex)
        {
            // Not a zip archive, or corrupt archive data: the file fails, and the message carries the reason
            context.WriteError(
                $"File '{displayPath}' could not be read as a zip archive: {MessageText.Sanitize(ex.Message)}");
            return;
        }

        using (zipContainer)
        {
            // Warn about every name that more than one entry of the archive carries. Nothing is dropped:
            // each such entry is counted and checked on its own, so the warning only tells the user why
            // the archive holds more entries of that name than a person would expect.
            foreach (var (name, count) in zipContainer.DuplicateNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                context.WriteWarning(
                    $"Zip archive '{displayPath}' holds {count} entries named '{MessageText.Sanitize(name)}'; " +
                    "every one is counted and checked");
            }

            // Run each file assertion against the zip container; breadcrumb context is
            // already baked into every display path produced by ZipFileContainer.GetDisplayPath.
            // The archive display path is passed so a pattern that matches nothing names the archive.
            foreach (var file in _files)
            {
                file.Run(context, zipContainer, displayPath);
            }
        }
    }
}
