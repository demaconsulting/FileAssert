### FileAssertPdfDocumentChecks Verification

This document describes the unit-level verification design for the `FileAssertPdfDocumentChecks` unit.
It defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertPdfDocumentChecks.cs`.

#### Verification Approach

`FileAssertPdfDocumentChecks` is verified with unit tests defined in
`FileAssertPdfDocumentChecksTests.cs`. Every document is generated in memory with PdfKit and opened
again, so no binary file is checked in: plain, tagged, encrypted (user password and owner-only), PDF/A-3B
and PDF/UA documents made by the writer, documents with attachments and bookmarks, and documents with
invisible text. The writer cannot produce some documents, so the tests build them with PdfKit's low-level
object model: XMP metadata of other PDF/A parts and levels and of PDF/UA part 2 (hand-written XMP
packets), XMP that is not well-formed XML, form fields (the writer has no form builder), a font without a
mapping to Unicode, an outline nested beyond the library's reading limit, a damaged end-of-file pointer
(a repaired document), and a page tree that cannot be used (error-severity issues). Truncated text uses a
page above the letter limit. The count comparison is also driven directly through the internal
`ApplyCount` method with a truncation flag, and the bounded well-formed message through
`DescribeWellFormedProblems`, because a bounded list of issues cannot be produced with the writer. The
problem checks use a blank PDF/A-3B document and a tagged blank document that PdfKit writes, a figure
without alternate text, and a structure tree marked as suspect.

The tests apply the checks to the opened document with a lazy layout and read the error log of the
context, which is flushed when the context is disposed. A "no layout work" test checks that the lazy
layout was never evaluated. The fixed order of the reports is verified by reading the sequence of the error
lines of one document that violates many checks. The escaping of document text is verified through the
public paths that quote it: a hand-written XMP packet whose conformance level carries a character reference for a
line feed (PdfKit returns it as a raw line feed), and the `internal` description methods for the issue lists, which
are driven directly because a list of hostile issues cannot be produced with the writer. The tests that read a PDF
feature through PdfKit also serve as the evidence for the PdfKit.Core and PdfKit.Layout OTS requirements that name
them.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No special hardware,
peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No test
failures, unhandled exceptions, or assertion errors occur. Code coverage for
`FileAssertPdfDocumentChecks.cs` meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------ | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with a log file. |
| PdfKit.Core, PdfKit.Layout | Used directly to create the documents and the layout analysis. |

#### Test Scenarios

##### FileAssertPdfDocumentChecks_Create_NullData_ThrowsArgumentNullException

**Scenario**: `Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

##### FileAssertPdfDocumentChecks_Create_NoChecks_DoesNotRequireLayout

**Scenario**: `Create` is called with data that configures no check.

**Expected**: `RequiresLayout` is false.

##### FileAssertPdfDocumentChecks_Create_TextStatisticsChecks_RequireLayout

**Scenario**: `Create` is called for `text-complete`, for `hidden-text`, and for `tagged` with
`well-formed`.

**Expected**: `RequiresLayout` is true for the first two and false for the last.

##### FileAssertPdfDocumentChecks_Create_VersionMalformed_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a version bound that is not `major.minor` (`1`, `1.x`, `v1.7`, an
empty text, `1.7.1`, `-1.0`).

**Expected**: An `InvalidOperationException` naming the `version` key is thrown.

##### FileAssertPdfDocumentChecks_Create_VersionMinGreaterThanMax_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a minimum of `1.7` and a maximum of `1.4`.

**Expected**: An `InvalidOperationException` saying min is greater than max is thrown.

##### FileAssertPdfDocumentChecks_Create_VersionNoBound_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a `version` block without a bound.

**Expected**: An `InvalidOperationException` is thrown.

##### FileAssertPdfDocumentChecks_Create_PdfaMalformed_ThrowsInvalidOperationException

