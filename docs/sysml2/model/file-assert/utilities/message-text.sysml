package FileAssert_MessageText {
    private import SoftwareItemMetadata::*;

    part def MessageText {
        doc /* Makes text taken from a file under test safe to echo in a one-line message: escapes control characters, bounds the length, and summarizes lists. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Utilities/MessageText.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Utilities/MessageTextTests.cs");
            designFiles = ("docs/design/file-assert/utilities/message-text.md");
            verificationFiles = ("docs/verification/file-assert/utilities/message-text.md");
            requirementFiles = ("docs/reqstream/file-assert/utilities/message-text.yaml");
        }
    }
}
