package FileAssert_Context {
    private import SoftwareItemMetadata::*;

    part def Context {
        doc /* Command-line argument parser and I/O owner implementing IContext. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Cli/Context.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Cli/ContextTests.cs");
            designFiles = ("docs/design/file-assert/cli/context.md");
            verificationFiles = ("docs/verification/file-assert/cli/context.md");
            requirementFiles = ("docs/reqstream/file-assert/cli/context.yaml");
        }
    }

    // Opens the log file as a replace-at-open stream, creating its missing folders
    dependency Context to FileAssert_PathHelpers::PathHelpers;

    // Escapes the unsupported argument and the log file path that an error echoes
    dependency Context to FileAssert_MessageText::MessageText;
}
