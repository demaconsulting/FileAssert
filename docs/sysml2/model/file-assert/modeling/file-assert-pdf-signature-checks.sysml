package FileAssert_FileAssertPdfSignatureChecks {
    private import SoftwareItemMetadata::*;

    part def FileAssertPdfSignatureChecks {
        doc /* Digital signature checks of a PDF file: count, validity, trust, and coverage of the whole file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertPdfSignatureChecks.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertPdfSignatureChecksTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-pdf-signature-checks.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-pdf-signature-checks.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-pdf-signature-checks.yaml");
        }
    }

    // Verifies the signatures of PDF files under test offline: integrity, later changes, and signer trust under an explicit chain policy
    dependency FileAssertPdfSignatureChecks to OtsDependencies::PdfKitSigning;

    // Reads the issue severity of a signature issue
    dependency FileAssertPdfSignatureChecks to OtsDependencies::PdfKitCore;

    // Reuses the count constraint, the true-only validation, and the sanitizing of the document checks
    dependency FileAssertPdfSignatureChecks to FileAssert_FileAssertPdfDocumentChecks::FileAssertPdfDocumentChecks;
}
