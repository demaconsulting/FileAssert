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

    // Parses the configuration into a node graph that keeps the position of every key
    dependency FileAssertConfigSchema to OtsDependencies::YamlDotNet;

    // Reads the YAML key aliases of the data transfer objects, which are the schema of the file
    dependency FileAssertConfigSchema to FileAssert_FileAssertData::FileAssertData;
}
