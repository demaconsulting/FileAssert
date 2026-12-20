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
using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Represents a glob file pattern with optional count constraints and file-type assertions.
/// </summary>
/// <remarks>
///     An entry that declares none of <c>min</c>, <c>max</c>, or <c>count</c> must match at least one
///     file (an implicit <c>min: 1</c>), so a pattern that matches nothing is never a silent pass. Declaring
///     any of the three replaces that default, which keeps intended emptiness expressible with
///     <c>count: 0</c>, <c>max: 0</c>, or <c>min: 0</c>.
///     <para>
///         The pattern is compiled once, when the entry is created, by the FileScope in-memory glob
///         matcher, so a malformed pattern is a configuration error that names the pattern and the test
///         instead of a failure in the middle of a run. A single in-memory engine serves the directory and
///         the zip container; it decides a match from the entry name alone and never touches the file
///         system. A pattern is relative to the container and cannot lexically leave it: <c>..</c> beyond
///         the container's top selects nothing. A single leading <c>/</c> (or <c>\</c>) is the supported
///         compatibility form that anchors the pattern at the base folder (<c>/sub/a.txt</c> means
///         <c>sub/a.txt</c>); it is not an absolute path. Two or more leading separators (a UNC path),
///         an absolute path, and a drive-qualified path (<c>C:\x</c>, <c>C:/x</c>, <c>C:x</c>) are
///         configuration errors at load on every operating system. This is a property of the names only,
///         not a security boundary:
///         the directory container lists and reads through the file system, which follows symbolic links
///         and junctions inside the folder like any other entry, so a link can make a file outside the
///         folder visible. That is by design, because the configuration is written by the user.
///         A <c>GlobPattern</c> (not a <c>PatternList</c>) is used so that a leading <c>!</c> stays an
///         ordinary character of the name.
///     </para>
/// </remarks>
internal sealed class FileAssertFile
{
    /// <summary>
    ///     The text that marks a failure message written by the safety net for an unexpected exception.
    /// </summary>
    /// <remarks>
    ///     An exception that no file-type assert unit expected is written as <c>... failed unexpectedly: {Type}:
    ///     {Message}</c> and fails only the file or pattern that raised it. The text is a constant so that tests and
    ///     the fuzz harness can recognize such a failure and treat it as a defect of FileAssert, which the safety net
    ///     must never hide.
    /// </remarks>
    internal const string UnexpectedFailureMarker = "failed unexpectedly";

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertFile"/> class.
    /// </summary>
    /// <param name="pattern">The glob pattern used to match files, as written in the configuration.</param>
    /// <param name="glob">The compiled form of <paramref name="pattern"/> used to match entry names.</param>
    /// <param name="testName">The name of the owning test used in messages, or null when unknown.</param>
    /// <param name="min">The minimum number of files that must match, or null for no lower bound.</param>
    /// <param name="max">The maximum number of files that may match, or null for no upper bound.</param>
    /// <param name="count">The exact number of files that must match, or null for no constraint.</param>
    /// <param name="minSize">The minimum file size in bytes, or null for no constraint.</param>
    /// <param name="maxSize">The maximum file size in bytes, or null for no constraint.</param>
    /// <param name="asserts">The file-type assert units, each null when the corresponding block is not declared.</param>
    private FileAssertFile(
        string pattern,
        GlobPattern glob,
        string? testName,
        int? min,
        int? max,
        int? count,
        long? minSize,
        long? maxSize,
        FileTypeAsserts asserts)
    {
        // Store all validated properties for use during execution
        Pattern = pattern;
        _glob = glob;
        TestName = testName;
        Min = min;
        Max = max;
        Count = count;
        MinSize = minSize;
        MaxSize = maxSize;
        TextAssert = asserts.TextAssert;
        PdfAssert = asserts.PdfAssert;
        XmlAssert = asserts.XmlAssert;
        HtmlAssert = asserts.HtmlAssert;
        YamlAssert = asserts.YamlAssert;
        JsonAssert = asserts.JsonAssert;
        ZipAssert = asserts.ZipAssert;
    }

