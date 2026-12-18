package FileAssert_PathHelpers {
    private import SoftwareItemMetadata::*;

    part def PathHelpers {
        doc /* Safe path-combination utility and writer of the results and log output files. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Utilities/PathHelpers.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Utilities/PathHelpersTests.cs");
            designFiles = ("docs/design/file-assert/utilities/path-helpers.md");
            verificationFiles = ("docs/verification/file-assert/utilities/path-helpers.md");
            requirementFiles = ("docs/reqstream/file-assert/utilities/path-helpers.yaml");
        }
    }

    // Writes a results file in one step and opens the log file as a replace-at-open stream, through a trusted scope
    dependency PathHelpers to OtsDependencies::FileScope;
}
