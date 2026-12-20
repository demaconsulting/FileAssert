## PdfKit.Core Verification

This document provides the verification evidence for the PdfKit.Core OTS software item.
Requirements for this OTS item are defined in the PdfKit.Core OTS Software Requirements document.

### Required Functionality

PdfKit.Core is the PDF reading and writing library used by FileAssert. FileAssert reads PDF
documents under test for `pdf:` assertions, and requires opening a document from a stream, the page
count, the document metadata, the version, the language, the tagged claim, the XMP conformance
identification, the encryption status, the attachments, the bookmarks, the form fields, the repair
status and issues, the PDF/A-3 and PDF/UA problem checkers, and the detection of files that are not
valid PDF documents (every PDF failure deriving from the one `PdfException` type) and of documents
that need a user password. A document with only an owner password must open, and a document with a
user password must open when given that password or the owner password. A password given for a
document that is not encrypted is ignored. The missing-password and incorrect-password failures
must have different failure codes. PdfKit.Core also creates PDF documents (including tagged and
encrypted ones) for the `FileAssert_Pdf` self-validation test and for the test fixtures.

### Verification Approach

PdfKit.Core is verified mostly indirectly through FileAssert's own test suite. Most scenarios name a
FileAssert test that exercises PdfKit.Core through the PDF assertion pipeline (the `FileAssertPdfAssert`
and `FileAssertZipAssert` tests and the `Validation` test); a few run FileAssert's document-check unit
directly against documents that PdfKit.Core wrote, or call PdfKit.Core directly to pin a behavior of
the library that the pipeline does not show on its own (the `PdfKitCore_*` tests of the OTS test
class, the language pin, and the PDF/A and PDF/UA checker pins). `Program_IsExpectedError_ExpectedFailure_ReturnsTrue`
does not touch the library: it shows that FileAssert's classification of an expected failure relies
on the `PdfException` base type. Every scenario records its result in a TRX file. A passing CI run
for all scenarios constitutes evidence that the requirement is satisfied.

### Test Environment

The standard `dotnet test` runner on the supported .NET runtimes (net10.0, net11.0); no
additional environment setup is required.

### Acceptance Criteria

N/A - Acceptance criteria are managed at the system integration level. This OTS item is considered
verified when the test scenarios that exercise its functionality pass in the CI pipeline.

### Test Scenarios

#### PdfKitCore_Open_ValidDocument_OpensWithoutException

**Scenario**: The OTS pin test opens a one-page document, built in memory, from a stream the way FileAssert
does, without a password; this is the control for the refusal scenarios below.

**Expected**: The document opens without an exception. The test passes and the result appears in the TRX
output.

#### FileAssertPdfAssert_Run_ValidPdf_PageCountSatisfied_NoError

**Scenario**: FileAssert opens a valid PDF with PdfKit.Core and asserts a page count that is
satisfied.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertZipAssert_Run_EntryPdfMatchesConstraint_NoError

**Scenario**: FileAssert opens a PDF stored as an archive entry; the entry stream is not seekable,
and PdfKit.Core reads it directly.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_ValidPdf_TooFewPages_WritesError

**Scenario**: FileAssert reads the page count of a valid PDF via PdfKit.Core and reports an error
when the document has fewer pages than the configured minimum.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_ValidPdf_TooManyPages_WritesError

**Scenario**: FileAssert reads the page count of a valid PDF via PdfKit.Core and reports an error
when the document has more pages than the configured maximum.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MetadataContainsRule_TitleMatches_NoError

**Scenario**: FileAssert reads PDF metadata via PdfKit.Core and asserts that the title contains an
expected value.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MetadataContainsRule_AuthorField_NoError

**Scenario**: FileAssert reads PDF metadata via PdfKit.Core and asserts that the author contains an
expected value.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MetadataMatchesRule_Matches_NoError

**Scenario**: FileAssert reads PDF metadata via PdfKit.Core and confirms that a `matches` regex rule
is satisfied by the field value.

**Expected**: The test passes and the result appears in the TRX output.

#### PdfKitCore_Open_NonPdfInput_ThrowsPdfException

**Scenario**: The OTS pin test opens three inputs that are not PDF documents: a text, no bytes at all, and a
PDF header without a body.

**Expected**: Each one is refused with an exception of the `PdfException` family; none is opened as an
empty or repaired document. The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_InvalidFile_WritesError

**Scenario**: FileAssert attempts to open a text file with a page-count constraint; PdfKit.Core raises a
parse error that FileAssert reports.