    /// <summary>
    ///     Groups the optional file-type assert units so they can be passed to the
    ///     <see cref="FileAssertFile"/> constructor as a single parameter.
    /// </summary>
    /// <param name="TextAssert">The text assert unit, or null when no text: block is declared.</param>
    /// <param name="PdfAssert">The PDF assert unit, or null when no pdf: block is declared.</param>
    /// <param name="XmlAssert">The XML assert unit, or null when no xml: block is declared.</param>
    /// <param name="HtmlAssert">The HTML assert unit, or null when no html: block is declared.</param>
    /// <param name="YamlAssert">The YAML assert unit, or null when no yaml: block is declared.</param>
    /// <param name="JsonAssert">The JSON assert unit, or null when no json: block is declared.</param>
    /// <param name="ZipAssert">The zip assert unit, or null when no zip: block is declared.</param>
    private readonly record struct FileTypeAsserts(
        FileAssertTextAssert? TextAssert,
        FileAssertPdfAssert? PdfAssert,
        FileAssertXmlAssert? XmlAssert,
        FileAssertHtmlAssert? HtmlAssert,
        FileAssertYamlAssert? YamlAssert,
        FileAssertJsonAssert? JsonAssert,
        FileAssertZipAssert? ZipAssert);

    /// <summary>
    ///     The compiled pattern that decides, from an entry name alone, whether the entry is a match.
    /// </summary>
    private readonly GlobPattern _glob;

    /// <summary>
    ///     Gets the glob pattern used to match files, exactly as written in the configuration.
    /// </summary>
    internal string Pattern { get; }

    /// <summary>
    ///     Gets the name of the test that owns this entry, or null when the entry was created without one.
    /// </summary>
    internal string? TestName { get; }

    /// <summary>
    ///     Gets the minimum number of files that must match the pattern, or null for no constraint.
    /// </summary>
    internal int? Min { get; }

    /// <summary>
    ///     Gets the maximum number of files that may match the pattern, or null for no constraint.
    /// </summary>
    internal int? Max { get; }

    /// <summary>
    ///     Gets the exact number of files that must match the pattern, or null for no constraint.
    /// </summary>
    internal int? Count { get; }

    /// <summary>
    ///     Gets the minimum file size in bytes, or null for no constraint.
    /// </summary>
    internal long? MinSize { get; }

    /// <summary>
    ///     Gets the maximum file size in bytes, or null for no constraint.
    /// </summary>
    internal long? MaxSize { get; }

    /// <summary>
    ///     Gets the text assert unit, or null when no text: block is declared.
    /// </summary>
    internal FileAssertTextAssert? TextAssert { get; }

    /// <summary>
    ///     Gets the PDF assert unit, or null when no pdf: block is declared.
    /// </summary>
    internal FileAssertPdfAssert? PdfAssert { get; }

    /// <summary>
    ///     Gets the XML assert unit, or null when no xml: block is declared.
    /// </summary>
    internal FileAssertXmlAssert? XmlAssert { get; }

    /// <summary>
    ///     Gets the HTML assert unit, or null when no html: block is declared.
    /// </summary>
    internal FileAssertHtmlAssert? HtmlAssert { get; }

    /// <summary>
    ///     Gets the YAML assert unit, or null when no yaml: block is declared.
    /// </summary>
    internal FileAssertYamlAssert? YamlAssert { get; }

    /// <summary>
    ///     Gets the JSON assert unit, or null when no json: block is declared.
    /// </summary>
    internal FileAssertJsonAssert? JsonAssert { get; }

    /// <summary>
    ///     Gets the zip assert unit, or null when no zip: block is declared.
    /// </summary>
    internal FileAssertZipAssert? ZipAssert { get; }

