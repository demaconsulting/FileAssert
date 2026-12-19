package FileAssert_SafeYamlLoader {
    private import SoftwareItemMetadata::*;

    part def SafeYamlLoader {
        doc /* Loads YAML into a YamlStream and refuses a forward alias key that makes YamlDotNet overflow the stack. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Utilities/SafeYamlLoader.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Utilities/SafeYamlLoaderTests.cs");
            designFiles = ("docs/design/file-assert/utilities/safe-yaml-loader.md");
            verificationFiles = ("docs/verification/file-assert/utilities/safe-yaml-loader.md");
            requirementFiles = ("docs/reqstream/file-assert/utilities/safe-yaml-loader.yaml");
        }
    }
}
