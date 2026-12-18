## PdfKit.Layout Verification

This document provides the verification evidence for the PdfKit.Layout OTS software item.
Requirements for this OTS item are defined in the PdfKit.Layout OTS Software Requirements document.

### Required Functionality

PdfKit.Layout is the PDF layout analysis library used by FileAssert to read the body text of PDF
documents under test for `pdf:` assertions. Reading-order text extraction (from the tagged structure
or by geometry), hyphenated line break joining, the flagging of pages whose analysis was cut short,
the reporting of page furniture apart from the body, the per-page text statistics (unmapped and hidden
glyphs with their reasons), and the tagged claim of the document are required.

### Verification Approach

PdfKit.Layout is verified indirectly through FileAssert's own test suite. Each scenario names a
specific FileAssert test that exercises PdfKit.Layout through the PDF assertion pipeline and records
its result in a TRX file. A passing CI run for all scenarios constitutes evidence that the
requirement is satisfied.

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
page does not merge with the first word of the second page.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_ArtifactFooter_FooterTextAsserted_NoError

**Scenario**: FileAssert extracts the text of a page whose footer is marked as an artifact;
PdfKit.Layout reports the footer as a page decoration apart from the body, and FileAssert includes
it, so a `contains` rule for the footer text is satisfied.

**Expected**: The test passes and the result appears in the TRX output.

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

**Scenario**: FileAssert analyzes a tagged document and a document with invisible text; PdfKit.Layout reports the tagged
claim and, for the second, six hidden glyphs whose reason is the invisible render mode.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_TextCompleteUnmappedGlyphs_NamesPage

**Scenario**: FileAssert analyzes a page drawn with a font that has no mapping to Unicode; PdfKit.Layout counts the
unmapped glyphs of the page.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_HiddenText_ReportsMismatch

**Scenario**: FileAssert analyzes pages with and without invisible text; PdfKit.Layout reports the hidden glyph count
and its reasons per page.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_DocumentChecksWithTextRules_SharedLayout_NoError

**Scenario**: FileAssert analyzes a tagged document with invisible text once and reads the tagged claim, the text
statistics, and the text from that one analysis.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_TaggedWithExistingLayout_ReusesLayout

**Scenario**: FileAssert reads the tagged claim from a layout analysis that already exists.

**Expected**: The test passes and the result appears in the TRX output.
