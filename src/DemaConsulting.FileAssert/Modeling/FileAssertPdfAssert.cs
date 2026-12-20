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

using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Applies PDF-specific assertions (metadata, page count, body text, and document-level checks) to a
///     matched file.
/// </summary>
/// <remarks>
///     The document-level checks (version, tagging, encryption, claimed conformance, the PDF/A and PDF/UA
///     problem checks, attachments,
///     bookmarks, form fields, well-formedness, text completeness, and hidden text) are delegated to
///     <see cref="FileAssertPdfDocumentChecks"/>. The per-page layout analysis is created lazily and
///     shared, so it runs once and only when the body text rules or a check needs it.
///     The digital signature checks are delegated to <see cref="FileAssertPdfSignatureChecks"/>, which
///     verifies the raw file: the entry is read a second time, only when a <c>signatures</c> key is
///     configured, and the password is passed to PdfKit as an option value that is never written.
///     A failure while checking one file (an unexpected parse or runtime error after the file was opened,
///     or a metadata regular expression that times out) fails only that file's test: it is reported as an
///     assertion failure and the run continues with the remaining files.
///     Body text is extracted in reading order: PdfKit's layout analysis groups the glyphs of each page
///     into blocks and orders them as a reader would read them, so a multi-column page reads column by
///     column rather than in the order the producer happened to draw the text. A tagged page is read in the
///     order and paragraphs of its structure, and a word hyphenated across a line break is joined again.
///     A document that needs a user password is opened with the configured password. The password is a
///     secret: it may be written as environment variable references, which are resolved only when the
///     assertions run, and it never appears in any message, exception text, or result this class produces.
/// </remarks>
internal sealed class FileAssertPdfAssert
{
    /// <summary>
    ///     The Unicode replacement character (code point U+FFFD) that stands in for a glyph PdfKit cannot map
    ///     to text. It is the value PdfKit 0.1.0-beta.11 uses by default, pinned here so a change of the
    ///     PdfKit default cannot change the extracted text. It is built from its code point rather than
    ///     written as an escape sequence so the spell checker has no token to flag. It is declared before the
    ///     option fields because their initializers use it.
    /// </summary>
    private static readonly string UnmappedCharacterReplacement = char.ConvertFromUtf32(0xFFFD);

