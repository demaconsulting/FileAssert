package FileAssert_FileAssertData {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    part def FileAssertData {
        doc /* YAML data transfer objects for configuration deserialization. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Configuration/FileAssertData.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Configuration/FileAssertConfigTests.cs");
            designFiles = ("docs/design/file-assert/configuration/file-assert-data.md");
            verificationFiles = ("docs/verification/file-assert/configuration/file-assert-data.md");
            requirementFiles = ("docs/reqstream/file-assert/configuration/file-assert-data.yaml");
        }

        // The attributes below model the `description` of a test and the scalar and range keys of the `pdf:` block
        // (password, version, conformance, the problem checks, counts, flags, signatures, and pages). The lists of the
        // `pdf:` block (`metadata[]` and `text[]`) and the other data objects of this unit are not modeled as
        // attributes yet.
        attribute testDescription : String [0..1];
        attribute pdfPassword : String [0..1];
        attribute pdfVersionMin : String [0..1];
        attribute pdfVersionMax : String [0..1];
        attribute pdfTagged : Boolean [0..1];
        attribute pdfEncrypted : Boolean [0..1];
        attribute pdfConformancePdfa : String [0..1];
        attribute pdfConformancePdfua : Integer [0..1];
        attribute pdfPdfaClean : Boolean [0..1];
        attribute pdfPdfuaClean : Boolean [0..1];
        attribute pdfAttachmentsMin : Integer [0..1];
        attribute pdfAttachmentsMax : Integer [0..1];
        attribute pdfBookmarksMin : Integer [0..1];
        attribute pdfBookmarksMax : Integer [0..1];
        attribute pdfFormFieldsMin : Integer [0..1];
        attribute pdfFormFieldsMax : Integer [0..1];
        attribute pdfWellFormed : Boolean [0..1];
        attribute pdfTextComplete : Boolean [0..1];
        attribute pdfHiddenText : Boolean [0..1];
        attribute pdfSignaturesCountMin : Integer [0..1];
        attribute pdfSignaturesCountMax : Integer [0..1];
        attribute pdfSignaturesValid : Boolean [0..1];
        attribute pdfSignaturesTrusted : Boolean [0..1];
        attribute pdfSignaturesCoversWholeFile : Boolean [0..1];
        attribute pdfPagesMin : Integer [0..1];
        attribute pdfPagesMax : Integer [0..1];
    }

    // Maps the YAML test-suite keys onto the data transfer objects
    dependency FileAssertData to OtsDependencies::SharpYaml;
}
