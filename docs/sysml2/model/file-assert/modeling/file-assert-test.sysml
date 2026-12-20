package FileAssert_FileAssertTest {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    part def FileAssertTest {
        doc /* Named test with file assertions and tag filtering. */

        // The optional description of the test, shown in the failure header; absent when the test has none
        attribute description : String [0..1];

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertTest.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertTestTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-test.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-test.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-test.yaml");
        }
    }

    // Escapes the name and the description of the test that its failure header and messages echo
    dependency FileAssertTest to FileAssert_MessageText::MessageText;
}