    /// <summary>
    ///     The layout options used to extract body text.
    /// </summary>
    /// <remarks>
    ///     Every option that affects the extracted text is stated explicitly, even where a value equals the
    ///     default of PdfKit 0.1.0-beta.11, so a PdfKit update cannot silently change what text the assertions
    ///     see. The one deliberate exception is the dehyphenation compound-prefix list of
    ///     <see cref="ParagraphTextOptions"/>, which follows PdfKit. The deliberate non-defaults are
    ///     <c>IncludeImages</c> (false: images are not text), <c>InferHeadings</c> (false: the assertions read
    ///     text, not heading levels) and <c>Text.MinimumContrast</c> (1: no low-contrast hidden-text flagging,
    ///     where PdfKit uses 1.1); every other value equals the PdfKit default. Hidden text (such as the
    ///     invisible OCR layer of a scanned document) is included, annotation appearance text is not body text,
    ///     and content marked as an artifact is kept out of the body and reported as a decoration
    ///     (<c>HonorArtifacts</c> is true), because the page text appends the decorations itself.
    ///     <see cref="PdfLayoutMode.Automatic"/> lays a page out from its tagged structure when that
    ///     structure is usable (it covers at least 90 percent of the non-artifact text of the page) and by
    ///     page geometry otherwise. <c>RegionDetection</c> does not choose between the two; it only selects
    ///     how tables and lists are reported as regions, and is pinned to the tagged structure so no geometric
    ///     table or list detection is run; the geometric region options are stated only so that no option
    ///     is left to the PdfKit defaults. The structure content options of <c>Reading</c> are null, which
    ///     makes PdfKit read the structure with the <c>Text</c> options below. The tests compare every value
    ///     with an explicit expectation and fail when PdfKit gains an option that is not decided here.
    /// </remarks>
    internal static readonly PdfLayoutOptions LayoutOptions = new()
    {
        Mode = PdfLayoutMode.Automatic,
        PageIndexes = null,
        Text = new PdfTextExtractionOptions
        {
            IncludeInvisibleText = true,
            UnmappedCharacter = UnmappedCharacterReplacement,
            ApplyActualText = true,
            MaxTextLength = 16_000_000,
            MaxIssues = 1_000,
            HiddenText = PdfHiddenTextHandling.Include,
            MinimumVisibleFontSize = 1.0,
            MinimumContrast = 1.0,
            OptionalContent = null,
            AnnotationAppearances = PdfAnnotationAppearanceKinds.None,
            ExpandLigatures = false,
            UnicodeNormalization = PdfUnicodeNormalization.None
        },
        Reading = new PdfLogicalReadingOptions
        {
            Structure = new PdfStructureReadOptions { MaxDepth = 256, MaxNodes = 1_048_576 },
            Content = null,
            MaxTextLength = 16_000_000,
            MinimumCoverage = 0.9,
            IncludeArtifacts = false
        },
        IncludeImages = false,
        HonorArtifacts = true,
        MaxLettersPerPage = 250_000,
        Words = new PdfWordOptions
        {
            DirectionTolerance = 1.0,
            BaselineTolerance = 0.3,
            WordGapRatio = 0.2,
            AdaptiveMinGaps = 4,
            MinWordGapRatio = 0.1,
            MaxWordGapRatio = 0.6,
            RemoveDuplicates = true,
            DuplicateTolerance = 0.1
        },
        Lines = new PdfLineOptions
        {
            VerticalOverlap = 0.5,
            MaxWordGap = 1.0,
            DetectBaselineShift = true,
            ScriptMaxSizeRatio = 0.85,
            ScriptMinShiftRatio = 0.15
        },
        Blocks = new PdfBlockOptions
        {
            MaxLineGap = 1.0,
            MinHorizontalOverlap = 0.3,
            FontSizeTolerance = 0.2,
            ParagraphSpacing = 0.5,
            SplitAtIndent = true,
            IndentRatio = 1.0,
            MinColumnGap = 1.0,
            MaxColumnBlocks = 400
        },
        Figures = new PdfFigureOptions
        {
            MinSizeRatio = 2.0,
            MaxPageAreaRatio = 0.8,
            MaxTextCoverage = 0.5
        },
        ReadingOrder = new PdfReadingOrderOptions
        {
            Tolerance = 0.5,
            MaxGraphItems = 400
        },
        HeadersFooters = new PdfHeaderFooterOptions
        {
            CandidatesPerEdge = 5,
            Threshold = 0.5,
            UseParity = true,
            MaxCompareLength = 64
        },
        StructuredRegions = true,
        InferHeadings = false,
        RegionDetection = PdfLayoutRegionDetection.Tagged,
        GeometricRegions = new PdfGeometricRegionOptions
        {
            DetectRuledTables = true,
            DetectWhitespaceTables = true,
            DetectLists = true,
            JoinTablesAcrossPages = true,
            RulingToleranceRatio = 0.2,
            MaxRulingThicknessRatio = 0.3,
            MinRulingLengthRatio = 1.0,
            MaxRulings = 5_000,
            MaxGridCells = 20_000,
            MinRuledRows = 2,
            MinRuledColumns = 2,
            MinRuledFraction = 0.5,
            WhitespaceMinRows = 3,
            WhitespaceMinColumns = 3,
            MaxCellWords = 6,
            MaxMeanCellWords = 3.0,
            MaxRowSpacingRatio = 2.5,
            MaxRowSpacingVariation = 1.75,
            AlignmentToleranceRatio = 0.5,
            MinAlignedFraction = 0.75,
            MinListItems = 2,
            MaxListLineSpacingRatio = 2.0,
            MaxListItemSpacingRatio = 3.0
        }
    };

    /// <summary>
    ///     The block text options: a wrapped paragraph reads as continuous text with its lines joined by a
    ///     single space, as a reader sees it, and a word hyphenated across a line break is joined by
    ///     PdfKit's own dehyphenation (no hyphenation heuristics of FileAssert's own).
    /// </summary>
    /// <remarks>
    ///     PdfKit's dehyphenation keeps the hyphen of a compound word broken at its hyphen and joins a
    ///     break between digits or alphanumerics without a space. Hidden text is not dropped from the block
    ///     text (<c>ExcludeHiddenText</c> is false), ligatures are not expanded, no Unicode normalization is
    ///     applied, and an unmapped character is the Unicode replacement character
    ///     (<see cref="UnmappedCharacterReplacement"/>), all pinned explicitly so the text is what it was
    ///     before those options existed.
    ///     <para>
    ///         The one option deliberately NOT pinned is <c>CompoundPrefixes</c>, the list of prefixes whose
    ///         hyphen survives dehyphenation. Knowledge of such special cases belongs to PdfKit, so it keeps
    ///         PdfKit's default and FileAssert inherits every improvement to it. A PdfKit update may therefore
    ///         change which compound words keep their hyphen; that is the intended behavior.
    ///     </para>
    /// </remarks>
    internal static readonly PdfBlockTextOptions ParagraphTextOptions = new()
    {
        LineBreaks = false,
        Dehyphenate = true,
        ExcludeHiddenText = false,
        ExpandLigatures = false,
        UnicodeNormalization = PdfUnicodeNormalization.None,
        UnmappedCharacter = UnmappedCharacterReplacement
    };