**Scenario**: `Create` is called with an invalid `pdfa` text (`5`, `3x`, `b`, `1u`, `4a`, `3bb`, empty).

**Expected**: An `InvalidOperationException` naming `pdfa` is thrown.

##### FileAssertPdfDocumentChecks_Create_PdfaValid_Creates

**Scenario**: `Create` is called with each valid form (`1a`, `2b`, `3u`, `4e`, `4f`, `3`, `4`, `3B`).

**Expected**: An instance is returned.

##### FileAssertPdfDocumentChecks_Create_PdfuaOutOfRange_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a `pdfua` of 0 and of 3.

**Expected**: An `InvalidOperationException` naming `pdfua` is thrown.

##### FileAssertPdfDocumentChecks_Create_ConformanceEmpty_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a `conformance` block that has neither claim.

**Expected**: An `InvalidOperationException` is thrown.

##### FileAssertPdfDocumentChecks_Create_CountMinGreaterThanMax_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a minimum of 3 and a maximum of 2 for `attachments`, `bookmarks`,
and `form-fields`.

**Expected**: An `InvalidOperationException` naming the key and saying min is greater than max is thrown.

##### FileAssertPdfDocumentChecks_Create_CountNegative_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a negative minimum for each count key.

**Expected**: An `InvalidOperationException` mentioning a negative bound is thrown.

##### FileAssertPdfDocumentChecks_Create_CountNoBound_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a count block without a bound for each count key.

**Expected**: An `InvalidOperationException` saying at least one bound is needed is thrown.

##### FileAssertPdfDocumentChecks_Create_TrueOnlyCheckFalse_ThrowsInvalidOperationException

**Scenario**: `Create` is called with `well-formed: false` and with `text-complete: false`.

**Expected**: An `InvalidOperationException` saying the value must be true is thrown.

##### FileAssertPdfDocumentChecks_Create_ValidFullData_Creates

**Scenario**: `Create` is called with every key and valid values.

**Expected**: An instance that requires the layout is returned.

##### FileAssertPdfDocumentChecks_Apply_AllKeysAbsent_ReportsNothingAndBuildsNoLayout

**Scenario**: `Apply` is called with no key configured on a repaired document.

**Expected**: Nothing is reported, the exit code is 0, and the lazy layout was not created.

##### FileAssertPdfDocumentChecks_FormatPageList_LongList_IsBounded

**Scenario**: `FormatPageList` is called with two pages and with 25 pages.

**Expected**: The first gives `3, 5`; the second names pages 1 to 20 and ends with `and others`.

##### FileAssertPdfDocumentChecks_Apply_Version_ComparesMajorAndMinor

**Scenario**: Documents written as 1.4 and 2.0 are checked against bounds, including equal bounds, a
minimum only, a maximum only, and `1.10`, which is above `1.9` numerically.

**Expected**: A version inside the bounds reports nothing; a lower or higher one reports the matching
"below the minimum" or "exceeds the maximum" message.

##### FileAssertPdfDocumentChecks_Apply_Tagged_ReportsMismatch

**Scenario**: A tagged and an untagged document are checked for `tagged` true and false.

**Expected**: A matching claim reports nothing; a mismatch reports "is not a tagged PDF but is required to
be" or "is a tagged PDF but is required not to be". The layout is never created.

##### FileAssertPdfDocumentChecks_Apply_TaggedWithExistingLayout_Passes

**Scenario**: The tagged check is applied with a layout that was already evaluated.

**Expected**: The check passes, and its answer is the tagged claim of the document, the same as without a layout.

##### FileAssertPdfDocumentChecks_Apply_Encrypted_ReportsMismatch

**Scenario**: A plain, a user-password (opened with the password), and an owner-only document are checked
for `encrypted` true and false.

**Expected**: Plain is not encrypted; both protected documents are; a mismatch reports "is not encrypted
but is required to be" or "is encrypted but is required not to be".

##### FileAssertPdfDocumentChecks_Apply_ConformancePdfaMatching_NoError