**Expected**: The exit code is 1, the log holds the message that the file could not be parsed as a PDF
document, and nothing else is written, so the page-count constraint was not applied to an opened document.
The test passes and the result appears in the TRX output.

#### PdfKitCore_Exceptions_PdfFailures_ShareOneBaseType

**Scenario**: The OTS pin test refuses input that is not a PDF, and a document that needs a user password
opened without it, and checks the exception types of the PdfKit.Core family.

**Expected**: The exception for the input that is not a PDF derives from `PdfException`, the password
exception is a `PdfPasswordException` that derives from `PdfException`, and `PdfFormatException`,
`PdfPasswordException`, and `PdfUnsupportedFeatureException` all derive from `PdfException`. The test passes
and the result appears in the TRX output.

#### Program_IsExpectedError_ExpectedFailure_ReturnsTrue

**Scenario**: The PdfKit.Core exception types (`PdfFormatException`, `PdfPasswordException`,
`PdfUnsupportedFeatureException`) are classified as expected failures, so a PDF failure raised after
the document was opened is reported as a plain error. The scenario shows FileAssert's reliance on the
`PdfException` base type, not a behavior of the library.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_EncryptedPdf_WritesError

**Scenario**: FileAssert attempts to open an AES-256 encrypted PDF that needs a user password, created
by PdfKit.Core; PdfKit.Core raises a password exception that FileAssert reports with a clear message.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_OwnerPasswordOnlyEncryptedPdf_OpensWithoutPassword_NoError

**Scenario**: FileAssert opens an AES-256 encrypted PDF that has only an owner password; PdfKit.Core
opens it without a password and the encrypted metadata, page count, and text are read.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_OwnerPasswordAsPassword_NoError

**Scenario**: FileAssert opens an encrypted PDF that has a user password and a different owner password,
passing the owner password to PdfKit.Core as the `password` option.

**Expected**: PdfKit.Core opens the document with the owner password and the encrypted metadata, page count,
and text are read. The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_UnencryptedPdf_WithPassword_NoError

**Scenario**: FileAssert opens a PDF that is not encrypted with a `password` option configured, so PdfKit.Core
is given a password for a document that does not need one.

**Expected**: PdfKit.Core ignores the password and opens the document, and the encrypted-document assertions
of the test (metadata, page count, and text) pass with no error. The test passes and the result appears in the
TRX output.

#### FileAssertPdfAssert_Run_UserPasswordPdf_AllEncryptionSchemes_NoError

**Scenario**: FileAssert opens PDF documents with a user password, created by PdfKit.Core with AES-256,
AES-128, RC4 128-bit, and RC4 40-bit encryption, passing the user password to PdfKit.Core; the
encrypted metadata, page count, and text are read.

**Expected**: The test passes for every scheme and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_UserPasswordPdf_WrongPassword_WritesIncorrectPasswordError

**Scenario**: FileAssert opens an AES-256 encrypted PDF with a password that is not its user or owner
password; PdfKit.Core raises a password exception whose failure code is the incorrect-password code,
and FileAssert reports that the password is incorrect.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_UserPasswordPdf_PasswordFailuresAreDistinct_NoSecretInLog

**Scenario**: For each of the four encryption schemes, FileAssert opens an encrypted PDF once without a
password and once with a wrong password; PdfKit.Core raises the missing-password failure for the first
and the incorrect-password failure for the second, so FileAssert can name each.

**Expected**: The test passes for every scheme and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_TaggedPdf_StructureOrderAndParagraphs_NoError

**Scenario**: FileAssert creates a tagged PDF with the PdfKit.Core structure builder, which the
test fixture needs to check how tagged pages are read.

**Expected**: The test passes and the result appears in the TRX output.

#### Validation_Run_WithSilentContext_LogContainsFileAssertPdf

**Scenario**: The `FileAssert_Pdf` self-validation test creates a PDF file with PdfKit.Core, with a
title and body text, and FileAssert asserts both.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_Version_ComparesMajorAndMinor

**Scenario**: FileAssert reads the effective version of documents written as PDF 1.4 and 2.0 from PdfKit.Core and
compares it with bounds.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_PdfKitLanguage_RoundTripsThroughSaveAndOpen

**Scenario**: A document with its language set is saved and opened again; PdfKit.Core returns the language.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MetadataLanguage_Matches_NoError

**Scenario**: FileAssert reads the language of a document from PdfKit.Core and a regular expression matches it.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_Run_MetadataLanguage_NotSet_WritesError

