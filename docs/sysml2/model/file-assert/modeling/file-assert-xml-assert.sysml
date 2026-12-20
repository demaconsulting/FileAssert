package FileAssert_FileAssertXmlAssert {
    private import SoftwareItemMetadata::*;

    part def FileAssertXmlAssert {
        doc /* XML document assertions (System.Xml.Linq/XPath). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertXmlAssert.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertXmlAssertTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-xml-assert.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-xml-assert.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-xml-assert.yaml");
        }
    }

    // Reads the content within the fixed size limit and rejects documents nested deeper than the fixed limit
    dependency FileAssertXmlAssert to FileAssert_InputLimits::InputLimits;

    // Escapes and bounds the reason text of a parser or archive failure before it is written to the log
    dependency FileAssertXmlAssert to FileAssert_MessageText::MessageText;
}
