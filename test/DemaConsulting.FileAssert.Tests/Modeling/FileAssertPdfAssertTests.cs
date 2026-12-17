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
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Unit tests for the <see cref="FileAssertPdfAssert"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertPdfAssertTests
{
    /// <summary>
    ///     Builds a PDF document in memory with one A4 page per entry.
    /// </summary>
    /// <param name="pageTexts">The text of each page; a null entry produces an empty page.</param>
    /// <param name="title">The document title, or null to leave it unset.</param>
    /// <param name="author">The document author, or null to leave it unset.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPdf(string?[] pageTexts, string? title = null, string? author = null)
    {
        using var document = PdfDocument.Create();
        document.Info.Title = title;
        document.Info.Author = author;
        foreach (var pageText in pageTexts)
        {
            var page = document.AddPage(PdfPageSize.A4);
            if (pageText == null)
            {
                continue;
            }

            page.BeginContent()
                .BeginText()
                .SetFont(PdfStandardFont.Helvetica, 12)
                .MoveText(50, 700)
                .ShowText(pageText)
                .EndText()
                .Finish();
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Verifies that Create succeeds given valid data.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_ValidData_CreatesPdfAssert()
    {
        // Arrange
        var data = new FileAssertPdfData
        {
            Pages = new FileAssertPdfPagesData { Min = 1 }
        };

        // Act
        var pdfAssert = FileAssertPdfAssert.Create(data);

        // Assert
        Assert.NotNull(pdfAssert);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertPdfAssert.Create(null!));
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file cannot be parsed as PDF.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_InvalidFile_WritesError()
    {
        // Arrange - create a temp file with non-PDF content
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "this is not a PDF file");
            var data = new FileAssertPdfData();
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the PDF satisfies all page count constraints.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_ValidPdf_PageCountSatisfied_NoError()
    {
        // Arrange - build a single-page PDF and assert min=1, max=5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null]));

            var data = new FileAssertPdfData
            {
                Pages = new FileAssertPdfPagesData { Min = 1, Max = 5 }
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the PDF has fewer pages than the minimum.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_ValidPdf_TooFewPages_WritesError()
    {
        // Arrange - build a single-page PDF but require at least 5 pages
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null]));

            var data = new FileAssertPdfData
            {
                Pages = new FileAssertPdfPagesData { Min = 5 }
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the PDF has more pages than the maximum.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_ValidPdf_TooManyPages_WritesError()
    {
        // Arrange - build a three-page PDF but allow at most 2 pages
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null, null, null]));

            var data = new FileAssertPdfData
            {
                Pages = new FileAssertPdfPagesData { Max = 2 }
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when a metadata contains assertion fails.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataContainsRule_FieldMissing_WritesError()
    {
        // Arrange - build a PDF without metadata; assert Title contains "Test"
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null]));

            var data = new FileAssertPdfData
            {
                Metadata =
                [
                    new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "Test" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when a text contains rule fails.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TextRule_ContentMissing_WritesError()
    {
        // Arrange - build a PDF with no text content; assert text contains "Hello"
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null]));

            var data = new FileAssertPdfData
            {
                Text =
                [
                    new FileAssertRuleData { Contains = "Hello" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the PDF metadata Title contains the required string.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataContainsRule_TitleMatches_NoError()
    {
        // Arrange - build a PDF with Title metadata set and assert it contains "Annual"
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null], title: "Annual Report 2024"));

            var data = new FileAssertPdfData
            {
                Metadata =
                [
                    new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "Annual" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the PDF metadata Author field is checked.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataContainsRule_AuthorField_NoError()
    {
        // Arrange - build a PDF with Author metadata and assert that field contains expected text
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null], author: "DEMA Consulting"));

            var data = new FileAssertPdfData
            {
                Metadata =
                [
                    new FileAssertPdfMetadataRuleData { Field = "Author", Contains = "DEMA" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a PDF metadata matches regex rule succeeds.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataMatchesRule_Matches_NoError()
    {
        // Arrange - build a PDF with Title set; assert it matches regex pattern
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null], title: "Report 2024"));

            var data = new FileAssertPdfData
            {
                Metadata =
                [
                    new FileAssertPdfMetadataRuleData { Field = "Title", Matches = @"Report \d{4}" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when a PDF metadata matches regex rule does not match.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataMatchesRule_NoMatch_WritesError()
    {
        // Arrange - build a PDF with Title set; assert it matches a pattern it does not satisfy
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf([null], title: "Annual Report"));

            var data = new FileAssertPdfData
            {
                Metadata =
                [
                    new FileAssertPdfMetadataRuleData { Field = "Title", Matches = @"^\d{4}$" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the PDF text contains the required string.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TextContainsRule_ContentPresent_NoError()
    {
        // Arrange - build a PDF with text "Hello World" and assert text contains "Hello"
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf(["Hello World"]));

            var data = new FileAssertPdfData
            {
                Text =
                [
                    new FileAssertRuleData { Contains = "Hello" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the PDF text matches a regex pattern.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TextMatchesRule_PatternMatches_NoError()
    {
        // Arrange - build a PDF with text "Hello World 2024" and assert it matches a regex
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf(["Hello World 2024"]));

            var data = new FileAssertPdfData
            {
                Text =
                [
                    new FileAssertRuleData { Matches = @"Hello World \d{4}" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that text extracted from adjacent pages is not concatenated across the page
    ///     boundary: the <c>\n</c> separator inserted between page texts prevents the trailing token
    ///     of one page from merging with the leading token of the next.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MultiPageText_PageBoundarySeparated_NoError()
    {
        // Arrange - build a two-page PDF where page one ends with "concat" and page two starts
        // with "enation"; without the page separator these would merge into "concatenation"
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, BuildPdf(["concat", "enation"]));

            var data = new FileAssertPdfData
            {
                Text =
                [
                    // Each page's token is present in the joined text
                    new FileAssertRuleData { Contains = "concat" },
                    // But the merged word must NOT appear because the pages are separated by '\n'
                    new FileAssertRuleData { DoesNotContain = "concatenation" }
                ]
            };
            var pdfAssert = FileAssertPdfAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            pdfAssert.Run(context, container, fileName);

            // Assert - both rules pass, proving the page boundary prevents cross-page concatenation
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when a metadata rule
    ///     does not specify a field name (negative path of <c>PdfMetadataRule.FromData</c>).
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_MetadataRuleMissingField_ThrowsInvalidOperationException()
    {
        // Arrange - a metadata rule with a constraint but no field name
        var data = new FileAssertPdfData
        {
            Metadata =
            [
                new FileAssertPdfMetadataRuleData { Contains = "Test" }
            ]
        };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when a metadata rule
    ///     specifies neither <c>contains</c> nor <c>matches</c> (negative path of
    ///     <c>PdfMetadataRule.FromData</c>).
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_MetadataRuleMissingContainsAndMatches_ThrowsInvalidOperationException()
    {
        // Arrange - a metadata rule with a field name but no contains/matches constraint
        var data = new FileAssertPdfData
        {
            Metadata =
            [
                new FileAssertPdfMetadataRuleData { Field = "Title" }
            ]
        };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Run reads a two-column page in reading order (column by column) even when
    ///     the producer drew the two columns row by row, so the content order interleaves them.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TwoColumnTextDrawnOutOfOrder_ReadingOrderMatched_NoError()
    {
        // Arrange - draw the left and right column row by row; content order is therefore
        // the first line of the left column, the first line of the right column, the second line of the left, ...
        string[] left = ["alpha one", "alpha two", "alpha three", "alpha four", "alpha five"];
        string[] right = ["omega one", "omega two", "omega three", "omega four", "omega five"];
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        for (var i = 0; i < left.Length; i++)
        {
            ShowTextAt(content, left[i], 50, 700 - (i * 20));
            ShowTextAt(content, right[i], 320, 700 - (i * 20));
        }

        content.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                // The left column is read completely before the right column starts
                new FileAssertRuleData { Contains = "alpha five\nomega one" },
                // The interleaved content order must not be what the rules see
                new FileAssertRuleData { DoesNotContain = "alpha one omega one" },
                new FileAssertRuleData { DoesNotContain = "alpha one\nomega one" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run reads a paragraph wrapped across several lines as continuous text, with
    ///     the wrapped lines joined by a single space.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_WrappedParagraph_LinesJoinedWithSpace_NoError()
    {
        // Arrange - one paragraph wrapped over three lines
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "The quick brown", 50, 700);
        ShowTextAt(content, "fox jumps over", 50, 686);
        ShowTextAt(content, "the lazy dog", 50, 672);
        content.Finish();

        var data = new FileAssertPdfData
        {
            Text = [new FileAssertRuleData { Contains = "The quick brown fox jumps over the lazy dog" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run includes text marked as an artifact (such as a page footer), which a
    ///     reader sees but which is not part of the body blocks.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_ArtifactFooter_FooterTextAsserted_NoError()
    {
        // Arrange - body text plus a footer marked as an artifact
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "Body text here", 50, 700);
        content.BeginMarkedContent(new PdfName("Artifact"));
        ShowTextAt(content, "Confidential Footer Notice", 50, 40);
        content.EndMarkedContent();
        content.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData { Contains = "Body text here" },
                new FileAssertRuleData { Contains = "Confidential Footer Notice" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run reports an error and does not apply the text rules when a page carries
    ///     more text than the analysis limit, because a partial text would give false results.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_PageBeyondLetterLimit_WritesTruncatedError()
    {
        // Arrange - one page of 260 000 letters in tiny type (above the 250 000 analysis limit)
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "Marker text before the limit", 40, 820);
        var line = new string('x', 100);
        for (var i = 0; i < 2600; i++)
        {
            ShowTextAt(content, line, 10, 800 - (i * 0.3), 1);
        }

        content.Finish();

        var data = new FileAssertPdfData
        {
            Text = [new FileAssertRuleData { Contains = "text-that-is-not-present" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert - the truncation is reported and the text rule was not applied
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF text could not be fully extracted: page(s) 1 exceed the text analysis limit", log);
        Assert.DoesNotContain("text-that-is-not-present", log);
    }

    /// <summary>
    ///     Verifies that Run reports a clear error for a password-protected PDF document.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_EncryptedPdf_WritesError()
    {
        // Arrange - an AES-256 encrypted PDF that requires a password to open
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("secret") });

        // Act
        var (exitCode, log) = RunOnPdf(bytes, new FileAssertPdfData());

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("could not be parsed as a PDF document because it is encrypted and requires a password", log);
    }

    /// <summary>
    ///     Writes a line of text at an absolute position using Helvetica.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="text">The text to show.</param>
    /// <param name="x">The horizontal position in points.</param>
    /// <param name="y">The vertical position in points.</param>
    /// <param name="size">The font size in points.</param>
    private static void ShowTextAt(PdfContentBuilder content, string text, double x, double y, double size = 12)
    {
        content.BeginText()
            .SetFont(PdfStandardFont.Helvetica, size)
            .MoveText(x, y)
            .ShowText(text)
            .EndText();
    }

    /// <summary>
    ///     Writes the PDF bytes to a temporary folder and runs the PDF assertions on the file.
    /// </summary>
    /// <param name="pdfBytes">The bytes of the PDF file.</param>
    /// <param name="data">The PDF assertion configuration.</param>
    /// <returns>The exit code of the context and the text of the error log.</returns>
    private static (int ExitCode, string Log) RunOnPdf(byte[] pdfBytes, FileAssertPdfData data)
    {
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), pdfBytes);
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(data);
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // The context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.Run(context, container, "input.pdf");
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty);
    }
}