**Scenario**: A PDF/A-3B document made by the writer is checked for `3b`, `3B`, and `3`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_ConformancePdfaHandWrittenXmp_NoError

**Scenario**: Documents with hand-written XMP for parts 1 (B), 2 (u), and 4 (F) are checked against
matching claims in either letter case, and part 4 without a level.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_ConformancePdfaDifferent_ReportsClaimedAndExpected

**Scenario**: A PDF/A-3B document is checked for `3a`, `2b`, and `2`.

**Expected**: The message says the document claims PDF/A-3B, not the expected claim.

##### FileAssertPdfDocumentChecks_Apply_ConformanceNoXmp_ReportsNoXmp

**Scenario**: A document without XMP metadata is checked for PDF/A `3b` and PDF/UA 1.

**Expected**: Two failures, each saying the document has no XMP metadata.

##### FileAssertPdfDocumentChecks_Apply_ConformanceMalformedXmp_ReportsUndeterminable

**Scenario**: A document whose XMP stream is not well-formed XML is checked for PDF/A `3b`.

**Expected**: The message says the claim could not be determined because the XMP metadata is not well
formed.

##### FileAssertPdfDocumentChecks_Apply_ConformanceNoClaimInXmp_ReportsNoClaim

**Scenario**: A document whose XMP claims only PDF/UA is checked for PDF/A `3b`.

**Expected**: The message says the document does not claim PDF/A conformance and does not mention missing
XMP metadata.

##### FileAssertPdfDocumentChecks_Apply_ConformancePdfuaMatching_NoError

**Scenario**: A document written with PDF/UA enabled is checked for PDF/UA 1.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_ConformancePdfuaDifferent_ReportsClaimedAndExpected

**Scenario**: A document claiming PDF/UA part 1 is checked for part 2.

**Expected**: The message says the document claims PDF/UA-1, not the expected PDF/UA-2.

##### FileAssertPdfDocumentChecks_Apply_ConformancePdfuaNoClaim_ReportsNoClaim

**Scenario**: A document that claims PDF/A only is checked for PDF/UA 1.

**Expected**: The message says the document does not claim PDF/UA conformance.

##### FileAssertPdfDocumentChecks_Apply_ConformanceBothConfiguredOneFails_ReportsOneError

**Scenario**: A document claiming PDF/A-3B and PDF/UA-1 is checked for `3b` and PDF/UA 2.

**Expected**: Exactly one failure, about PDF/UA.

##### FileAssertPdfDocumentChecks_Apply_Attachments_ComparesCount

**Scenario**: Documents with 0, 1, and 2 attachments are checked against bounds.

**Expected**: A count inside the bounds reports nothing; otherwise the message gives the count and the
violated bound.

##### FileAssertPdfDocumentChecks_Apply_Bookmarks_CountsEveryLevel

**Scenario**: A document with two top-level bookmarks, one with a child, is checked against bounds.

**Expected**: The count is 3, so the nested bookmark counts and the messages state 3.

##### FileAssertPdfDocumentChecks_Apply_FormFields_CountsTerminalFields

**Scenario**: Documents with 0, 2, and 3 form fields, with and without a group node holding the fields, are
checked against bounds.

**Expected**: Only the value-holding fields are counted; the group node does not count.

##### FileAssertPdfDocumentChecks_ApplyCount_Truncated_ReportsCouldNotBeDetermined

**Scenario**: `ApplyCount` is called with a truncation flag and bounds that the count would violate or
satisfy.

**Expected**: Exactly one "could not be fully determined" failure and no minimum or maximum message.

##### FileAssertPdfDocumentChecks_ApplyCount_NotTruncatedWithinBounds_NoError

**Scenario**: `ApplyCount` is called with a complete count inside its bounds.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_BookmarksNestedBeyondLimit_ReportsCouldNotBeDetermined

