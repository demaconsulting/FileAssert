package FileAssert_FileAssertZipAssert {
    private import SoftwareItemMetadata::*;

    part def FileAssertZipAssert {
        doc /* Zip archive entry assertions (System.IO.Compression). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertZipAssert.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertZipAssertTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-zip-assert.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-zip-assert.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-zip-assert.yaml");
        }
    }

    // Applies the fixed archive limits to every archive it opens and passes them to nested entries
    dependency FileAssertZipAssert to FileAssert_InputLimits::InputLimits;
}
