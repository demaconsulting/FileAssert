### FileAssertPdfAssert Verification

This document describes the unit-level verification design for the `FileAssertPdfAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertPdfAssert.cs`.

#### Verification Approach

`FileAssertPdfAssert` is verified with unit tests defined in `FileAssertPdfAssertTests.cs`. Tests
generate PDF documents dynamically with PdfKit (`PdfDocument.Create`), write them to temporary
files, and assert on page-count constraints, metadata field assertions, and text content
assertions, including reading order, tagged structure, hyphenated line breaks, page furniture,
truncated pages (a warning, with the text rules still applied), and encrypted documents (owner
password only and user password). The log file of the context also receives warnings, so the tests
read it to check them.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertPdfAssert.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------ | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |

#### Test Scenarios

##### FileAssertPdfAssert_Create_ValidData_CreatesPdfAssert

**Scenario**: `FileAssertPdfAssert.Create` is called with valid data.

**Expected**: A non-null `FileAssertPdfAssert` instance is returned.

##### FileAssertPdfAssert_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertPdfAssert.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertPdfAssert_Create_MetadataRuleMissingField_ThrowsInvalidOperationException

**Scenario**: `FileAssertPdfAssert.Create` is called with a metadata rule that declares a constraint
but no field name, exercising the negative validation path of `PdfMetadataRule.FromData`.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Missing metadata field guard.

##### FileAssertPdfAssert_Create_MetadataRuleMissingContainsAndMatches_ThrowsInvalidOperationException

**Scenario**: `FileAssertPdfAssert.Create` is called with a metadata rule that declares a field name
but neither a `contains` nor a `matches` constraint, exercising the negative validation path of
`PdfMetadataRule.FromData`.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Missing metadata constraint guard.

##### FileAssertPdfAssert_Run_InvalidFile_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called with a path that is not a valid PDF file.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Invalid PDF file error path.

##### FileAssertPdfAssert_Run_ValidPdf_PageCountSatisfied_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a valid PDF that meets the page count
constraints.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertPdfAssert_Run_ValidPdf_TooFewPages_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called on a valid PDF with fewer pages than the minimum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertPdfAssert_Run_ValidPdf_TooManyPages_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called on a valid PDF with more pages than the maximum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertPdfAssert_Run_MetadataContainsRule_FieldMissing_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called with a metadata `contains` rule on a field that
does not exist in the PDF metadata.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertPdfAssert_Run_MetadataContainsRule_TitleMatches_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called with a metadata `contains` rule on the Title
field, and the Title contains the expected value.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertPdfAssert_Run_MetadataContainsRule_AuthorField_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called with a metadata `contains` rule on the Author
field, and the Author contains the expected value.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertPdfAssert_Run_MetadataMatchesRule_Matches_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called with a metadata `matches` regex rule that
matches the field value.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertPdfAssert_Run_MetadataMatchesRule_NoMatch_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called with a metadata `matches` regex rule that does
not match the field value.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertPdfAssert_Run_TextContainsRule_ContentPresent_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called with a text `contains` rule and the PDF text
contains the expected value.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertPdfAssert_Run_TextRule_ContentMissing_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called with a text rule and the PDF text does not
satisfy the rule.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertPdfAssert_Run_TextMatchesRule_PatternMatches_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called with a text `matches` regex rule and the PDF
text matches the pattern.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertPdfAssert_Run_MultiPageText_PageBoundarySeparated_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a dynamically generated two-page PDF where the
first page ends with the token `concat` and the second begins with `enation`. A `contains` rule for
`concat` and a `does-not-contain` rule for `concatenation` are applied to the joined page text.

**Expected**: Both rules pass and exit code is 0, demonstrating that the `\n` separator inserted
between page texts prevents the trailing token of one page from merging with the leading token of
the next.

##### FileAssertPdfAssert_Run_TwoColumnTextDrawnOutOfOrder_ReadingOrderMatched_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a one-page PDF whose two five-line columns were
drawn row by row (left line, then right line), so the content order interleaves the columns. A
`contains` rule names the last line of the left column followed by a line break and the first line of
the right column, and two `does-not-contain` rules name the interleaved order.

**Expected**: All rules pass and exit code is 0, demonstrating that the text is read column by
column in reading order, not in content order.

##### FileAssertPdfAssert_Run_WrappedParagraph_LinesJoinedWithSpace_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a one-page PDF with one paragraph wrapped over
three lines, and a `contains` rule names the whole sentence.

