package FileAssert_YamlLoader {
    private import SoftwareItemMetadata::*;

    part def YamlLoader {
        doc /* Loads YAML text into the SharpYaml node tree through bounded APIs only (nesting, alias expansion, duplicate keys, documents). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Utilities/YamlLoader.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Utilities/YamlLoaderTests.cs");
            designFiles = ("docs/design/file-assert/utilities/yaml-loader.md");
            verificationFiles = ("docs/verification/file-assert/utilities/yaml-loader.md");
            requirementFiles = ("docs/reqstream/file-assert/utilities/yaml-loader.yaml");
        }
    }

    // Parses the text to events and deserializes the first document with the fixed limits
    dependency YamlLoader to OtsDependencies::SharpYaml;
}
