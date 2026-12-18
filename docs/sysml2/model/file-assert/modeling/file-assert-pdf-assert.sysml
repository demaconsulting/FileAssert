package FileAssert_FileAssertPdfAssert {
    private import SoftwareItemMetadata::*;

    part def FileAssertPdfAssert {
        doc /* PDF document assertions (PdfKit). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertPdfAssert.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertPdfAssertTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-pdf-assert.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-pdf-assert.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-pdf-assert.yaml");
        }
    }

    // Opens PDF documents under test and reads the page count and metadata
    dependency FileAssertPdfAssert to OtsDependencies::PdfKitCore;

    // Reads the body text of PDF documents under test in reading order
    dependency FileAssertPdfAssert to OtsDependencies::PdfKitLayout;

    // Validates and applies the document-level checks (version, tagging, conformance claim, problem checks, counts, and so on)
    dependency FileAssertPdfAssert to FileAssert_FileAssertPdfDocumentChecks::FileAssertPdfDocumentChecks;

    // Validates and applies the digital signature checks, reading the entry a second time; the signature checks unit owns the PdfKit.Signing dependency
    dependency FileAssertPdfAssert to FileAssert_FileAssertPdfSignatureChecks::FileAssertPdfSignatureChecks;

    // Resolves the environment variable references of the PDF password
    dependency FileAssertPdfAssert to FileAssert_EnvironmentTemplate::EnvironmentTemplate;
}