**Expected**: The rule passes and exit code is 0, demonstrating that the lines of a wrapped
paragraph are joined by a single space.

##### FileAssertPdfAssert_Run_ArtifactFooter_FooterTextAsserted_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a one-page PDF with body text and a footer
marked as an artifact, with `contains` rules for both texts.

**Expected**: Both rules pass and exit code is 0, demonstrating that page furniture reported apart
from the body blocks is included in the text.

##### FileAssertPdfAssert_Run_HyphenatedLineBreak_WordJoined_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a one-page PDF with a paragraph whose first
line ends in `under-` and whose second line starts with `standing of this`. A `contains` rule names
`The understanding of this`, and two `does-not-contain` rules name the hyphenated forms
`under-standing` and `under- standing`.

**Expected**: All rules pass and exit code is 0, demonstrating that a word hyphenated across a line
break is joined. A compound word that breaks at its own hyphen is PdfKit's behavior and is not tested.

##### FileAssertPdfAssert_Run_TaggedPdf_StructureOrderAndParagraphs_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a tagged one-page PDF written with the structure
builder. The first paragraph has two lines 100 points apart and the second paragraph is drawn above
it. A `contains` rule names the first paragraph as one line followed by the second paragraph, and a
`does-not-contain` rule names the reverse order.

**Expected**: Both rules pass and exit code is 0. By page geometry the order would be reversed and
the lines would be separate blocks, so the test fails if the tagged structure is not used.

##### FileAssertPdfAssert_Run_TaggedPdf_TableAndList_TextIncluded_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a tagged PDF with a heading, a table of two
rows and two columns with a header row, and a list of two items, with a `contains` rule for the text
of each.

**Expected**: All rules pass and exit code is 0, demonstrating that the text of headings, table
cells, and list items of a tagged page is included.

##### FileAssertPdfAssert_Run_MixedTaggedAndUntaggedPages_UntaggedPageReadByGeometry_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a two-page PDF whose first page is tagged and
whose second page is untagged and draws its bottom line first. Rules name the text of the first
page and the second page's top line followed by its bottom line.

**Expected**: Both rules pass and exit code is 0, demonstrating that the fall back to page geometry
is made page by page.

##### FileAssertPdfAssert_Run_PageBeyondLetterLimit_WritesWarning_TextRulesApplied_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a one-page PDF with more letters than the text
analysis limit and a marker text drawn first, with a `contains` rule for the marker text.

**Expected**: Exit code is 0 (the file does not fail), the log holds a `Warning: ` message that names
page 1 as containing too much text to analyze fully so that the results may be partial, and the log
holds no `could not be fully extracted` message, demonstrating that the text rules are applied to
the partial text.

**Boundary / error path**: Truncated text.

##### FileAssertPdfAssert_Run_PageBeyondLetterLimit_TextRuleFails_WritesRuleErrorAndWarning

**Scenario**: `FileAssertPdfAssert.Run` is called on the same kind of PDF with a `contains` rule for
a text that is not in the document.

**Expected**: Exit code is non-zero, the log holds the `does not contain expected text` message of
the rule and the warning, demonstrating that the rule was applied to the partial text.

**Boundary / error path**: Truncated text with a failing rule.

##### FileAssertPdfAssert_Run_MultiplePagesTruncated_WarningNamesTruncatedPages

**Scenario**: `FileAssertPdfAssert.Run` is called on a three-page PDF whose first and third pages are
beyond the text analysis limit and whose second page is small.

**Expected**: Exit code is 0 and the warning names pages `1, 3`. The branch that names at most 20
pages and then `, and others` is not exercised, because it needs 21 oversized pages (about 30
seconds).

**Boundary / error path**: Several truncated pages.

##### FileAssertPdfAssert_Run_EncryptedPdf_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called on an AES-256 encrypted PDF that requires a user
password.

**Expected**: Exit code is non-zero and the error log states that the file could not be parsed as a
PDF document because it is encrypted and requires a password.

**Boundary / error path**: Document that needs a user password.

##### FileAssertPdfAssert_Run_OwnerPasswordOnlyEncryptedPdf_OpensWithoutPassword_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on an AES-256 encrypted PDF that has an owner
password and an empty user password, with a title and an author, with metadata, page count, and
text rules.

**Expected**: Exit code is 0 and the log is empty, demonstrating that the document opens without a
password and that its encrypted metadata and text can be asserted.
