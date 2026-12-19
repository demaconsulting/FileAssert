package FileAssert_FileAssertYamlAssert {
    private import SoftwareItemMetadata::*;

    part def FileAssertYamlAssert {
        doc /* YAML document assertions (SharpYaml). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertYamlAssert.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertYamlAssertTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-yaml-assert.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-yaml-assert.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-yaml-assert.yaml");
        }
    }

    // Reads the node tree of the YAML documents under test for the path-count assertions
    dependency FileAssertYamlAssert to OtsDependencies::SharpYaml;

    // Loads the document through the bounded loader
    dependency FileAssertYamlAssert to FileAssert_YamlLoader::YamlLoader;

    // Reads the document within the fixed size limit
    dependency FileAssertYamlAssert to FileAssert_InputLimits::InputLimits;
}
