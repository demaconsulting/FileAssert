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
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Unit tests for the <see cref="FileAssertPdfDocumentChecks"/> class. The tests that read a PDF
///     feature with PdfKit (version, language, structure tree, XMP, encryption, attachments, outline,
///     form, issues, text statistics, and the tagged claim) also serve as the evidence that the PdfKit
///     library provides that feature.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertPdfDocumentChecksTests
{
    /// <summary>The identification line of a minimal XMP packet; {0} part, {1} level, {2} PDF/UA part.</summary>
    private const string XmpTemplate =
        "<?xpacket begin=\"\" id=\"packet\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">" +
        "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        "<rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" " +
        "xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\">{0}{1}{2}</rdf:Description></rdf:RDF></x:xmpmeta>" +
        "<?xpacket end=\"w\"?>";

    // ----- fixtures -----

    /// <summary>
    ///     Builds a one-page PDF document, letting the caller adjust the document before it is saved.
    /// </summary>
    /// <param name="configure">Adjusts the document and its first page; null leaves a plain document.</param>
    /// <param name="text">The body text of the page.</param>
    /// <param name="encryption">The encryption to save the document with, or null for none.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] Build(
        Action<PdfDocument, PdfPage>? configure = null,
        string text = "Body text",
        PdfEncryptionOptions? encryption = null)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        ShowText(content, text, 50, 700);
        content.Finish();
        configure?.Invoke(document, page);
        return encryption == null
            ? document.ToArray()
            : document.ToArray(new PdfSaveOptions { Encryption = encryption });
    }

    /// <summary>
    ///     Writes a line of text at an absolute position using Helvetica.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="text">The text to show.</param>
    /// <param name="x">The horizontal position in points.</param>
    /// <param name="y">The vertical position in points.</param>
    private static void ShowText(PdfContentBuilder content, string text, double x, double y)
    {
        content.BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .MoveText(x, y)
            .ShowText(text)
            .EndText();
    }

    /// <summary>
    ///     Builds the XMP packet of a document that claims PDF/A and optionally PDF/UA.
    /// </summary>
    /// <param name="part">The PDF/A part, or null for no PDF/A claim.</param>
    /// <param name="level">The PDF/A level text as it is stored, or null for none.</param>
    /// <param name="pdfua">The PDF/UA part, or null for no PDF/UA claim.</param>
    /// <returns>The XMP packet text.</returns>
    private static string BuildXmp(int? part, string? level, int? pdfua)
    {
        return string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            XmpTemplate,
            part == null ? string.Empty : $"<pdfaid:part>{part}</pdfaid:part>",
            level == null ? string.Empty : $"<pdfaid:conformance>{level}</pdfaid:conformance>",
            pdfua == null ? string.Empty : $"<pdfuaid:part>{pdfua}</pdfuaid:part>");
    }

    /// <summary>
    ///     Builds a document whose XMP metadata carries the given claims.
    /// </summary>
    /// <param name="part">The PDF/A part, or null for no PDF/A claim.</param>
    /// <param name="level">The PDF/A level text, or null for none.</param>
    /// <param name="pdfua">The PDF/UA part, or null for no PDF/UA claim.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithXmp(int? part, string? level, int? pdfua)
    {
        return Build((document, _) => document.SetXmpMetadata(BuildXmp(part, level, pdfua)));
    }

    /// <summary>
    ///     Builds a document with an XMP metadata stream that is not well-formed XML. The writer refuses such
    ///     text, so the stream is attached through the low-level object model.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithMalformedXmp()
    {
        return Build((document, _) =>
        {
            var dictionary = new PdfDictionary
            {
                { "Type", new PdfName("Metadata") },
                { "Subtype", new PdfName("XML") }
            };
            var stream = PdfStream.Create("<not xml"u8, null, dictionary);
            document.Catalog["Metadata"] = document.AddObject(stream);
        });
    }

    /// <summary>
    ///     Builds a document with <paramref name="count"/> attachments.
    /// </summary>
    /// <param name="count">The number of embedded files.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithAttachments(int count)
    {
        return Build((document, _) =>
        {
            for (var i = 0; i < count; i++)
            {
                document.EmbeddedFileBuilder.Add($"a{i}.txt", "data"u8.ToArray(), PdfEmbeddedFileOptions.Default);
            }
        });
    }

    /// <summary>
    ///     Builds a document with two top-level bookmarks, the first of which has one child (three in total).
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithBookmarks()
    {
        return Build((document, page) =>
        {
            var one = document.OutlineBuilder.Add("One", PdfDestinationTarget.Fit(page));
            one.Add("One A", PdfDestinationTarget.Fit(page));
            document.OutlineBuilder.Add("Two", PdfDestinationTarget.Fit(page));
        });
    }

    /// <summary>
    ///     Builds a document with <paramref name="fields"/> text fields, optionally placed below a group
    ///     node, using the low-level object model because the writer has no form builder.
    /// </summary>
    /// <param name="fields">The number of terminal (value-holding) fields.</param>
    /// <param name="grouped">True to place the fields below a non-terminal group node.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithFormFields(int fields, bool grouped)
    {
        return Build((document, _) =>
        {
            var refs = new List<PdfObject>();
            for (var i = 0; i < fields; i++)
            {
                var field = new PdfDictionary
                {
                    { "T", PdfString.FromText($"field{i}") },
                    { "FT", new PdfName("Tx") },
                    { "V", PdfString.FromText("Ann") }
                };
                refs.Add(document.AddObject(field));
            }

            if (grouped)
            {
                var group = new PdfDictionary
                {
                    { "T", PdfString.FromText("group") },
                    { "Kids", new PdfArray(refs) }
                };
                refs = [document.AddObject(group)];
            }

            document.Catalog.Add("AcroForm", new PdfDictionary { { "Fields", new PdfArray(refs) } });
        });
    }

    /// <summary>
    ///     Builds a tagged document (structure tree with a document element and a paragraph).
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildTagged()
    {
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var structure = document.StructureBuilder;
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var paragraph = structure.BeginElement(PdfStandardStructureType.P, root);
        using (content.Tag(paragraph))
        {
            ShowText(content, "Tagged body text", 50, 700);
        }

        paragraph.End();
        root.End();
        content.Finish();
        return document.ToArray();
    }

    /// <summary>
    ///     Builds a document with visible text and invisible (render mode 3) text.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithHiddenText()
    {
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowText(content, "Visible text", 50, 700);
        content.BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .SetTextRenderingMode(PdfTextRenderingMode.Invisible)
            .MoveText(50, 600)
            .ShowText("Hidden")
            .EndText()
            .Finish();
        return document.ToArray();
    }

    /// <summary>
    ///     Builds a document whose text is drawn with a composite font that has no mapping to Unicode, so
    ///     its glyphs cannot be mapped to text, optionally followed by a second, invisible line of such glyphs.
    /// </summary>
    /// <param name="withHiddenLine">Whether to add a line drawn with the invisible render mode.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithUnmappedGlyphs(bool withHiddenLine = false)
    {
        return Build((document, page) =>
        {
            var descendant = new PdfDictionary
            {
                { "Type", new PdfName("Font") },
                { "Subtype", new PdfName("CIDFontType2") },
                { "BaseFont", new PdfName("Unmapped") },
                {
                    "CIDSystemInfo", new PdfDictionary
                    {
                        { "Registry", PdfString.FromText("Adobe") },
                        { "Ordering", PdfString.FromText("Identity") },
                        { "Supplement", new PdfInteger(0) }
                    }
                },
                { "DW", new PdfInteger(1000) }
            };
            var font = new PdfDictionary
            {
                { "Type", new PdfName("Font") },
                { "Subtype", new PdfName("Type0") },
                { "BaseFont", new PdfName("Unmapped") },
                { "Encoding", new PdfName("Identity-H") },
                { "DescendantFonts", new PdfArray([document.AddObject(descendant)]) }
            };
            page.Resources["Font"] = new PdfDictionary { { "F2", document.AddObject(font) } };
            var hiddenLine = withHiddenLine ? " 3 Tr 0 -30 Td <000700080009> Tj" : string.Empty;
            page.SetContent(Encoding.ASCII.GetBytes($"BT /F2 10 Tf 50 650 Td <000700080009> Tj{hiddenLine} ET"));
        });
    }

    /// <summary>
    ///     Builds a document with one page above the text analysis limit, so its text is truncated.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithTruncatedText()
    {
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var line = new string('x', 100);
        for (var i = 0; i < 2600; i++)
        {
            content.BeginText()
                .SetFont(PdfStandardFont.Helvetica, 1)
                .MoveText(10, 800 - (i * 0.3))
                .ShowText(line)
                .EndText();
        }

        content.Finish();
        return document.ToArray();
    }

    /// <summary>
    ///     Builds a document whose end-of-file pointer is wrong, so PdfKit repairs it while reading.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildRepaired() => Repair(Build());

    /// <summary>
    ///     Corrupts the end-of-file pointer of a document, so PdfKit repairs it while reading.
    /// </summary>
    /// <param name="pdfBytes">The bytes of a valid PDF document.</param>
    /// <returns>The bytes of the damaged PDF document.</returns>
    private static byte[] Repair(byte[] pdfBytes)
    {
        var text = Encoding.Latin1.GetString(pdfBytes);
        var start = text.LastIndexOf("startxref", StringComparison.Ordinal) + "startxref".Length;
        var end = text.IndexOf("%%EOF", start, StringComparison.Ordinal);
        return Encoding.Latin1.GetBytes(string.Concat(text.AsSpan(0, start), "\n99999\n", text.AsSpan(end)));
    }

    /// <summary>
    ///     Builds a document whose page tree is unusable, which gives error-severity issues without a repair.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithErrorIssues()
    {
        return Build((document, _) => document.Catalog["Pages"] = new PdfInteger(1));
    }

    /// <summary>
    ///     Builds a document with only a warning-severity issue (a page whose contents is not a stream).
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithWarningIssueOnly()
    {
        return Build((_, page) => page.Dictionary["Contents"] = new PdfInteger(5));
    }

    /// <summary>
    ///     Opens the PDF bytes and applies the document checks.
    /// </summary>
    /// <param name="pdfBytes">The bytes of the PDF file.</param>
    /// <param name="data">The PDF configuration.</param>
    /// <param name="layout">The lazy layout to pass; null creates one for the opened document.</param>
    /// <param name="password">The password to open the document with, or null.</param>
    /// <returns>The exit code of the context, its error log, and the lazy layout that was passed.</returns>
    private static (int ExitCode, string Log, Lazy<PdfLayoutDocument> Layout) Apply(
        byte[] pdfBytes,
        FileAssertPdfData data,
        Lazy<PdfLayoutDocument>? layout = null,
        string? password = null)
    {
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var checks = FileAssertPdfDocumentChecks.Create(data);
        using var stream = new MemoryStream(pdfBytes);
        using var document = PdfDocument.Open(stream, password);
        layout ??= new Lazy<PdfLayoutDocument>(
            () => PdfLayoutAnalyzer.Analyze(document, PdfLayoutOptions.Default, CancellationToken.None));

        // The context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            checks.Apply(context, "input.pdf", document, layout);
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty, layout);
    }

    /// <summary>
    ///     Counts the failures in an error log.
    /// </summary>
    /// <param name="log">The text of the error log.</param>
    /// <returns>The number of reported failures.</returns>
    private static int CountFailures(string log)
    {
        return log.Split('\n').Count(line => line.Contains("File 'input.pdf'", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Counts the lines of an error log, which is the number of messages when no message holds a line break.
    /// </summary>
    /// <param name="log">The text of the error log.</param>
    /// <returns>The number of lines that are not empty.</returns>
    private static int CountLines(string log)
    {
        return log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
    }

    /// <summary>
    ///     Creates a version constraint.
    /// </summary>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    /// <returns>The PDF configuration.</returns>
    private static FileAssertPdfData Version(string? min, string? max) =>
        new() { Version = new FileAssertPdfVersionData { Min = min, Max = max } };

    /// <summary>
    ///     Creates a conformance claim configuration.
    /// </summary>
    /// <param name="pdfa">The PDF/A claim text, or null.</param>
    /// <param name="pdfua">The PDF/UA part, or null.</param>
    /// <returns>The PDF configuration.</returns>
    private static FileAssertPdfData Conformance(string? pdfa, int? pdfua = null) =>
        new() { Conformance = new FileAssertPdfConformanceData { Pdfa = pdfa, Pdfua = pdfua } };

    /// <summary>
    ///     Creates a count constraint.
    /// </summary>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    /// <returns>The count data.</returns>
    private static FileAssertPdfCountData Count(int? min, int? max) => new() { Min = min, Max = max };

    // ----- Create -----

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertPdfDocumentChecks.Create(null!));
    }

    /// <summary>
    ///     Verifies that a configuration without any document check reports that it has none.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_NoChecks_HasNoChecks()
    {
        // Act
        var checks = FileAssertPdfDocumentChecks.Create(new FileAssertPdfData());

        // Assert
        Assert.False(checks.HasChecks);
    }

    /// <summary>
    ///     Verifies that a configuration with one document check of each kind reports that it has checks.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_AnyDocumentCheck_HasChecks()
    {
        // Arrange - one configuration per kind of document-level check
        var configurations = new[]
        {
            new FileAssertPdfData { Version = new FileAssertPdfVersionData { Min = "1.4" } },
            new FileAssertPdfData { Tagged = true },
            new FileAssertPdfData { Encrypted = false },
            new FileAssertPdfData { Conformance = new FileAssertPdfConformanceData { Pdfua = 1 } },
            new FileAssertPdfData { PdfaClean = true },
            new FileAssertPdfData { PdfuaClean = true },
            new FileAssertPdfData { Attachments = new FileAssertPdfCountData { Min = 0 } },
            new FileAssertPdfData { Bookmarks = new FileAssertPdfCountData { Min = 0 } },
            new FileAssertPdfData { FormFields = new FileAssertPdfCountData { Min = 0 } },
            new FileAssertPdfData { WellFormed = true },
            new FileAssertPdfData { TextComplete = true },
            new FileAssertPdfData { HiddenText = false }
        };

        // Act
        var results = configurations.Select(data => FileAssertPdfDocumentChecks.Create(data).HasChecks).ToList();

        // Assert
        Assert.All(results, Assert.True);
    }

    /// <summary>
    ///     Verifies that a configuration without any document check needs no layout.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_NoChecks_DoesNotRequireLayout()
    {
        // Act
        var checks = FileAssertPdfDocumentChecks.Create(new FileAssertPdfData());

        // Assert
        Assert.False(checks.RequiresLayout);
    }

    /// <summary>
    ///     Verifies that the checks that need text statistics require the layout, and the others do not.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_TextStatisticsChecks_RequireLayout()
    {
        // Act
        var textComplete = FileAssertPdfDocumentChecks.Create(new FileAssertPdfData { TextComplete = true });
        var hidden = FileAssertPdfDocumentChecks.Create(new FileAssertPdfData { HiddenText = false });
        var tagged = FileAssertPdfDocumentChecks.Create(new FileAssertPdfData { Tagged = true, WellFormed = true });

        // Assert
        Assert.True(textComplete.RequiresLayout);
        Assert.True(hidden.RequiresLayout);
        Assert.False(tagged.RequiresLayout);
    }

    /// <summary>
    ///     Verifies that a malformed version bound is a configuration error.
    /// </summary>
    /// <param name="bound">The malformed bound.</param>
    [Theory]
    [InlineData("1")]
    [InlineData("1.x")]
    [InlineData("v1.7")]
    [InlineData("")]
    [InlineData("1.7.1")]
    [InlineData("-1.0")]
    public void FileAssertPdfDocumentChecks_Create_VersionMalformed_ThrowsInvalidOperationException(string bound)
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfDocumentChecks.Create(Version(bound, null)));
        Assert.Contains("version", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a version range with min greater than max is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_VersionMinGreaterThanMax_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfDocumentChecks.Create(Version("1.7", "1.4")));
        Assert.Contains("greater than max", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a version without any bound is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_VersionNoBound_ThrowsInvalidOperationException()
    {
        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertPdfDocumentChecks.Create(Version(null, null)));
    }

    /// <summary>
    ///     Verifies that an invalid PDF/A claim is a configuration error.
    /// </summary>
    /// <param name="claim">The invalid claim.</param>
    [Theory]
    [InlineData("5")]
    [InlineData("3x")]
    [InlineData("b")]
    [InlineData("1u")]
    [InlineData("4a")]
    [InlineData("3bb")]
    [InlineData("")]
    public void FileAssertPdfDocumentChecks_Create_PdfaMalformed_ThrowsInvalidOperationException(string claim)
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfDocumentChecks.Create(Conformance(claim)));
        Assert.Contains("pdfa", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that every valid PDF/A claim form is accepted.
    /// </summary>
    /// <param name="claim">The valid claim.</param>
    [Theory]
    [InlineData("1a")]
    [InlineData("2b")]
    [InlineData("3u")]
    [InlineData("4e")]
    [InlineData("4f")]
    [InlineData("3")]
    [InlineData("4")]
    [InlineData("3B")]
    public void FileAssertPdfDocumentChecks_Create_PdfaValid_Creates(string claim)
    {
        // Act
        var checks = FileAssertPdfDocumentChecks.Create(Conformance(claim));

        // Assert
        Assert.NotNull(checks);
    }

    /// <summary>
    ///     Verifies that a PDF/UA part other than 1 or 2 is a configuration error.
    /// </summary>
    /// <param name="part">The invalid part.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void FileAssertPdfDocumentChecks_Create_PdfuaOutOfRange_ThrowsInvalidOperationException(int part)
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfDocumentChecks.Create(Conformance(null, part)));
        Assert.Contains("pdfua", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a conformance block without a claim is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_ConformanceEmpty_ThrowsInvalidOperationException()
    {
        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertPdfDocumentChecks.Create(Conformance(null)));
    }

    /// <summary>
    ///     Builds the PDF configuration that sets one count key.
    /// </summary>
    /// <param name="key">The key: attachments, bookmarks, or form-fields.</param>
    /// <param name="data">The count data.</param>
    /// <returns>The PDF configuration.</returns>
    private static FileAssertPdfData CountKey(string key, FileAssertPdfCountData data)
    {
        return key switch
        {
            "attachments" => new FileAssertPdfData { Attachments = data },
            "bookmarks" => new FileAssertPdfData { Bookmarks = data },
            _ => new FileAssertPdfData { FormFields = data }
        };
    }

    /// <summary>
    ///     Verifies that a count range with min greater than max is a configuration error.
    /// </summary>
    /// <param name="key">The count key.</param>
    [Theory]
    [InlineData("attachments")]
    [InlineData("bookmarks")]
    [InlineData("form-fields")]
    public void FileAssertPdfDocumentChecks_Create_CountMinGreaterThanMax_ThrowsInvalidOperationException(string key)
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfDocumentChecks.Create(CountKey(key, Count(3, 2))));
        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
        Assert.Contains("greater than max", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a negative count bound is a configuration error.
    /// </summary>
    /// <param name="key">The count key.</param>
    [Theory]
    [InlineData("attachments")]
    [InlineData("bookmarks")]
    [InlineData("form-fields")]
    public void FileAssertPdfDocumentChecks_Create_CountNegative_ThrowsInvalidOperationException(string key)
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfDocumentChecks.Create(CountKey(key, Count(-1, null))));
        Assert.Contains("negative", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a count without any bound is a configuration error.
    /// </summary>
    /// <param name="key">The count key.</param>
    [Theory]
    [InlineData("attachments")]
    [InlineData("bookmarks")]
    [InlineData("form-fields")]
    public void FileAssertPdfDocumentChecks_Create_CountNoBound_ThrowsInvalidOperationException(string key)
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfDocumentChecks.Create(CountKey(key, Count(null, null))));
        Assert.Contains("at least one of", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that false for a check that accepts only true is a configuration error.
    /// </summary>
    /// <param name="key">The key: well-formed or text-complete.</param>
    [Theory]
    [InlineData("well-formed")]
    [InlineData("text-complete")]
    public void FileAssertPdfDocumentChecks_Create_TrueOnlyCheckFalse_ThrowsInvalidOperationException(string key)
    {
        // Arrange
        var data = key == "well-formed"
            ? new FileAssertPdfData { WellFormed = false }
            : new FileAssertPdfData { TextComplete = false };

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfDocumentChecks.Create(data));
        Assert.Contains("must be true", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a configuration with every check and valid values is accepted.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Create_ValidFullData_Creates()
    {
        // Arrange
        var data = new FileAssertPdfData
        {
            Version = new FileAssertPdfVersionData { Min = "1.4", Max = "2.0" },
            Tagged = true,
            Encrypted = false,
            Conformance = new FileAssertPdfConformanceData { Pdfa = "3b", Pdfua = 1 },
            Attachments = Count(0, 0),
            Bookmarks = Count(1, null),
            FormFields = Count(null, 0),
            WellFormed = true,
            TextComplete = true,
            HiddenText = false
        };

        // Act
        var checks = FileAssertPdfDocumentChecks.Create(data);

        // Assert
        Assert.True(checks.RequiresLayout);
    }

    // ----- unchecked when absent -----

    /// <summary>
    ///     Verifies that with every key absent nothing is reported and no layout is built.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_AllKeysAbsent_ReportsNothingAndBuildsNoLayout()
    {
        // Arrange - a hostile document would fail most checks
        var bytes = BuildRepaired();

        // Act
        var (exitCode, log, layout) = Apply(bytes, new FileAssertPdfData());

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, log);
        Assert.False(layout.IsValueCreated);
    }

    /// <summary>
    ///     Verifies that FormatPageList names the first pages and bounds a long list.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_FormatPageList_LongList_IsBounded()
    {
        // Act
        var shortList = FileAssertPdfDocumentChecks.FormatPageList([3, 5]);
        var longList = FileAssertPdfDocumentChecks.FormatPageList(Enumerable.Range(1, 25));

        // Assert
        Assert.Equal("3, 5", shortList);
        Assert.StartsWith("1, 2, 3", longList, StringComparison.Ordinal);
        Assert.EndsWith("20, and others", longList, StringComparison.Ordinal);
        Assert.DoesNotContain("21", longList, StringComparison.Ordinal);
    }

    // ----- version -----

    /// <summary>
    ///     Verifies the version check against PdfKit's effective version.
    /// </summary>
    /// <param name="documentVersion">The version of the document.</param>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    /// <param name="expectedFailure">A text of the expected failure, or null when the check passes.</param>
    [Theory]
    [InlineData("1.4", "1.4", "2.0", null)]
    [InlineData("2.0", "1.4", "2.0", null)]
    [InlineData("1.4", "1.5", null, "below the minimum of 1.5")]
    [InlineData("2.0", null, "1.7", "exceeds the maximum of 1.7")]
    [InlineData("1.4", "1.4", null, null)]
    [InlineData("1.4", null, "2.0", null)]
    [InlineData("1.4", "1.10", null, "below the minimum of 1.10")]
    public void FileAssertPdfDocumentChecks_Apply_Version_ComparesMajorAndMinor(
        string documentVersion,
        string? min,
        string? max,
        string? expectedFailure)
    {
        // Arrange
        var bytes = Build((document, _) => document.Version = System.Version.Parse(documentVersion));

        // Act
        var (exitCode, log, _) = Apply(bytes, Version(min, max));

        // Assert
        if (expectedFailure == null)
        {
            Assert.Equal(0, exitCode);
            Assert.Equal(string.Empty, log);
        }
        else
        {
            Assert.Equal(1, exitCode);
            Assert.Contains("PDF version", log, StringComparison.Ordinal);
            Assert.Contains(expectedFailure, log, StringComparison.Ordinal);
        }
    }

    // ----- tagged -----

    /// <summary>
    ///     Verifies the tagged check for every combination of expectation and document.
    /// </summary>
    /// <param name="documentIsTagged">Whether the document is tagged.</param>
    /// <param name="expectTagged">The configured expectation.</param>
    /// <param name="expectedFailure">The expected failure text, or null when the check passes.</param>
    [Theory]
    [InlineData(true, true, null)]
    [InlineData(false, true, "is not a tagged PDF but is required to be")]
    [InlineData(false, false, null)]
    [InlineData(true, false, "is a tagged PDF but is required not to be")]
    public void FileAssertPdfDocumentChecks_Apply_Tagged_ReportsMismatch(
        bool documentIsTagged,
        bool expectTagged,
        string? expectedFailure)
    {
        // Arrange
        var bytes = documentIsTagged ? BuildTagged() : Build();

        // Act
        var (exitCode, log, layout) = Apply(bytes, new FileAssertPdfData { Tagged = expectTagged });

        // Assert
        Assert.False(layout.IsValueCreated);
        if (expectedFailure == null)
        {
            Assert.Equal(0, exitCode);
        }
        else
        {
            Assert.Equal(1, exitCode);
            Assert.Contains(expectedFailure, log, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that the tagged check passes for a tagged document when a layout that has already been
    ///     built exists. (That the existing layout is reused rather than built again is a design decision of
    ///     the unit, not an observable behavior this test depends on.)
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_TaggedWithExistingLayout_Passes()
    {
        // Arrange
        var bytes = BuildTagged();
        var data = new FileAssertPdfData { Tagged = true };
        using var stream = new MemoryStream(bytes);
        using var document = PdfDocument.Open(stream);
        var layout = new Lazy<PdfLayoutDocument>(
            () => PdfLayoutAnalyzer.Analyze(document, PdfLayoutOptions.Default, CancellationToken.None));
        _ = layout.Value;
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            FileAssertPdfDocumentChecks.Create(data).Apply(context, "input.pdf", document, layout);
            exitCode = context.ExitCode;
        }

        // Assert
        Assert.Equal(0, exitCode);
        Assert.True(layout.Value.IsTagged);
    }

    // ----- encrypted -----

    /// <summary>
    ///     Verifies the encrypted check against plain, user-password, and owner-only documents.
    /// </summary>
    /// <param name="scheme">The kind of document: plain, user, or owner.</param>
    /// <param name="expectEncrypted">The configured expectation.</param>
    /// <param name="expectedFailure">The expected failure text, or null when the check passes.</param>
    [Theory]
    [InlineData("plain", false, null)]
    [InlineData("plain", true, "is not encrypted but is required to be")]
    [InlineData("user", true, null)]
    [InlineData("user", false, "is encrypted but is required not to be")]
    [InlineData("owner", true, null)]
    public void FileAssertPdfDocumentChecks_Apply_Encrypted_ReportsMismatch(
        string scheme,
        bool expectEncrypted,
        string? expectedFailure)
    {
        // Arrange
        var encryption = scheme switch
        {
            "user" => PdfEncryptionOptions.Aes256("user-pw"),
            "owner" => PdfEncryptionOptions.Aes256(string.Empty, "owner-pw"),
            _ => null
        };
        var bytes = Build(encryption: encryption);

        // Act
        var (exitCode, log, _) = Apply(bytes, new FileAssertPdfData { Encrypted = expectEncrypted }, password: scheme == "user" ? "user-pw" : null);

        // Assert
        if (expectedFailure == null)
        {
            Assert.Equal(0, exitCode);
        }
        else
        {
            Assert.Equal(1, exitCode);
            Assert.Contains(expectedFailure, log, StringComparison.Ordinal);
        }
    }

    // ----- conformance -----

    /// <summary>
    ///     Verifies that a PDF/A-3B document made by the writer satisfies the claims that match it.
    /// </summary>
    /// <param name="claim">The PDF/A claim text.</param>
    [Theory]
    [InlineData("3b")]
    [InlineData("3B")]
    [InlineData("3")]
    public void FileAssertPdfDocumentChecks_Apply_ConformancePdfaMatching_NoError(string claim)
    {
        // Arrange
        var bytes = Build((document, _) => document.EnablePdfA(PdfAConformance.A3b));

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance(claim));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that hand-written XMP claims are read for each PDF/A part and level.
    /// </summary>
    /// <param name="part">The part in the XMP.</param>
    /// <param name="level">The level text in the XMP.</param>
    /// <param name="claim">The configured claim.</param>
    [Theory]
    [InlineData(1, "B", "1b")]
    [InlineData(2, "u", "2U")]
    [InlineData(4, "F", "4f")]
    [InlineData(4, "F", "4")]
    public void FileAssertPdfDocumentChecks_Apply_ConformancePdfaHandWrittenXmp_NoError(int part, string level, string claim)
    {
        // Arrange
        var bytes = BuildWithXmp(part, level, null);

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance(claim));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a different level or part is reported with both the claimed and the expected value.
    /// </summary>
    /// <param name="claim">The configured claim.</param>
    [Theory]
    [InlineData("3a")]
    [InlineData("2b")]
    [InlineData("2")]
    public void FileAssertPdfDocumentChecks_Apply_ConformancePdfaDifferent_ReportsClaimedAndExpected(string claim)
    {
        // Arrange
        var bytes = Build((document, _) => document.EnablePdfA(PdfAConformance.A3b));

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance(claim));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("claims PDF/A-3B, not the expected PDF/A-" + claim.ToUpperInvariant(), log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document without XMP metadata is reported as such.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformanceNoXmp_ReportsNoXmp()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), Conformance("3b", 1));

        // Assert - one failure for each claim
        Assert.Equal(1, exitCode);
        Assert.Contains("does not claim PDF/A conformance (expected PDF/A-3B) because it has no XMP metadata", log, StringComparison.Ordinal);
        Assert.Contains("does not claim PDF/UA conformance (expected PDF/UA-1) because it has no XMP metadata", log, StringComparison.Ordinal);
        Assert.Equal(2, CountFailures(log));
    }

    /// <summary>
    ///     Verifies that malformed XMP is reported as an undeterminable claim.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformanceMalformedXmp_ReportsUndeterminable()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildWithMalformedXmp(), Conformance("3b"));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("claim (expected PDF/A-3B) could not be determined because its XMP metadata is not well formed", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that XMP without a PDF/A claim is reported as no claim.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformanceNoClaimInXmp_ReportsNoClaim()
    {
        // Arrange - the XMP claims PDF/UA only
        var bytes = BuildWithXmp(null, null, 1);

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance("3b"));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("does not claim PDF/A conformance (expected PDF/A-3B)", log, StringComparison.Ordinal);
        Assert.DoesNotContain("XMP metadata", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies the PDF/UA claim of a document the writer made with PDF/UA enabled.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformancePdfuaMatching_NoError()
    {
        // Arrange
        var bytes = Build((document, _) => document.StructureBuilder.EnablePdfUa("Title"));

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance(null, 1));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a different PDF/UA part is reported with both parts.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformancePdfuaDifferent_ReportsClaimedAndExpected()
    {
        // Arrange - the XMP claims PDF/UA part 1
        var bytes = BuildWithXmp(null, null, 1);

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance(null, 2));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("claims PDF/UA-1, not the expected PDF/UA-2", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document with XMP but no PDF/UA claim is reported as no claim.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformancePdfuaNoClaim_ReportsNoClaim()
    {
        // Arrange
        var bytes = BuildWithXmp(3, "B", null);

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance(null, 1));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("does not claim PDF/UA conformance (expected PDF/UA-1)", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that with both claims configured, one failing claim reports one error.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformanceBothConfiguredOneFails_ReportsOneError()
    {
        // Arrange - PDF/A-3B and PDF/UA-1
        var bytes = BuildWithXmp(3, "B", 1);

        // Act
        var (exitCode, log, _) = Apply(bytes, Conformance("3b", 2));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Equal(1, CountFailures(log));
        Assert.Contains("PDF/UA", log, StringComparison.Ordinal);
    }

    // ----- counts -----

    /// <summary>
    ///     Verifies the attachment count against its bounds.
    /// </summary>
    /// <param name="attachments">The number of attachments in the document.</param>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    /// <param name="expectedFailure">The expected failure text, or null when the check passes.</param>
    [Theory]
    [InlineData(2, 1, 3, null)]
    [InlineData(0, 0, 0, null)]
    [InlineData(1, 2, null, "has 1 attachment(s) which is below the minimum of 2")]
    [InlineData(2, null, 1, "has 2 attachment(s) which exceeds the maximum of 1")]
    [InlineData(1, 0, 0, "has 1 attachment(s) which exceeds the maximum of 0")]
    public void FileAssertPdfDocumentChecks_Apply_Attachments_ComparesCount(
        int attachments,
        int? min,
        int? max,
        string? expectedFailure)
    {
        // Arrange
        var data = new FileAssertPdfData { Attachments = Count(min, max) };

        // Act
        var (exitCode, log, _) = Apply(BuildWithAttachments(attachments), data);

        // Assert
        AssertCountResult(exitCode, log, expectedFailure);
    }

    /// <summary>
    ///     Verifies the bookmark count: every level counts, not just the top level.
    /// </summary>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    /// <param name="expectedFailure">The expected failure text, or null when the check passes.</param>
    [Theory]
    [InlineData(3, 3, null)]
    [InlineData(1, null, null)]
    [InlineData(4, null, "has 3 bookmark(s) which is below the minimum of 4")]
    [InlineData(null, 2, "has 3 bookmark(s) which exceeds the maximum of 2")]
    public void FileAssertPdfDocumentChecks_Apply_Bookmarks_CountsEveryLevel(
        int? min,
        int? max,
        string? expectedFailure)
    {
        // Arrange - two top-level bookmarks, one with a child: three in total
        var data = new FileAssertPdfData { Bookmarks = Count(min, max) };

        // Act
        var (exitCode, log, _) = Apply(BuildWithBookmarks(), data);

        // Assert
        AssertCountResult(exitCode, log, expectedFailure);
    }

    /// <summary>
    ///     Verifies the form field count against its bounds, counting terminal fields only.
    /// </summary>
    /// <param name="fields">The number of terminal fields.</param>
    /// <param name="grouped">Whether the fields sit below a group node.</param>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    /// <param name="expectedFailure">The expected failure text, or null when the check passes.</param>
    [Theory]
    [InlineData(3, false, 3, 3, null)]
    [InlineData(3, true, 3, 3, null)]
    [InlineData(0, false, null, 0, null)]
    [InlineData(2, false, 3, null, "has 2 form field(s) which is below the minimum of 3")]
    [InlineData(2, true, null, 1, "has 2 form field(s) which exceeds the maximum of 1")]
    public void FileAssertPdfDocumentChecks_Apply_FormFields_CountsTerminalFields(
        int fields,
        bool grouped,
        int? min,
        int? max,
        string? expectedFailure)
    {
        // Arrange - a group node holding the fields would be four nodes for three fields if it were counted
        var data = new FileAssertPdfData { FormFields = Count(min, max) };

        // Act
        var (exitCode, log, _) = Apply(BuildWithFormFields(fields, grouped), data);

        // Assert
        AssertCountResult(exitCode, log, expectedFailure);
    }

    /// <summary>
    ///     Verifies a count result: a pass without messages, or a failure with the expected text.
    /// </summary>
    /// <param name="exitCode">The exit code of the context.</param>
    /// <param name="log">The error log.</param>
    /// <param name="expectedFailure">The expected failure text, or null when the check passes.</param>
    private static void AssertCountResult(int exitCode, string log, string? expectedFailure)
    {
        if (expectedFailure == null)
        {
            Assert.Equal(0, exitCode);
            Assert.Equal(string.Empty, log);
        }
        else
        {
            Assert.Equal(1, exitCode);
            Assert.Contains(expectedFailure, log, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that a count PdfKit could only read in part is never compared with the bounds.
    /// </summary>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    [Theory]
    [InlineData(5, null)]
    [InlineData(null, 0)]
    [InlineData(1, 10)]
    public void FileAssertPdfDocumentChecks_ApplyCount_Truncated_ReportsCouldNotBeDetermined(int? min, int? max)
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            FileAssertPdfDocumentChecks.ApplyCount(context, "input.pdf", "attachment(s)", 3, true, min, max);
            exitCode = context.ExitCode;
        }

        // Assert - exactly one message, and none of the bound messages
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Equal(1, CountFailures(log));
        Assert.Contains("could not be fully determined", log, StringComparison.Ordinal);
        Assert.DoesNotContain("minimum", log, StringComparison.Ordinal);
        Assert.DoesNotContain("maximum", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a complete count within its bounds reports nothing through the count method.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_ApplyCount_NotTruncatedWithinBounds_NoError()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            FileAssertPdfDocumentChecks.ApplyCount(context, "input.pdf", "attachment(s)", 3, false, 1, 3);
            exitCode = context.ExitCode;
        }

        // Assert
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Verifies that PdfKit marks an outline nested more deeply than it reads as truncated and the check
    ///     then reports that the count could not be determined.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_BookmarksNestedBeyondLimit_ReportsCouldNotBeDetermined()
    {
        // Arrange - an outline chain of 100 levels built with raw objects
        var bytes = Build((document, page) =>
        {
            var root = new PdfDictionary { { "Type", new PdfName("Outlines") } };
            var rootRef = document.AddObject(root);
            PdfObject parent = rootRef;
            PdfDictionary parentDict = root;
            for (var i = 0; i < 100; i++)
            {
                var item = new PdfDictionary
                {
                    { "Title", PdfString.FromText($"Level {i}") },
                    { "Parent", parent }
                };
                var itemRef = document.AddObject(item);
                parentDict["First"] = itemRef;
                parentDict["Last"] = itemRef;
                parent = itemRef;
                parentDict = item;
            }

            document.Catalog["Outlines"] = rootRef;
        });

        // Act
        var (exitCode, log, _) = Apply(bytes, new FileAssertPdfData { Bookmarks = Count(1, null) });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("could not be fully determined", log, StringComparison.Ordinal);
    }

    // ----- well-formed -----

    /// <summary>
    ///     Verifies that a clean document is well formed.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_WellFormedCleanDocument_NoError()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { WellFormed = true });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a document PdfKit had to repair is not well formed.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_WellFormedRepairedDocument_ReportsRepair()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildRepaired(), new FileAssertPdfData { WellFormed = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("is not well formed: the file structure had to be repaired", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document with an error-severity issue is not well formed and the message quotes the issue.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_WellFormedErrorIssue_ReportsIssueMessage()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildWithErrorIssues(), new FileAssertPdfData { WellFormed = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("is not well formed", log, StringComparison.Ordinal);
        Assert.Contains("error(s):", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a warning-severity issue alone does not fail the well-formed check.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_WellFormedWarningOnly_NoError()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildWithWarningIssueOnly(), new FileAssertPdfData { WellFormed = true });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that the well-formed message quotes at most five issues and counts the rest.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_DescribeWellFormedProblems_ManyIssues_AreBounded()
    {
        // Arrange
        var errors = Enumerable.Range(1, 8).Select(i => $"issue {i}").ToList();

        // Act
        var text = FileAssertPdfDocumentChecks.DescribeWellFormedProblems(false, errors);

        // Assert
        Assert.Equal("8 error(s): issue 1; issue 2; issue 3; issue 4; issue 5; and 3 more", text);
    }

    // ----- text-complete -----

    /// <summary>
    ///     Verifies that a document whose text is fully mapped and analyzed is complete.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_TextCompleteCleanDocument_NoError()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { TextComplete = true });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a truncated page makes the text incomplete and is named.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_TextCompleteTruncatedPage_NamesPage()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildWithTruncatedText(), new FileAssertPdfData { TextComplete = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("text is not complete: page(s) 1 contain too much text to analyze fully", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that unmapped glyphs make the text incomplete and the page is named.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_TextCompleteUnmappedGlyphs_NamesPage()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildWithUnmappedGlyphs(), new FileAssertPdfData { TextComplete = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("page(s) 1 contain characters that cannot be mapped to text", log, StringComparison.Ordinal);
    }

    // ----- hidden-text -----

    /// <summary>
    ///     Verifies the hidden text check for every combination of expectation and document.
    /// </summary>
    /// <param name="documentHasHidden">Whether the document has hidden text.</param>
    /// <param name="expectHidden">The configured expectation.</param>
    /// <param name="expectedFailure">The expected failure text, or null when the check passes.</param>
    [Theory]
    [InlineData(false, false, null)]
    [InlineData(true, true, null)]
    [InlineData(true, false, "contains hidden text on page(s) 1 (invisible render mode: 6)")]
    [InlineData(false, true, "contains no hidden text but is required to")]
    public void FileAssertPdfDocumentChecks_Apply_HiddenText_ReportsMismatch(
        bool documentHasHidden,
        bool expectHidden,
        string? expectedFailure)
    {
        // Arrange
        var bytes = documentHasHidden ? BuildWithHiddenText() : Build();

        // Act
        var (exitCode, log, _) = Apply(bytes, new FileAssertPdfData { HiddenText = expectHidden });

        // Assert
        if (expectedFailure == null)
        {
            Assert.Equal(0, exitCode);
        }
        else
        {
            Assert.Equal(1, exitCode);
            Assert.Contains(expectedFailure, log, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that an absence of hidden text cannot be established for a truncated page.
    /// </summary>
    /// <param name="expectHidden">The configured expectation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FileAssertPdfDocumentChecks_Apply_HiddenTextTruncatedPage_ReportsCouldNotBeDetermined(bool expectHidden)
    {
        // Act
        var (exitCode, log, _) = Apply(BuildWithTruncatedText(), new FileAssertPdfData { HiddenText = expectHidden });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("hidden text could not be fully determined", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds a document whose only text is drawn under a graphics state that the PDF library cannot
    ///     evaluate, so the visibility of the text is undetermined (it is neither shown nor known hidden).
    /// </summary>
    /// <param name="graphicsState">The entries of the graphics state that is applied before the text.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildWithUndeterminedText(PdfDictionary graphicsState)
    {
        return Build((document, page) =>
        {
            var font = new PdfDictionary
            {
                { "Type", new PdfName("Font") },
                { "Subtype", new PdfName("Type1") },
                { "BaseFont", new PdfName("Helvetica") }
            };
            page.Resources["Font"] = new PdfDictionary { { "F1", document.AddObject(font) } };
            page.Resources["ExtGState"] = new PdfDictionary { { "G1", graphicsState } };
            page.SetContent(Encoding.ASCII.GetBytes("/G1 gs BT /F1 12 Tf 50 700 Td (Undetermined text) Tj ET"));
        });
    }

    /// <summary>
    ///     Gets the graphics states that leave the visibility of the text drawn under them undetermined.
    /// </summary>
    /// <returns>The theory data: a name and the graphics state.</returns>
    public static TheoryData<string, Func<PdfDictionary>> UndeterminedGraphicsStates() => new()
    {
        { "unrecognized blend mode", () => new PdfDictionary { { "BM", new PdfName("NotABlendMode") } } },
        {
            "soft mask",
            () => new PdfDictionary
            {
                {
                    "SMask", new PdfDictionary
                    {
                        { "Type", new PdfName("Mask") },
                        { "S", new PdfName("Luminosity") }
                    }
                }
            }
        }
    };

    /// <summary>
    ///     Verifies that text whose visibility the PDF library cannot determine (a soft mask, a blend mode it
    ///     cannot evaluate) is not counted as hidden: the check passes when hidden text is forbidden and fails
    ///     when it is required. The statistics prove that the document really has undetermined text.
    /// </summary>
    /// <param name="name">The kind of graphics state, for the test display name.</param>
    /// <param name="graphicsState">Creates the graphics state applied before the text.</param>
    [Theory]
    [MemberData(nameof(UndeterminedGraphicsStates))]
    public void FileAssertPdfDocumentChecks_Apply_UndeterminedText_IsNotCountedAsHidden(
        string name,
        Func<PdfDictionary> graphicsState)
    {
        // Arrange
        var bytes = BuildWithUndeterminedText(graphicsState());

        // Act
        var forbidden = Apply(bytes, new FileAssertPdfData { HiddenText = false });
        var required = Apply(bytes, new FileAssertPdfData { HiddenText = true });

        // Assert - the document does have undetermined text, and none of it is hidden
        var statistics = forbidden.Layout.Value.Pages[0].Statistics;
        Assert.True(statistics.UndeterminedGlyphCount > 0, $"The {name} fixture has no undetermined glyph.");
        Assert.Equal(0, statistics.HiddenGlyphCount);
        Assert.Equal(0, forbidden.ExitCode);
        Assert.Equal(1, required.ExitCode);
        Assert.Contains("contains no hidden text but is required to", required.Log, StringComparison.Ordinal);
    }

    // ----- pdfa-clean and pdfua-clean -----

    /// <summary>
    ///     Builds a blank page document that PdfKit writes as PDF/A-3b, which the problem check finds clean.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPdfa()
    {
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        document.EnablePdfA(PdfAConformance.A3b);
        return document.ToArray();
    }

    /// <summary>
    ///     Builds a tagged blank page document with a language and a title that the PDF/UA check finds
    ///     clean, optionally adding a figure without alternate text or a suspect structure marker.
    /// </summary>
    /// <param name="figureWithoutAlt">Whether to add a figure element without alternate text.</param>
    /// <param name="suspects">Whether to mark the structure tree as suspect.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPdfua(bool figureWithoutAlt = false, bool suspects = false)
    {
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        document.Language = "en-US";
        var structure = document.StructureBuilder;
        structure.EnablePdfUa("Title");
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        if (figureWithoutAlt)
        {
            var figure = structure.BeginElement(PdfStandardStructureType.Figure, root);
            using (content.Tag(figure))
            {
                ShowText(content, "Figure", 50, 700);
            }

            figure.End();
        }

        root.End();
        content.Finish();
        if (suspects)
        {
            document.Catalog["MarkInfo"] = new PdfDictionary
            {
                { "Marked", PdfBoolean.True },
                { "Suspects", PdfBoolean.True }
            };
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Verifies that a document PdfKit wrote as PDF/A-3b passes the PDF/A problem check.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfaCleanDocument_NoError()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildPdfa(), new FileAssertPdfData { PdfaClean = true });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a plain document fails the PDF/A problem check and the problems are listed.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfaCleanPlainDocument_ListsProblems()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { PdfaClean = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Equal(1, CountFailures(log));
        Assert.Contains("PDF/A check found", log, StringComparison.Ordinal);
        Assert.Contains("issue(s):", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that <c>false</c> is satisfied by a document with problems.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfaCleanFalse_WithProblems_NoError()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { PdfaClean = false });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that <c>false</c> fails for a document the problem check finds clean.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfaCleanFalse_WithoutProblems_ReportsRequiredProblems()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildPdfa(), new FileAssertPdfData { PdfaClean = false });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF/A check found no issues but issues are required", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a claim of a PDF/A part other than 3 cannot be validated, whichever value is configured.
    /// </summary>
    /// <param name="part">The claimed part.</param>
    /// <param name="level">The claimed level.</param>
    /// <param name="expectClean">The configured value.</param>
    [Theory]
    [InlineData(1, "B", true)]
    [InlineData(1, "B", false)]
    [InlineData(2, "u", true)]
    [InlineData(2, "u", false)]
    [InlineData(4, "f", true)]
    [InlineData(4, "f", false)]
    public void FileAssertPdfDocumentChecks_Apply_PdfaCleanClaimsOtherPart_ReportsCannotBeValidated(
        int part,
        string level,
        bool expectClean)
    {
        // Act
        var (exitCode, log, _) = Apply(
            BuildWithXmp(part, level, null),
            new FileAssertPdfData { PdfaClean = expectClean });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Equal(1, CountFailures(log));
        Assert.Contains($"PDF claims PDF/A-{part}{level.ToUpperInvariant()}", log, StringComparison.Ordinal);
        Assert.Contains("cannot be validated", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document without XMP metadata is not "unsupported": the checker reports the missing
    ///     identification as a problem.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfaCleanNoXmp_ReportsMissingIdentification()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { PdfaClean = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.DoesNotContain("cannot be validated", log, StringComparison.Ordinal);
        Assert.Contains("PDF/A", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a PDF/UA-clean document passes the PDF/UA problem check.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfuaCleanDocument_NoError()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildPdfua(), new FileAssertPdfData { PdfuaClean = true });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a plain document fails the PDF/UA problem check and the problems are listed.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfuaCleanPlainDocument_ListsProblems()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { PdfuaClean = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Equal(1, CountFailures(log));
        Assert.Contains("PDF/UA check found", log, StringComparison.Ordinal);
        Assert.Contains("issue(s):", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an issue of a page names the one-based page number.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfuaCleanPageProblem_NamesPage()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildPdfua(figureWithoutAlt: true), new FileAssertPdfData { PdfuaClean = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("page 1: A Figure element has no alternate description", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that <c>false</c> is satisfied by a document with errors.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfuaCleanFalse_WithErrors_NoError()
    {
        // Act
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { PdfuaClean = false });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that <c>false</c> fails for a document the PDF/UA check finds clean.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfuaCleanFalse_WithoutErrors_ReportsRequiredErrors()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildPdfua(), new FileAssertPdfData { PdfuaClean = false });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF/UA check found no errors but errors are required", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that warning-severity issues are written as warnings and never fail the check.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfuaCleanWarningOnly_WritesWarningNotError()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildPdfua(suspects: true), new FileAssertPdfData { PdfuaClean = true });

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Contains("(warnings)", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a claim of PDF/UA part 2 is reported as a warning that the rules of part 1 apply.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfuaCleanClaimsPart2_WritesWarning()
    {
        // Act
        var (exitCode, log, _) = Apply(BuildWithXmp(null, null, 2), new FileAssertPdfData { PdfuaClean = false });

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Contains("claims PDF/UA-2; the PDF/UA check applies the rules of PDF/UA-1", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that neither checker runs when its key is absent.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfaPdfuaKeysAbsent_RunsNoChecker()
    {
        // Act - a plain document would fail both checkers
        var (exitCode, log, _) = Apply(Build(), new FileAssertPdfData { Tagged = false });

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.DoesNotContain("PDF/A", log, StringComparison.Ordinal);
        Assert.DoesNotContain("PDF/UA", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that both values of the problem checks are accepted when the configuration is loaded.
    /// </summary>
    /// <param name="value">The configured value.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FileAssertPdfDocumentChecks_Create_PdfaCleanBothValues_Creates(bool value)
    {
        // Act
        var checks = FileAssertPdfDocumentChecks.Create(new FileAssertPdfData { PdfaClean = value, PdfuaClean = value });

        // Assert
        Assert.False(checks.RequiresLayout);
    }

    /// <summary>
    ///     Verifies that the issue list quotes at most five issues and counts the rest.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_DescribeIssueList_MoreThanFive_AppendsCount()
    {
        // Arrange
        var messages = Enumerable.Range(1, 8).Select(i => $"issue {i}").ToList();

        // Act
        var text = FileAssertPdfDocumentChecks.DescribeIssueList(messages);

        // Assert
        Assert.Equal("8 issue(s): issue 1; issue 2; issue 3; issue 4; issue 5; and 3 more", text);
    }

    /// <summary>
    ///     Verifies that the control characters of a document's text are escaped as visible sequences, so they
    ///     cannot split a log line, and the escaped text is kept as it is otherwise.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_DescribeIssueList_ControlCharacters_Sanitized()
    {
        // Act
        var text = FileAssertPdfDocumentChecks.DescribeIssueList(["first\r\nFile 'x' forged\tline"]);

        // Assert
        Assert.Equal("1 issue(s): first\\r\\nFile 'x' forged\\tline", text);
    }

    /// <summary>
    ///     Verifies that a long issue message is cut at the bound of a text and marked with an ellipsis.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_DescribeIssueList_LongMessage_IsTruncated()
    {
        // Act
        var text = FileAssertPdfDocumentChecks.DescribeIssueList([new string('x', MessageText.MaxTextLength * 3)]);

        // Assert
        Assert.Equal($"1 issue(s): {new string('x', MessageText.MaxTextLength)}...", text);
    }

    /// <summary>
    ///     Verifies that the well-formed message escapes and bounds the issue messages of the document and
    ///     lists at most five of them.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_DescribeWellFormedProblems_ControlCharacters_AreEscapedAndBounded()
    {
        // Arrange - a forged line, a long message, and enough messages to exceed the list bound
        var errors = new List<string>
        {
            "first\r\nFile 'x' forged",
            new string('y', MessageText.MaxTextLength * 2),
            "third",
            "fourth",
            "fifth",
            "sixth",
            "seventh"
        };

        // Act
        var text = FileAssertPdfDocumentChecks.DescribeWellFormedProblems(true, errors);

        // Assert
        Assert.DoesNotContain('\r', text);
        Assert.DoesNotContain('\n', text);
        Assert.Equal(
            "the file structure had to be repaired to read it; 7 error(s): first\\r\\nFile 'x' forged; " +
            $"{new string('y', MessageText.MaxTextLength)}...; third; fourth; fifth; and 2 more",
            text);
    }

    /// <summary>
    ///     Verifies that a PDF/A conformance level taken from the XMP metadata, which contains a line feed and
    ///     a forged log line, is written as one escaped line, and that a very long level is bounded.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_ConformanceClaimWithLineFeed_IsEscapedAndBounded()
    {
        // Arrange - the character reference becomes a raw line feed when PdfKit reads the packet
        var forged = BuildWithXmp(3, "B&#10;File 'x' forged", null);
        var longLevel = BuildWithXmp(3, "B" + new string('z', 500), null);

        // Act
        var (forgedExit, forgedLog, _) = Apply(forged, Conformance("3a"));
        var (longExit, longLog, _) = Apply(longLevel, Conformance("3a"));

        // Assert - one line, escaped
        Assert.Equal(1, forgedExit);
        Assert.Equal(1, CountLines(forgedLog));
        Assert.Contains("PDF claims PDF/A-3B\\nFILE 'X' FORGED, not the expected PDF/A-3A", forgedLog, StringComparison.Ordinal);

        // Assert - the level is cut at the bound of a name
        Assert.Equal(1, longExit);
        Assert.Equal(1, CountLines(longLog));
        Assert.Contains("PDF claims PDF/A-3B" + new string('Z', MessageText.MaxNameLength - 1) + "...,", longLog, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('Z', MessageText.MaxNameLength), longLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the message about a claim of another PDF/A part escapes the level of the claim.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_PdfaClaimOfOtherPartWithControlCharacters_IsEscaped()
    {
        // Arrange
        var bytes = BuildWithXmp(1, "B&#10;File 'x' forged", null);

        // Act
        var (exitCode, log, _) = Apply(bytes, new FileAssertPdfData { PdfaClean = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Equal(1, CountLines(log));
        Assert.Contains("PDF claims PDF/A-1B\\nFILE 'X' FORGED; the PDF/A check supports only PDF/A-3", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that PdfKit's PDF/A checker reports the kinds of problems of a plain document and none for a
    ///     document it wrote as PDF/A.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_PdfKitCore_PdfAChecker_ReportsIssueKinds()
    {
        // Arrange
        using var plainStream = new MemoryStream(Build());
        using var plain = PdfDocument.Open(plainStream);
        using var pdfaStream = new MemoryStream(BuildPdfa());
        using var pdfa = PdfDocument.Open(pdfaStream);

        // Act
        var plainIssues = PdfAChecker.Check(plain);
        var pdfaIssues = PdfAChecker.Check(pdfa);

        // Assert
        Assert.Contains(plainIssues, issue => issue.Kind == PdfAIssueKind.MissingIdentification);
        Assert.All(plainIssues, issue => Assert.Equal(PdfIssueSeverity.Error, issue.Severity));
        Assert.Empty(pdfaIssues);
    }

    /// <summary>
    ///     Verifies that PdfKit's PDF/UA checker reports issues with their severity and page.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_PdfKitCore_PdfUaChecker_ReportsIssuesWithSeverityAndPage()
    {
        // Arrange
        using var figureStream = new MemoryStream(BuildPdfua(figureWithoutAlt: true));
        using var figure = PdfDocument.Open(figureStream);
        using var suspectStream = new MemoryStream(BuildPdfua(suspects: true));
        using var suspect = PdfDocument.Open(suspectStream);

        // Act
        var figureIssues = PdfUaChecker.Check(figure);
        var suspectIssues = PdfUaChecker.Check(suspect);

        // Assert
        var missing = Assert.Single(figureIssues, issue => issue.Kind == PdfUaIssueKind.MissingAlternateDescription);
        Assert.Equal(PdfIssueSeverity.Error, missing.Severity);
        Assert.Equal(0, missing.PageIndex);
        var unreliable = Assert.Single(suspectIssues);
        Assert.Equal(PdfUaIssueKind.UnreliableStructure, unreliable.Kind);
        Assert.Equal(PdfIssueSeverity.Warning, unreliable.Severity);
    }

    // ----- combined -----

    /// <summary>
    ///     Verifies that several failing checks each report once.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_MultipleFailingChecks_ReportEachOnce()
    {
        // Arrange - an untagged PDF 1.4 with invisible text, no attachments, and a repaired structure
        var bytes = Repair(BuildWithHiddenText());
        var data = new FileAssertPdfData
        {
            Tagged = true,
            Attachments = Count(1, null),
            HiddenText = false,
            WellFormed = true
        };

        // Act
        var (exitCode, log, _) = Apply(bytes, data);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Equal(4, CountFailures(log));
        Assert.Contains("not a tagged PDF", log, StringComparison.Ordinal);
        Assert.Contains("attachment(s)", log, StringComparison.Ordinal);
        Assert.Contains("hidden text", log, StringComparison.Ordinal);
        Assert.Contains("not well formed", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the failures of one document that violates every configured check are written in the
    ///     fixed order of the checks, each once.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_Apply_MultipleFailingChecks_ReportInFixedOrder()
    {
        // Arrange - an old, untagged, unencrypted document with unmapped and invisible glyphs and a repaired
        // structure, which violates all of the configured checks
        var bytes = Repair(BuildWithUnmappedGlyphs(withHiddenLine: true));
        var data = new FileAssertPdfData
        {
            Version = new FileAssertPdfVersionData { Min = "9.0" },
            Tagged = true,
            Encrypted = true,
            Conformance = new FileAssertPdfConformanceData { Pdfa = "3b" },
            PdfaClean = true,
            PdfuaClean = true,
            Attachments = Count(1, null),
            Bookmarks = Count(1, null),
            FormFields = Count(1, null),
            TextComplete = true,
            HiddenText = false,
            WellFormed = true
        };
        string[] expectedInOrder =
        [
            "PDF version ",
            "is not a tagged PDF",
            "is not encrypted but",
            "PDF does not claim PDF/A conformance",
            "PDF/A check found",
            "PDF/UA check found",
            "attachment(s)",
            "bookmark(s)",
            "form field(s)",
            "PDF text is not complete",
            "PDF contains hidden text",
            "PDF is not well formed"
        ];

        // Act
        var (exitCode, log, _) = Apply(bytes, data);

        // Assert - each check reported once, and in the order of the design
        Assert.Equal(1, exitCode);
        Assert.Equal(expectedInOrder.Length, CountFailures(log));
        var lines = log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(expectedInOrder.Length, lines.Length);
        for (var i = 0; i < expectedInOrder.Length; i++)
        {
            Assert.Contains(expectedInOrder[i], lines[i], StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that PdfKit reports the language of a document.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_PdfKitLanguage_RoundTripsThroughSaveAndOpen()
    {
        // Arrange
        var bytes = Build((document, _) => document.Language = "en-US");

        // Act
        using var stream = new MemoryStream(bytes);
        using var reopened = PdfDocument.Open(stream);

        // Assert
        Assert.Equal("en-US", reopened.Language);
    }

    /// <summary>
    ///     Verifies that PdfKit's layout analysis reports the tagged claim and the text statistics per page.
    /// </summary>
    [Fact]
    public void FileAssertPdfDocumentChecks_PdfKitLayout_ReportsTaggedClaimAndStatisticsPerPage()
    {
        // Arrange
        using var taggedStream = new MemoryStream(BuildTagged());
        using var tagged = PdfDocument.Open(taggedStream);
        using var hiddenStream = new MemoryStream(BuildWithHiddenText());
        using var hidden = PdfDocument.Open(hiddenStream);

        // Act
        var taggedLayout = PdfLayoutAnalyzer.Analyze(tagged, PdfLayoutOptions.Default, CancellationToken.None);
        var hiddenLayout = PdfLayoutAnalyzer.Analyze(hidden, PdfLayoutOptions.Default, CancellationToken.None);

        // Assert
        Assert.True(taggedLayout.IsTagged);
        Assert.False(hiddenLayout.IsTagged);
        Assert.Equal(6, hiddenLayout.Pages[0].Statistics.HiddenGlyphCount);
        Assert.Equal(6, hiddenLayout.Pages[0].Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.InvisibleRenderMode]);
        Assert.Equal(0, taggedLayout.Pages[0].Statistics.UnmappedGlyphCount);
    }
}