    /// <summary>
    ///     Represents a single PDF metadata field assertion.
    /// </summary>
    private sealed class PdfMetadataRule
    {
        /// <summary>The compiled regex for the matches constraint, or null if no matches check.</summary>
        private readonly Regex? _matchesRegex;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PdfMetadataRule"/> class.
        /// </summary>
        /// <param name="field">The metadata field name.</param>
        /// <param name="contains">The required substring, or null if no contains check.</param>
        /// <param name="matches">The required regex pattern, or null if no matches check.</param>
        /// <param name="regexTimeout">The evaluation timeout of the matches regex.</param>
        private PdfMetadataRule(string field, string? contains, string? matches, TimeSpan regexTimeout)
        {
            Field = field;
            Contains = contains;
            Matches = matches;
            _matchesRegex = matches != null
                ? new Regex(matches, RegexOptions.Compiled, regexTimeout)
                : null;
        }

        /// <summary>Gets the metadata field name.</summary>
        internal string Field { get; }

        /// <summary>Gets the required substring, or null if no contains check.</summary>
        internal string? Contains { get; }

        /// <summary>Gets the required regex pattern, or null if no matches check.</summary>
        internal string? Matches { get; }

        /// <summary>
        ///     Creates a <see cref="PdfMetadataRule"/> from the provided data.
        /// </summary>
        /// <param name="data">The rule data from YAML configuration.</param>
        /// <param name="regexTimeout">The evaluation timeout of the matches regex.</param>
        /// <returns>A new <see cref="PdfMetadataRule"/> instance.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when the field name is missing, when neither contains nor matches is specified, or when
        ///     one of them is an empty string.
        /// </exception>
        internal static PdfMetadataRule FromData(FileAssertPdfMetadataRuleData data, TimeSpan regexTimeout)
        {
            ArgumentNullException.ThrowIfNull(data);
            if (string.IsNullOrWhiteSpace(data.Field))
            {
                throw new InvalidOperationException("PDF metadata rule must specify a 'field'");
            }

            if (data.Contains == null && data.Matches == null)
            {
                throw new InvalidOperationException(
                    $"PDF metadata rule for field '{MessageText.Sanitize(data.Field)}' must specify at least one of 'contains' or 'matches'");
            }

            // An empty 'contains' is always true and an empty 'matches' matches everything, so they check nothing
            if (data.Contains?.Length == 0 || data.Matches?.Length == 0)
            {
                throw new InvalidOperationException(
                    $"PDF metadata rule for field '{MessageText.Sanitize(data.Field)}' must not have an empty 'contains' or 'matches'");
            }

            return new PdfMetadataRule(data.Field, data.Contains, data.Matches, regexTimeout);
        }

        /// <summary>
        ///     Applies the rule to the given metadata field value, reporting violations.
        /// </summary>
        /// <param name="context">The context used for reporting errors.</param>
        /// <param name="fileName">The file being validated.</param>
        /// <param name="value">The metadata field value, or null if not present.</param>
        internal void Apply(IContext context, string fileName, string? value)
        {
            ArgumentNullException.ThrowIfNull(context);

            // The field and the rule values are configuration text of any length: escape and bound each one
            // in the messages below
            // Check contains constraint when specified
            if (Contains != null && (value == null || !value.Contains(Contains, StringComparison.Ordinal)))
            {
                context.WriteError(
                    $"File '{fileName}' PDF metadata '{MessageText.Sanitize(Field)}' " +
                    $"does not contain '{MessageText.Sanitize(Contains)}'");
            }

            // Check matches constraint using pre-compiled regex when specified; a pattern that backtracks
            // catastrophically on this value times out, which fails this rule only
            if (_matchesRegex != null)
            {
                try
                {
                    if (value == null || !_matchesRegex.IsMatch(value))
                    {
                        context.WriteError(
                            $"File '{fileName}' PDF metadata '{MessageText.Sanitize(Field)}' does not match '{MessageText.Sanitize(Matches)}'");
                    }
                }
                catch (RegexMatchTimeoutException)
                {
                    context.WriteError(
                        $"File '{fileName}' PDF metadata '{MessageText.Sanitize(Field)}' could not be evaluated: " +
                        $"the regular expression '{MessageText.Sanitize(Matches)}' timed out");
                }
            }
        }
    }

