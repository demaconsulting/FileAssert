package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Off-the-shelf (OTS) runtime dependencies used by FileAssert; each one ships with the tool. */

    part def SharpYaml {
        doc /* OTS: SharpYaml. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Ots/SharpYamlTests.cs");
            designFiles = ("docs/design/ots/sharpyaml.md");
            verificationFiles = ("docs/verification/ots/sharpyaml.md");
            requirementFiles = ("docs/reqstream/ots/sharpyaml.yaml");
        }
    }

    part def PdfKitCore {
        doc /* OTS: PdfKit.Core. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/pdfkitcore.md");
            verificationFiles = ("docs/verification/ots/pdfkitcore.md");
            requirementFiles = ("docs/reqstream/ots/pdfkitcore.yaml");
        }
    }

    part def PdfKitLayout {
        doc /* OTS: PdfKit.Layout. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/pdfkitlayout.md");
            verificationFiles = ("docs/verification/ots/pdfkitlayout.md");
            requirementFiles = ("docs/reqstream/ots/pdfkitlayout.yaml");
        }
    }

    part def PdfKitSigning {
        doc /* OTS: PdfKit.Signing. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/pdfkitsigning.md");
            verificationFiles = ("docs/verification/ots/pdfkitsigning.md");
            requirementFiles = ("docs/reqstream/ots/pdfkitsigning.yaml");
        }
    }

    part def HtmlAgilityPack {
        doc /* OTS: HtmlAgilityPack. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/htmlagilitypack.md");
            verificationFiles = ("docs/verification/ots/htmlagilitypack.md");
            requirementFiles = ("docs/reqstream/ots/htmlagilitypack.yaml");
        }
    }

    part def FileScope {
        doc /* OTS: DemaConsulting.FileScope. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.FileAssert.Tests/Ots/FileScopeTests.cs");
            designFiles = ("docs/design/ots/filescope.md");
            verificationFiles = ("docs/verification/ots/filescope.md");
            requirementFiles = ("docs/reqstream/ots/filescope.yaml");
        }
    }

    part def TestResults {
        doc /* OTS: DemaConsulting.TestResults. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/test-results.md");
            verificationFiles = ("docs/verification/ots/test-results.md");
            requirementFiles = ("docs/reqstream/ots/test-results.yaml");
        }
    }

    part def HelpCards {
        doc /* OTS: DemaConsulting.HelpCards. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/help-cards.md");
            verificationFiles = ("docs/verification/ots/help-cards.md");
            requirementFiles = ("docs/reqstream/ots/help-cards.yaml");
        }
    }
}
