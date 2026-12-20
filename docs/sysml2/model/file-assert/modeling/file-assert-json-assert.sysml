package FileAssert_FileAssertJsonAssert {
    private import SoftwareItemMetadata::*;

    part def FileAssertJsonAssert {
        doc /* JSON document assertions (System.Text.Json). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertJsonAssert.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertJsonAssertTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-json-assert.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-json-assert.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-json-assert.yaml");
        }
    }

    // Reads the content within the fixed size limit
    dependency FileAssertJsonAssert to FileAssert_InputLimits::InputLimits;

    // Escapes and bounds the reason text of a parser or archive failure before it is written to the log
    dependency FileAssertJsonAssert to FileAssert_MessageText::MessageText;
}
