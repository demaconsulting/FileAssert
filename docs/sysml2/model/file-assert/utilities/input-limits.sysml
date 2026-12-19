package FileAssert_InputLimits {
    private import SoftwareItemMetadata::*;

    part def InputLimits {
        doc /* Fixed resource limits (content size, archive entries, expanded bytes, nested archive size, element nesting) and the bounded-read helpers that enforce them. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Utilities/InputLimits.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Utilities/InputLimitsTests.cs");
            designFiles = ("docs/design/file-assert/utilities/input-limits.md");
            verificationFiles = ("docs/verification/file-assert/utilities/input-limits.md");
            requirementFiles = ("docs/reqstream/file-assert/utilities/input-limits.yaml");
        }
    }
}
