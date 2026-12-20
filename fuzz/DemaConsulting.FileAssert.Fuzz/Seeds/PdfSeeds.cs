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

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing;

namespace DemaConsulting.FileAssert.Fuzz.Seeds;

/// <summary>
///     Builds the seeds of the PDF target with the PdfKit writer.
/// </summary>
/// <remarks>
///     Each seed is a one-page document that exercises one group of checks: metadata and text, tagging, conformance
///     claims, attachments, bookmarks, form fields, hidden text, encryption with the password that the harness
///     supplies, and a digital signature. The signing certificate is created in memory, used once, and discarded.
/// </remarks>
internal static class PdfSeeds
{
    /// <summary>The key of the encrypted seed; the harness supplies it through the password option.</summary>
    private const string OpenSecret = "fuzz";

    /// <summary>The XMP packet that claims PDF/A-3b and PDF/UA-1.</summary>
    private const string Xmp =
        "<?xpacket begin=\"\" id=\"packet\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">" +
        "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        "<rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" " +
        "xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\"><pdfaid:part>3</pdfaid:part>" +
        "<pdfaid:conformance>B</pdfaid:conformance><pdfuaid:part>1</pdfuaid:part></rdf:Description></rdf:RDF>" +
        "</x:xmpmeta><?xpacket end=\"w\"?>";

    /// <summary>
    ///     Creates the PDF seeds.
    /// </summary>
    /// <returns>The seeds.</returns>
    internal static IEnumerable<SeedGenerator.Seed> All()
    {
        yield return Seed("report", Build(
            (document, _) =>
            {
                document.Info.Title = "Annual Report";
                document.Info.Author = "Fuzz Author";
            },
            "Report of 2026-12-18 error: none"));
        yield return Seed("tagged", BuildTagged());
        yield return Seed("conformance-claims", Build((document, _) => document.SetXmpMetadata(Xmp)));
        yield return Seed("attachments-bookmarks", Build((document, page) =>
        {
            document.EmbeddedFileBuilder.Add("a.txt", "data"u8.ToArray(), PdfEmbeddedFileOptions.Default);
            var one = document.OutlineBuilder.Add("One", PdfDestinationTarget.Fit(page));
            one.Add("One A", PdfDestinationTarget.Fit(page));
        }));
        yield return Seed("form-fields", Build((document, _) => AddFormField(document)));
        yield return Seed("hidden-text", BuildHiddenText());
        yield return Seed("encrypted", Build(null, "Secret body", PdfEncryptionOptions.Aes256(OpenSecret)));
        yield return Seed("signed", BuildSigned());
    }

    /// <summary>
    ///     Creates a seed.
    /// </summary>
    /// <param name="name">The file name without the extension.</param>
    /// <param name="data">The bytes of the document.</param>
    /// <returns>The seed.</returns>
    private static SeedGenerator.Seed Seed(string name, byte[] data) => new("pdf", name, data);

    /// <summary>
    ///     Builds a one-page document, letting the caller adjust it before it is saved.
    /// </summary>
    /// <param name="configure">Adjusts the document and its page, or null for none.</param>
    /// <param name="text">The body text of the page.</param>
    /// <param name="encryption">The encryption to save the document with, or null for none.</param>
    /// <returns>The bytes of the document.</returns>
    private static byte[] Build(Action<PdfDocument, PdfPage>? configure = null, string text = "Body text", PdfEncryptionOptions? encryption = null)
    {
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        ShowText(content, text);
        content.Finish();
        configure?.Invoke(document, page);
        return encryption == null
            ? document.ToArray()
            : document.ToArray(new PdfSaveOptions { Encryption = encryption });
    }

    /// <summary>
    ///     Writes a line of Helvetica text near the top of the page.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="text">The text to show.</param>
    private static void ShowText(PdfContentBuilder content, string text)
    {
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(50, 700).ShowText(text).EndText();
    }

    /// <summary>
    ///     Builds a tagged document: a structure tree with a document element and a paragraph.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    private static byte[] BuildTagged()
    {
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var structure = document.StructureBuilder;
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var paragraph = structure.BeginElement(PdfStandardStructureType.P, root);
        using (content.Tag(paragraph))
        {
            ShowText(content, "Tagged body text");
        }

        paragraph.End();
        root.End();
        content.Finish();
        return document.ToArray();
    }

    /// <summary>
    ///     Builds a document with visible text and invisible text.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    private static byte[] BuildHiddenText()
    {
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        ShowText(content, "Visible text");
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
    ///     Adds a form with one text field, through the low-level object model.
    /// </summary>
    /// <param name="document">The document to add the form to.</param>
    private static void AddFormField(PdfDocument document)
    {
        var field = new PdfDictionary
        {
            { "T", PdfString.FromText("field0") },
            { "FT", new PdfName("Tx") },
            { "V", PdfString.FromText("Ann") }
        };
        document.Catalog.Add("AcroForm", new PdfDictionary { { "Fields", new PdfArray([document.AddObject(field)]) } });
    }

    /// <summary>
    ///     Builds a document signed by a certificate that exists only for the duration of the call.
    /// </summary>
    /// <returns>The bytes of the signed document; it carries the public certificate and no private key.</returns>
    private static byte[] BuildSigned()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Fuzz Signer", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign, true));
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));

        var signer = new PdfCertificateSigner(certificate);
        return PdfDocumentSigner.SignAsync(Build(null, "Signed contract"), signer).GetAwaiter().GetResult();
    }
}
