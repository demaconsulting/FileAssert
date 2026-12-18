package FileAssert_Validation {
    private import SoftwareItemMetadata::*;

    part def Validation {
        doc /* Self-validation test runner. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/SelfTest/Validation.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/SelfTest/ValidationTests.cs");
            designFiles = ("docs/design/file-assert/selftest/validation.md");
            verificationFiles = ("docs/verification/file-assert/selftest/validation.md");
            requirementFiles = ("docs/reqstream/file-assert/selftest/validation.yaml");
        }
    }

    // Writes the PDF fixture that the PDF self-validation test asserts on
    dependency Validation to OtsDependencies::PdfKitCore;

    // Writes the results file in one step, creating its missing folders
    dependency Validation to FileAssert_PathHelpers::PathHelpers;

    // Serializes the self-validation results to the TRX or JUnit results file
    dependency Validation to OtsDependencies::TestResults;
}
