## PdfKit.Layout Verification

This document provides the verification evidence for the PdfKit.Layout OTS software item.
Requirements for this OTS item are defined in the PdfKit.Layout OTS Software Requirements document.

### Required Functionality

PdfKit.Layout is the PDF layout analysis library used by FileAssert to read the body text of PDF
documents under test for `pdf:` assertions. Reading-order text extraction (from the tagged structure
or by geometry), hyphenated line break joining, the flagging of pages whose analysis was cut short,
the keeping of hidden text (the invisible text layer of a scanned page) in the extracted text, the
reporting of repeating headers and margin texts and of marked artifacts apart from the body, the
per-page text statistics (unmapped and hidden glyphs with their reasons), and the tagged claim of
the document are required.

### Verification Approach

PdfKit.Layout is verified mostly indirectly through FileAssert's own test suite. Each scenario names
a specific FileAssert test that exercises PdfKit.Layout through the PDF assertion pipeline, or through
the document-check unit that shares the pipeline's layout, and records its result in a TRX file. The
behaviors that those tests cannot show on their own are pinned by the `PdfKitLayout_*` tests of the OTS
test class, which run through `FileAssertPdfAssert` so they use the layout options that FileAssert
states. Some of the generic text rule tests exercise FileAssert's own page joining and rule evaluation
as much as the library; they are supplementary evidence, and the evidence for the reading order rests
on the two-column scenario. A passing CI run for all scenarios constitutes evidence that the requirement
is satisfied.

### Test Environment

The standard `dotnet test` runner on the supported .NET runtimes (net10.0, net11.0); no
additional environment setup is required.

### Acceptance Criteria

N/A - Acceptance criteria are managed at the system integration level. This OTS item is considered
verified when the test scenarios that exercise its functionality pass in the CI pipeline.

### Test Scenarios

#### FileAssertPdfAssert_Run_TwoColumnTextDrawnOutOfOrder_ReadingOrderMatched_NoError

**Scenario**: FileAssert extracts the text of a two-column page whose columns were drawn row by row;
the last line of the left column is followed by the first line of the right column, and the
interleaved order does not appear.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_WrappedParagraph_LinesJoinedWithSpace_NoError

**Scenario**: FileAssert extracts the text of a paragraph wrapped over three lines; the lines are
grouped into one paragraph and joined by single spaces.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_TextContainsRule_ContentPresent_NoError

**Scenario**: FileAssert extracts page text via PdfKit.Layout and confirms that a `contains` rule is
satisfied when the required content is present.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_TextMatchesRule_PatternMatches_NoError

**Scenario**: FileAssert extracts page text via PdfKit.Layout and confirms that a `matches` regex
rule is satisfied when the extracted text matches the pattern.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_TextRule_ContentMissing_WritesError

**Scenario**: FileAssert extracts page text via PdfKit.Layout from a page with no text and reports an
error when required content is missing.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MultiPageText_PageBoundarySeparated_NoError

**Scenario**: FileAssert extracts the text of a two-page document, and the last word of the first
page does not merge with the first word of the second page. This scenario exercises FileAssert's
page joining and is supplementary evidence for the reading order.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_ArtifactFooter_FooterTextAsserted_NoError

**Scenario**: FileAssert extracts the text of a page whose footer is marked as an artifact;
PdfKit.Layout reports the footer as a page decoration apart from the body, and FileAssert includes
it, so a `contains` rule for the footer text is satisfied, which shows the artifact is not dropped.

**Expected**: The test passes and the result appears in the TRX output.

#### PdfKitLayout_PageFurniture_ArtifactAboveBody_IsReportedAfterBody

**Scenario**: The OTS pin test builds a page whose topmost text, a stamp, is marked as an artifact and drawn
before the body, and applies a `contains` rule for the body text followed by a line break and the stamp.

**Expected**: The stamp is in the page text after the body, not before it as its position would put it, so
PdfKit.Layout reported it as a decoration apart from the body and did not drop it. The test passes and the result
appears in the TRX output.

#### PdfKitLayout_PageFurniture_RepeatingHeaderAndMarginText_AreReportedApartFromBody

**Scenario**: The OTS pin test builds three pages with different body text, and on each page the same header at
the top and the same margin text to the left of the body, both drawn after the body, and applies a `contains`
rule for the header, the body, and the margin text in that order, separated by line breaks, for each page.

**Expected**: The page text is the header, the body, and then the margin text, which is the order that the
reporting of repeating text as decorations gives (by position the margin text would come first). The test passes
and the result appears in the TRX output.

#### PdfKitLayout_HiddenText_InvisibleRenderModeText_IsFoundByContains

**Scenario**: The OTS pin test builds a page with a visible line and a line drawn with the invisible render mode,
applies a `contains` rule for each line, and requires hidden text with the `hidden-text` check.

