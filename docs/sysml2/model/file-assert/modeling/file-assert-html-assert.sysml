package FileAssert_FileAssertHtmlAssert {
    private import SoftwareItemMetadata::*;

    part def FileAssertHtmlAssert {
        doc /* HTML document assertions (HtmlAgilityPack). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.FileAssert/Modeling/FileAssertHtmlAssert.cs");
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Modeling/FileAssertHtmlAssertTests.cs");
            designFiles = ("docs/design/file-assert/modeling/file-assert-html-assert.md");
            verificationFiles = ("docs/verification/file-assert/modeling/file-assert-html-assert.md");
            requirementFiles = ("docs/reqstream/file-assert/modeling/file-assert-html-assert.yaml");
        }
    }

    // Parses HTML documents under test for the XPath assertions
    dependency FileAssertHtmlAssert to OtsDependencies::HtmlAgilityPack;

    // Reads the document within the fixed size limit and sets the parser's nesting limit
    dependency FileAssertHtmlAssert to FileAssert_InputLimits::InputLimits;

    // Escapes and bounds the reason text of a parser or archive failure before it is written to the log
    dependency FileAssertHtmlAssert to FileAssert_MessageText::MessageText;
}