    /// <summary>
    ///     Creates a new <see cref="FileAssertFile"/> from the provided YAML data.
    /// </summary>
    /// <param name="data">The file data deserialized from YAML configuration.</param>
    /// <param name="testName">
    ///     The name of the owning test, named in the message written when the pattern matches no
    ///     file; null omits the test name from the message.
    /// </param>
    /// <param name="limits">
    ///     The fixed limits applied to the content, archives, and nesting this entry checks, or null for
    ///     <see cref="InputLimits.Default"/>. Production code never passes a value; it exists so that tests and the
    ///     fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertFile"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the pattern is not specified, is an absolute, UNC, or drive-qualified path, holds a lone
    ///     surrogate or a Unicode noncharacter, or is not a valid glob pattern (the message names the pattern, the
    ///     test, and the reason).
    /// </exception>
    internal static FileAssertFile Create(FileAssertFileData data, string? testName = null, InputLimits? limits = null)
    {
        // Validate that data was provided
        ArgumentNullException.ThrowIfNull(data);

        // Validate that a glob pattern was specified
        if (string.IsNullOrWhiteSpace(data.Pattern))
        {
            throw new InvalidOperationException("File assertion must specify a pattern");
        }

        // Compile the pattern now so that a malformed pattern is reported when the configuration is
        // loaded, naming the pattern and the test, rather than on the first run
        var glob = CompilePattern(data.Pattern, testName);

        // Build file-type assert units from the YAML data when declared, giving each the fixed limits
        var effective = limits ?? InputLimits.Default;
        var textAssert = data.Text != null ? FileAssertTextAssert.Create(data.Text, limits: effective) : null;
        var pdfAssert = data.Pdf != null ? FileAssertPdfAssert.Create(data.Pdf, limits: effective) : null;
        var xmlAssert = data.Xml != null ? FileAssertXmlAssert.Create(data.Xml, effective) : null;
        var htmlAssert = data.Html != null ? FileAssertHtmlAssert.Create(data.Html, effective) : null;
        var yamlAssert = data.Yaml != null ? FileAssertYamlAssert.Create(data.Yaml, effective) : null;
        var jsonAssert = data.Json != null ? FileAssertJsonAssert.Create(data.Json, effective) : null;
        var zipAssert = data.Zip != null ? FileAssertZipAssert.Create(data.Zip, testName, effective) : null;

        // Return the fully constructed file assertion
        return new FileAssertFile(
            data.Pattern, glob, testName, data.Min, data.Max, data.Count, data.MinSize, data.MaxSize,
            new FileTypeAsserts(textAssert, pdfAssert, xmlAssert, htmlAssert, yamlAssert, jsonAssert, zipAssert));
    }

    /// <summary>
    ///     Rewrites a configured pattern into the relative, forward-slash form the matcher is given.
    /// </summary>
    /// <remarks>
    ///     Three rewrites keep configurations written for earlier releases working the same way on every
    ///     operating system. Backslashes become forward slashes (a backslash is a separator only on
    ///     Windows to the matcher, but the container entry names always use forward slashes). A single
    ///     leading slash is dropped: it is the compatibility form that anchors the pattern at the base
    ///     folder (the folder of the configuration file, or the zip archive), so <c>/a.txt</c> means
    ///     <c>a.txt</c> and <c>/sub/a.txt</c> means <c>sub/a.txt</c>. It is not an absolute path and never
    ///     names a file elsewhere on the machine. Two or more leading separators and a drive prefix
    ///     (<c>C:</c>) are rejected before this method is called (see <see cref="IsAbsoluteOrUnc"/>).
    ///     A trailing slash, or a final <c>**</c> segment, selects the files beneath a folder and
    ///     never an entry that has the folder's own name, so <c>sub/</c> and <c>sub/**</c> both mean
    ///     <c>sub/**/*</c>. (The matcher on its own lets <c>sub/**</c> also select an entry named exactly
    ///     <c>sub</c>, so <c>*/**</c> would select every top-level file.)
    ///     Pure function; no I/O.
    /// </remarks>
    /// <param name="pattern">The pattern as written. Must not be null.</param>
    /// <returns>The pattern in the form given to the matcher.</returns>
    internal static string NormalizePattern(string pattern)
    {
        // Use forward slashes everywhere so a Windows-style pattern selects the same entries on every OS
        var normalized = pattern.Replace('\\', '/');

        // A single leading slash anchors the pattern at the base folder (it is not an absolute path);
        // a trailing slash selects everything beneath the folder it names
        var relative = normalized.StartsWith('/') ? normalized[1..] : normalized;
        if (normalized.EndsWith('/'))
        {
            relative += "**";
        }

        // Require at least one more segment after a final ** that follows a folder name: the matcher would
        // otherwise let "sub/**" select an entry named exactly "sub", which is a file here, not a folder
        return relative.EndsWith("/**", StringComparison.Ordinal) ? relative + "/*" : relative;
    }

