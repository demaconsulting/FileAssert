package FileAssert_FileAssertTextAssert {
    private import SoftwareItemMetadata::*;

    part def FileAssertTextAssert {
        doc /* Text content assertions. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertTextAssert.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertTextAssertTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-text-assert.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-text-assert.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-text-assert.yaml");
        }
    }

    // Reads the content within the fixed size limit
    dependency FileAssertTextAssert to FileAssert_InputLimits::InputLimits;

    // Escapes and bounds the reason text of a parser or archive failure before it is written to the log
    dependency FileAssertTextAssert to FileAssert_MessageText::MessageText;
}
