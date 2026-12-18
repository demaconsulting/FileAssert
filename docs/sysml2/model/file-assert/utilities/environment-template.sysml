package FileAssert_EnvironmentTemplate {
    private import SoftwareItemMetadata::*;

    part def EnvironmentTemplate {
        doc /* Text value with environment variable references, parsed once and resolved on demand. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Utilities/EnvironmentTemplate.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Utilities/EnvironmentTemplateTests.cs");
            designFiles = ("docs/design/file-assert/utilities/environment-template.md");
            verificationFiles = ("docs/verification/file-assert/utilities/environment-template.md");
            requirementFiles = ("docs/reqstream/file-assert/utilities/environment-template.yaml");
        }
    }
}
