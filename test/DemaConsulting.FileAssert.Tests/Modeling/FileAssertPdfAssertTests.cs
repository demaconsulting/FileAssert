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
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;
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
    ///     Verifies that a metadata <c>matches</c> pattern that is not a valid regular expression is rejected
    ///     by Create with an <see cref="ArgumentException"/> (the engine's parse exception, which is not
    ///     wrapped).
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_MetadataInvalidMatchesPattern_ThrowsArgumentException()
    {
        // Arrange
        var data = new FileAssertPdfData
        {
            Metadata = [new FileAssertPdfMetadataRuleData { Field = "Title", Matches = "(" }]
        };

        // Act & Assert
        Assert.ThrowsAny<ArgumentException>(() => FileAssertPdfAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file cannot be parsed as PDF, and nothing else.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_InvalidFile_WritesError()
    {
        // Arrange - a file that is not a PDF, checked with every kind of rule
        var data = new FileAssertPdfData
        {
            Pages = new FileAssertPdfPagesData { Min = 1 },
            Metadata = [new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "x" }],
            Text = [new FileAssertRuleData { Contains = "x" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf("this is not a PDF file"u8.ToArray(), data);

        // Assert - exactly the parse message, and no metadata, page, or text message
        Assert.Equal(1, exitCode);
        var line = Assert.Single(log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.Contains("File '", line, StringComparison.Ordinal);
        Assert.EndsWith("input.pdf' could not be parsed as a PDF document", line, StringComparison.Ordinal);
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
            ShowTextAt(content, left[i], 50, 700 - (i * 20.0));
            ShowTextAt(content, right[i], 320, 700 - (i * 20.0));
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
    ///     Verifies that Run joins a word that is hyphenated across a line break, using PdfKit's
    ///     dehyphenation.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_HyphenatedLineBreak_WordJoined_NoError()
    {
        // Arrange - one paragraph in which "understanding" is hyphenated across the line break
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "The under-", 50, 700);
        ShowTextAt(content, "standing of this", 50, 686);
        content.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData { Contains = "The understanding of this" },
                new FileAssertRuleData { DoesNotContain = "under-standing" },
                new FileAssertRuleData { DoesNotContain = "under- standing" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run keeps the hyphen of a compound word that breaks at its own hyphen.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_HyphenatedCompoundBreak_HyphenKept_NoError()
    {
        // Arrange - one paragraph in which the compound "well-known" is broken at its hyphen
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "This is a well-", 50, 700);
        ShowTextAt(content, "known fact", 50, 686);
        content.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData { Contains = "well-known" },
                new FileAssertRuleData { DoesNotContain = "wellknown" },
                new FileAssertRuleData { DoesNotContain = "well- known" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run joins a hyphenated break between letters and digits without a space.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_HyphenatedAlphanumericBreak_JoinedWithoutSpace_NoError()
    {
        // Arrange - one paragraph in which "ISO-9001" and "10-20" are each broken after the hyphen
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "Certified to ISO-", 50, 700);
        ShowTextAt(content, "9001 and rated 10-", 50, 686);
        ShowTextAt(content, "20 points", 50, 672);
        content.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData { Contains = "ISO-9001" },
                new FileAssertRuleData { Contains = "10-20" },
                new FileAssertRuleData { DoesNotContain = "ISO- 9001" },
                new FileAssertRuleData { DoesNotContain = "10- 20" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run reads a tagged page in the order and paragraphs of its structure rather
    ///     than by page geometry.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TaggedPdf_StructureOrderAndParagraphs_NoError()
    {
        // Arrange - the first paragraph has two lines 100 points apart, and the second paragraph sits
        // above it on the page; by geometry the order would be reversed and the lines would be separate blocks
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var structure = document.StructureBuilder;
        var root = structure.BeginElement(PdfStandardStructureType.Document);

        var first = structure.BeginElement(PdfStandardStructureType.P, root);
        using (content.Tag(first))
        {
            ShowTextAt(content, "First tagged paragraph line one", 50, 400);
            ShowTextAt(content, "line two far below", 50, 300);
        }

        first.End();

        var second = structure.BeginElement(PdfStandardStructureType.P, root);
        using (content.Tag(second))
        {
            ShowTextAt(content, "Second tagged paragraph on top", 50, 700);
        }

        second.End();
        root.End();
        content.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData
                {
                    Contains = "First tagged paragraph line one line two far below\nSecond tagged paragraph on top"
                },
                new FileAssertRuleData { DoesNotContain = "Second tagged paragraph on top\nFirst" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run includes the text of headings, table cells, and list items of a tagged page.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TaggedPdf_TableAndList_TextIncluded_NoError()
    {
        // Arrange - a heading, a 2x2 table with a header row, and a list of two items
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var structure = document.StructureBuilder;
        var root = structure.BeginElement(PdfStandardStructureType.Document);

        var heading = structure.BeginElement(PdfStandardStructureType.H1, root);
        using (content.Tag(heading))
        {
            ShowTextAt(content, "Heading Text", 50, 780, 20);
        }

        heading.End();

        var table = structure.BeginElement(PdfStandardStructureType.Table, root);
        string[][] rows = [["Item", "Quantity"], ["Bolts", "120"]];
        for (var r = 0; r < rows.Length; r++)
        {
            var row = structure.BeginElement(PdfStandardStructureType.TR, table);
            for (var c = 0; c < rows[r].Length; c++)
            {
                var cell = structure.BeginElement(r == 0 ? PdfStandardStructureType.TH : PdfStandardStructureType.TD, row);
                using (content.Tag(cell))
                {
                    ShowTextAt(content, rows[r][c], 50 + (c * 200.0), 700 - (r * 20.0));
                }

                cell.End();
            }

            row.End();
        }

        table.End();

        var list = structure.BeginElement(PdfStandardStructureType.L, root);
        for (var i = 1; i <= 2; i++)
        {
            var item = structure.BeginElement(PdfStandardStructureType.LI, list);
            var label = structure.BeginElement(PdfStandardStructureType.Lbl, item);
            using (content.Tag(label))
            {
                ShowTextAt(content, $"{i}.", 50, 600 - (i * 20.0));
            }

            label.End();
            var body = structure.BeginElement(PdfStandardStructureType.LBody, item);
            using (content.Tag(body))
            {
                ShowTextAt(content, $"List item number {i}", 80, 600 - (i * 20.0));
            }

            body.End();
            item.End();
        }

        list.End();
        root.End();
        content.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData { Contains = "Heading Text" },
                new FileAssertRuleData { Contains = "Item" },
                new FileAssertRuleData { Contains = "Quantity" },
                new FileAssertRuleData { Contains = "Bolts" },
                new FileAssertRuleData { Contains = "120" },
                new FileAssertRuleData { Contains = "List item number 1" },
                new FileAssertRuleData { Contains = "List item number 2" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run reads a tagged page by its structure and an untagged page of the same
    ///     document by page geometry.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MixedTaggedAndUntaggedPages_UntaggedPageReadByGeometry_NoError()
    {
        // Arrange - page 1 is tagged; page 2 is untagged and draws its bottom line first
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var tagged = document.AddPage(PdfPageSize.A4).BeginContent();
        var paragraph = structure.BeginElement(PdfStandardStructureType.P, root);
        using (tagged.Tag(paragraph))
        {
            ShowTextAt(tagged, "Tagged page one text", 50, 700);
        }

        paragraph.End();
        root.End();
        tagged.Finish();

        var untagged = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(untagged, "Bottom line", 50, 300);
        ShowTextAt(untagged, "Top line", 50, 700);
        untagged.Finish();

        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData { Contains = "Tagged page one text" },
                new FileAssertRuleData { Contains = "Top line\nBottom line" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that Run warns about a page that carries more text than the analysis limit, applies
    ///     the text rules to the text that was read, and does not fail the file.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_PageBeyondLetterLimit_WritesWarning_TextRulesApplied_NoError()
    {
        // Arrange - one page of 260 000 letters in tiny type (above the 250 000 analysis limit)
        using var document = PdfDocument.Create();
        AddOversizedPage(document, "Marker text before the limit");

        var data = new FileAssertPdfData
        {
            Text = [new FileAssertRuleData { Contains = "Marker text before the limit" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert - the warning is written, the rule found the text, and the exit code is not affected
        Assert.True(exitCode == 0, log);
        Assert.Contains("Warning: ", log);
        Assert.Contains(
            "PDF page(s) 1 contain too much text to analyze fully, so text rule results may be partial",
            log);
        Assert.DoesNotContain("could not be fully extracted", log);
    }

    /// <summary>
    ///     Verifies that Run applies a failing text rule to the partial text of a truncated page,
    ///     reporting both the rule error and the warning.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_PageBeyondLetterLimit_TextRuleFails_WritesRuleErrorAndWarning()
    {
        // Arrange
        using var document = PdfDocument.Create();
        AddOversizedPage(document, "Marker text before the limit");

        var data = new FileAssertPdfData
        {
            Text = [new FileAssertRuleData { Contains = "text-that-is-not-present" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert - the rule ran on the partial text and failed, and the warning is also reported
        Assert.Equal(1, exitCode);
        Assert.Contains("does not contain expected text 'text-that-is-not-present'", log);
        Assert.Contains("PDF page(s) 1 contain too much text to analyze fully", log);
    }

    /// <summary>
    ///     Verifies that the warning of Run names every truncated page and not the pages that are
    ///     within the analysis limit.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MultiplePagesTruncated_WarningNamesTruncatedPages()
    {
        // Arrange - pages 1 and 3 are beyond the limit, page 2 is small
        using var document = PdfDocument.Create();
        AddOversizedPage(document, "Marker on page one");
        var small = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(small, "Small page", 50, 700);
        small.Finish();
        AddOversizedPage(document, "Marker on page three");

        var data = new FileAssertPdfData
        {
            Text = [new FileAssertRuleData { Contains = "Marker on page one" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Contains("PDF page(s) 1, 3 contain too much text to analyze fully", log);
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
        var (exitCode, log) = RunOnPdf(bytes, new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("could not be parsed as a PDF document because it is encrypted and requires a password", log);
    }

    /// <summary>
    ///     Verifies that Run opens a PDF document protected only by an owner password (empty user
    ///     password) without a password, and applies the metadata, page, and text assertions to it.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_OwnerPasswordOnlyEncryptedPdf_OpensWithoutPassword_NoError()
    {
        // Arrange - an AES-256 encrypted PDF with an empty user password and an owner password
        using var document = PdfDocument.Create();
        document.Info.Title = "Owner Protected";
        document.Info.Author = "Test Author";
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "Owner protected body text", 50, 700);
        content.Finish();
        var bytes = document.ToArray(
            new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256(string.Empty, ownerPassword: "owner") });

        var data = new FileAssertPdfData
        {
            Metadata =
            [
                new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "Owner Protected" },
                new FileAssertPdfMetadataRuleData { Field = "Author", Contains = "Test Author" }
            ],
            Pages = new FileAssertPdfPagesData { Min = 1 },
            Text = [new FileAssertRuleData { Contains = "Owner protected body text" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(bytes, data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Builds an encrypted PDF document with a title, a page count of one, and a line of body text.
    /// </summary>
    /// <param name="encryption">The encryption options to save the document with; null for no encryption.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildProtectedPdf(PdfEncryptionOptions? encryption)
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Protected Title";
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "Protected body text", 50, 700);
        content.Finish();
        return encryption == null
            ? document.ToArray()
            : document.ToArray(new PdfSaveOptions { Encryption = encryption });
    }

    /// <summary>
    ///     Creates encryption options for a named scheme. A scheme name is used as test data (rather than the
    ///     options themselves) so the test display names never contain a password.
    /// </summary>
    /// <param name="scheme">One of aes256, aes128, rc4-128, or rc4-40.</param>
    /// <param name="userPassword">The user password.</param>
    /// <param name="ownerPassword">The owner password, or null to use the user password.</param>
    /// <returns>The encryption options.</returns>
    private static PdfEncryptionOptions CreateEncryption(string scheme, string userPassword, string? ownerPassword = null)
    {
        return scheme switch
        {
            "aes256" => PdfEncryptionOptions.Aes256(userPassword, ownerPassword),
            "aes128" => PdfEncryptionOptions.Aes128(userPassword, ownerPassword),
            "rc4-128" => PdfEncryptionOptions.LegacyRc4Key128(userPassword, ownerPassword),
            "rc4-40" => PdfEncryptionOptions.LegacyRc4Key40(userPassword, ownerPassword),
            _ => throw new ArgumentOutOfRangeException(nameof(scheme), scheme, "Unknown encryption scheme")
        };
    }

    /// <summary>
    ///     Creates PDF assertions that pass only when the document was opened and read: a title rule, a
    ///     page-count rule, and a body text rule.
    /// </summary>
    /// <param name="password">The password setting, or null for none.</param>
    /// <returns>The PDF assertion configuration.</returns>
    private static FileAssertPdfData ProtectedPdfAssertions(string? password)
    {
        return new FileAssertPdfData
        {
            Password = password,
            Metadata = [new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "Protected Title" }],
            Pages = new FileAssertPdfPagesData { Min = 1, Max = 1 },
            Text = [new FileAssertRuleData { Contains = "Protected body text" }]
        };
    }

    /// <summary>
    ///     Verifies that Run opens a user-password PDF with a literal password and asserts its content.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_LiteralPassword_NoError()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("user-pw-1"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("user-pw-1"));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that Run opens a user-password PDF for each supported encryption scheme.
    /// </summary>
    /// <param name="scheme">The encryption scheme name.</param>
    [Theory]
    [InlineData("aes256")]
    [InlineData("aes128")]
    [InlineData("rc4-128")]
    [InlineData("rc4-40")]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_AllEncryptionSchemes_NoError(string scheme)
    {
        // Arrange
        var bytes = BuildProtectedPdf(CreateEncryption(scheme, "user-pw-2", "owner-pw-2"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("user-pw-2"));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that Run opens a user-password PDF when given the owner password.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_OwnerPasswordAsPassword_NoError()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("user-pw-3", ownerPassword: "owner-pw-3"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("owner-pw-3"));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that a configured password does not matter for a PDF that is not encrypted.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UnencryptedPdf_WithPassword_NoError()
    {
        // Arrange
        var bytes = BuildProtectedPdf(null);

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("unneeded-pw-4"));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that the owner password opens a PDF that has only an owner password (an empty user password).
    ///     A password that matches neither is reported as incorrect, as for any other encrypted PDF.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_OwnerPasswordOnlyPdf_WithOwnerPassword_NoError()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256(string.Empty, ownerPassword: "owner-pw-5"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("owner-pw-5"));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that an empty password is treated as no password, so a user-password PDF still reports
    ///     that it requires one.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_EmptyPassword_TreatedAsNoPassword()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("user-pw-6"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions(string.Empty));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("encrypted and requires a password", log);
    }

    /// <summary>
    ///     Verifies that Run takes the password from an environment variable.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_PasswordFromEnvironment_NoError()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("env-pw-7"));
        var environment = new Dictionary<string, string> { ["TEST_PDF_PASSWORD"] = "env-pw-7" };

        // Act
        var (exitCode, log) = RunOnPdf(
            bytes,
            ProtectedPdfAssertions("${TEST_PDF_PASSWORD}"),
            name => environment.GetValueOrDefault(name));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that text around a reference is kept when the password is built.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_ReferenceWithSurroundingText_NoError()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("pre-middle-post"));
        var environment = new Dictionary<string, string> { ["TEST_PDF_PART"] = "middle" };

        // Act
        var (exitCode, log) = RunOnPdf(
            bytes,
            ProtectedPdfAssertions("pre-${TEST_PDF_PART}-post"),
            name => environment.GetValueOrDefault(name));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that an escaped dollar brace is used as literal text and not as a reference.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_EscapedDollarBrace_UsedAsLiteral_NoError()
    {
        // Arrange - the document password is the literal text "pw-${LITERAL}"
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("pw-${LITERAL}"));

        // Act - the lookup throws if the escaped text is ever treated as a reference
        var (exitCode, log) = RunOnPdf(
            bytes,
            ProtectedPdfAssertions("pw-$${LITERAL}"),
            name => throw new InvalidOperationException("Unexpected lookup"));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that a variable defined as empty gives an empty password, which is treated as none.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_EmptyVariable_TreatedAsNoPassword()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("user-pw-9"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("${TEST_PDF_EMPTY}"), _ => string.Empty);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("encrypted and requires a password", log);
    }

    /// <summary>
    ///     Verifies that an undefined variable fails the file and names the variable.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_UndefinedVariable_WritesErrorNamingVariable()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("user-pw-10"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("${TEST_PDF_MISSING}"), _ => null);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("environment variable 'TEST_PDF_MISSING' is not defined", log);
    }

    /// <summary>
    ///     Verifies that Create rejects a malformed environment variable reference in the password.
    /// </summary>
    /// <param name="password">The malformed password text.</param>
    [Theory]
    [InlineData("${UNTERMINATED")]
    [InlineData("pw${")]
    [InlineData("${}")]
    [InlineData("${1STARTS_WITH_DIGIT}")]
    [InlineData("${HAS SPACE}")]
    [InlineData("${HAS-DASH}")]
    public void FileAssertPdfAssert_Create_MalformedPasswordReference_ThrowsInvalidOperationException(string password)
    {
        // Arrange
        var data = new FileAssertPdfData { Password = password };

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));
        Assert.Contains("malformed environment variable reference", ex.Message);
    }

    /// <summary>
    ///     Verifies that Create rejects a block that declares no check at all.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_NoChecks_ThrowsInvalidOperationException()
    {
        // Arrange - an empty block opens the file but would check nothing
        var data = new FileAssertPdfData();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));

        // Assert
        Assert.Equal(
            "PDF assertion must specify at least one check, such as 'pages', 'metadata', 'text', or 'well-formed'",
            ex.Message);
    }

    /// <summary>
    ///     Verifies that Create rejects a block with only a password, which opens the file but checks nothing,
    ///     and that the message does not contain the password.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_PasswordOnly_ThrowsInvalidOperationException()
    {
        // Arrange - a password is not a check
        var data = new FileAssertPdfData { Password = "secret-only-pw" };

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));

        // Assert
        Assert.Contains("must specify at least one check", ex.Message);
        Assert.DoesNotContain("secret-only-pw", ex.Message);
    }

    /// <summary>
    ///     Verifies that Create accepts a block whose only check is of each kind.
    /// </summary>
    /// <param name="check">The name of the check that the block declares.</param>
    [Theory]
    [InlineData("metadata")]
    [InlineData("pages")]
    [InlineData("text")]
    [InlineData("version")]
    [InlineData("tagged")]
    [InlineData("encrypted")]
    [InlineData("conformance")]
    [InlineData("pdfa-clean")]
    [InlineData("pdfua-clean")]
    [InlineData("signatures")]
    [InlineData("attachments")]
    [InlineData("bookmarks")]
    [InlineData("form-fields")]
    [InlineData("well-formed")]
    [InlineData("text-complete")]
    [InlineData("hidden-text")]
    public void FileAssertPdfAssert_Create_SingleCheck_CreatesPdfAssert(string check)
    {
        // Arrange - a block with exactly one check
        var data = new FileAssertPdfData();
        switch (check)
        {
            case "metadata":
                data.Metadata = [new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "x" }];
                break;
            case "pages":
                data.Pages = new FileAssertPdfPagesData { Min = 1 };
                break;
            case "text":
                data.Text = [new FileAssertRuleData { Contains = "x" }];
                break;
            case "version":
                data.Version = new FileAssertPdfVersionData { Min = "1.4" };
                break;
            case "tagged":
                data.Tagged = true;
                break;
            case "encrypted":
                data.Encrypted = false;
                break;
            case "conformance":
                data.Conformance = new FileAssertPdfConformanceData { Pdfua = 1 };
                break;
            case "pdfa-clean":
                data.PdfaClean = true;
                break;
            case "pdfua-clean":
                data.PdfuaClean = true;
                break;
            case "signatures":
                data.Signatures = new FileAssertPdfSignaturesData { Valid = true };
                break;
            case "attachments":
                data.Attachments = new FileAssertPdfCountData { Min = 0 };
                break;
            case "bookmarks":
                data.Bookmarks = new FileAssertPdfCountData { Min = 0 };
                break;
            case "form-fields":
                data.FormFields = new FileAssertPdfCountData { Min = 0 };
                break;
            case "well-formed":
                data.WellFormed = true;
                break;
            case "text-complete":
                data.TextComplete = true;
                break;
            default:
                data.HiddenText = false;
                break;
        }

        // Act
        var pdfAssert = FileAssertPdfAssert.Create(data);

        // Assert
        Assert.NotNull(pdfAssert);
    }

    /// <summary>
    ///     Verifies that Create rejects a metadata or text list that is written but empty.
    /// </summary>
    /// <param name="section">The name of the empty list.</param>
    [Theory]
    [InlineData("metadata")]
    [InlineData("text")]
    public void FileAssertPdfAssert_Create_EmptyList_ThrowsInvalidOperationException(string section)
    {
        // Arrange - an empty list beside a real check, so only the empty list can be the cause
        var data = new FileAssertPdfData { WellFormed = true };
        if (section == "metadata")
        {
            data.Metadata = [];
        }
        else
        {
            data.Text = [];
        }

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));

        // Assert
        Assert.Equal($"PDF '{section}' must specify at least one rule", ex.Message);
    }

    /// <summary>
    ///     Verifies that Create rejects a <c>pages</c> block with neither a minimum nor a maximum.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_PagesWithoutBound_ThrowsInvalidOperationException()
    {
        // Arrange - a pages block with no bound would check nothing
        var data = new FileAssertPdfData { Pages = new FileAssertPdfPagesData() };

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));

        // Assert
        Assert.Equal("PDF 'pages' must specify at least one of 'min' or 'max'", ex.Message);
    }

    /// <summary>
    ///     Verifies that Create rejects a metadata rule whose <c>contains</c> or <c>matches</c> is empty.
    /// </summary>
    /// <param name="key">The key that is given as an empty string.</param>
    [Theory]
    [InlineData("contains")]
    [InlineData("matches")]
    public void FileAssertPdfAssert_Create_MetadataEmptyValue_ThrowsInvalidOperationException(string key)
    {
        // Arrange - an empty string is always contained and always matched
        var rule = new FileAssertPdfMetadataRuleData
        {
            Field = "Title",
            Contains = key == "contains" ? string.Empty : null,
            Matches = key == "matches" ? string.Empty : null
        };
        var data = new FileAssertPdfData { Metadata = [rule] };

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));

        // Assert
        Assert.Equal(
            "PDF metadata rule for field 'Title' must not have an empty 'contains' or 'matches'",
            ex.Message);
    }

    /// <summary>
    ///     Verifies that Create accepts a well-formed password reference, together with a check, without
    ///     reading the environment.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_ValidPasswordReference_CreatesPdfAssert()
    {
        // Arrange
        var data = new FileAssertPdfData
        {
            Password = "pw-${TEST_PDF_NOT_YET_READ}",
            Pages = new FileAssertPdfPagesData { Min = 1 }
        };

        // Act - the lookup throws if Create reads the environment
        var pdfAssert = FileAssertPdfAssert.Create(
            data,
            name => throw new InvalidOperationException("Unexpected lookup"));

        // Assert
        Assert.NotNull(pdfAssert);
    }

    /// <summary>
    ///     Verifies that a missing password is reported with a hint naming the password option.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_NoPassword_WritesErrorWithHint()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("user-pw-11"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("encrypted and requires a password", log);
        Assert.Contains("'password' option", log);
    }

    /// <summary>
    ///     Verifies that a wrong password is reported as incorrect and not as missing.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_WrongPassword_WritesIncorrectPasswordError()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("user-pw-12"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("not-the-password-12"));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("encrypted and the password is incorrect", log);
        Assert.DoesNotContain("requires a password", log);
    }

    /// <summary>
    ///     Verifies that a wrong password for a document with only an owner password (an empty user password)
    ///     is reported as incorrect, and the log holds neither password.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_OwnerOnlyPdf_WrongPassword_IsReportedIncorrect()
    {
        // Arrange - a document that opens without a password, given a password that matches neither password
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256(string.Empty, "owner-pw-15"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("wrong-pw-15"));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("encrypted and the password is incorrect", log, StringComparison.Ordinal);
        Assert.DoesNotContain("requires a password", log, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong-pw-15", log, StringComparison.Ordinal);
        Assert.DoesNotContain("owner-pw-15", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that PdfKit opens a document with a user password for each supported scheme and raises
    ///     the incorrect-password failure, distinct from the missing-password failure, for a wrong password.
    /// </summary>
    /// <param name="scheme">The encryption scheme name.</param>
    [Theory]
    [InlineData("aes256")]
    [InlineData("aes128")]
    [InlineData("rc4-128")]
    [InlineData("rc4-40")]
    public void FileAssertPdfAssert_Run_UserPasswordPdf_PasswordFailuresAreDistinct_NoSecretInLog(string scheme)
    {
        // Arrange
        var bytes = BuildProtectedPdf(CreateEncryption(scheme, "user-pw-13"));

        // Act
        var (missingExit, missingLog) = RunOnPdf(bytes, new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } });
        var (wrongExit, wrongLog) = RunOnPdf(bytes, ProtectedPdfAssertions("wrong-pw-13"));

        // Assert
        Assert.Equal(1, missingExit);
        Assert.Contains("requires a password", missingLog);
        Assert.Equal(1, wrongExit);
        Assert.Contains("password is incorrect", wrongLog);
        Assert.DoesNotContain("user-pw-13", wrongLog);
        Assert.DoesNotContain("wrong-pw-13", wrongLog);
    }

    /// <summary>
    ///     Verifies that the log of a run with a wrong password contains neither the configured nor the
    ///     document's password.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_WrongPassword_LogDoesNotContainPassword()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("document-secret-14"));
        var environment = new Dictionary<string, string> { ["TEST_PDF_WRONG"] = "configured-secret-14" };

        // Act
        var (exitCode, log) = RunOnPdf(
            bytes,
            ProtectedPdfAssertions("${TEST_PDF_WRONG}"),
            name => environment.GetValueOrDefault(name));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.NotEqual(string.Empty, log);
        Assert.DoesNotContain("configured-secret-14", log);
        Assert.DoesNotContain("document-secret-14", log);
    }

    /// <summary>
    ///     Verifies that the log of a run with an undefined variable names the variable but contains none of
    ///     the surrounding password text.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_UndefinedVariable_LogDoesNotContainPasswordText()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("document-secret-15"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("prefix-secret-15-${TEST_PDF_GONE}-suffix"), _ => null);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("TEST_PDF_GONE", log);
        Assert.DoesNotContain("prefix-secret-15", log);
        Assert.DoesNotContain("-suffix", log);
        Assert.DoesNotContain("document-secret-15", log);
    }

    /// <summary>
    ///     Verifies that the message for a malformed reference does not contain the password text.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_MalformedPasswordReference_MessageOmitsPasswordText()
    {
        // Arrange
        var data = new FileAssertPdfData { Password = "hunter2-secret-${bad name}" };

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));

        // Assert
        Assert.DoesNotContain("hunter2", ex.Message);
        Assert.DoesNotContain("bad name", ex.Message);
        Assert.DoesNotContain("secret", ex.Message);
    }

    /// <summary>
    ///     Verifies that a successful run with a password writes nothing to the log.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_ValidPassword_LogIsEmpty()
    {
        // Arrange
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("valid-secret-16"));

        // Act
        var (exitCode, log) = RunOnPdf(bytes, ProtectedPdfAssertions("valid-secret-16"));

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that the Language metadata field is read from the document catalog.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataLanguage_Matches_NoError()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.Language = "en-US";
        document.AddPage(PdfPageSize.A4);
        var data = new FileAssertPdfData
        {
            Metadata = [new FileAssertPdfMetadataRuleData { Field = "Language", Matches = "^en" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that an unset Language fails every rule on that field.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataLanguage_NotSet_WritesError()
    {
        // Arrange
        var data = new FileAssertPdfData
        {
            Metadata = [new FileAssertPdfMetadataRuleData { Field = "Language", Contains = "en" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(BuildPdf([null]), data);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF metadata 'Language' does not contain 'en'", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a metadata regular expression that times out fails that rule only, and the rules
    ///     after it still run.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_MetadataMatchesRule_RegexTimesOut_WritesErrorAndContinues()
    {
        // Arrange - a pattern that backtracks catastrophically on the title, then a second rule that fails
        var title = new string('a', 40) + "b";
        var data = new FileAssertPdfData
        {
            Metadata =
            [
                new FileAssertPdfMetadataRuleData { Field = "Title", Matches = "^(a+)+$" },
                new FileAssertPdfMetadataRuleData { Field = "Title", Contains = "missing" }
            ]
        };
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), BuildPdf([null], title));
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(data, null, TimeSpan.FromMilliseconds(50));
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.Run(context, container, "input.pdf");
            exitCode = context.ExitCode;
        }

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF metadata 'Title' could not be evaluated: the regular expression '^(a+)+$' timed out", log, StringComparison.Ordinal);
        Assert.Contains("PDF metadata 'Title' does not contain 'missing'", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the regular expression timeout given to the PDF unit also applies to the body text
    ///     rules: a text rule that times out fails that rule, the next text rule still runs, and nothing is thrown.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TextMatchesRule_RegexTimesOut_WritesErrorAndContinues()
    {
        // Arrange - a pattern that backtracks catastrophically on the page text, then a second rule that fails
        var pageText = new string('a', 40) + "b";
        var data = new FileAssertPdfData
        {
            Text =
            [
                new FileAssertRuleData { Matches = "^(a+)+$" },
                new FileAssertRuleData { Contains = "missing" }
            ]
        };
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), BuildPdf([pageText]));
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(data, null, TimeSpan.FromMilliseconds(50));
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.Run(context, container, "input.pdf");
            exitCode = context.ExitCode;
        }

        // Assert - the timeout is a failure of its rule, and the second rule was still evaluated
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("rule '^(a+)+$' could not be evaluated", log, StringComparison.Ordinal);
        Assert.Contains("does not contain expected text 'missing'", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an error while the assertions read an opened document fails that file only: the
    ///     error is reported without throwing, and the next file is checked normally.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_RunDocumentAssertions_DisposedDocument_WritesErrorAndRunContinues()
    {
        // Arrange - a document that fails as soon as it is read, then a good file
        var data = new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } };
        var pdfAssert = FileAssertPdfAssert.Create(data);
        using var brokenStream = new MemoryStream(BuildPdf([null]));
        using var broken = PdfDocument.Open(brokenStream);
        broken.Dispose();
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("good.pdf"), BuildPdf([null]));
        var logPath = tempDir.GetFilePath("errors.log");
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.RunDocumentAssertions(context, "broken.pdf", broken);
            var exitAfterBroken = context.ExitCode;
            pdfAssert.Run(context, container, "good.pdf");
            exitCode = context.ExitCode;
            Assert.Equal(1, exitAfterBroken);
        }

        // Assert - exactly one failure, for the broken file, naming the exception
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("File 'broken.pdf' PDF could not be fully checked: ObjectDisposedException:", log, StringComparison.Ordinal);
        Assert.DoesNotContain("good.pdf", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the isolation message never carries the configured password.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_RunDocumentAssertions_FailureOnProtectedDocument_LogOmitsPassword()
    {
        // Arrange
        const string password = "never-log-this-7f3a";
        var data = ProtectedPdfAssertions(password);
        var pdfAssert = FileAssertPdfAssert.Create(data);
        using var protectedStream = new MemoryStream(BuildProtectedPdf(PdfEncryptionOptions.Aes256(password)));
        using var protectedDocument = PdfDocument.Open(protectedStream, password);
        protectedDocument.Dispose();
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.RunDocumentAssertions(context, "input.pdf", protectedDocument);
            exitCode = context.ExitCode;
        }

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains("could not be fully checked", log, StringComparison.Ordinal);
        Assert.DoesNotContain(password, log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the failure description names the exception type and message.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_DescribeFailure_PdfException_IncludesTypeAndMessage()
    {
        // Act
        var text = FileAssertPdfAssert.DescribeFailure(new PdfFormatException("broken xref"));

        // Assert
        Assert.Equal("PdfFormatException: broken xref", text);
    }

    /// <summary>
    ///     Verifies that the failure description escapes the control characters of the exception message, so a
    ///     message that quotes the document cannot start a forged log line, and bounds its length.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_DescribeFailure_ControlCharacters_AreEscaped()
    {
        // Act
        var forged = FileAssertPdfAssert.DescribeFailure(
            new InvalidOperationException("font 'A\r\nFile 'x' forged' is missing"));
        var longText = FileAssertPdfAssert.DescribeFailure(
            new InvalidOperationException(new string('q', MessageText.MaxTextLength * 5)));

        // Assert
        Assert.Equal("InvalidOperationException: font 'A\\r\\nFile 'x' forged' is missing", forged);
        Assert.Equal($"InvalidOperationException: {new string('q', MessageText.MaxTextLength)}...", longText);
    }

    /// <summary>
    ///     Verifies that an invalid document check is a configuration error raised by Create.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Create_InvalidDocumentCheck_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new FileAssertPdfData
        {
            Version = new FileAssertPdfVersionData { Min = "not-a-version" }
        };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertPdfAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that the document checks and the text rules share one layout of a tagged document with
    ///     invisible text: every check reads the same analysis and passes.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_DocumentChecksWithTextRules_SharedLayout_NoError()
    {
        // Arrange - a tagged document that also has invisible text
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var structure = document.StructureBuilder;
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var paragraph = structure.BeginElement(PdfStandardStructureType.P, root);
        using (content.Tag(paragraph))
        {
            ShowTextAt(content, "Tagged visible text", 50, 700);
            content.BeginText()
                .SetFont(PdfStandardFont.Helvetica, 12)
                .SetTextRenderingMode(PdfTextRenderingMode.Invisible)
                .MoveText(50, 600)
                .ShowText("Hidden")
                .EndText();
        }

        paragraph.End();
        root.End();
        content.Finish();
        var data = new FileAssertPdfData
        {
            Tagged = true,
            HiddenText = true,
            TextComplete = true,
            WellFormed = true,
            Text = [new FileAssertRuleData { Contains = "Tagged visible text" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that document checks that need no text analysis do no text work: a document whose page
    ///     is too large to analyze fully gives no truncation warning.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_OnlyDocumentChecks_NoTextWork_NoWarning()
    {
        // Arrange
        using var document = PdfDocument.Create();
        AddOversizedPage(document, "marker");
        var data = new FileAssertPdfData
        {
            Attachments = new FileAssertPdfCountData { Max = 0 },
            Encrypted = false
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that the text-complete check fails a document with a page too large to analyze, through Run.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_TextCompleteOnOversizedPage_WritesError()
    {
        // Arrange
        using var document = PdfDocument.Create();
        AddOversizedPage(document, "marker");

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), new FileAssertPdfData { TextComplete = true });

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("text is not complete", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Adds a page of 260 000 letters in tiny type (above the 250 000 letter analysis limit), with a
    ///     marker text drawn first.
    /// </summary>
    /// <param name="document">The document to add the page to.</param>
    /// <param name="marker">The marker text, drawn before the bulk of the letters.</param>
    private static void AddOversizedPage(PdfDocument document, string marker)
    {
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, marker, 40, 820);
        var line = new string('x', 100);
        for (var i = 0; i < 2600; i++)
        {
            ShowTextAt(content, line, 10, 800 - (i * 0.3), 1);
        }

        content.Finish();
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

    // ----- signature checks -----

    /// <summary>
    ///     A container that counts how often an entry is opened.
    /// </summary>
    /// <param name="inner">The container that holds the entries.</param>
    private sealed class CountingContainer(IFileContainer inner) : IFileContainer
    {
        /// <summary>Gets the number of times an entry was opened.</summary>
        public int OpenCount { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<string> GetEntries() => inner.GetEntries();

        /// <inheritdoc />
        public Stream OpenEntry(string entryPath)
        {
            OpenCount++;
            return inner.OpenEntry(entryPath);
        }

        /// <inheritdoc />
        public long GetEntrySize(string entryPath) => inner.GetEntrySize(entryPath);

        /// <inheritdoc />
        public string GetDisplayPath(string entryPath) => inner.GetDisplayPath(entryPath);
    }

    /// <summary>
    ///     Runs the PDF assertions on a file and counts how often its entry was opened.
    /// </summary>
    /// <param name="pdfBytes">The bytes of the file.</param>
    /// <param name="data">The PDF assertion configuration.</param>
    /// <param name="chainPolicyFactory">The chain policy factory, or null for the offline system policy.</param>
    /// <returns>The exit code, the error log, and the number of times the entry was opened.</returns>
    private static (int ExitCode, string Log, int OpenCount) RunCounting(
        byte[] pdfBytes,
        FileAssertPdfData data,
        Func<X509ChainPolicy>? chainPolicyFactory = null)
    {
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), pdfBytes);
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(data, null, null, chainPolicyFactory);
        using var directory = new DirectoryFileContainer(tempDir.DirectoryPath);
        var container = new CountingContainer(directory);

        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.Run(context, container, "input.pdf");
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty, container.OpenCount);
    }

    /// <summary>
    ///     Creates a PDF configuration that checks the signatures.
    /// </summary>
    /// <param name="signatures">The signature checks.</param>
    /// <returns>The PDF assertion configuration.</returns>
    private static FileAssertPdfData SignatureData(FileAssertPdfSignaturesData signatures)
    {
        return new FileAssertPdfData { Signatures = signatures };
    }

    /// <summary>
    ///     Verifies that Run applies the signature checks to a signed PDF whose signer is trusted by the
    ///     injected policy, reading the entry a second time.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_SignatureChecks_ValidSignedPdf_NoError()
    {
        // Arrange
        using var certificate = FileAssertPdfSignatureChecksTests.CreateCertificate("Signer");
        var bytes = FileAssertPdfSignatureChecksTests.Sign(FileAssertPdfSignatureChecksTests.BuildPdf(), certificate);
        var data = SignatureData(new FileAssertPdfSignaturesData
        {
            Count = new FileAssertPdfCountData { Min = 1 },
            Valid = true,
            Trusted = true,
            CoversWholeFile = true
        });

        // Act
        var (exitCode, log, openCount) = RunCounting(
            bytes,
            data,
            () => FileAssertPdfSignatureChecksTests.CreateCustomRootPolicy(certificate));

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(2, openCount);
    }

    /// <summary>
    ///     Verifies that Run reports a tampered signed PDF.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_SignatureChecks_TamperedPdf_WritesError()
    {
        // Arrange
        var bytes = FileAssertPdfSignatureChecksTests.Tamper(FileAssertPdfSignatureChecksTests.BuildSignedPdf());

        // Act
        var (exitCode, log, _) = RunCounting(
            bytes,
            SignatureData(new FileAssertPdfSignaturesData { Valid = true }));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF signatures are not valid", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run reports a self-signed signature as not trusted under the default policy.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_SignatureChecks_UntrustedSignedPdf_WritesError()
    {
        // Act
        var (exitCode, log, _) = RunCounting(
            FileAssertPdfSignatureChecksTests.BuildSignedPdf(),
            SignatureData(new FileAssertPdfSignaturesData { Valid = true, Trusted = true }));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF signatures are not trusted", log, StringComparison.Ordinal);
        Assert.DoesNotContain("are not valid", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a configuration without a <c>signatures</c> key opens the entry only once.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_NoSignaturesKey_EntryOpenedOnce()
    {
        // Act
        var (exitCode, log, openCount) = RunCounting(
            FileAssertPdfSignatureChecksTests.BuildSignedPdf(),
            new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } });

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(1, openCount);
    }

    /// <summary>
    ///     Verifies that the password also opens the second read of an encrypted PDF.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_SignatureChecks_EntryOpenedTwice_PasswordPdf_NoError()
    {
        // Arrange - an unsigned encrypted document
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("sig-pw-1"));
        var data = new FileAssertPdfData
        {
            Password = "sig-pw-1",
            Signatures = new FileAssertPdfSignaturesData { Count = new FileAssertPdfCountData { Max = 0 } }
        };

        // Act
        var (exitCode, log, openCount) = RunCounting(bytes, data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(2, openCount);
    }

    /// <summary>
    ///     Verifies that a failure to read the entry again is reported for that file and does not affect the
    ///     other checks.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_RunSignatureChecks_OpenThrows_WritesCouldNotBeChecked_OtherChecksUnaffected()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(SignatureData(new FileAssertPdfSignaturesData { Valid = true }));
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);

        // Act
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.RunDocumentAssertions(context, "input.pdf", document);
            pdfAssert.RunSignatureChecks(context, "input.pdf", () => throw new IOException("disk gone"), null);
            exitCode = context.ExitCode;
        }

        // Assert - the document checks (none configured) passed and only the signature read failed
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "File 'input.pdf' PDF signatures could not be checked: IOException: disk gone",
            log,
            StringComparison.Ordinal);
        Assert.DoesNotContain("could not be fully checked", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a password failure of the signature verification is described by its code and the
    ///     password is never written.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_RunSignatureChecks_Failure_NoPasswordInLog()
    {
        // Arrange - the verification is given a wrong password for an encrypted document
        const string wrongPassword = "wrong-sig-pw-77";
        var bytes = BuildProtectedPdf(PdfEncryptionOptions.Aes256("right-sig-pw"));
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(SignatureData(new FileAssertPdfSignaturesData { Valid = true }));

        // Act
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.RunSignatureChecks(context, "input.pdf", () => new MemoryStream(bytes), wrongPassword);
        }

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.Contains("PDF signatures could not be checked: PdfPasswordException (", log, StringComparison.Ordinal);
        Assert.DoesNotContain(wrongPassword, log, StringComparison.Ordinal);
        Assert.DoesNotContain("right-sig-pw", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a file that is not a PDF gets the parse error only; the signatures are not attempted.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_SignatureChecks_NonPdf_WritesParseErrorOnly()
    {
        // Act
        var (exitCode, log, openCount) = RunCounting(
            "not a pdf"u8.ToArray(),
            SignatureData(new FileAssertPdfSignaturesData { Valid = true }));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("could not be parsed as a PDF document", log, StringComparison.Ordinal);
        Assert.DoesNotContain("signatures could not be checked", log, StringComparison.Ordinal);
        Assert.Equal(1, openCount);
    }

    // ----- fixed size limit -----

    /// <summary>
    ///     Runs the PDF assertions on one entry of a container under the given limits.
    /// </summary>
    /// <param name="container">The container that holds the entry.</param>
    /// <param name="entryPath">The entry to check.</param>
    /// <param name="data">The PDF assertion configuration.</param>
    /// <param name="limits">The limits to apply.</param>
    /// <returns>The exit code and the error log.</returns>
    private static (int ExitCode, string Log) RunWithLimits(
        IFileContainer container,
        string entryPath,
        FileAssertPdfData data,
        InputLimits limits)
    {
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(data, limits: limits);

        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.Run(context, container, entryPath);
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty);
    }

    /// <summary>
    ///     Creates a container over an in-memory zip archive with one entry.
    /// </summary>
    /// <param name="entryName">The name of the entry.</param>
    /// <param name="content">The bytes of the entry.</param>
    /// <returns>The container; the caller disposes it.</returns>
    private static ZipFileContainer CreateZipContainer(string entryName, byte[] content)
    {
        return new ZipFileContainer(new MemoryStream(CreateZipBytes(entryName, content)), "package.zip", InputLimits.Small);
    }

    /// <summary>
    ///     Verifies that a PDF file on disk over the fixed size limit fails that file with a message that names the
    ///     limit, reads the file only once (the signature checks are not attempted), and sets the exit code.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_FileOverSizeLimit_WritesLimitErrorOnce()
    {
        // Arrange - a tiny synthetic file one byte over the small limit, with every kind of check configured
        var limit = InputLimits.Small.MaxPdfBytes;
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), new byte[limit + 1]);
        using var directory = new DirectoryFileContainer(tempDir.DirectoryPath);
        var container = new CountingContainer(directory);
        var data = new FileAssertPdfData
        {
            Pages = new FileAssertPdfPagesData { Min = 1 },
            Signatures = new FileAssertPdfSignaturesData { Valid = true }
        };

        // Act
        var (exitCode, log) = RunWithLimits(container, "input.pdf", data, InputLimits.Small);

        // Assert - one failure naming the limit and its value, one read, nothing else reported
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "input.pdf' could not be read: The PDF file exceeds the fixed limit of 8,192 bytes",
            log,
            StringComparison.Ordinal);
        Assert.DoesNotContain("could not be parsed", log, StringComparison.Ordinal);
        Assert.DoesNotContain("signatures", log, StringComparison.Ordinal);
        Assert.Equal(1, container.OpenCount);
    }

    /// <summary>
    ///     Verifies that a PDF entry of a zip archive over the fixed size limit fails that entry with a message that
    ///     names the limit.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_ZipEntryOverSizeLimit_WritesLimitError()
    {
        // Arrange - an entry of zero bytes that is one byte over the limit and compresses to almost nothing
        using var container = CreateZipContainer("inner.pdf", new byte[InputLimits.Small.MaxPdfBytes + 1]);
        var data = new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } };

        // Act
        var (exitCode, log) = RunWithLimits(container, "inner.pdf", data, InputLimits.Small);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("inner.pdf' could not be read: The PDF file exceeds the fixed limit of 8,192 bytes", log, StringComparison.Ordinal);
        Assert.DoesNotContain("could not be parsed", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a PDF of exactly the limit is accepted (a file on disk and an entry of a zip archive) and that
    ///     one byte less of limit rejects the same file.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_FileAtSizeLimit_IsAcceptedAndOneByteLessIsRejected()
    {
        // Arrange - a real PDF, and limits that equal its size and are one byte below it
        var bytes = BuildPdf(["Body text"]);
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), bytes);
        using var directory = new DirectoryFileContainer(tempDir.DirectoryPath);
        var data = new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } };
        var atLimit = InputLimits.Default with { MaxPdfBytes = bytes.Length };
        var belowLimit = InputLimits.Default with { MaxPdfBytes = bytes.Length - 1 };

        // Act
        var onDisk = RunWithLimits(directory, "input.pdf", data, atLimit);
        using var zipContainer = new ZipFileContainer(
            new MemoryStream(CreateZipBytes("inner.pdf", bytes)), "package.zip", InputLimits.Default);
        var inZip = RunWithLimits(zipContainer, "inner.pdf", data, atLimit);
        var rejected = RunWithLimits(directory, "input.pdf", data, belowLimit);

        // Assert
        Assert.Equal(0, onDisk.ExitCode);
        Assert.Equal(0, inZip.ExitCode);
        Assert.Equal(1, rejected.ExitCode);
        Assert.Contains("The PDF file exceeds the fixed limit of", rejected.Log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the signature checks, which read the entry again, are bounded by the same limit: a file that
    ///     passes the first read but is over the limit on the second read, and a stream that never ends, fail with a
    ///     message that names the limit.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_RunSignatureChecks_OverSizeLimit_WritesLimitError()
    {
        // Arrange
        var pdfAssert = FileAssertPdfAssert.Create(
            SignatureData(new FileAssertPdfSignaturesData { Valid = true }),
            limits: InputLimits.Small);
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");

        // Act - one stream one byte over the limit, one that is endless (its length is never known)
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            pdfAssert.RunSignatureChecks(
                context, "over.pdf", () => new MemoryStream(new byte[InputLimits.Small.MaxPdfBytes + 1]), null);
            pdfAssert.RunSignatureChecks(context, "endless.pdf", () => new EndlessStream(), null);
            exitCode = context.ExitCode;
        }

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "File 'over.pdf' PDF signatures could not be checked: The PDF file exceeds the fixed limit of 8,192 bytes",
            log,
            StringComparison.Ordinal);
        Assert.Contains(
            "File 'endless.pdf' PDF signatures could not be checked: The PDF file exceeds the fixed limit of 8,192 bytes",
            log,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a PDF at the limit is accepted by the signature checks as well.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_Run_SignatureChecks_FileAtSizeLimit_NoError()
    {
        // Arrange
        var bytes = BuildPdf(["Body text"]);
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), bytes);
        using var directory = new DirectoryFileContainer(tempDir.DirectoryPath);
        var data = SignatureData(new FileAssertPdfSignaturesData { Count = new FileAssertPdfCountData { Max = 0 } });

        // Act
        var (exitCode, log) = RunWithLimits(
            directory, "input.pdf", data, InputLimits.Default with { MaxPdfBytes = bytes.Length });

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Creates the bytes of a zip archive with one entry.
    /// </summary>
    /// <param name="entryName">The name of the entry.</param>
    /// <param name="content">The bytes of the entry.</param>
    /// <returns>The bytes of the archive.</returns>
    private static byte[] CreateZipBytes(string entryName, byte[] content)
    {
        using var archive = new MemoryStream();
        using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = zip.CreateEntry(entryName).Open();
            entry.Write(content);
        }

        return archive.ToArray();
    }

    /// <summary>
    ///     A readable stream that never ends and reports no length, so only counting the bytes read can bound it.
    /// </summary>
    private sealed class EndlessStream : Stream
    {
        /// <inheritdoc />
        public override bool CanRead => true;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void Flush()
        {
            // Read-only
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count) => count;

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    // ----- pinned text extraction options -----

    /// <summary>Marks a pinned property whose value is a nested option record that has its own table entry.</summary>
    private static readonly object NestedOptions = new();

    /// <summary>
    ///     Builds the table of the option values that the text extraction states, one entry per option record, with
    ///     an explicit expected value for every property (the nested records are marked, and have their own entry).
    ///     The dehyphenation compound prefixes are the single property that is not pinned.
    /// </summary>
    /// <returns>The option record, and the expected value of each of its properties.</returns>
    private static List<(object Options, (string Name, object? Value)[] Pins)> ExpectedOptionPins()
    {
        var layout = FileAssertPdfAssert.LayoutOptions;
        Assert.NotNull(layout.Text);
        Assert.NotNull(layout.Reading);
        Assert.NotNull(layout.Reading.Structure);
        var text = layout.Text;
        var reading = layout.Reading;
        var structure = layout.Reading.Structure;
        return
        [
            (layout,
            [
                ("Mode", PdfLayoutMode.Automatic),
                ("PageIndexes", null),
                ("Text", NestedOptions),
                ("Reading", NestedOptions),
                ("IncludeImages", false),
                ("HonorArtifacts", true),
                ("MaxLettersPerPage", 250_000),
                ("Words", NestedOptions),
                ("Lines", NestedOptions),
                ("Blocks", NestedOptions),
                ("Figures", NestedOptions),
                ("ReadingOrder", NestedOptions),
                ("HeadersFooters", NestedOptions),
                ("StructuredRegions", true),
                ("InferHeadings", false),
                ("RegionDetection", PdfLayoutRegionDetection.Tagged),
                ("GeometricRegions", NestedOptions)
            ]),
            (text,
            [
                ("IncludeInvisibleText", true),
                ("UnmappedCharacter", char.ConvertFromUtf32(0xFFFD)),
                ("ApplyActualText", true),
                ("MaxTextLength", 16_000_000),
                ("MaxIssues", 1_000),
                ("HiddenText", PdfHiddenTextHandling.Include),
                ("MinimumVisibleFontSize", 1.0),
                ("MinimumContrast", 1.0),
                ("OptionalContent", null),
                ("AnnotationAppearances", PdfAnnotationAppearanceKinds.None),
                ("ExpandLigatures", false),
                ("UnicodeNormalization", PdfUnicodeNormalization.None)
            ]),
            (reading,
            [
                ("Structure", NestedOptions),
                ("Content", null),
                ("MaxTextLength", 16_000_000),
                ("MinimumCoverage", 0.9),
                ("IncludeArtifacts", false)
            ]),
            (structure,
            [
                ("MaxDepth", 256),
                ("MaxNodes", 1_048_576)
            ]),
            (layout.Words,
            [
                ("DirectionTolerance", 1.0),
                ("BaselineTolerance", 0.3),
                ("WordGapRatio", 0.2),
                ("AdaptiveMinGaps", 4),
                ("MinWordGapRatio", 0.1),
                ("MaxWordGapRatio", 0.6),
                ("RemoveDuplicates", true),
                ("DuplicateTolerance", 0.1)
            ]),
            (layout.Lines,
            [
                ("VerticalOverlap", 0.5),
                ("MaxWordGap", 1.0),
                ("DetectBaselineShift", true),
                ("ScriptMaxSizeRatio", 0.85),
                ("ScriptMinShiftRatio", 0.15)
            ]),
            (layout.Blocks,
            [
                ("MaxLineGap", 1.0),
                ("MinHorizontalOverlap", 0.3),
                ("FontSizeTolerance", 0.2),
                ("ParagraphSpacing", 0.5),
                ("SplitAtIndent", true),
                ("IndentRatio", 1.0),
                ("MinColumnGap", 1.0),
                ("MaxColumnBlocks", 400)
            ]),
            (layout.Figures,
            [
                ("MinSizeRatio", 2.0),
                ("MaxPageAreaRatio", 0.8),
                ("MaxTextCoverage", 0.5)
            ]),
            (layout.ReadingOrder,
            [
                ("Tolerance", 0.5),
                ("MaxGraphItems", 400)
            ]),
            (layout.HeadersFooters,
            [
                ("CandidatesPerEdge", 5),
                ("Threshold", 0.5),
                ("UseParity", true),
                ("MaxCompareLength", 64)
            ]),
            (layout.GeometricRegions,
            [
                ("DetectRuledTables", true),
                ("DetectWhitespaceTables", true),
                ("DetectLists", true),
                ("JoinTablesAcrossPages", true),
                ("RulingToleranceRatio", 0.2),
                ("MaxRulingThicknessRatio", 0.3),
                ("MinRulingLengthRatio", 1.0),
                ("MaxRulings", 5_000),
                ("MaxGridCells", 20_000),
                ("MinRuledRows", 2),
                ("MinRuledColumns", 2),
                ("MinRuledFraction", 0.5),
                ("WhitespaceMinRows", 3),
                ("WhitespaceMinColumns", 3),
                ("MaxCellWords", 6),
                ("MaxMeanCellWords", 3.0),
                ("MaxRowSpacingRatio", 2.5),
                ("MaxRowSpacingVariation", 1.75),
                ("AlignmentToleranceRatio", 0.5),
                ("MinAlignedFraction", 0.75),
                ("MinListItems", 2),
                ("MaxListLineSpacingRatio", 2.0),
                ("MaxListItemSpacingRatio", 3.0)
            ]),
            (FileAssertPdfAssert.ParagraphTextOptions,
            [
                ("LineBreaks", false),
                ("Dehyphenate", true),
                ("ExcludeHiddenText", false),
                ("ExpandLigatures", false),
                ("UnicodeNormalization", PdfUnicodeNormalization.None),
                ("UnmappedCharacter", char.ConvertFromUtf32(0xFFFD))
            ])
        ];
    }

    /// <summary>
    ///     Verifies that every option of the text extraction has the stated value: the values that equal the PdfKit
    ///     defaults, and the deliberate non-defaults (images, headings, minimum contrast, line breaks, dehyphenation).
    ///     The dehyphenation compound prefixes are the one option that follows PdfKit.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_LayoutOptions_PinEveryContentOption()
    {
        // Act & Assert - compare every property of every option record with its expected value
        foreach (var (options, pins) in ExpectedOptionPins())
        {
            var type = options.GetType();
            foreach (var (name, expected) in pins)
            {
                var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                Assert.True(property != null, $"{type.Name}.{name} does not exist");
                var actual = property.GetValue(options);
                if (ReferenceEquals(expected, NestedOptions))
                {
                    Assert.True(actual != null, $"{type.Name}.{name} must be stated");
                }
                else
                {
                    Assert.True(Equals(expected, actual), $"{type.Name}.{name} is {actual ?? "null"}, expected {expected ?? "null"}");
                }
            }
        }

        // The compound prefixes follow PdfKit, so they are PdfKit's list
        Assert.Equal(PdfBlockTextOptions.Default.CompoundPrefixes, FileAssertPdfAssert.ParagraphTextOptions.CompoundPrefixes);
    }

    /// <summary>
    ///     Verifies that every public property of every option record that affects the extracted text has an expected
    ///     value in the table of this test class, so a PdfKit update that adds (or removes) an option fails here and
    ///     forces a decision. The dehyphenation compound prefixes are the only allowed exception.
    /// </summary>
    [Fact]
    public void FileAssertPdfAssert_LayoutOptions_CoverEveryPublicProperty()
    {
        // Arrange
        Type[] optionTypes =
        [
            typeof(PdfLayoutOptions),
            typeof(PdfTextExtractionOptions),
            typeof(PdfLogicalReadingOptions),
            typeof(PdfStructureReadOptions),
            typeof(PdfWordOptions),
            typeof(PdfLineOptions),
            typeof(PdfBlockOptions),
            typeof(PdfReadingOrderOptions),
            typeof(PdfHeaderFooterOptions),
            typeof(PdfFigureOptions),
            typeof(PdfGeometricRegionOptions),
            typeof(PdfBlockTextOptions)
        ];
        var pinned = ExpectedOptionPins().ToDictionary(
            entry => entry.Options.GetType(),
            entry => entry.Pins.Select(pin => pin.Name).ToHashSet(StringComparer.Ordinal));

        // Act & Assert - the table has exactly the public properties of the record, except the allowed exception
        foreach (var type in optionTypes)
        {
            Assert.True(pinned.TryGetValue(type, out var pinnedNames), $"{type.Name} has no expected values");
            var properties = type
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(property => property.Name)
                .Where(name => !(type == typeof(PdfBlockTextOptions) && name == "CompoundPrefixes"))
                .ToHashSet(StringComparer.Ordinal);
            Assert.True(
                properties.SetEquals(pinnedNames),
                $"{type.Name}: not decided: [{string.Join(", ", properties.Except(pinnedNames))}], " +
                $"no longer in PdfKit: [{string.Join(", ", pinnedNames.Except(properties))}]");
        }
    }

    /// <summary>
    ///     Writes the PDF bytes to a temporary folder and runs the PDF assertions on the file.
    /// </summary>
    /// <param name="pdfBytes">The bytes of the PDF file.</param>
    /// <param name="data">The PDF assertion configuration.</param>
    /// <param name="environmentLookup">The environment variable lookup, or null for the process environment.</param>
    /// <returns>The exit code of the context and the text of the error log.</returns>
    private static (int ExitCode, string Log) RunOnPdf(
        byte[] pdfBytes,
        FileAssertPdfData data,
        Func<string, string?>? environmentLookup = null)
    {
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("input.pdf"), pdfBytes);
        var logPath = tempDir.GetFilePath("errors.log");
        var pdfAssert = FileAssertPdfAssert.Create(data, environmentLookup);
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