**Scenario**: A document whose outline is nested 100 levels deep is checked for a bookmark minimum.

**Expected**: PdfKit flags the outline as truncated and the check reports that the count could not be
fully determined.

##### FileAssertPdfDocumentChecks_Apply_WellFormedCleanDocument_NoError

**Scenario**: A clean document is checked for `well-formed`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_WellFormedRepairedDocument_ReportsRepair

**Scenario**: A document with a wrong end-of-file pointer is checked for `well-formed`.

**Expected**: The message says the file structure had to be repaired.

##### FileAssertPdfDocumentChecks_Apply_WellFormedErrorIssue_ReportsIssueMessage

**Scenario**: A document with an unusable page tree is checked for `well-formed`.

**Expected**: The message says the document is not well formed and quotes the error issues.

##### FileAssertPdfDocumentChecks_Apply_WellFormedWarningOnly_NoError

**Scenario**: A document whose only problem is a warning-severity issue is checked for `well-formed`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_DescribeWellFormedProblems_ManyIssues_AreBounded

**Scenario**: The problem text is built for eight issues.

**Expected**: Five issues are quoted, followed by `and 3 more`.

##### FileAssertPdfDocumentChecks_Apply_TextCompleteCleanDocument_NoError

**Scenario**: A document with plain text is checked for `text-complete`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_TextCompleteTruncatedPage_NamesPage

**Scenario**: A document with a page above the letter limit is checked for `text-complete`.

**Expected**: The message names page 1 as containing too much text to analyze fully.

##### FileAssertPdfDocumentChecks_Apply_TextCompleteUnmappedGlyphs_NamesPage

**Scenario**: A document drawn with a font that has no mapping to Unicode is checked for `text-complete`.

**Expected**: The message names page 1 as containing characters that cannot be mapped to text.

##### FileAssertPdfDocumentChecks_Apply_HiddenText_ReportsMismatch

**Scenario**: A document with and without invisible text is checked for `hidden-text` true and false.

**Expected**: A matching result reports nothing; hidden text where it is forbidden is reported with the page
and the reason (`invisible render mode: 6`), and missing hidden text where it is required is reported.

##### FileAssertPdfDocumentChecks_Apply_HiddenTextTruncatedPage_ReportsCouldNotBeDetermined

**Scenario**: A document with a truncated page is checked for `hidden-text` true and false.

**Expected**: The message says hidden text could not be fully determined.

##### FileAssertPdfDocumentChecks_Apply_UndeterminedText_IsNotCountedAsHidden

**Scenario**: A document whose text is drawn under a soft mask, and one under a blend mode the PDF library cannot
evaluate, is checked for `hidden-text` false and true.

**Expected**: The layout statistics show undetermined glyphs and no hidden glyph; `false` passes, and `true`
reports that the document contains no hidden text but is required to.

##### FileAssertPdfDocumentChecks_Apply_PdfaCleanDocument_NoError

**Scenario**: A blank page document that PdfKit wrote as PDF/A-3B is checked for `pdfa-clean: true`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_PdfaCleanPlainDocument_ListsProblems

**Scenario**: A plain document without PDF/A identification is checked for `pdfa-clean: true`.

**Expected**: One failure that says the PDF/A check found issues, and lists them.

##### FileAssertPdfDocumentChecks_Apply_PdfaCleanFalse_WithProblems_NoError

**Scenario**: A plain document is checked for `pdfa-clean: false`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_PdfaCleanFalse_WithoutProblems_ReportsRequiredProblems

**Scenario**: A PDF/A-3B document is checked for `pdfa-clean: false`.

**Expected**: The failure says the PDF/A check found no issues but issues are required.

##### FileAssertPdfDocumentChecks_Apply_PdfaCleanClaimsOtherPart_ReportsCannotBeValidated

**Scenario**: Documents whose XMP metadata claims PDF/A-1B, PDF/A-2U, and PDF/A-4F are checked for
`pdfa-clean` true and false.

