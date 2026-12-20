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
using DemaConsulting.PdfKit;

namespace DemaConsulting.FileAssert.Tests.Ots;

/// <summary>
///     Verification of the PdfKit.Core behaviors that FileAssert relies on.
/// </summary>
/// <remarks>
///     PdfKit.Core is a runtime OTS item. FileAssert's own tests show it working through the PDF assertions; these
///     tests pin, directly against the library, the behaviors that the assertion pipeline cannot show on its own:
///     that input that is not a PDF document is refused with a PDF exception instead of being opened as an empty or
///     repaired document, and that every PDF-specific failure derives from the one base type that FileAssert
///     classifies as an expected failure. A PdfKit upgrade that changes one of them fails here first. The documents
///     are built in memory by the tests.
/// </remarks>
[Collection("Sequential")]
public sealed class PdfKitCoreTests
{
    // ----- fixtures -----

    /// <summary>
    ///     Builds a one-page PDF document with a title.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPdf()
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Report";
        document.AddPage(PdfPageSize.A4);
        return document.ToArray();
    }

    /// <summary>
    ///     Opens a document from bytes the way FileAssert does, from a stream and without a password.
    /// </summary>
    /// <param name="bytes">The bytes of the file.</param>
    private static void Open(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var document = PdfDocument.Open(stream, null);
        Assert.NotNull(document);
    }

    // ----- invalid input -----

    /// <summary>
    ///     Verifies that PdfKit refuses input that is not a valid PDF document with a PDF exception: a text file, a
    ///     file of no bytes, and a file that is only a PDF header.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_NonPdfInput_ThrowsPdfException()
    {
        // Arrange
        var text = Encoding.ASCII.GetBytes("this is not a PDF file");
        var empty = Array.Empty<byte>();
        var headerOnly = Encoding.ASCII.GetBytes("%PDF-1.7\n");

        // Act
        var fromText = Record.Exception(() => Open(text));
        var fromEmpty = Record.Exception(() => Open(empty));
        var fromHeader = Record.Exception(() => Open(headerOnly));

        // Assert - each one is refused, with an exception of the PDF family and not by returning a document
        Assert.Multiple(
            () => Assert.IsAssignableFrom<PdfException>(fromText),
            () => Assert.IsAssignableFrom<PdfException>(fromEmpty),
            () => Assert.IsAssignableFrom<PdfException>(fromHeader));
    }

    // ----- exception types -----

    /// <summary>
    ///     Verifies that every PDF-specific failure derives from <see cref="PdfException"/>: the exceptions that
    ///     PdfKit.Core raises for input that is not a PDF and for a document that needs a password, and the types of
    ///     the family, so a single type test classifies them all.
    /// </summary>
    [Fact]
    public void PdfKitCore_Exceptions_PdfFailures_ShareOneBaseType()
    {
        // Arrange - a document that needs a user password
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var encrypted = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("pw") });

        // Act
        var notPdf = Record.Exception(() => Open(Encoding.ASCII.GetBytes("this is not a PDF file")));
        var needsPassword = Record.Exception(() => Open(encrypted));

        // Assert
        Assert.Multiple(
            () => Assert.IsAssignableFrom<PdfException>(notPdf),
            () => Assert.IsType<PdfPasswordException>(needsPassword),
            () => Assert.IsAssignableFrom<PdfException>(needsPassword),
            () => Assert.True(typeof(PdfException).IsAssignableFrom(typeof(PdfFormatException))),
            () => Assert.True(typeof(PdfException).IsAssignableFrom(typeof(PdfPasswordException))),
            () => Assert.True(typeof(PdfException).IsAssignableFrom(typeof(PdfUnsupportedFeatureException))));
    }

    // ----- control -----

    /// <summary>
    ///     Verifies that the helper that opens documents opens a valid document, so the refusals above are the
    ///     library's and not the helper's.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_ValidDocument_OpensWithoutException()
    {
        // Act
        var failure = Record.Exception(() => Open(BuildPdf()));

        // Assert
        Assert.Null(failure);
    }
}
