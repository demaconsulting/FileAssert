package FileAssert_FileAssertPdfDocumentChecks {
    private import SoftwareItemMetadata::*;

    part def FileAssertPdfDocumentChecks {
        doc /* Document-level PDF checks: version, tagging, encryption, claimed conformance, PDF/A and PDF/UA problem checks, counts, well-formedness, text completeness, and hidden text. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertPdfDocumentChecks.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertPdfDocumentChecksTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-pdf-document-checks.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-pdf-document-checks.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-pdf-document-checks.yaml");
        }
    }

    // Reads the version, tagging, encryption, XMP conformance claim, attachments, outline, form, and issues of PDF documents under test, and runs the PDF/A and PDF/UA problem checkers
    dependency FileAssertPdfDocumentChecks to OtsDependencies::PdfKitCore;

    // Reads the text statistics (unmapped and hidden glyphs) and the tagged claim from the page layout analysis
    dependency FileAssertPdfDocumentChecks to OtsDependencies::PdfKitLayout;
}
