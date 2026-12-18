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

using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     Helper utilities for safe path operations that prevent path-traversal attacks and for writing
///     the tool's output files.
///     Path traversal is a security vulnerability where an attacker supplies relative-path
///     components (such as <c>../</c>) to escape an intended base directory and access or
///     overwrite arbitrary files. The path-combination operation in this class resolves paths to their
///     absolute form and verifies they remain within the declared base directory before use.
///     The output operations write the results and log files through the FileScope trusted scope, so
///     a results file is replaced in one step and a log is replaced when it is opened.
/// </summary>
internal static class PathHelpers
{
    /// <summary>
    ///     Safely combines two paths, ensuring the resolved combined path stays within
    ///     the base directory, preventing path-traversal attacks.
    ///     Null inputs are rejected immediately. The combined path is then resolved to its
    ///     absolute form and compared against the resolved base directory to detect escape
    ///     attempts using <c>../</c> sequences, absolute paths, or other traversal vectors.
    /// </summary>
    /// <param name="basePath">
    ///     The root directory that the combined result must remain within. Must not be
    ///     <see langword="null"/>; must be a valid file-system path (relative or absolute).
    /// </param>
    /// <param name="relativePath">
    ///     The path to append to <paramref name="basePath"/>. Must not be <see langword="null"/>.
    ///     Must not contain traversal segments (<c>../</c>) or be an absolute path, as these
    ///     would cause the resolved result to escape <paramref name="basePath"/>.
    ///     An empty string is accepted and causes the method to return <paramref name="basePath"/> unchanged.
    /// </param>
    /// <returns>
    ///     The combined path string as returned by <see cref="Path.Combine(string, string)"/>.
    ///     The resolved (absolute) form of this path is guaranteed to reside within the resolved
    ///     form of <paramref name="basePath"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="basePath"/> or <paramref name="relativePath"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the resolved combined path escapes the base directory, or when a supplied path is invalid.
    /// </exception>
    /// <exception cref="NotSupportedException">Thrown when a supplied path contains an unsupported format.</exception>
    /// <exception cref="PathTooLongException">Thrown when the combined or resolved path exceeds the system-defined maximum length.</exception>
    internal static string SafePathCombine(string basePath, string relativePath)
    {
        // Validate inputs
        ArgumentNullException.ThrowIfNull(basePath);
        ArgumentNullException.ThrowIfNull(relativePath);

        // Reject rooted relative paths up-front. A rooted path supplied as the
        // second argument to Path.Combine replaces basePath entirely, which can
        // happen even when the rooted path resolves underneath basePath. Such
        // inputs are never legitimate "relative" paths.
        if (Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException($"Invalid path component: {relativePath}", nameof(relativePath));
        }

        // Combine the paths (preserves the caller's relative/absolute style)
        var combinedPath = Path.Combine(basePath, relativePath);

        // Security check: resolve both paths to absolute form and verify the combined
        // path is still inside the base directory. Path.GetRelativePath handles root
        // paths, platform case-sensitivity, and directory-separator normalization natively.
        var absoluteBase = Path.GetFullPath(basePath);
        var absoluteCombined = Path.GetFullPath(combinedPath);
        var checkRelative = Path.GetRelativePath(absoluteBase, absoluteCombined);

        if (string.Equals(checkRelative, "..", StringComparison.Ordinal)
            || checkRelative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || checkRelative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(checkRelative))
        {
            throw new ArgumentException($"Invalid path component: {relativePath}", nameof(relativePath));
        }

        return combinedPath;
    }

    /// <summary>
    ///     Writes a text output file in one step, so the file is never left partly written, creating the
    ///     folders that do not exist yet.
    /// </summary>
    /// <param name="filePath">
    ///     Path of the output file (absolute or relative to the current directory). Must not be null,
    ///     empty, or only white space.
    /// </param>
    /// <param name="content">The complete text to write, encoded as UTF-8 without a byte-order mark. Must not be null.</param>
    /// <remarks>
    ///     Every results file the tool writes goes through this helper. The text is written to a temporary
    ///     file beside the destination and renamed over it, so a reader (for example a CI step that
    ///     collects the results) sees either the previous file or the complete new one, and a crash cannot
    ///     leave a truncated file. A link or hard link at the destination is replaced as a name and never
    ///     written through, so the file the link pointed to keeps its content. Missing folders on the path
    ///     are created; an existing folder is left as it is. The OS-level work is done by the FileScope
    ///     trusted scope (it follows links in the path and enforces no roots, because the user names the
    ///     output location). A relative path resolves against the working directory at the time of the call.
    ///     Not safe against a concurrent writer of the same destination (the last rename wins).
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="filePath"/> or <paramref name="content"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="filePath"/> is empty or only white space.</exception>
    /// <exception cref="PathException">Thrown when the path is not a valid output path.</exception>
    /// <exception cref="PathAccessException">Thrown when a folder stands at the destination.</exception>
    /// <exception cref="FileNotFoundException">Thrown when a file stands where a folder is expected on the path.</exception>
    /// <exception cref="IOException">Thrown for other operating-system errors, such as a full disk.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the operating system denies a step.</exception>
    internal static void WriteOutputFile(string filePath, string content)
    {
        // Validate input: an empty or blank file name names no file
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(content);

        // Replace the destination atomically, creating missing folders
        using var scope = Scope.Trusted();
        scope.WriteAllText(filePath, content);
    }

    /// <summary>
    ///     Opens the log file for writing, replacing any previous file at the path when it is opened and
    ///     creating the folders that do not exist yet.
    /// </summary>
    /// <param name="filePath">
    ///     Path of the log file (absolute or relative to the current directory). Must not be null, empty,
    ///     or only white space.
    /// </param>
    /// <returns>
    ///     A seekable write stream that owns the new file; the caller disposes it. Flush it after each
    ///     entry (for example with a <see cref="StreamWriter"/> whose <c>AutoFlush</c> is set) so that
    ///     everything written so far survives a crash.
    /// </returns>
    /// <remarks>
    ///     A log is written entry by entry and must still exist after a crash, so it cannot use the
    ///     write-then-rename of <see cref="WriteOutputFile"/>. Instead the previous file is replaced at open
    ///     time by a new, empty file (created as a temporary file and renamed into place at once), and what is
    ///     written afterward is in the destination from the first flushed byte. As for a results file, a link
    ///     or hard link at the destination is replaced as a name and never written through. On Windows the
    ///     open stream holds delete access, so another process can read the log while it is open only when it
    ///     shares read, write, and delete access; a crash between creating the temporary file and renaming
    ///     it can leave an empty temporary file beside the log. A relative path resolves against the working
    ///     directory at the time of the call.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="filePath"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="filePath"/> is empty or only white space.</exception>
    /// <exception cref="PathException">Thrown when the path is not a valid output path.</exception>
    /// <exception cref="PathAccessException">Thrown when a folder stands at the destination.</exception>
    /// <exception cref="FileNotFoundException">Thrown when a file stands where a folder is expected on the path.</exception>
    /// <exception cref="IOException">Thrown for other operating-system errors.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the operating system denies a step.</exception>
    internal static Stream OpenLogStream(string filePath)
    {
        // Validate input: an empty or blank file name names no file
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        // Replace the destination when it is opened; a trusted scope holds no handles, so the stream
        // stays valid after the scope is disposed
        using var scope = Scope.Trusted();
        return scope.CreateOrReplace(filePath);
    }
}