    /// <summary>
    ///     Represents PDF page count constraints.
    /// </summary>
    private sealed class PdfPages
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="PdfPages"/> class.
        /// </summary>
        /// <param name="min">The minimum page count, or null for no lower bound.</param>
        /// <param name="max">The maximum page count, or null for no upper bound.</param>
        private PdfPages(int? min, int? max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>Gets the minimum page count, or null for no lower bound.</summary>
        internal int? Min { get; }

        /// <summary>Gets the maximum page count, or null for no upper bound.</summary>
        internal int? Max { get; }

        /// <summary>
        ///     Creates a <see cref="PdfPages"/> from the provided data.
        /// </summary>
        /// <param name="data">The pages data from YAML configuration.</param>
        /// <returns>A new <see cref="PdfPages"/> instance.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
        /// <exception cref="InvalidOperationException">Thrown when neither a minimum nor a maximum is given.</exception>
        internal static PdfPages FromData(FileAssertPdfPagesData data)
        {
            ArgumentNullException.ThrowIfNull(data);

            // At least one bound is needed, otherwise the key would check nothing
            if (data.Min == null && data.Max == null)
            {
                throw new InvalidOperationException("PDF 'pages' must specify at least one of 'min' or 'max'");
            }

            return new PdfPages(data.Min, data.Max);
        }

        /// <summary>
        ///     Applies page count constraints, reporting violations.
        /// </summary>
        /// <param name="context">The context used for reporting errors.</param>
        /// <param name="fileName">The file being validated.</param>
        /// <param name="n">The actual page count.</param>
        internal void Apply(IContext context, string fileName, int n)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (Min.HasValue && n < Min.Value)
            {
                context.WriteError(
                    $"File '{fileName}' PDF has {n} page(s) which is below the minimum of {Min.Value}");
            }

            if (Max.HasValue && n > Max.Value)
            {
                context.WriteError(
                    $"File '{fileName}' PDF has {n} page(s) which exceeds the maximum of {Max.Value}");
            }
        }
    }

    /// <summary>Metadata field assertion rules applied to the PDF document information dictionary.</summary>
    private readonly IReadOnlyList<PdfMetadataRule> _metadata;

    /// <summary>Page count constraints applied to the parsed PDF, or null when no page constraints are configured.</summary>
    private readonly PdfPages? _pages;

    /// <summary>Body text content rules applied to the concatenated text extracted from all PDF pages.</summary>
    private readonly IReadOnlyList<FileAssertRule> _text;

    /// <summary>
    ///     The password template used to open the document, or null when no password is configured. Its
    ///     text is a secret; it is resolved only when the assertions run and never written anywhere.
    /// </summary>
    private readonly EnvironmentTemplate? _password;

    /// <summary>Returns the value of a named environment variable, or null when it is not defined.</summary>
    private readonly Func<string, string?> _environmentLookup;

    /// <summary>The document-level checks (version, tagging, conformance claim, counts, and so on).</summary>
    private readonly FileAssertPdfDocumentChecks _documentChecks;

    /// <summary>The digital signature checks, or null when no <c>signatures</c> key is configured.</summary>
    private readonly FileAssertPdfSignatureChecks? _signatureChecks;

    /// <summary>The fixed limits that bound the number of bytes read for one PDF file.</summary>
    private readonly InputLimits _limits;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertPdfAssert"/> class.
    /// </summary>
    /// <param name="metadata">The list of metadata rules to apply.</param>
    /// <param name="pages">The page count constraints, or null for none.</param>
    /// <param name="text">The list of body text rules to apply.</param>
    /// <param name="password">The password template, or null for no password.</param>
    /// <param name="environmentLookup">The environment variable lookup used to resolve the password.</param>
    /// <param name="documentChecks">The document-level checks.</param>
    /// <param name="signatureChecks">The digital signature checks, or null for none.</param>
    /// <param name="limits">The fixed limits that bound the number of bytes read for one PDF file.</param>
    private FileAssertPdfAssert(
        IReadOnlyList<PdfMetadataRule> metadata,
        PdfPages? pages,
        IReadOnlyList<FileAssertRule> text,
        EnvironmentTemplate? password,
        Func<string, string?> environmentLookup,
        FileAssertPdfDocumentChecks documentChecks,
        FileAssertPdfSignatureChecks? signatureChecks,
        InputLimits limits)
    {
        _limits = limits;
        _metadata = metadata;
        _pages = pages;
        _text = text;
        _password = password;
        _environmentLookup = environmentLookup;
        _documentChecks = documentChecks;
        _signatureChecks = signatureChecks;
    }

    /// <summary>
    ///     Creates a new <see cref="FileAssertPdfAssert"/> from the provided PDF data.
    /// </summary>
    /// <remarks>
    ///     The password syntax is checked here, when the configuration is loaded, because a malformed
    ///     reference is a static configuration error. Whether the referenced variables are defined is
    ///     checked only when the assertions run.
    /// </remarks>
    /// <param name="data">The PDF data deserialized from YAML configuration.</param>
    /// <param name="environmentLookup">
    ///     Returns the value of a named environment variable, or null when it is not defined; null selects the
    ///     process environment. Injectable so tests need not change the process environment.
    /// </param>
    /// <param name="regexTimeout">
    ///     The evaluation timeout of the metadata <c>matches</c> regular expressions; null selects the shared
    ///     default. Injectable so tests can provoke a timeout quickly.
    /// </param>
    /// <param name="chainPolicyFactory">
    ///     Creates the certificate chain policy of the <c>signatures</c> trust check; null selects the offline
    ///     operating system policy. Injectable so tests can trust a certificate without installing it.
    /// </param>
    /// <param name="limits">
    ///     The fixed limits that bound the number of bytes read for one PDF file, or null for
    ///     <see cref="InputLimits.Default"/>. Production code never passes a value; it exists so that tests and the
    ///     fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertPdfAssert"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown (as the <see cref="RegexParseException"/> of the regular expression engine, which is not wrapped)
    ///     when a metadata <c>matches</c> pattern is not a valid regular expression; the configuration loader
    ///     treats it as an expected configuration error.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a metadata rule does not specify a field name or constraint, when a <c>metadata</c> or
    ///     <c>text</c> list is empty, when <c>pages</c> specifies no bound, when a document-level or
    ///     signature check has an invalid value, when the password contains a malformed environment variable
    ///     reference, or when the block specifies no check at all (a <c>password</c> alone is not a check).
    ///     The message never contains the password.
    /// </exception>
    internal static FileAssertPdfAssert Create(
        FileAssertPdfData data,
        Func<string, string?>? environmentLookup = null,
        TimeSpan? regexTimeout = null,
        Func<X509ChainPolicy>? chainPolicyFactory = null,
        InputLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);

        // Build metadata rules from configuration data
        // A metadata list that is written but empty would check nothing
        if (data.Metadata is { Count: 0 })
        {
            throw new InvalidOperationException("PDF 'metadata' must specify at least one rule");
        }

        var timeout = regexTimeout ?? RegexTimeout.Default;
        var metadata = (data.Metadata ?? [])
            .Select(rule => PdfMetadataRule.FromData(rule, timeout))
            .ToList();

        // Build page count constraints when declared
        var pages = data.Pages != null ? PdfPages.FromData(data.Pages) : null;

        // Build body text rules from configuration data; a text list that is written but empty would check nothing
        if (data.Text is { Count: 0 })
        {
            throw new InvalidOperationException("PDF 'text' must specify at least one rule");
        }

        var text = (data.Text ?? [])
            .Select(rule => FileAssertRule.Create(rule, timeout))
            .ToList();

        // Parse the password template when one is declared; a syntax error is reported by kind only,
        // because the text of the password is a secret and must not reach any message
        EnvironmentTemplate? password = null;
        if (data.Password != null)
        {
            try
            {
                password = EnvironmentTemplate.Parse(data.Password);
            }
            catch (FormatException ex)
            {
                throw new InvalidOperationException(
                    $"PDF 'password' contains a malformed environment variable reference: {ex.Message}");
            }
        }

        // Build the document-level and signature checks
        var documentChecks = FileAssertPdfDocumentChecks.Create(data);
        var signatureChecks = data.Signatures != null
            ? FileAssertPdfSignatureChecks.Create(data.Signatures, chainPolicyFactory)
            : null;

        // A block with only a password (or nothing) opens the file but checks nothing, so it is rejected
        var hasRuleCheck = metadata.Count > 0 || text.Count > 0 || pages != null;
        var hasOtherCheck = documentChecks.HasChecks || signatureChecks != null;
        if (!hasRuleCheck && !hasOtherCheck)
        {
            throw new InvalidOperationException(
                "PDF assertion must specify at least one check, such as 'pages', 'metadata', 'text', or 'well-formed'");
        }

        return new FileAssertPdfAssert(
            metadata.AsReadOnly(),
            pages,
            text.AsReadOnly(),
            password,
            environmentLookup ?? (name => Environment.GetEnvironmentVariable(name)),
            documentChecks,
            signatureChecks,
            limits ?? InputLimits.Default);
    }

    /// <summary>
    ///     Opens the PDF entry and applies all configured assertions, reporting violations.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container from which the entry is opened.</param>
    /// <param name="entryPath">The relative path of the entry to validate.</param>
    internal void Run(IContext context, IFileContainer container, string entryPath)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(entryPath);

        // Compute the display path once for use in error messages
        var displayPath = container.GetDisplayPath(entryPath);

        // Resolve the password (if any) before the entry is opened; an undefined variable fails this file
        // and names the variable only, never the password text
        if (!TryResolvePassword(context, displayPath, out var password))
        {
            return;
        }

        // Attempt to open the entry as a PDF document; the entry is read into memory first, counting the bytes
        // actually read against the fixed limit (never a size the file or archive entry claims), so a file beyond the
        // limit fails before PdfKit allocates anything for it
        PdfDocument document;
        try
        {
            var bytes = ReadBounded(() => container.OpenEntry(entryPath));
            using var stream = new MemoryStream(bytes, writable: false);
            document = PdfDocument.Open(stream, password);
        }
        catch (IOException ex)
        {
            context.WriteError($"File '{displayPath}' could not be read: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (UnauthorizedAccessException ex)
        {
            context.WriteError($"File '{displayPath}' could not be read: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (PdfPasswordException ex)
        {
            // The failure code (never the exception text) tells a wrong password from a missing one
            context.WriteError(
                ex.Code == PdfErrorCodes.EncryptionPasswordIncorrect
                    ? $"File '{displayPath}' could not be parsed as a PDF document because it is encrypted and the password is incorrect"
                    : $"File '{displayPath}' could not be parsed as a PDF document because it is encrypted and requires a password; set the 'password' option of the 'pdf:' block");
            return;
        }
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            // Fallback: malformed PDF input surfaces as PdfFormatException or
            // PdfUnsupportedFeatureException, and an unforeseen parse failure may surface as
            // another type. Treat any unrecognized parse exception as an invalid PDF so
            // behavior degrades gracefully. Resource exhaustion is excluded: it reaches the safety net of
            // FileAssertFile and is reported as an unexpected failure.
            context.WriteError($"File '{displayPath}' could not be parsed as a PDF document");
            return;
        }

        using (document)
        {
            RunDocumentAssertions(context, displayPath, document);
        }

        // The signature checks verify the raw file, so they read the entry once more, and only when configured;
        // the second read is bounded by the same fixed limit
        RunSignatureChecks(context, displayPath, () => container.OpenEntry(entryPath), password);
    }

    /// <summary>
    ///     Reads the PDF file into memory, failing as soon as more bytes than the fixed limit have been read.
    /// </summary>
    /// <param name="openEntry">Opens a new stream over the bytes of the file; the stream is disposed here.</param>
    /// <returns>The bytes of the file.</returns>
    /// <exception cref="InputLimitException">Thrown when the file holds more than the fixed limit of bytes.</exception>
    private byte[] ReadBounded(Func<Stream> openEntry)
    {
        using var stream = openEntry();
        return InputLimits.ReadAllBytes(stream, _limits.MaxPdfBytes, "The PDF file");
    }

    /// <summary>
    ///     Verifies the digital signatures of the file and applies the configured signature checks, when any
    ///     is configured, and contains any failure to this document.
    /// </summary>
    /// <remarks>
    ///     A failure while the signatures are checked (the entry cannot be read again, or PdfKit cannot read
    ///     the file) is reported as an assertion failure of this file and the run continues. A password
    ///     exception is described by its failure code only, never by its text. The password is passed to
    ///     PdfKit as an option value and is never written.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="openEntry">Opens a new stream over the bytes of the entry.</param>
    /// <param name="password">The password to open the document with, or null.</param>
    internal void RunSignatureChecks(IContext context, string displayPath, Func<Stream> openEntry, string? password)
    {
        if (_signatureChecks == null)
        {
            return;
        }

        try
        {
            // The bytes are read under the fixed limit; the verifier then reads them from memory
            _signatureChecks.Run(
                context, displayPath, () => new MemoryStream(ReadBounded(openEntry), writable: false), password);
        }
        catch (PdfPasswordException ex)
        {
            context.WriteError($"File '{displayPath}' PDF signatures could not be checked: PdfPasswordException ({ex.Code})");
        }
        catch (InputLimitException ex)
        {
            // A fixed limit is a failure of this file, and the message names the limit and its value
            context.WriteError($"File '{displayPath}' PDF signatures could not be checked: {MessageText.Sanitize(ex.Message)}");
        }
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            // A failure while checking one file must fail only this file's test, whatever its type; resource
            // exhaustion is excluded so that it reaches the safety net of FileAssertFile as an unexpected failure
            context.WriteError($"File '{displayPath}' PDF signatures could not be checked: {DescribeFailure(ex)}");
        }
    }

    /// <summary>
    ///     Resolves the configured password from the environment.
    /// </summary>
    /// <remarks>
    ///     An empty resolved password is returned as null, which PdfKit treats as the empty user password:
    ///     the document is opened as if no password were configured, so an empty value neither helps nor
    ///     changes the "requires a password" diagnosis. The resolved value is handed straight to the caller
    ///     and is never stored or written.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="password">The password to open the document with, or null for none.</param>
    /// <returns>True when the password is available (possibly none); false when a variable is undefined.</returns>
    private bool TryResolvePassword(IContext context, string displayPath, out string? password)
    {
        password = null;
        if (_password == null)
        {
            return true;
        }

        // Substitute the environment variables; an undefined variable is reported by name only
        if (!_password.TryResolve(_environmentLookup, out var resolved, out var undefinedName))
        {
            context.WriteError(
                $"File '{displayPath}' PDF password could not be resolved because environment variable '{MessageText.Sanitize(undefinedName, MessageText.MaxNameLength)}' is not defined");
            return false;
        }

        password = resolved.Length > 0 ? resolved : null;
        return true;
    }

    /// <summary>
    ///     Applies all configured assertions to an already-opened PDF document, reporting violations via
    ///     <paramref name="context"/>, and contains any failure to this document.
    /// </summary>
    /// <remarks>
    ///     PdfKit is tolerant of damaged documents after they are opened, but a parse or runtime error can
    ///     still surface while the assertions read the document. It is reported as an assertion failure of
    ///     this file, naming the exception type and message, so the run continues with the next file. The
    ///     text comes from PdfKit and the runtime, which describe the document and never carry the
    ///     configured password.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="document">The opened PDF document to assert against.</param>
    internal void RunDocumentAssertions(IContext context, string displayPath, PdfDocument document)
    {
        try
        {
            ApplyAssertions(context, displayPath, document);
        }
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            // A failure while checking one file must fail only this file's test, whatever its type; resource
            // exhaustion is excluded so that it reaches the safety net of FileAssertFile as an unexpected failure
            context.WriteError($"File '{displayPath}' PDF could not be fully checked: {DescribeFailure(ex)}");
        }
    }

    /// <summary>
    ///     Describes an exception for a failure message.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The exception type name and the message, escaped and bounded by <see cref="MessageText.Sanitize"/>.</returns>
    internal static string DescribeFailure(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        // The text can embed names taken from the document (PdfKit quotes font names), so it is escaped and bounded
        return $"{exception.GetType().Name}: {MessageText.Sanitize(exception.Message)}";
    }

    /// <summary>
    ///     Applies the configured metadata, page-count, text, and document-level assertions.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="document">The opened PDF document to assert against.</param>
    private void ApplyAssertions(IContext context, string displayPath, PdfDocument document)
    {
        // The (comparatively expensive) layout analysis of all pages is created once, only when the text
        // rules or a document check first need it, so a configuration without them does no layout work.
        // All pages are analyzed in one call so that headers and footers repeated across pages can be recognized
        var layout = new Lazy<PdfLayoutDocument>(
            () => PdfLayoutAnalyzer.Analyze(document, LayoutOptions, CancellationToken.None));

        // Apply metadata assertions to the document information
        foreach (var rule in _metadata)
        {
            var value = GetMetadataField(document, rule.Field);
            rule.Apply(context, displayPath, value);
        }

        // Apply the page-count constraint; the count is available without reading any page content
        _pages?.Apply(context, displayPath, document.PageCount);

        // Apply the body text rules
        if (_text.Count > 0)
        {
            ApplyTextRules(context, displayPath, layout.Value);
        }

        // Apply the document-level checks, which share the layout analysis
        _documentChecks.Apply(context, displayPath, document, layout);
    }

    /// <summary>
    ///     Applies the body text rules to the text of the analyzed document.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="layout">The layout analysis of the PDF document.</param>
    private void ApplyTextRules(IContext context, string displayPath, PdfLayoutDocument layout)
    {
        // A truncated page has only part of its text analyzed, so 'contains' rules may fail and 'does-not-contain'
        // rules may pass wrongly; warn (before the rules run) and still apply the rules to the text that was read
        var truncatedPages = layout.Pages
            .Where(page => page.IsTruncated)
            .Select(page => page.PageIndex + 1)
            .ToList();
        if (truncatedPages.Count > 0)
        {
            context.WriteWarning(
                $"File '{displayPath}' PDF page(s) {FileAssertPdfDocumentChecks.FormatPageList(truncatedPages)} contain too much text to analyze fully, so text rule results may be partial");
        }

        var content = BuildPageText(layout);
        foreach (var rule in _text)
        {
            rule.Apply(context, displayPath, content);
        }
    }

    /// <summary>
    ///     Builds the text of all pages in reading order, separating pages with newlines so that text
    ///     rules do not see words from adjacent pages merged together.
    /// </summary>
    /// <remarks>
    ///     Per page the pieces are, in order: header decorations, the body blocks in reading order, then all
    ///     other decorations (footers, page numbers, margin text, artifacts). Decorations are included
    ///     because they are text a reader sees. Each non-empty piece is written on its own line.
    /// </remarks>
    /// <param name="layout">The layout analysis of the PDF document.</param>
    /// <returns>A single string containing all page text joined with newline separators.</returns>
    private static string BuildPageText(PdfLayoutDocument layout)
    {
        var pageTexts = new List<string>(layout.Pages.Count);
        foreach (var page in layout.Pages)
        {
            var pieces = new List<string>();
            AddPieces(pieces, page.Decorations.Where(d => d.Kind == PdfLayoutDecorationKind.Header).Select(d => d.Block));
            AddPieces(pieces, page.Blocks);
            AddPieces(pieces, page.Decorations.Where(d => d.Kind != PdfLayoutDecorationKind.Header).Select(d => d.Block));
            pageTexts.Add(string.Join('\n', pieces));
        }

        return string.Join('\n', pageTexts);
    }

    /// <summary>
    ///     Adds the paragraph text of each block that has any text to the list of pieces.
    /// </summary>
    /// <param name="pieces">The list to add to.</param>
    /// <param name="blocks">The blocks, in the order they are to appear.</param>
    private static void AddPieces(List<string> pieces, IEnumerable<PdfLayoutBlock> blocks)
    {
        // Map each block to its paragraph text, then keep only the blocks that have any text
        pieces.AddRange(blocks
            .Select(block => block.GetText(ParagraphTextOptions))
            .Where(text => text.Length > 0));
    }

    /// <summary>
    ///     Retrieves a named metadata field value from the PDF document.
    /// </summary>
    /// <param name="document">The PDF document.</param>
    /// <param name="field">The field name (Title, Author, Subject, Keywords, Creator, Producer, Language).</param>
    /// <returns>The field value, or null if the field is unknown or not set.</returns>
    private static string? GetMetadataField(PdfDocument document, string field)
    {
        return field switch
        {
            "Title" => document.Info.Title,
            "Author" => document.Info.Author,
            "Subject" => document.Info.Subject,
            "Keywords" => document.Info.Keywords,
            "Creator" => document.Info.Creator,
            "Producer" => document.Info.Producer,
            "Language" => document.Language,
            _ => null
        };
    }
}
