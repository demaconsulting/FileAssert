package FileAssert_FileAssertConfig {
    private import SoftwareItemMetadata::*;

    part def FileAssertConfig {
        doc /* Top-level configuration loader and test runner. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Configuration/FileAssertConfig.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Configuration/FileAssertConfigTests.cs");
            designFiles = ("docs/design/file-assert/configuration/file-assert-config.md");
            verificationFiles = ("docs/verification/file-assert/configuration/file-assert-config.md");
            requirementFiles = ("docs/reqstream/file-assert/configuration/file-assert-config.yaml");
        }
    }

    // Deserializes the YAML test-suite configuration file
    dependency FileAssertConfig to OtsDependencies::SharpYaml;

    // Loads the configuration text through the bounded loader
    dependency FileAssertConfig to FileAssert_YamlLoader::YamlLoader;

    // Checks the configuration for unknown keys before it is deserialized
    dependency FileAssertConfig to FileAssert_FileAssertConfigSchema::FileAssertConfigSchema;

    // Writes the results file in one step, creating its missing folders
    dependency FileAssertConfig to FileAssert_PathHelpers::PathHelpers;

    // Serializes the assertion results to the TRX or JUnit results file
    dependency FileAssertConfig to OtsDependencies::TestResults;

    // Escapes a filter and a file path from the command line that an error echoes
    dependency FileAssertConfig to FileAssert_MessageText::MessageText;
}
