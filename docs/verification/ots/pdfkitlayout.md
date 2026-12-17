## PdfKit.Layout Verification

This document provides the verification evidence for the PdfKit.Layout OTS software item.
Requirements for this OTS item are defined in the PdfKit.Layout OTS Software Requirements document.

### Required Functionality

PdfKit.Layout is the PDF layout analysis library used by FileAssert to read the body text of PDF
documents under test for `pdf:` assertions. Reading-order text extraction, the flagging of pages
whose analysis was cut short, and the reporting of page furniture apart from the body are required.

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

#### FileAssertPdfAssert_Run_PageBeyondLetterLimit_WritesTruncatedError

**Scenario**: FileAssert analyzes a page with more letters than the analysis limit; PdfKit.Layout
flags the page as truncated and FileAssert reports an error instead of applying the text rules.

**Expected**: The test passes and the result appears in the TRX output.
