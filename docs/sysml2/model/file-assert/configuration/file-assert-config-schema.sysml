package FileAssert_FileAssertConfigSchema {
    private import SoftwareItemMetadata::*;

    part def FileAssertConfigSchema {
        doc /* Checks a YAML configuration document against the schema and rejects unknown keys and empty sections. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Configuration/FileAssertConfigSchema.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Configuration/FileAssertConfigSchemaTests.cs");
            designFiles = ("docs/design/file-assert/configuration/file-assert-config-schema.md");
            verificationFiles = ("docs/verification/file-assert/configuration/file-assert-config-schema.md");
            requirementFiles = ("docs/reqstream/file-assert/configuration/file-assert-config-schema.yaml");
        }
    }

    // Walks the node tree of the configuration, which keeps the position of every key
    dependency FileAssertConfigSchema to OtsDependencies::SharpYaml;

    // Loads the configuration text through the bounded loader
    dependency FileAssertConfigSchema to FileAssert_YamlLoader::YamlLoader;

    // Reads the YAML key names of the data transfer objects, which are the schema of the file
    dependency FileAssertConfigSchema to FileAssert_FileAssertData::FileAssertData;

    // Escapes and bounds the keys, tags, and path segments of the file that a finding echoes
    dependency FileAssertConfigSchema to FileAssert_MessageText::MessageText;
}