**Expected**: One failure for each combination that names the claim and says the document cannot be validated.

##### FileAssertPdfDocumentChecks_Apply_PdfaCleanNoXmp_ReportsMissingIdentification

**Scenario**: A document without XMP metadata is checked for `pdfa-clean: true`.

**Expected**: The check fails with a problem of the checker and does not say that the document cannot be
validated.

##### FileAssertPdfDocumentChecks_Apply_PdfuaCleanDocument_NoError

**Scenario**: A tagged document with a language, a title, and a PDF/UA identification is checked for
`pdfua-clean: true`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_PdfuaCleanPlainDocument_ListsProblems

**Scenario**: A plain document is checked for `pdfua-clean: true`.

**Expected**: One failure that says the PDF/UA check found issues, and lists them.

##### FileAssertPdfDocumentChecks_Apply_PdfuaCleanPageProblem_NamesPage

**Scenario**: A tagged document with a figure that has no alternate text is checked for `pdfua-clean: true`.

**Expected**: The failure names page 1 and the missing alternate description.

##### FileAssertPdfDocumentChecks_Apply_PdfuaCleanFalse_WithErrors_NoError

**Scenario**: A plain document is checked for `pdfua-clean: false`.

**Expected**: No error.

##### FileAssertPdfDocumentChecks_Apply_PdfuaCleanFalse_WithoutErrors_ReportsRequiredErrors

**Scenario**: A clean PDF/UA document is checked for `pdfua-clean: false`.

**Expected**: The failure says the PDF/UA check found no errors but errors are required.

##### FileAssertPdfDocumentChecks_Apply_PdfuaCleanWarningOnly_WritesWarningNotError

**Scenario**: A tagged document whose structure tree is marked as suspect is checked for `pdfua-clean: true`.

**Expected**: The exit code stays zero and the log holds a warning.

##### FileAssertPdfDocumentChecks_Apply_PdfuaCleanClaimsPart2_WritesWarning

**Scenario**: A document whose XMP metadata claims PDF/UA part 2 is checked for `pdfua-clean: false`.

**Expected**: A warning says that the rules of PDF/UA-1 are applied, and there is no error.

##### FileAssertPdfDocumentChecks_Apply_PdfaPdfuaKeysAbsent_RunsNoChecker

**Scenario**: A plain document is checked with a configuration that has neither `pdfa-clean` nor `pdfua-clean`.

**Expected**: No error and no mention of either check.

##### FileAssertPdfDocumentChecks_Create_PdfaCleanBothValues_Creates

**Scenario**: `Create` is called with `true` and with `false` for both keys.

**Expected**: The checks are created and need no layout.

##### FileAssertPdfDocumentChecks_DescribeIssueList_MoreThanFive_AppendsCount

**Scenario**: Eight issue messages are described.

**Expected**: The text quotes the first five and ends with `and 3 more`.

##### FileAssertPdfDocumentChecks_DescribeIssueList_ControlCharacters_Sanitized

**Scenario**: An issue message that contains a line break and a tab is described.

**Expected**: The line break appears as the escape sequence `\n` and the tab as `\t`, so the quoted text is on one
line.

##### FileAssertPdfDocumentChecks_DescribeIssueList_LongMessage_IsTruncated

**Scenario**: An issue message much longer than the bound of a quoted text is described.

**Expected**: The quoted text is cut at the bound and ends in `...`.

##### FileAssertPdfDocumentChecks_DescribeWellFormedProblems_ControlCharacters_AreEscapedAndBounded

**Scenario**: The well-formed problem text is built for issue messages with a line break, a Unicode line separator,
and a very long message.

**Expected**: The control characters and the separator appear as escape sequences, the long message is cut and ends
in `...`, and the whole text is one line.

##### FileAssertPdfDocumentChecks_Apply_ConformanceClaimWithLineFeed_IsEscapedAndBounded

