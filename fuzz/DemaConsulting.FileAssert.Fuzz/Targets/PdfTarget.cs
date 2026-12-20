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

using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Fuzz target for the <c>pdf:</c> assertions: opens the input as a PDF document and applies every kind of
///     check, including the signature checks.
/// </summary>
/// <remarks>
///     <para>
///         The first block applies the metadata, page, text, and document-level checks; the second block opens the
///         document with a password and verifies the signatures. The signature checks use the offline certificate
///         chain policy that FileAssert uses by default, so the target never touches the network.
///     </para>
///     <para>
///         FileAssert converts every PDF library exception into an assertion failure by design, so the findings of
///         this target are the ones that no exception handler can contain (a hang, an out-of-memory condition, a
///         stack overflow) and a message written by the safety net. With the environment variable
///         <c>FUZZ_REPORT_THIRD_PARTY=1</c> the target also writes, once per distinct type and first line of
///         message, what PdfKit threw for an input, to feed the log of third-party findings.
///     </para>
/// </remarks>
internal static class PdfTarget
{
    /// <summary>The name of the file the input is presented as.</summary>
    private const string EntryName = "f.pdf";

    /// <summary>The name of the environment variable that selects the third-party report.</summary>
    private const string ReportVariable = "FUZZ_REPORT_THIRD_PARTY";

    /// <summary>The name of the variable that the password template of the second block refers to.</summary>
    private const string PasswordVariable = "FUZZ_PDF_PASSWORD";

    /// <summary>The fixed value the injected lookup returns for <see cref="PasswordVariable"/>.</summary>
    private const string OpenSecret = "fuzz";

    /// <summary>The fixed configuration of the first block: metadata, pages, text, and the document checks.</summary>
    private const string DocumentConfig = """
        tests:
          - name: fuzz-pdf-document
            files:
              - pattern: f.pdf
                pdf:
                  metadata:
                    - field: Title
                      contains: "a"
                    - field: Author
                      matches: '^[A-Za-z ]*$'
                  pages:
                    min: 0
                    max: 1000
                  text:
                    - contains: "a"
                    - does-not-contain: "zzz"
                    - matches: '[0-9]{4}-[0-9]{2}-[0-9]{2}'
                  version:
                    min: "1.0"
                    max: "2.0"
                  tagged: false
                  encrypted: false
                  conformance:
                    pdfa: "3"
                    pdfua: 1
                  attachments:
                    min: 0
                  bookmarks:
                    min: 0
                  form-fields:
                    min: 0
                  well-formed: true
                  text-complete: true
                  hidden-text: false
                  pdfa-clean: true
                  pdfua-clean: true
        """;

    /// <summary>The fixed configuration of the second block: the password and the signature checks.</summary>
    private const string SignatureConfig = """
        tests:
          - name: fuzz-pdf-signatures
            files:
              - pattern: f.pdf
                pdf:
                  password: "${FUZZ_PDF_PASSWORD}"
                  pages:
                    min: 0
                  signatures:
                    count:
                      min: 0
                    valid: true
                    trusted: true
                    covers-whole-file: true
        """;

    /// <summary>The distinct third-party exceptions already reported, by type and first line of the message.</summary>
    private static readonly HashSet<string> Reported = [];

    /// <summary>The document block built once from <see cref="DocumentConfig"/>.</summary>
    private static readonly FileAssertPdfAssert DocumentChecks =
        FileAssertPdfAssert.Create(TargetSupport.LoadFileData(DocumentConfig).Pdf!, limits: InputLimits.Fuzz);

    /// <summary>The signature block built once from <see cref="SignatureConfig"/>, with an injected variable lookup.</summary>
    private static readonly FileAssertPdfAssert SignatureChecks =
        FileAssertPdfAssert.Create(
            TargetSupport.LoadFileData(SignatureConfig).Pdf!,
            name => name == PasswordVariable ? OpenSecret : null,
            limits: InputLimits.Fuzz);

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the PDF file.</param>
    /// <exception cref="FuzzCrashException">Thrown when FileAssert contained an unexpected failure.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        var context = new FuzzContext();
        var container = new ByteArrayFileContainer(EntryName, data);
        DocumentChecks.Run(context, container, EntryName);
        SignatureChecks.Run(context, container, EntryName);
        context.AssertNoUnexpectedFailure();

        if (Environment.GetEnvironmentVariable(ReportVariable) == "1")
        {
            ReportThirdPartyFailure(data);
        }
    }

    /// <summary>
    ///     Opens the input directly with PdfKit and writes the exception it throws, once per distinct kind.
    /// </summary>
    /// <param name="data">The bytes of the PDF file.</param>
    private static void ReportThirdPartyFailure(ReadOnlySpan<byte> data)
    {
        try
        {
            using var stream = new MemoryStream(data.ToArray(), writable: false);
            using var document = PdfDocument.Open(stream, OpenSecret);
        }
        // Generic catch is justified: the purpose of this report is to record whatever the third-party reader throws.
        // Resource exhaustion is not recorded as a third-party finding: it escapes to libFuzzer as the crash it is
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            var firstLine = ex.Message.Split('\n')[0].Trim();
            var key = $"{ex.GetType().FullName}: {firstLine}";
            if (Reported.Add(key))
            {
                Console.Error.WriteLine($"third-party: {key}");
            }
        }
    }
}