    /// <summary>
    ///     Determines whether a configured pattern is an absolute, UNC, or drive-qualified path, none of
    ///     which is supported because a pattern is relative to the base folder.
    /// </summary>
    /// <remarks>
    ///     Two or more leading separators (<c>//server/share/x</c>, <c>\\server\share\x</c>, <c>///x</c>)
    ///     and a drive prefix (a letter followed by a colon, so <c>C:\x</c>, <c>C:/x</c>, and the
    ///     drive-relative <c>C:x</c>) are rejected on every operating system, so a configuration is accepted
    ///     or rejected the same way everywhere. The drive prefix is looked for after the one leading separator
    ///     that <see cref="NormalizePattern"/> drops, so <c>/C:/x</c>, <c>\C:\x</c>, and <c>/C:x</c> are
    ///     rejected as well and are never turned into a drive-relative pattern by that rewrite. A single leading
    ///     separator before an ordinary name is the supported base-anchored form and is not rejected.
    ///     Pure function; no I/O.
    /// </remarks>
    /// <param name="pattern">The pattern as written. Must not be null.</param>
    /// <returns>True when the pattern is an absolute, UNC, or drive-qualified path.</returns>
    internal static bool IsAbsoluteOrUnc(string pattern)
    {
        // Two or more leading separators of either kind: a UNC path or a rooted path with extra separators
        var normalized = pattern.Replace('\\', '/');
        if (normalized.StartsWith("//", StringComparison.Ordinal))
        {
            return true;
        }

        // Look past the single leading separator that normalization drops, so a drive behind it is found too
        var rest = normalized.StartsWith('/') ? normalized[1..] : normalized;

        // A drive prefix: a letter followed by a colon, absolute (C:/x) or drive-relative (C:x)
        return rest.Length >= 2 && char.IsAsciiLetter(rest[0]) && rest[1] == ':';
    }

    /// <summary>
    ///     Compiles a configured pattern into the in-memory matcher, reporting a malformed pattern as a
    ///     configuration error.
    /// </summary>
    /// <remarks>
    ///     The pattern is parsed with <see cref="GlobOptions.Default"/>: case is ignored on every operating
    ///     system (so one committed configuration selects the same files everywhere), names that start with a
    ///     dot are matched by every wildcard, and braces are ordinary characters. An absolute, UNC, or
    ///     drive-qualified pattern is rejected here, before the matcher sees it, and so is a pattern that holds a lone
    ///     surrogate or a Unicode noncharacter. Any <see cref="ArgumentException"/> that the matcher raises for a
    ///     pattern (FileScope documents <see cref="PathException"/>, but its normalization of the text can raise a plain
    ///     <see cref="ArgumentException"/>) is turned into the same configuration error.
    /// </remarks>
    /// <param name="pattern">The pattern as written in the configuration. Must not be null.</param>
    /// <param name="testName">The owning test, named in the error message, or null when unknown.</param>
    /// <returns>The compiled pattern.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the pattern is an absolute, UNC, or drive-qualified path, holds a lone surrogate or a
    ///     noncharacter, or is not a valid glob pattern.
    /// </exception>
    private static GlobPattern CompilePattern(string pattern, string? testName)
    {
        // Name the pattern and the test so the author can find the entry in a large configuration
        var inTest = InTest(testName);
        var shownPattern = MessageText.Sanitize(pattern);

        // Fail loudly: a pattern that names an absolute location can never be relative to the base folder
        if (IsAbsoluteOrUnc(pattern))
        {
            throw new InvalidOperationException(
                $"Invalid pattern '{shownPattern}'{inTest}: absolute and UNC paths are not supported; " +
                "patterns are relative to the configuration folder");
        }

        // Fail loudly, and the same way on every runtime: the normalization that the matcher applies to a pattern
        // rejects some of these characters with an exception that FileScope does not document, and accepts others
        // (see FindInvalidCodePoint)
        var invalidAt = FindInvalidCodePoint(pattern, out var invalidValue);
        if (invalidAt >= 0)
        {
            throw new InvalidOperationException(
                $"Invalid pattern '{shownPattern}'{inTest}: a pattern must not contain a lone surrogate or a " +
                $"noncharacter (U+{invalidValue:X4} at position {invalidAt})");
        }

        try
        {
            return GlobPattern.Parse(NormalizePattern(pattern), GlobOptions.Default);
        }
        catch (ArgumentException ex)
        {
            // FileScope documents PathException (an ArgumentException) for a pattern it rejects; any other
            // argument exception that it raises while compiling is a rejection of the pattern as well. Only
            // argument exceptions are converted, so an exhausted resource or an unrelated defect is never hidden
            throw new InvalidOperationException(
                $"Invalid pattern '{shownPattern}'{inTest}: {MessageText.Sanitize(ex.Message)}", ex);
        }
    }

