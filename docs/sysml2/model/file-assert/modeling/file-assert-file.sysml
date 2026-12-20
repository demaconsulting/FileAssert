package FileAssert_FileAssertFile {
    private import SoftwareItemMetadata::*;

    part def FileAssertFile {
        doc /* Glob pattern matcher with count constraints and content rules. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertFile.cs");
            testFiles = (
                "test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertFileTests.cs",
                "test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertFileGlobTests.cs"
            );
            designFiles = ("docs/design/file-assert/modeling/file-assert-file.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-file.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-file.yaml");
        }
    }

    // Compiles the glob pattern of each file entry and matches it, in memory, against the names of the candidate files
    dependency FileAssertFile to OtsDependencies::FileScope;

    // Passes the fixed limits to the content, zip, and nested assert units it creates
    dependency FileAssertFile to FileAssert_InputLimits::InputLimits;

    // Escapes the pattern and the test name of the configuration that a message echoes
    dependency FileAssertFile to FileAssert_MessageText::MessageText;
}