**Scenario**: A document whose hand-written XMP packet states the PDF/A conformance level as `B`, a character
reference for a line feed, and a forged `File 'x' forged` line, with a very long variant, is checked for PDF/A `3a`.
PdfKit returns the line feed raw.

**Expected**: The message about the different claim is one line, the line feed appears as `\n`, the forged text
appears inside the quoted claim and not as a line of its own, and the long claim is cut and ends in `...`.

**Boundary / error path**: Hostile document text in a conformance claim.

##### FileAssertPdfDocumentChecks_Apply_PdfaClaimOfOtherPartWithControlCharacters_IsEscaped

**Scenario**: A document whose XMP claims PDF/A part 1 with a level that contains control characters is checked for
`pdfa-clean`.

**Expected**: The message that the document cannot be validated is one line and shows the control characters as
escape sequences.

**Boundary / error path**: Hostile document text in the claim of another PDF/A part.

##### FileAssertPdfDocumentChecks_PdfKitCore_PdfAChecker_ReportsIssueKinds

**Scenario**: `PdfAChecker.Check` is run on a plain document and on a PDF/A-3B document.

**Expected**: The plain document has issues, including a missing identification, all of error severity;
the PDF/A-3B document has none (PdfKit.Core evidence).

##### FileAssertPdfDocumentChecks_PdfKitCore_PdfUaChecker_ReportsIssuesWithSeverityAndPage

**Scenario**: `PdfUaChecker.Check` is run on a document with a figure without alternate text and on one
with a suspect structure tree.

**Expected**: The figure issue is an error on page index 0, and the suspect tree gives one warning
(PdfKit.Core evidence).

##### FileAssertPdfDocumentChecks_Apply_MultipleFailingChecks_ReportEachOnce

**Scenario**: A repaired, untagged document with invisible text and no attachments is checked for
`tagged`, `attachments`, `hidden-text`, and `well-formed`.

**Expected**: Four failures, one per check.

##### FileAssertPdfDocumentChecks_Apply_MultipleFailingChecks_ReportInFixedOrder

**Scenario**: One document is checked for several checks that it violates at once: at least `version`, `tagged`,
`encrypted`, `conformance`, `attachments`, `bookmarks`, `form-fields`, `hidden-text`, and `well-formed`, and also
`text-complete`, `pdfa-clean`, and `pdfua-clean` where the document can violate them too. The error lines of the log
are read in the order they were written.

**Expected**: The errors appear in the fixed order version, tagged, encrypted, conformance claim, PDF/A problems,
PDF/UA problems, attachments, bookmarks, form fields, text completeness, hidden text, and well-formedness, limited to
the checks the test configured, and each check appears once.

##### FileAssertPdfDocumentChecks_PdfKitLanguage_RoundTripsThroughSaveAndOpen

**Scenario**: A document with its language set is saved and opened again.

**Expected**: The language reads back unchanged (PdfKit.Core evidence).

##### FileAssertPdfDocumentChecks_PdfKitLayout_ReportsTaggedClaimAndStatisticsPerPage

**Scenario**: The layout of a tagged document and of a document with invisible text are analyzed.

**Expected**: The tagged claim is true only for the tagged document, and the page statistics report six
hidden glyphs with the invisible render mode as the reason (PdfKit.Layout evidence).

##### FileAssertPdfDocumentChecks_Create_NoChecks_HasNoChecks

**Scenario**: `Create` is called with an empty `FileAssertPdfData`.

**Expected**: `HasChecks` is false.

##### FileAssertPdfDocumentChecks_Create_AnyDocumentCheck_HasChecks

**Scenario**: `Create` is called once for each kind of document-level check as the only check: `version`,
`tagged`, `encrypted`, `conformance`, `pdfa-clean`, `pdfua-clean`, `attachments`, `bookmarks`, `form-fields`,
`well-formed`, `text-complete`, and `hidden-text`.

**Expected**: `HasChecks` is true for every one.