    /// <summary>
    ///     Finds the first character of a text that the matcher cannot normalize or that is not valid text: a lone
    ///     surrogate or a Unicode noncharacter.
    /// </summary>
    /// <remarks>
    ///     The noncharacters are U+FDD0 to U+FDEF and the last two code points of every plane (U+FFFE, U+FFFF,
    ///     U+1FFFE, and so on). The Unicode normalization of the runtime, which FileScope applies to every pattern
    ///     and name it compares, throws an <see cref="ArgumentException"/> ("String contains invalid Unicode code
    ///     points") for a lone surrogate and for U+FFFE but not for the other noncharacters. Rejecting the whole
    ///     class makes the rule independent of the runtime and of the operating system. Pure function.
    /// </remarks>
    /// <param name="text">The text to examine. Must not be null.</param>
    /// <param name="value">The UTF-16 value or code point that was found, or 0 when none was found.</param>
    /// <returns>The index of the first invalid character, or -1 when the text has none.</returns>
    private static int FindInvalidCodePoint(string text, out int value)
    {
        for (var index = 0; index < text.Length;)
        {
            if (IsInvalidAt(text, index, out var units, out value))
            {
                return index;
            }

            index += units;
        }

        value = 0;
        return -1;
    }

    /// <summary>
    ///     Classifies the character at an index of a text: a lone surrogate or a noncharacter is invalid.
    /// </summary>
    /// <remarks>
    ///     Works on the UTF-16 units directly, so it needs no decoder state: a high surrogate that is followed by a low
    ///     surrogate is one supplementary code point of two units; any other surrogate, including a high surrogate
    ///     at the end of the text or one followed by anything but a low surrogate, is lone and is one invalid unit.
    ///     Every call consumes at least one unit, so a loop that advances by <paramref name="units"/> always ends.
    ///     Pure function.
    /// </remarks>
    /// <param name="text">The text. Must not be null.</param>
    /// <param name="index">The index of the character; less than the length of the text.</param>
    /// <param name="units">The number of UTF-16 units of the character: 1 or 2.</param>
    /// <param name="value">The UTF-16 value of a lone surrogate, or the code point otherwise.</param>
    /// <returns>True when the character is a lone surrogate or a noncharacter.</returns>
    private static bool IsInvalidAt(string text, int index, out int units, out int value)
    {
        var current = text[index];
        if (char.IsHighSurrogate(current) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            units = 2;
            value = char.ConvertToUtf32(current, text[index + 1]);
            return IsNoncharacter(value);
        }

        units = 1;
        value = current;
        return char.IsSurrogate(current) || IsNoncharacter(current);
    }

    /// <summary>
    ///     Determines whether a code point is a Unicode noncharacter.
    /// </summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>True for U+FDD0 to U+FDEF and for the last two code points of every plane.</returns>
    private static bool IsNoncharacter(int codePoint) =>
        codePoint is >= 0xFDD0 and <= 0xFDEF || (codePoint & 0xFFFE) == 0xFFFE;