**Scenario**: FileAssert reads the language of a document without one; PdfKit.Core returns null and does not throw.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_Tagged_ReportsMismatch

**Scenario**: FileAssert reads the tagged claim of a tagged document and of an untagged document from the PdfKit.Core
structure tree.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_ConformancePdfaMatching_NoError

**Scenario**: FileAssert reads the PDF/A part and level from the XMP metadata of a PDF/A-3B document written by
PdfKit.Core.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_ConformancePdfaHandWrittenXmp_NoError

**Scenario**: FileAssert reads the PDF/A part and level (in the case stored) from hand-written XMP metadata for parts 1,
2, and 4.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_ConformancePdfuaMatching_NoError

**Scenario**: FileAssert reads the PDF/UA part from the XMP metadata of a document written with PDF/UA enabled.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_ConformanceNoXmp_ReportsNoXmp

**Scenario**: PdfKit.Core returns no XMP information for a document without a metadata stream.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_ConformanceMalformedXmp_ReportsUndeterminable

**Scenario**: PdfKit.Core reports XMP information that is not well formed for a metadata stream that is not XML.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_Encrypted_ReportsMismatch

**Scenario**: PdfKit.Core reports a plain document as not encrypted and a user-password document (opened with its
password) and an owner-only document as encrypted.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_Attachments_ComparesCount

**Scenario**: PdfKit.Core reports the number of embedded files of documents with none, one, and two attachments.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_Bookmarks_CountsEveryLevel

**Scenario**: PdfKit.Core reports a total outline count of three for two top-level bookmarks, one with a child.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_BookmarksNestedBeyondLimit_ReportsCouldNotBeDetermined

**Scenario**: PdfKit.Core flags an outline nested beyond its reading limit as truncated.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_FormFields_CountsTerminalFields

**Scenario**: PdfKit.Core reports the terminal fields of a form built from low-level objects and does not count a group
node.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_TextCompleteUnmappedGlyphs_NamesPage

**Scenario**: FileAssert creates a page drawn with a font that PdfKit.Core builds from low-level objects and that
maps no glyph to text, which the test fixture needs to check the text-complete check.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_WellFormedCleanDocument_NoError

**Scenario**: PdfKit.Core reports a clean document as not repaired with no error-severity issues.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_WellFormedRepairedDocument_ReportsRepair

**Scenario**: PdfKit.Core reports a document with a wrong end-of-file pointer as repaired.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_WellFormedErrorIssue_ReportsIssueMessage

**Scenario**: PdfKit.Core reports error-severity issues, with messages, for a document whose page tree is unusable.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_WellFormedWarningOnly_NoError

**Scenario**: PdfKit.Core reports only a warning-severity issue for a page whose contents is not a stream.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_PdfKitCore_PdfAChecker_ReportsIssueKinds

**Scenario**: PdfKit.Core checks a plain document and a document it wrote as PDF/A-3B against its PDF/A-3
profile.

**Expected**: The plain document has issues, including a missing identification, all of error severity;
the PDF/A-3B document has none. The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_PdfaCleanPlainDocument_ListsProblems

**Scenario**: FileAssert runs the PdfKit.Core PDF/A checker on a plain document and lists the issues it
returns.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_PdfKitCore_PdfUaChecker_ReportsIssuesWithSeverityAndPage

**Scenario**: PdfKit.Core checks a document with a figure that has no alternate text and a document whose
structure tree is marked as suspect.

**Expected**: The figure issue has error severity and page index 0, and the suspect tree gives one issue of
warning severity. The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_PdfuaCleanPageProblem_NamesPage

**Scenario**: FileAssert runs the PdfKit.Core PDF/UA checker on a tagged document with a figure that has
no alternate text and names the page of the issue.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_PdfaCleanDocument_NoError

**Scenario**: FileAssert creates a blank-page document with the PdfKit.Core PDF/A-3B identification, which
the test fixture needs to check the PDF/A problem check.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_PdfuaCleanDocument_NoError

**Scenario**: FileAssert creates a tagged document with a language, a title, and the PdfKit.Core PDF/UA
identification, which the test fixture needs to check the PDF/UA problem check.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfDocumentChecks_Apply_HiddenText_ReportsMismatch

**Scenario**: FileAssert creates a document with invisible text through the PdfKit.Core content builder, which the test
fixture needs to check hidden text.

**Expected**: The test passes and the result appears in the TRX output.
