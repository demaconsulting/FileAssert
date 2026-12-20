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

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Applies the document-level PDF checks (version, tagging, encryption, claimed conformance, the PDF/A
///     and PDF/UA problem checks, attachments, bookmarks, form fields, well-formedness, text completeness,
///     and hidden text) to an opened PDF document.
/// </summary>
/// <remarks>
///     Every check is optional: a check whose key is absent from the configuration is not evaluated and
///     costs nothing. The expensive analyses (the per-page layout that yields text statistics, or the
///     structure tree that yields the tagged claim) run only when a check needs them, and the per-page
///     layout is shared with the body text rules through a lazily created layout. The <c>conformance</c>
///     key is a <em>claim</em> read from the document's XMP metadata and is not validated; the
///     <c>pdfa-clean</c> and <c>pdfua-clean</c> keys run PdfKit's PDF/A-3 and PDF/UA problem checkers.
///     Those are checkers, not validators: no problem found does not prove conformance. A count that PdfKit
///     could only read in part is never compared with its bounds: the check fails because the count
///     could not be fully determined. Text that comes from the document (the claimed conformance level and
///     the issue messages of PdfKit) is escaped and bounded by <see cref="MessageText"/> wherever a message
///     quotes it.
/// </remarks>
internal sealed class FileAssertPdfDocumentChecks
{
    /// <summary>The maximum number of page numbers named in a message.</summary>
    private const int MaxNamedPages = 20;

    /// <summary>The only PDF/A part the PDF/A problem check supports.</summary>
    private const int SupportedPdfaPart = 3;

    /// <summary>
    ///     Represents the parsed PDF version bounds.
    /// </summary>
    private sealed class VersionConstraint
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="VersionConstraint"/> class.
        /// </summary>
        /// <param name="min">The lowest version allowed, or null for no lower bound.</param>
        /// <param name="max">The highest version allowed, or null for no upper bound.</param>
        private VersionConstraint((int Major, int Minor)? min, (int Major, int Minor)? max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>Gets the lowest version allowed, or null for no lower bound.</summary>
        internal (int Major, int Minor)? Min { get; }

        /// <summary>Gets the highest version allowed, or null for no upper bound.</summary>
        internal (int Major, int Minor)? Max { get; }

        /// <summary>
        ///     Creates a <see cref="VersionConstraint"/> from the provided data.
        /// </summary>
        /// <param name="data">The version data from YAML configuration.</param>
        /// <returns>A new <see cref="VersionConstraint"/> instance.</returns>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when a bound is not of the form <c>major.minor</c>, when neither bound is given, or when
        ///     the minimum is greater than the maximum.
        /// </exception>
        internal static VersionConstraint FromData(FileAssertPdfVersionData data)
        {
            var min = ParseBound(data.Min, "min");
            var max = ParseBound(data.Max, "max");

            // At least one bound is needed, otherwise the key would check nothing
            if (min == null && max == null)
            {
                throw new InvalidOperationException("PDF 'version' must specify at least one of 'min' or 'max'");
            }

            // A range that no version can satisfy is a mistake, not a failing document
            if (min != null && max != null && min.Value.CompareTo(max.Value) > 0)
            {
                throw new InvalidOperationException(
                    $"PDF 'version' has min '{MessageText.Sanitize(data.Min)}' greater than max '{MessageText.Sanitize(data.Max)}'");
            }

            return new VersionConstraint(min, max);
        }

        /// <summary>
        ///     Applies the version constraints, reporting violations.
        /// </summary>
        /// <param name="context">The context used for reporting errors.</param>
        /// <param name="displayPath">The file being validated.</param>
        /// <param name="version">The effective version of the document.</param>
        internal void Apply(IContext context, string displayPath, Version version)
        {
            var actual = (version.Major, version.Minor);
            if (Min != null && actual.CompareTo(Min.Value) < 0)
            {
                context.WriteError(
                    $"File '{displayPath}' PDF version {Format(actual)} is below the minimum of {Format(Min.Value)}");
            }

            if (Max != null && actual.CompareTo(Max.Value) > 0)
            {
                context.WriteError(
                    $"File '{displayPath}' PDF version {Format(actual)} exceeds the maximum of {Format(Max.Value)}");
            }
        }

        /// <summary>
        ///     Formats a version as <c>major.minor</c>.
        /// </summary>
        /// <param name="version">The version to format.</param>
        /// <returns>The text of the version.</returns>
        private static string Format((int Major, int Minor) version)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{version.Major}.{version.Minor}");
        }

        /// <summary>
        ///     Parses one version bound.
        /// </summary>
        /// <param name="text">The bound text, or null when the bound is not given.</param>
        /// <param name="name">The name of the bound, used in the error message.</param>
        /// <returns>The parsed bound, or null when the bound is not given.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the text is not of the form <c>major.minor</c>.</exception>
        private static (int Major, int Minor)? ParseBound(string? text, string name)
        {
            if (text == null)
            {
                return null;
            }

            // Exactly two groups of plain decimal digits separated by one dot; the PDF versions are not
            // whitelisted so a future version needs no change here
            var parts = text.Split('.');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) &&
                int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
            {
                return (major, minor);
            }

            throw new InvalidOperationException(
                $"PDF 'version' {name} '{MessageText.Sanitize(text)}' is not a valid version; use the form 'major.minor', for example '1.7'");
        }
    }

    /// <summary>
    ///     Represents the PDF/A and PDF/UA conformance claims a document must make.
    /// </summary>
    private sealed class ConformanceClaim
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="ConformanceClaim"/> class.
        /// </summary>
        /// <param name="pdfaPart">The required PDF/A part, or null when no PDF/A claim is required.</param>
        /// <param name="pdfaLevel">The required PDF/A level letter, or null for any level.</param>
        /// <param name="pdfuaPart">The required PDF/UA part, or null when no PDF/UA claim is required.</param>
        private ConformanceClaim(int? pdfaPart, string? pdfaLevel, int? pdfuaPart)
        {
            PdfaPart = pdfaPart;
            PdfaLevel = pdfaLevel;
            PdfuaPart = pdfuaPart;
        }

        /// <summary>Gets the required PDF/A part, or null when no PDF/A claim is required.</summary>
        internal int? PdfaPart { get; }

        /// <summary>Gets the required PDF/A level letter, or null for any level.</summary>
        internal string? PdfaLevel { get; }

        /// <summary>Gets the required PDF/UA part, or null when no PDF/UA claim is required.</summary>
        internal int? PdfuaPart { get; }

        /// <summary>
        ///     Creates a <see cref="ConformanceClaim"/> from the provided data.
        /// </summary>
        /// <param name="data">The conformance data from YAML configuration.</param>
        /// <returns>A new <see cref="ConformanceClaim"/> instance.</returns>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when neither claim is given, when the PDF/A text is not a part with an optional level
        ///     that exists for that part, or when the PDF/UA part is not 1 or 2.
        /// </exception>
        internal static ConformanceClaim FromData(FileAssertPdfConformanceData data)
        {
            if (data.Pdfa == null && data.Pdfua == null)
            {
                throw new InvalidOperationException("PDF 'conformance' must specify at least one of 'pdfa' or 'pdfua'");
            }

            int? pdfaPart = null;
            string? pdfaLevel = null;
            if (data.Pdfa != null)
            {
                (pdfaPart, pdfaLevel) = ParsePdfa(data.Pdfa);
            }

            if (data.Pdfua != null && data.Pdfua != 1 && data.Pdfua != 2)
            {
                throw new InvalidOperationException(
                    $"PDF 'conformance' pdfua '{data.Pdfua}' is not valid; use part 1 or 2");
            }

            return new ConformanceClaim(pdfaPart, pdfaLevel, data.Pdfua);
        }

        /// <summary>
        ///     Applies the claims, reporting violations.
        /// </summary>
        /// <param name="context">The context used for reporting errors.</param>
        /// <param name="displayPath">The file being validated.</param>
        /// <param name="xmp">The XMP information of the document, or null when it has no XMP metadata.</param>
        internal void Apply(IContext context, string displayPath, PdfXmpInfo? xmp)
        {
            if (PdfaPart != null)
            {
                ApplyPdfa(context, displayPath, xmp);
            }

            if (PdfuaPart != null)
            {
                ApplyPdfua(context, displayPath, xmp);
            }
        }

        /// <summary>
        ///     Applies the PDF/A claim, reporting a violation.
        /// </summary>
        /// <param name="context">The context used for reporting errors.</param>
        /// <param name="displayPath">The file being validated.</param>
        /// <param name="xmp">The XMP information of the document, or null when it has no XMP metadata.</param>
        private void ApplyPdfa(IContext context, string displayPath, PdfXmpInfo? xmp)
        {
            var expected = $"PDF/A-{PdfaPart}{PdfaLevel}";
            var problem = DescribeProblem(xmp, "PDF/A", expected, () =>
            {
                var claim = xmp!.PdfA;
                if (claim == null)
                {
                    return (false, null);
                }

                // The level comes from the XMP packet and has no length limit, so it is escaped and bounded
                var level = MessageText.Sanitize(claim.Conformance?.ToUpperInvariant(), MessageText.MaxNameLength);
                var matches = claim.Part == PdfaPart &&
                              (PdfaLevel == null || string.Equals(claim.Conformance, PdfaLevel, StringComparison.OrdinalIgnoreCase));
                return (matches, $"PDF/A-{claim.Part}{level}");
            });
            if (problem != null)
            {
                context.WriteError($"File '{displayPath}' {problem}");
            }
        }

        /// <summary>
        ///     Applies the PDF/UA claim, reporting a violation.
        /// </summary>
        /// <param name="context">The context used for reporting errors.</param>
        /// <param name="displayPath">The file being validated.</param>
        /// <param name="xmp">The XMP information of the document, or null when it has no XMP metadata.</param>
        private void ApplyPdfua(IContext context, string displayPath, PdfXmpInfo? xmp)
        {
            var expected = $"PDF/UA-{PdfuaPart}";
            var problem = DescribeProblem(xmp, "PDF/UA", expected, () =>
            {
                var claim = xmp!.PdfUaPart;
                return claim == null ? (false, null) : (claim == PdfuaPart, $"PDF/UA-{claim}");
            });
            if (problem != null)
            {
                context.WriteError($"File '{displayPath}' {problem}");
            }
        }

        /// <summary>
        ///     Describes why a claim is not satisfied, distinguishing the four reasons.
        /// </summary>
        /// <param name="xmp">The XMP information of the document, or null when it has no XMP metadata.</param>
        /// <param name="standard">The name of the standard, for example <c>PDF/A</c>.</param>
        /// <param name="expected">The expected claim, for example <c>PDF/A-3B</c>.</param>
        /// <param name="evaluate">
        ///     Evaluates the claim of a well-formed XMP packet: whether it matches, and the text of the claim
        ///     (null when the document makes no such claim).
        /// </param>
        /// <returns>The description of the problem as a sentence about the PDF, or null when the claim is satisfied.</returns>
        private static string? DescribeProblem(
            PdfXmpInfo? xmp,
            string standard,
            string expected,
            Func<(bool Matches, string? Claimed)> evaluate)
        {
            // No metadata stream at all: nothing can be claimed
            if (xmp == null)
            {
                return $"PDF does not claim {standard} conformance (expected {expected}) because it has no XMP metadata";
            }

            // The packet cannot be read reliably, so neither presence nor absence of a claim is known
            if (!xmp.IsWellFormed)
            {
                return $"PDF conformance claim (expected {expected}) could not be determined because its XMP metadata is not well formed";
            }

            var (matches, claimed) = evaluate();
            if (claimed == null)
            {
                return $"PDF does not claim {standard} conformance (expected {expected})";
            }

            return matches ? null : $"PDF claims {claimed}, not the expected {expected}";
        }

        /// <summary>
        ///     Parses the PDF/A claim text.
        /// </summary>
        /// <param name="text">The text: a part from 1 to 4 optionally followed by one level letter.</param>
        /// <returns>The part and the upper-case level letter (null for any level).</returns>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when the text does not have that form or the level does not exist for the part.
        /// </exception>
        private static (int Part, string? Level) ParsePdfa(string text)
        {
            // Part 1 has levels a and b; parts 2 and 3 have a, b, and u; part 4 has e and f
            var match = Regex.Match(text, "^([1-4])([A-Za-z])?$", RegexOptions.CultureInvariant, RegexTimeout.Default);
            if (match.Success)
            {
                var part = match.Groups[1].Value[0] - '0';
                if (!match.Groups[2].Success)
                {
                    return (part, null);
                }

                var level = match.Groups[2].Value.ToUpperInvariant();
                var allowed = part switch
                {
                    1 => "AB",
                    4 => "EF",
                    _ => "ABU"
                };
                if (allowed.Contains(level, StringComparison.Ordinal))
                {
                    return (part, level);
                }
            }

            throw new InvalidOperationException(
                $"PDF 'conformance' pdfa '{MessageText.Sanitize(text)}' is not valid; use a part from 1 to 4 optionally followed by a level, for example '3b' or '3'");
        }
    }

    /// <summary>
    ///     Represents the bounds of an element count (attachments, bookmarks, or form fields).
    /// </summary>
    internal sealed class CountConstraint
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="CountConstraint"/> class.
        /// </summary>
        /// <param name="noun">The plural-neutral name of the counted element, for example <c>attachment(s)</c>.</param>
        /// <param name="min">The minimum count, or null for no lower bound.</param>
        /// <param name="max">The maximum count, or null for no upper bound.</param>
        private CountConstraint(string noun, int? min, int? max)
        {
            Noun = noun;
            Min = min;
            Max = max;
        }

        /// <summary>Gets the name of the counted element.</summary>
        internal string Noun { get; }

        /// <summary>Gets the minimum count, or null for no lower bound.</summary>
        internal int? Min { get; }

        /// <summary>Gets the maximum count, or null for no upper bound.</summary>
        internal int? Max { get; }

        /// <summary>
        ///     Creates a <see cref="CountConstraint"/> from the provided data.
        /// </summary>
        /// <param name="key">The configuration key, used in error messages.</param>
        /// <param name="noun">The name of the counted element, used in failure messages.</param>
        /// <param name="data">The count data from YAML configuration.</param>
        /// <returns>A new <see cref="CountConstraint"/> instance.</returns>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when a bound is negative, when neither bound is given, or when min is greater than max.
        /// </exception>
        internal static CountConstraint FromData(string key, string noun, FileAssertPdfCountData data)
        {
            if (data.Min < 0 || data.Max < 0)
            {
                throw new InvalidOperationException($"PDF '{key}' must not have a negative min or max");
            }

            if (data.Min == null && data.Max == null)
            {
                throw new InvalidOperationException($"PDF '{key}' must specify at least one of 'min' or 'max'");
            }

            if (data.Min > data.Max)
            {
                throw new InvalidOperationException($"PDF '{key}' has min greater than max");
            }

            return new CountConstraint(noun, data.Min, data.Max);
        }
    }

    /// <summary>The version constraints, or null when the version is not checked.</summary>
    private readonly VersionConstraint? _version;

    /// <summary>Whether the document must be tagged (true) or untagged (false); null when not checked.</summary>
    private readonly bool? _tagged;

    /// <summary>Whether the document must be encrypted (true) or not (false); null when not checked.</summary>
    private readonly bool? _encrypted;

    /// <summary>The conformance claims, or null when conformance is not checked.</summary>
    private readonly ConformanceClaim? _conformance;

    /// <summary>The attachment count constraints, or null when not checked.</summary>
    private readonly CountConstraint? _attachments;

    /// <summary>The bookmark count constraints, or null when not checked.</summary>
    private readonly CountConstraint? _bookmarks;

    /// <summary>The form field count constraints, or null when not checked.</summary>
    private readonly CountConstraint? _formFields;

    /// <summary>Whether the document must be well formed.</summary>
    private readonly bool _wellFormed;

    /// <summary>
    ///     Whether the PDF/A-3 problem check must find no problem (true) or at least one (false); null when
    ///     not checked.
    /// </summary>
    private readonly bool? _pdfaClean;

    /// <summary>
    ///     Whether the PDF/UA problem check must find no error (true) or at least one (false); null when
    ///     not checked.
    /// </summary>
    private readonly bool? _pdfuaClean;

    /// <summary>Whether the text of every page must be completely readable.</summary>
    private readonly bool _textComplete;

    /// <summary>Whether the document must contain (true) or not contain (false) hidden text; null when not checked.</summary>
    private readonly bool? _hiddenText;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertPdfDocumentChecks"/> class.
    /// </summary>
    /// <param name="data">The validated PDF data.</param>
    private FileAssertPdfDocumentChecks(FileAssertPdfData data)
    {
        _version = data.Version != null ? VersionConstraint.FromData(data.Version) : null;
        _tagged = data.Tagged;
        _encrypted = data.Encrypted;
        _conformance = data.Conformance != null ? ConformanceClaim.FromData(data.Conformance) : null;
        _attachments = data.Attachments != null
            ? CountConstraint.FromData("attachments", "attachment(s)", data.Attachments)
            : null;
        _bookmarks = data.Bookmarks != null
            ? CountConstraint.FromData("bookmarks", "bookmark(s)", data.Bookmarks)
            : null;
        _formFields = data.FormFields != null
            ? CountConstraint.FromData("form-fields", "form field(s)", data.FormFields)
            : null;
        _pdfaClean = data.PdfaClean;
        _pdfuaClean = data.PdfuaClean;
        _wellFormed = RequireTrue(data.WellFormed, "well-formed");
        _textComplete = RequireTrue(data.TextComplete, "text-complete");
        _hiddenText = data.HiddenText;
    }

    /// <summary>
    ///     Gets a value indicating whether a check needs the per-page layout analysis (text completeness
    ///     or hidden text), which the body text rules share.
    /// </summary>
    internal bool RequiresLayout => _textComplete || _hiddenText != null;

    /// <summary>
    ///     Gets a value indicating whether at least one document-level check is configured (version, tagged,
    ///     encrypted, conformance claim, PDF/A or PDF/UA problem check, attachment, bookmark or form-field
    ///     count, well-formed, text-complete, or hidden text).
    /// </summary>
    /// <remarks>
    ///     The owning PDF assertion uses this to reject a <c>pdf</c> block that would check nothing. The
    ///     digital signature checks are held by the owner, not here, and are not part of this answer.
    /// </remarks>
    internal bool HasChecks
    {
        get
        {
            // The two flags that are plain booleans: true means the check is configured
            var hasFlagCheck = _wellFormed || _textComplete;

            // Every other check is held as null when it is not configured
            object?[] optionalChecks =
            [
                _version, _tagged, _encrypted, _conformance, _attachments, _bookmarks, _formFields,
                _pdfaClean, _pdfuaClean, _hiddenText
            ];
            return hasFlagCheck || optionalChecks.Any(check => check != null);
        }
    }

    /// <summary>
    ///     Creates a new <see cref="FileAssertPdfDocumentChecks"/> from the provided PDF data.
    /// </summary>
    /// <param name="data">The PDF data deserialized from YAML configuration.</param>
    /// <returns>A new <see cref="FileAssertPdfDocumentChecks"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a document check is configured with an invalid value: a malformed version, a
    ///     version or count range with min greater than max, a negative or missing count bound, an invalid
    ///     conformance claim, or <c>false</c> for a check that accepts only <c>true</c>.
    /// </exception>
    internal static FileAssertPdfDocumentChecks Create(FileAssertPdfData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new FileAssertPdfDocumentChecks(data);
    }

    /// <summary>
    ///     Applies the configured document checks to an opened PDF document, reporting violations.
    /// </summary>
    /// <remarks>
    ///     The checks run in a fixed order: version, tagged, encrypted, conformance claim, the PDF/A problem
    ///     check, the PDF/UA problem check, attachments, bookmarks,
    ///     form fields, text completeness, hidden text, and well-formedness last, because reading the
    ///     document can repair it and the repair flag is only complete after everything was read. Each
    ///     violated check reports once. The layout is created only when a check needs it.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="document">The opened PDF document to check.</param>
    /// <param name="layout">The lazily created layout analysis of the document.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    internal void Apply(IContext context, string displayPath, PdfDocument document, Lazy<PdfLayoutDocument> layout)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(displayPath);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layout);

        _version?.Apply(context, displayPath, document.Version);

        if (_tagged != null)
        {
            ApplyTagged(context, displayPath, document, layout);
        }

        if (_encrypted != null && document.IsEncrypted != _encrypted)
        {
            context.WriteError(_encrypted.Value
                ? $"File '{displayPath}' PDF is not encrypted but is required to be"
                : $"File '{displayPath}' PDF is encrypted but is required not to be");
        }

        _conformance?.Apply(context, displayPath, document.GetXmpInfo());

        if (_pdfaClean != null)
        {
            ApplyPdfaClean(context, displayPath, document, _pdfaClean.Value);
        }

        if (_pdfuaClean != null)
        {
            ApplyPdfuaClean(context, displayPath, document, _pdfuaClean.Value);
        }

        if (_attachments != null)
        {
            var files = document.EmbeddedFiles;
            ApplyCount(context, displayPath, _attachments.Noun, files.Count, files.IsTruncated, _attachments.Min, _attachments.Max);
        }

        if (_bookmarks != null)
        {
            var outline = document.Outline;
            ApplyCount(context, displayPath, _bookmarks.Noun, outline.TotalCount, outline.IsTruncated, _bookmarks.Min, _bookmarks.Max);
        }

        if (_formFields != null)
        {
            var form = document.Form;
            ApplyCount(context, displayPath, _formFields.Noun, form.TerminalFields.Count, form.IsTruncated, _formFields.Min, _formFields.Max);
        }

        if (_textComplete)
        {
            ApplyTextComplete(context, displayPath, layout.Value);
        }

        if (_hiddenText != null)
        {
            ApplyHiddenText(context, displayPath, layout.Value, _hiddenText.Value);
        }

        if (_wellFormed)
        {
            ApplyWellFormed(context, displayPath, document);
        }
    }

    /// <summary>
    ///     Formats one-based page numbers as a bounded, comma separated list.
    /// </summary>
    /// <param name="oneBasedPages">The page numbers, in the order to name them.</param>
    /// <returns>
    ///     The first pages as a comma separated list, followed by <c>and others</c> when there are more than
    ///     the limit.
    /// </returns>
    internal static string FormatPageList(IEnumerable<int> oneBasedPages)
    {
        ArgumentNullException.ThrowIfNull(oneBasedPages);

        var pages = oneBasedPages.ToList();
        var named = string.Join(
            ", ",
            pages.Take(MaxNamedPages).Select(n => n.ToString(CultureInfo.InvariantCulture)));
        return pages.Count > MaxNamedPages ? $"{named}, and others" : named;
    }

    /// <summary>
    ///     Applies a count constraint, reporting violations.
    /// </summary>
    /// <remarks>
    ///     A count that PdfKit could only read in part is never compared with the bounds: a partial count
    ///     could satisfy or violate a bound wrongly, so the check fails with a single message instead.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="noun">The name of the counted element, for example <c>attachment(s)</c>.</param>
    /// <param name="count">The number of elements read.</param>
    /// <param name="truncated">Whether PdfKit stopped reading before the end, so the count is partial.</param>
    /// <param name="min">The minimum count, or null for no lower bound.</param>
    /// <param name="max">The maximum count, or null for no upper bound.</param>
    internal static void ApplyCount(
        IContext context,
        string displayPath,
        string noun,
        int count,
        bool truncated,
        int? min,
        int? max)
    {
        ArgumentNullException.ThrowIfNull(context);

        // A partial count cannot be compared with any bound
        if (truncated)
        {
            context.WriteError(
                $"File '{displayPath}' PDF number of {noun} could not be fully determined because PdfKit could not read the complete list of {noun}");
            return;
        }

        if (min.HasValue && count < min.Value)
        {
            context.WriteError(
                $"File '{displayPath}' PDF has {count} {noun} which is below the minimum of {min.Value}");
        }

        if (max.HasValue && count > max.Value)
        {
            context.WriteError(
                $"File '{displayPath}' PDF has {count} {noun} which exceeds the maximum of {max.Value}");
        }
    }

    /// <summary>
    ///     Checks that a flag which accepts only <c>true</c> is not <c>false</c>.
    /// </summary>
    /// <param name="value">The configured value, or null when the key is absent.</param>
    /// <param name="key">The configuration key, used in the error message.</param>
    /// <returns>True when the check is configured (the value is true).</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value is false.</exception>
    internal static bool RequireTrue(bool? value, string key)
    {
        if (value == false)
        {
            throw new InvalidOperationException($"PDF '{key}' must be true; omit it to leave it unchecked");
        }

        return value == true;
    }

    /// <summary>
    ///     Applies the tagged check, reusing the layout analysis when one exists or will be needed anyway.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="document">The opened PDF document.</param>
    /// <param name="layout">The lazily created layout analysis of the document.</param>
    private void ApplyTagged(IContext context, string displayPath, PdfDocument document, Lazy<PdfLayoutDocument> layout)
    {
        // The layout reports the same claim as the structure tree; reuse it when it exists or another
        // check will build it, and otherwise read only the (much cheaper) structure tree
        var isTagged = layout.IsValueCreated || RequiresLayout
            ? layout.Value.IsTagged
            : PdfStructureTree.Read(document).IsTagged;

        if (isTagged != _tagged)
        {
            context.WriteError(_tagged == true
                ? $"File '{displayPath}' PDF is not a tagged PDF but is required to be"
                : $"File '{displayPath}' PDF is a tagged PDF but is required not to be");
        }
    }

    /// <summary>
    ///     Applies the PDF/A problem check.
    /// </summary>
    /// <remarks>
    ///     PdfKit's checker tests a fixed PDF/A-3 profile and is a checker, not a validator: an empty list
    ///     means that none of the problems it knows was found. A document whose XMP metadata claims another
    ///     PDF/A part is not validated at all, which is a failure whichever value is configured, because
    ///     neither answer could be given.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="document">The opened PDF document.</param>
    /// <param name="expectClean">Whether no problem (true) or at least one problem (false) is required.</param>
    private static void ApplyPdfaClean(IContext context, string displayPath, PdfDocument document, bool expectClean)
    {
        // A readable claim of another part cannot be validated; a missing or unreadable claim is left to the
        // checker, which reports it as a problem
        var xmp = document.GetXmpInfo();
        var claim = xmp is { IsWellFormed: true } ? xmp.PdfA : null;
        if (claim != null && claim.Part != SupportedPdfaPart)
        {
            var claimedLevel = MessageText.Sanitize(claim.Conformance?.ToUpperInvariant(), MessageText.MaxNameLength);
            context.WriteError(
                $"File '{displayPath}' PDF claims PDF/A-{claim.Part}{claimedLevel}; the PDF/A check supports only PDF/A-3 (levels A, B, and U), so the document cannot be validated");
            return;
        }

        var problems = PdfAChecker.Check(document).Select(issue => issue.Message).ToList();
        if (expectClean && problems.Count > 0)
        {
            context.WriteError($"File '{displayPath}' PDF/A check found {DescribeIssueList(problems)}");
        }
        else if (!expectClean && problems.Count == 0)
        {
            context.WriteError($"File '{displayPath}' PDF/A check found no issues but issues are required");
        }
    }

    /// <summary>
    ///     Applies the PDF/UA problem check.
    /// </summary>
    /// <remarks>
    ///     Only error-severity issues are problems, as for the well-formed check. Warning-severity issues
    ///     (which PdfKit says may be a false alarm) are reported as warnings and never change the result.
    ///     PdfKit checks the rules of PDF/UA-1 whichever part the document claims, so a claim of part 2
    ///     is reported as a warning.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="document">The opened PDF document.</param>
    /// <param name="expectClean">Whether no error (true) or at least one error (false) is required.</param>
    private static void ApplyPdfuaClean(IContext context, string displayPath, PdfDocument document, bool expectClean)
    {
        var xmp = document.GetXmpInfo();
        if (xmp is { IsWellFormed: true, PdfUaPart: 2 })
        {
            context.WriteWarning(
                $"File '{displayPath}' PDF claims PDF/UA-2; the PDF/UA check applies the rules of PDF/UA-1");
        }

        var issues = PdfUaChecker.Check(document);
        var errors = issues
            .Where(issue => issue.Severity == PdfIssueSeverity.Error)
            .Select(DescribeUaIssue)
            .ToList();
        var warnings = issues
            .Where(issue => issue.Severity != PdfIssueSeverity.Error)
            .Select(DescribeUaIssue)
            .ToList();

        if (warnings.Count > 0)
        {
            context.WriteWarning($"File '{displayPath}' PDF/UA check found {DescribeIssueList(warnings)} (warnings)");
        }

        if (expectClean && errors.Count > 0)
        {
            context.WriteError($"File '{displayPath}' PDF/UA check found {DescribeIssueList(errors)}");
        }
        else if (!expectClean && errors.Count == 0)
        {
            context.WriteError($"File '{displayPath}' PDF/UA check found no errors but errors are required");
        }
    }

    /// <summary>
    ///     Describes one PDF/UA issue, naming its page when it has one.
    /// </summary>
    /// <remarks>
    ///     The issue text comes from the document; it is escaped and bounded when the issues are listed by
    ///     <see cref="DescribeIssueList"/>.
    /// </remarks>
    /// <param name="issue">The issue.</param>
    /// <returns>The message, prefixed by the one-based page number for an issue of a page.</returns>
    private static string DescribeUaIssue(PdfUaIssue issue)
    {
        return issue.PageIndex == null
            ? issue.Message
            : string.Create(CultureInfo.InvariantCulture, $"page {issue.PageIndex.Value + 1}: {issue.Message}");
    }

    /// <summary>
    ///     Applies the text completeness check.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="layout">The layout analysis of the document.</param>
    private static void ApplyTextComplete(IContext context, string displayPath, PdfLayoutDocument layout)
    {
        var truncated = layout.Pages.Where(p => p.IsTruncated).Select(p => p.PageIndex + 1).ToList();
        var unmapped = layout.Pages.Where(p => p.Statistics.UnmappedGlyphCount > 0).Select(p => p.PageIndex + 1).ToList();
        if (truncated.Count == 0 && unmapped.Count == 0)
        {
            return;
        }

        var problems = new List<string>();
        if (truncated.Count > 0)
        {
            problems.Add($"page(s) {FormatPageList(truncated)} contain too much text to analyze fully");
        }

        if (unmapped.Count > 0)
        {
            problems.Add($"page(s) {FormatPageList(unmapped)} contain characters that cannot be mapped to text");
        }

        context.WriteError($"File '{displayPath}' PDF text is not complete: {string.Join("; ", problems)}");
    }

    /// <summary>
    ///     Applies the hidden text check.
    /// </summary>
    /// <remarks>
    ///     The count and the reasons come from PdfKit's own definition of hidden text. A truncated page
    ///     counts only the letters analyzed, so an absence of hidden text cannot be established for it.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="layout">The layout analysis of the document.</param>
    /// <param name="expected">Whether hidden text is required (true) or forbidden (false).</param>
    private static void ApplyHiddenText(IContext context, string displayPath, PdfLayoutDocument layout, bool expected)
    {
        var hiddenPages = layout.Pages.Where(p => p.Statistics.HiddenGlyphCount > 0).ToList();
        var anyTruncated = layout.Pages.Any(p => p.IsTruncated);

        // Hidden text was found
        if (hiddenPages.Count > 0)
        {
            if (!expected)
            {
                context.WriteError(
                    $"File '{displayPath}' PDF contains hidden text on page(s) {FormatPageList(hiddenPages.Select(p => p.PageIndex + 1))} ({DescribeReasons(hiddenPages)})");
            }

            return;
        }

        // None was found, but a truncated page was only partly analyzed: neither answer is established
        if (anyTruncated)
        {
            context.WriteError(
                $"File '{displayPath}' PDF hidden text could not be fully determined because some pages contain too much text to analyze fully");
            return;
        }

        if (expected)
        {
            context.WriteError($"File '{displayPath}' PDF contains no hidden text but is required to");
        }
    }

    /// <summary>
    ///     Describes the reasons text was hidden, summed over the pages.
    /// </summary>
    /// <param name="pages">The pages that contain hidden text.</param>
    /// <returns>The reasons with their glyph counts, for example <c>invisible render mode: 6</c>.</returns>
    private static string DescribeReasons(IEnumerable<PdfLayoutPage> pages)
    {
        // Sum the glyph count of each individual reason (a key can combine several flags)
        var totals = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var page in pages)
        {
            foreach (var (reasons, count) in page.Statistics.HiddenGlyphReasonCounts)
            {
                var reasonWords = reasons.ToString()
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(SplitWords);
                foreach (var words in reasonWords)
                {
                    totals[words] = totals.GetValueOrDefault(words) + count;
                }
            }
        }

        return totals.Count == 0
            ? "no reason recorded"
            : string.Join("; ", totals.Select(t => $"{t.Key}: {t.Value}"));
    }

    /// <summary>
    ///     Converts a PascalCase name to lower-case words.
    /// </summary>
    /// <param name="name">The name, for example <c>InvisibleRenderMode</c>.</param>
    /// <returns>The words, for example <c>invisible render mode</c>.</returns>
    private static string SplitWords(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        foreach (var c in name)
        {
            if (char.IsUpper(c) && builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Applies the well-formedness check.
    /// </summary>
    /// <remarks>
    ///     A document is well formed when PdfKit did not have to repair it and the page validation found no
    ///     error-severity issue. Warnings and informational issues are deliberately not failures.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="document">The opened PDF document.</param>
    private static void ApplyWellFormed(IContext context, string displayPath, PdfDocument document)
    {
        // Validate first: it loads every page, which can itself trigger a repair; the repair flag is read after
        var errors = document.ValidatePages()
            .Where(issue => issue.Severity == PdfIssueSeverity.Error)
            .Select(issue => issue.Message)
            .ToList();
        var repaired = document.IsRepaired;
        if (!repaired && errors.Count == 0)
        {
            return;
        }

        context.WriteError($"File '{displayPath}' PDF is not well formed: {DescribeWellFormedProblems(repaired, errors)}");
    }

    /// <summary>
    ///     Describes why a document is not well formed, quoting a bounded number of issue messages.
    /// </summary>
    /// <remarks>
    ///     The messages derive from the document, so <see cref="MessageText.DescribeList"/> escapes and bounds
    ///     each one and lists at most <see cref="MessageText.MaxListedItems"/> of them.
    /// </remarks>
    /// <param name="repaired">Whether PdfKit had to repair the file structure.</param>
    /// <param name="errors">The messages of the error-severity issues.</param>
    /// <returns>
    ///     The description: the repair, and the first issue messages followed by the number of further
    ///     issues.
    /// </returns>
    internal static string DescribeWellFormedProblems(bool repaired, IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var problems = new List<string>();
        if (repaired)
        {
            problems.Add("the file structure had to be repaired to read it");
        }

        if (errors.Count > 0)
        {
            problems.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{errors.Count} error(s): {MessageText.DescribeList(errors)}"));
        }

        return string.Join("; ", problems);
    }

    /// <summary>
    ///     Describes a list of issue messages, quoting a bounded number of them.
    /// </summary>
    /// <remarks>
    ///     The messages derive from the document, so <see cref="MessageText.DescribeList"/> escapes and bounds
    ///     each one and lists at most <see cref="MessageText.MaxListedItems"/> of them.
    /// </remarks>
    /// <param name="messages">The issue messages.</param>
    /// <returns>
    ///     The number of issues, the first messages separated by semicolons, and the number of further
    ///     issues when there are more than the limit.
    /// </returns>
    internal static string DescribeIssueList(IReadOnlyList<string> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{messages.Count} issue(s): {MessageText.DescribeList(messages)}");
    }
}