    /// <summary>
    ///     Replaces every lone surrogate and noncharacter of an entry name with U+FFFD, so that the name can be
    ///     matched.
    /// </summary>
    /// <remarks>
    ///     A file system can hold a name with a lone surrogate (Windows) and an archive can store a name with
    ///     U+FFFE, but the matcher refuses to compare such a name. The name is matched with U+FFFD in place of each
    ///     such character, so that the entry is still selected by a wildcard pattern (a rule that says "no file may
    ///     match <c>*.exe</c>" holds for a name that carries one) and is never skipped silently. The entry keeps its
    ///     own name everywhere else. Pure function.
    /// </remarks>
    /// <param name="name">The entry name. Must not be null.</param>
    /// <returns>The name itself when it has no such character; otherwise the name with each replaced.</returns>
    private static string ForMatching(string name)
    {
        var first = FindInvalidCodePoint(name, out _);
        if (first < 0)
        {
            return name;
        }

        var builder = new StringBuilder(name.Length);
        builder.Append(name, 0, first);
        for (var index = first; index < name.Length;)
        {
            var invalid = IsInvalidAt(name, index, out var units, out _);
            if (invalid)
            {
                builder.Append(Rune.ReplacementChar);
            }
            else
            {
                builder.Append(name, index, units);
            }

            index += units;
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Builds the phrase that names the owning test in a message.
    /// </summary>
    /// <param name="testName">The name of the owning test as written in the configuration, or null when unknown.</param>
    /// <returns>
    ///     <c> in test '{name}'</c> with the name escaped and bounded by <see cref="MessageText.Sanitize"/>, or an
    ///     empty string when the test is unknown.
    /// </returns>
    private static string InTest(string? testName) =>
        testName != null ? $" in test '{MessageText.Sanitize(testName)}'" : string.Empty;

    /// <summary>
    ///     Executes the file assertion against the provided container, reporting any violations.
    /// </summary>
    /// <remarks>
    ///     The compiled glob pattern is matched against all entries exposed by
    ///     <paramref name="container"/> in memory, which works uniformly for both directory-backed
    ///     and zip-backed containers. The matches are sorted in ordinal order so that the order of any
    ///     per-file messages is the same on every run and every operating system. Per-file type asserters
    ///     receive the scoped container and the relative entry path so they can open the entry as a
    ///     stream without needing to know whether the content lives on disk or inside an archive.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container in which to evaluate the glob pattern.</param>
    internal void Run(IContext context, IFileContainer container) => Run(context, container, null);

    /// <summary>
    ///     Executes the file assertion against the provided container, naming the archive that holds
    ///     the container in the message written when the pattern matches no file.
    /// </summary>
    /// <remarks>
    ///     When none of <c>min</c>, <c>max</c>, or <c>count</c> is declared, the entry must match at least
    ///     one file and a pattern that matches nothing writes
    ///     <c>Error: pattern '{pattern}' in test '{test}' matched no files</c> (with <c> in '{archive}'</c>
    ///     appended for an entry inside a zip archive). Any declared count constraint replaces that default
    ///     and keeps its own message, which also ends with <c> in '{archive}'</c> for an entry inside a zip archive.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container in which to evaluate the glob pattern.</param>
    /// <param name="archive">
    ///     The display path of the zip archive that holds <paramref name="container"/>, or null when the
    ///     container is a directory. It is echoed in messages as it is, so it must be a display path produced
    ///     by <c>ZipFileContainer.GetDisplayPath</c>, which is already escaped and bounded.
    /// </param>
    internal void Run(IContext context, IFileContainer container, string? archive)
    {
        // Validate required parameters before performing any container operations
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(container);

        // Perform the glob match against the container entry names, in memory. The pattern was
        // normalized to forward slashes when it was compiled, matching the entry names reported by the
        // container. Every entry is kept, even when several share a name, and is carried by its key so
        // that each is checked as itself. Sorting by name (a stable sort) makes the order of the matches
        // (and of any per-file messages) deterministic.
        var files = ListMatches(context, container);
        if (files == null)
        {
            return;
        }

        var count = files.Count;
        var inArchive = archive != null ? $" in '{archive}'" : string.Empty;
        var shownPattern = MessageText.Sanitize(Pattern);

        // An entry without any count constraint must match at least one file; a pattern that
        // matches nothing would otherwise run its per-file checks over zero files and pass vacuously
        var hasCountConstraint = Min.HasValue || Max.HasValue || Count.HasValue;
        if (!hasCountConstraint && count == 0)
        {
            context.WriteError($"Error: pattern '{shownPattern}'{InTest(TestName)} matched no files{inArchive}");
            return;
        }

        // Enforce the minimum file count constraint if specified
        if (Min.HasValue && count < Min.Value)
        {
            context.WriteError(
                $"Pattern '{shownPattern}' matched {count} file(s), but expected at least {Min.Value}{inArchive}");
            return;
        }

        // Enforce the maximum file count constraint if specified
        if (Max.HasValue && count > Max.Value)
        {
            context.WriteError(
                $"Pattern '{shownPattern}' matched {count} file(s), but expected at most {Max.Value}{inArchive}");
            return;
        }

        // Enforce the exact file count constraint if specified
        if (Count.HasValue && count != Count.Value)
        {
            context.WriteError(
                $"Pattern '{shownPattern}' matched {count} file(s), but expected exactly {Count.Value}{inArchive}");
            return;
        }

        // Skip the per-file loop entirely when no size or file-type assertions are configured,
        // avoiding unnecessary container reads for purely count-constrained patterns.
        var hasSizeCheck = MinSize.HasValue || MaxSize.HasValue;
        object?[] typeAsserts = [TextAssert, PdfAssert, XmlAssert, HtmlAssert, YamlAssert, JsonAssert, ZipAssert];
        var hasPerFileChecks = hasSizeCheck || typeAsserts.Any(assert => assert != null);

        if (hasPerFileChecks)
        {
            foreach (var entry in files)
            {
                RunEntryChecks(context, container, entry.Key);
            }
        }
    }

    /// <summary>
    ///     Lists the entries of the container that match the pattern, in ordinal name order.
    /// </summary>
    /// <remarks>
    ///     Listing reads the container, which can fail (an inaccessible sub-folder, a container that cannot be
    ///     enumerated). A failure that the file system or the archive reports as an error
    ///     (<see cref="IOException"/>, <see cref="UnauthorizedAccessException"/>, <see cref="InvalidDataException"/>)
    ///     is written as <c>Pattern '{pattern}' in test '{test}' could not list files: {reason}</c>; any other
    ///     exception is written with the <see cref="UnexpectedFailureMarker"/>. Either way only this pattern fails and
    ///     the run continues.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container in which to evaluate the glob pattern.</param>
    /// <returns>The matching (name, key) pairs, or null when the container could not be listed.</returns>
    private List<(string Name, string Key)>? ListMatches(IContext context, IFileContainer container)
    {
        var inTest = InTest(TestName);
        var shownPattern = MessageText.Sanitize(Pattern);
        try
        {
            return container.GetFileEntries()
                .Where(entry => _glob.IsMatch(ForMatching(entry.Name)))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (IsExpectedReadFailure(ex))
        {
            context.WriteError($"Pattern '{shownPattern}'{inTest} could not list files: {MessageText.Sanitize(ex.Message)}");
        }
        // Generic catch is justified here: this is the safety net that keeps an unforeseen failure of one
        // pattern from ending the run. The failure is reported through WriteUnexpectedError (the same output as an
        // ordinary error) so that it is visible as a defect (the fuzz harness treats it as a crash) and is never
        // swallowed silently.
        catch (Exception ex)
        {
            context.WriteUnexpectedError($"Pattern '{shownPattern}'{inTest} {UnexpectedFailureMarker}: {Describe(ex)}");
        }

        return null;
    }

    /// <summary>
    ///     Determines whether an exception is one that reading a file or archive entry is expected to raise.
    /// </summary>
    /// <remarks>
    ///     These describe a problem with the data or the file system (the file vanished, access was denied, an
    ///     archive entry is corrupt), so they are reported with their message; any other exception type is an
    ///     unexpected failure. Pure function.
    /// </remarks>
    /// <param name="ex">The exception. Must not be null.</param>
    /// <returns>True for I/O, access, and invalid-data errors.</returns>
    private static bool IsExpectedReadFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or InvalidDataException;

    /// <summary>
    ///     Describes an exception as its type name followed by its message.
    /// </summary>
    /// <remarks>
    ///     The type name tells a defect report apart from a data problem; the message is sanitized (see
    ///     <see cref="MessageText.Sanitize"/>) because a library can embed text of the file in it. Pure function.
    /// </remarks>
    /// <param name="ex">The exception. Must not be null.</param>
    /// <returns>The text <c>{Type}: {Message}</c>.</returns>
    internal static string Describe(Exception ex) => $"{ex.GetType().Name}: {MessageText.Sanitize(ex.Message)}";

    /// <summary>
    ///     Runs one check of an entry and contains any exception it throws to this entry.
    /// </summary>
    /// <remarks>
    ///     This is the safety net of the three-tier failure containment: the file-type assert units catch the
    ///     exceptions their parsers are documented to raise, and everything else lands here, so that a failure
    ///     while checking one file fails only that file, never the run. A read failure of the expected kind (see
    ///     <see cref="IsExpectedReadFailure"/>) is written as <c>File '{path}' {kind} checks could not be completed:
    ///     {reason}</c>; any other exception is written as <c>File '{path}' {kind} checks failed unexpectedly:
    ///     {Type}: {Message}</c> (see <see cref="UnexpectedFailureMarker"/>).
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container that holds the entry.</param>
    /// <param name="entryPath">The relative path of the entry within the container.</param>
    /// <param name="kind">The kind of check, named in the message (for example <c>XML</c>).</param>
    /// <param name="check">The check to run.</param>
    private static void RunGuarded(
        IContext context, IFileContainer container, string entryPath, string kind, Action check)
    {
        try
        {
            check();
        }
        catch (Exception ex) when (IsExpectedReadFailure(ex))
        {
            context.WriteError(
                $"File '{container.GetDisplayPath(entryPath)}' {kind} checks could not be completed: {MessageText.Sanitize(ex.Message)}");
        }
        // Generic catch is justified here: this is the safety net that keeps an unforeseen failure of one file
        // from ending the run. The failure is reported through WriteUnexpectedError (the same output as an ordinary
        // error) so that it is visible as a defect (the fuzz harness treats it as a crash) and is never swallowed
        // silently.
        catch (Exception ex)
        {
            context.WriteUnexpectedError(
                $"File '{container.GetDisplayPath(entryPath)}' {kind} checks {UnexpectedFailureMarker}: {Describe(ex)}");
        }
    }

    /// <summary>
    ///     Runs size and file-type assertions for a single matched entry, reporting violations.
    /// </summary>
    /// <remarks>
    ///     Each group of checks runs through <see cref="RunGuarded"/>, so an exception in one group is
    ///     reported for this entry and the next group, and the next entry, are still checked.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container that holds the entry.</param>
    /// <param name="entryPath">The relative path of the entry within the container.</param>
    private void RunEntryChecks(IContext context, IFileContainer container, string entryPath)
    {
        // Enforce size constraints when specified
        if (MinSize.HasValue || MaxSize.HasValue)
        {
            RunGuarded(context, container, entryPath, "size", () => CheckSize(context, container, entryPath));
        }

        // Delegate to each file-type assert unit when declared
        if (TextAssert != null)
        {
            RunGuarded(context, container, entryPath, "text", () => TextAssert?.Run(context, container, entryPath));
        }

        if (PdfAssert != null)
        {
            RunGuarded(context, container, entryPath, "PDF", () => PdfAssert?.Run(context, container, entryPath));
        }

        if (XmlAssert != null)
        {
            RunGuarded(context, container, entryPath, "XML", () => XmlAssert?.Run(context, container, entryPath));
        }

        if (HtmlAssert != null)
        {
            RunGuarded(context, container, entryPath, "HTML", () => HtmlAssert?.Run(context, container, entryPath));
        }

        if (YamlAssert != null)
        {
            RunGuarded(context, container, entryPath, "YAML", () => YamlAssert?.Run(context, container, entryPath));
        }

        if (JsonAssert != null)
        {
            RunGuarded(context, container, entryPath, "JSON", () => JsonAssert?.Run(context, container, entryPath));
        }

        if (ZipAssert != null)
        {
            RunGuarded(context, container, entryPath, "zip", () => ZipAssert?.Run(context, container, entryPath));
        }
    }

    /// <summary>
    ///     Enforces the size constraints on a single matched entry, reporting violations.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container that holds the entry.</param>
    /// <param name="entryPath">The relative path of the entry within the container.</param>
    private void CheckSize(IContext context, IFileContainer container, string entryPath)
    {
        var size = container.GetEntrySize(entryPath);
        var displayPath = container.GetDisplayPath(entryPath);

        if (MinSize.HasValue && size < MinSize.Value)
        {
            context.WriteError(
                $"File '{displayPath}' is {size} byte(s), which is less than the minimum {MinSize.Value} bytes");
        }

        if (MaxSize.HasValue && size > MaxSize.Value)
        {
            context.WriteError(
                $"File '{displayPath}' is {size} byte(s), which exceeds the maximum {MaxSize.Value} bytes");
        }
    }
}
