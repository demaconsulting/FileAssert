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

namespace DemaConsulting.FileAssert.Tests.Ots;

/// <summary>
///     Verification of the PdfKit.Layout behaviors that FileAssert relies on.
/// </summary>
/// <remarks>
///     PdfKit.Layout is a runtime OTS item. FileAssert's own tests show it working through the PDF assertions; these
///     tests pin the behaviors that a PdfKit upgrade could change without any other test noticing: that text drawn
///     invisibly (the OCR layer of a scanned page) stays in the text the rules see, that a header, a margin text, and
///     a marked artifact are reported apart from the body (and so appear in the page text in the place FileAssert
///     assembles them, not where their position on the page would put them), and that a document reports the tagged
///     claim of its structure also when the structure is not used. They run through <see cref="FileAssertPdfAssert"/>,
///     so they exercise the layout options that FileAssert states, and use only documents that the tests build in
///     memory.
/// </remarks>
[Collection("Sequential")]
public sealed class PdfKitLayoutTests
{
    // ----- fixtures -----

    /// <summary>
    ///     Writes a line of text at an absolute position using Helvetica.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="text">The text to show.</param>
    /// <param name="x">The horizontal position in points.</param>
    /// <param name="y">The vertical position in points.</param>
    private static void ShowTextAt(PdfContentBuilder content, string text, double x, double y)
    {
        content.BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .MoveText(x, y)
            .ShowText(text)
            .EndText();
    }

    /// <summary>
    ///     Writes a line of text with the invisible render mode, as the text layer of a scanned page does.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="text">The text to show.</param>
    /// <param name="x">The horizontal position in points.</param>
    /// <param name="y">The vertical position in points.</param>
    private static void ShowInvisibleTextAt(PdfContentBuilder content, string text, double x, double y)
    {
        content.BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .SetTextRenderingMode(PdfTextRenderingMode.Invisible)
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

    // ----- hidden text -----

    /// <summary>
    ///     Verifies that text drawn with the invisible render mode, such as the OCR layer of a scanned page, stays in
    ///     the text that the rules are applied to, so a <c>contains</c> rule finds it, while the hidden text check
    ///     still counts it as hidden.
    /// </summary>
    [Fact]
    public void PdfKitLayout_HiddenText_InvisibleRenderModeText_IsFoundByContains()
    {
        // Arrange - one visible line and one line that is drawn invisibly lower on the page
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowTextAt(content, "Visible scan caption", 50, 700);
        ShowInvisibleTextAt(content, "Invisible OCR layer text", 50, 600);
        content.Finish();
        var data = new FileAssertPdfData
        {
            HiddenText = true,
            Text =
            [
                new FileAssertRuleData { Contains = "Visible scan caption" },
                new FileAssertRuleData { Contains = "Invisible OCR layer text" }
            ]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    // ----- page furniture -----

    /// <summary>
    ///     Verifies that a header and a margin text that repeat on every page are reported apart from the body, so the
    ///     page text starts with the header, continues with the body, and ends with the margin text, although the
    ///     header and the margin text are drawn after the body and the margin text lies to the left of it.
    /// </summary>
    [Fact]
    public void PdfKitLayout_PageFurniture_RepeatingHeaderAndMarginText_AreReportedApartFromBody()
    {
        // Arrange - three pages with different body text and the same header and margin text, drawn after the body
        string[] bodies = ["Findings of the audit", "Recommendations follow below", "Appendix with raw tables"];
        using var document = PdfDocument.Create();
        foreach (var body in bodies)
        {
            var content = document.AddPage(PdfPageSize.A4).BeginContent();
            ShowTextAt(content, body, 100, 600);
            ShowTextAt(content, "Annual Report 2026", 100, 800);
            ShowTextAt(content, "Confidential", 10, 400);
            content.Finish();
        }

        var data = new FileAssertPdfData
        {
            Text = bodies
                .Select(body => new FileAssertRuleData { Contains = $"Annual Report 2026\n{body}\nConfidential" })
                .ToList()
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    /// <summary>
    ///     Verifies that content marked as an artifact is kept and reported apart from the body: a stamp that is drawn
    ///     first and lies above the body is in the page text after the body.
    /// </summary>
    [Fact]
    public void PdfKitLayout_PageFurniture_ArtifactAboveBody_IsReportedAfterBody()
    {
        // Arrange - the artifact is drawn first and is the topmost text of the page
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        content.BeginMarkedContent(new PdfName("Artifact"));
        ShowTextAt(content, "Draft stamp", 50, 800);
        content.EndMarkedContent();
        ShowTextAt(content, "Body text here", 50, 700);
        content.Finish();
        var data = new FileAssertPdfData
        {
            Text = [new FileAssertRuleData { Contains = "Body text here\nDraft stamp" }]
        };

        // Act
        var (exitCode, log) = RunOnPdf(document.ToArray(), data);

        // Assert
        Assert.True(exitCode == 0, log);
        Assert.Equal(string.Empty, log);
    }

    // ----- tagged claim -----

    /// <summary>
    ///     Verifies that a document that claims to be tagged is reported as tagged also when its structure is not used
    ///     because it covers too little of the text: the page is read by geometry, and the tagged check, which reads
    ///     the claim from the layout analysis, still sees a tagged document.
    /// </summary>
    [Fact]
    public void PdfKitLayout_TaggedClaim_StructureNotUsed_DocumentStillReportsTagged()
    {
        // Arrange - half of the text of the page is outside the structure, so the page is laid out by geometry
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var structure = document.StructureBuilder;
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var paragraph = structure.BeginElement(PdfStandardStructureType.P, root);
        using (content.Tag(paragraph))
        {
            ShowTextAt(content, "Tagged half text", 50, 300);
        }

        paragraph.End();
        root.End();
        ShowTextAt(content, "Loose half text", 50, 700);
        content.Finish();
        var bytes = document.ToArray();
        var tagged = new FileAssertPdfData
        {
            Tagged = true,
            TextComplete = true,
            Text = [new FileAssertRuleData { Contains = "Loose half text\nTagged half text" }]
        };
        var notTagged = new FileAssertPdfData
        {
            Tagged = false,
            TextComplete = true
        };

        // Act
        var claimed = RunOnPdf(bytes, tagged);
        var denied = RunOnPdf(bytes, notTagged);

        // Assert - the text is in geometric order, and the claim is tagged
        Assert.True(claimed.ExitCode == 0, claimed.Log);
        Assert.Equal(1, denied.ExitCode);
        Assert.Contains("is a tagged PDF but is required not to be", denied.Log, StringComparison.Ordinal);
    }
}