**Expected**: Both rules are satisfied, so the invisible text is in the text of the rules, and the hidden text
check finds the hidden glyphs. The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_PageBeyondLetterLimit_WritesWarning_TextRulesApplied_NoError

**Scenario**: FileAssert analyzes a page with more letters than the analysis limit; PdfKit.Layout
flags the page as truncated, and FileAssert writes a warning and applies the text rules to the text
that was read.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_PageBeyondLetterLimit_TextRuleFails_WritesRuleErrorAndWarning

**Scenario**: FileAssert analyzes the same kind of page with a `contains` rule for a text that is not
present; the rule runs on the partial text and fails, and the warning is written.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MultiplePagesTruncated_WarningNamesTruncatedPages

**Scenario**: FileAssert analyzes a three-page document whose first and third pages are beyond the
analysis limit; PdfKit.Layout flags exactly those pages and the warning names them.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_TextCompleteTruncatedPage_NamesPage

**Scenario**: The `text-complete` check reads the truncation flag of a document whose page is beyond the
analysis limit.

**Expected**: The check fails and names the page as containing too much text to analyze fully. The test passes
and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_HiddenTextTruncatedPage_ReportsCouldNotBeDetermined

**Scenario**: The `hidden-text` check reads the truncation flag of a document whose page is beyond the analysis
limit, with hidden text required and with hidden text forbidden.

**Expected**: In both cases the check reports that the hidden text could not be fully determined. The test
passes for both values and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_HyphenatedLineBreak_WordJoined_NoError

**Scenario**: FileAssert renders a paragraph with a word hyphenated across a line break
(`under-` and `standing`); PdfKit.Layout dehyphenation joins it into `understanding`.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_HyphenatedCompoundBreak_HyphenKept_NoError

**Scenario**: FileAssert renders a paragraph with a compound word broken at its own hyphen
(`well-` and `known`); PdfKit.Layout dehyphenation keeps the hyphen and reads `well-known`.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_HyphenatedAlphanumericBreak_JoinedWithoutSpace_NoError

**Scenario**: FileAssert renders a paragraph with breaks after `ISO-` and `10-`; PdfKit.Layout
dehyphenation joins them without a space into `ISO-9001` and `10-20`.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_TaggedPdf_StructureOrderAndParagraphs_NoError

**Scenario**: FileAssert lays out a tagged page; PdfKit.Layout reads it from its structure, in the
structure's order and with its paragraphs, which differ from the order and blocks found by geometry.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_TaggedPdf_TableAndList_TextIncluded_NoError

**Scenario**: FileAssert lays out a tagged page with a heading, a table, and a list; the text of all
of them is in the blocks PdfKit.Layout reports.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MixedTaggedAndUntaggedPages_UntaggedPageReadByGeometry_NoError

**Scenario**: FileAssert lays out a document with a tagged page and an untagged page; PdfKit.Layout
reads the tagged page from its structure and the untagged page by geometry.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_PdfKitLayout_ReportsTaggedClaimAndStatisticsPerPage

**Scenario**: The pin test analyzes a tagged document and a document with invisible text with the library's
default layout options; PdfKit.Layout reports the tagged claim and, for the second, six hidden glyphs whose
reason is the invisible render mode, and no unmapped glyphs for the first.

**Expected**: The test passes and the result appears in the TRX output.

#### PdfKitLayout_TaggedClaim_StructureNotUsed_DocumentStillReportsTagged

**Scenario**: The OTS pin test builds a document that is marked as tagged but whose structure covers only half
of the text of its page, so the page is read by geometry (the untagged text, drawn higher, comes first in the
page text). The `tagged` check, which reads the claim from the layout analysis because the `text-complete`
check and the text rule need one, runs with tagged required and with tagged forbidden.

**Expected**: The text rule for the geometric order is satisfied, the required claim passes, and the forbidden
claim fails with the message that the document is a tagged PDF but is required not to be. The test passes and
the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_TextCompleteUnmappedGlyphs_NamesPage

**Scenario**: FileAssert analyzes a page drawn with a font that has no mapping to Unicode; PdfKit.Layout counts the
unmapped glyphs of the page.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_HiddenText_ReportsMismatch

**Scenario**: FileAssert analyzes pages with and without invisible text; PdfKit.Layout reports the hidden glyph count
and its reasons per page (the failure for forbidden hidden text names six glyphs of the invisible render mode).

**Expected**: The test passes for every combination of expectation and document, and the result appears in the TRX
output.

#### FileAssertPdfAssert_Run_DocumentChecksWithTextRules_SharedLayout_NoError

**Scenario**: FileAssert analyzes a tagged document with invisible text once and reads the tagged claim, the text
statistics, and the text from that one analysis, so the statistics are taken although the hidden text is kept in the
extracted text.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_TaggedWithExistingLayout_Passes

**Scenario**: FileAssert reads the tagged claim from a layout analysis that already exists.

**Expected**: The test passes and the result appears in the TRX output.
