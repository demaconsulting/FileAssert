### FileAssertPdfAssert Verification

This document describes the unit-level verification design for the `FileAssertPdfAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertPdfAssert.cs`.

#### Verification Approach

`FileAssertPdfAssert` is verified with unit tests defined in `FileAssertPdfAssertTests.cs`. Tests
generate PDF documents dynamically with PdfKit (`PdfDocument.Create`), write them to temporary
files, and assert on page-count constraints, metadata field assertions, and text content
assertions, including reading order, tagged structure, hyphenated line breaks, page furniture,
truncated pages (a warning, with the text rules still applied), the `Language` metadata field, the
document-level checks sharing one layout, failure isolation (a document that fails when it is read is
reported without throwing, a metadata regular expression that times out is an assertion failure with an
injected short timeout), and encrypted documents (owner
password only and user password, in each encryption scheme PdfKit writes: AES-256, AES-128, and RC4
with 128-bit and 40-bit keys). Passwords come from an injected environment lookup (a dictionary), so
no test changes the process environment; a lookup that throws proves where the environment is not
read. The password tests use throwaway passwords, and they assert that neither the password nor the
text around a reference appears in the log, which is read from the log file of the context. The log
file of the context also receives warnings, so the tests read it to check them.

The options that decide the extracted text are verified without a document: two guard tests compare the
`internal` option objects of the unit with explicit expected values and with the full list of public properties
of the PdfKit option records, so the claim that every option is stated explicitly is checked and not only
written. Hostile exception text is verified through `DescribeFailure` directly, because PdfKit raises no error for
a document that a test can build with its writer.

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
| `EnvironmentTemplate` | Used directly (not mocked); the variable lookup is injected. |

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

##### FileAssertPdfAssert_Create_MetadataInvalidMatchesPattern_ThrowsArgumentException

**Scenario**: `FileAssertPdfAssert.Create` is called with a metadata rule whose `matches` text is not a valid
regular expression (an unterminated group).

**Expected**: An `ArgumentException` (the `RegexParseException` of the regular expression engine, which derives from
it) is thrown, so the pattern is rejected when the unit is created and not when a file is checked.

**Boundary / error path**: Invalid pattern, unwrapped.

##### FileAssertPdfAssert_Run_InvalidFile_WritesError

**Scenario**: `FileAssertPdfAssert.Run` is called with a path that is not a valid PDF file.

**Expected**: Exit code is 1, and the log holds exactly one error that says the file could not be parsed as a PDF
document, with no metadata, page, or text message.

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
break is joined.

##### FileAssertPdfAssert_Run_HyphenatedCompoundBreak_HyphenKept_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a one-page PDF with a paragraph whose first
line ends in `well-` and whose second line starts with `known fact`. A `contains` rule names
`well-known`, and two `does-not-contain` rules name `wellknown` and `well- known`.

**Expected**: All rules pass and exit code is 0, demonstrating that the hyphen of a compound word
broken at its own hyphen is kept.

##### FileAssertPdfAssert_Run_HyphenatedAlphanumericBreak_JoinedWithoutSpace_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on a one-page PDF with a paragraph broken after
`ISO-` (next line starting `9001`) and after `10-` (next line starting `20`). `contains` rules name
`ISO-9001` and `10-20`, and `does-not-contain` rules name `ISO- 9001` and `10- 20`.

**Expected**: All rules pass and exit code is 0, demonstrating that a hyphenated break between
letters and digits, or between digits, is joined without a space.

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

##### FileAssertPdfAssert_LayoutOptions_PinEveryContentOption

**Scenario**: The layout options and the paragraph text options that the unit uses to extract text are compared with
explicit expected values: the pages, mode, region detection, image and artifact handling, heading inference, the
letter limit per page (250,000), the structure coverage threshold (90 percent), the header and footer detection
thresholds, the invisible text, replacement text, hidden text, annotation appearance, contrast, ligature,
normalization, and unmapped glyph options, and the line break, dehyphenation, and hidden text options of the
paragraph text.

**Expected**: Every value equals the expected one, so a change of a PdfKit default or of a value in this unit fails the
test and is a conscious decision.

##### FileAssertPdfAssert_LayoutOptions_CoverEveryPublicProperty

**Scenario**: By reflection, every public property of the PdfKit layout, text extraction, logical reading, word, line,
block, reading-order, header and footer, figure, geometric-region, and block-text option records is looked up in the
table of options that the test pins.

**Expected**: Every property is in the table, and the dehyphenation compound prefixes are the only allowed exception.
A PdfKit update that adds an option fails this test until the option is decided on and pinned.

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
password, with no password configured.

**Expected**: Exit code is non-zero and the error log states that the file could not be parsed as a
PDF document because it is encrypted and requires a password.

**Boundary / error path**: Document that needs a user password.

##### FileAssertPdfAssert_Run_OwnerPasswordOnlyEncryptedPdf_OpensWithoutPassword_NoError

**Scenario**: `FileAssertPdfAssert.Run` is called on an AES-256 encrypted PDF that has an owner
password and an empty user password, with a title and an author, with metadata, page count, and
text rules.

**Expected**: Exit code is 0 and the log is empty, demonstrating that the document opens without a
password and that its encrypted metadata and text can be asserted.

##### FileAssertPdfAssert_Run_UserPasswordPdf_LiteralPassword_NoError

**Scenario**: `Run` is called on an AES-256 PDF with a user password, with the password given
literally, and with metadata, page count, and text rules.

**Expected**: Exit code is 0 and the log is empty.

##### FileAssertPdfAssert_Run_UserPasswordPdf_AllEncryptionSchemes_NoError

**Scenario**: A theory over AES-256, AES-128, RC4 128-bit, and RC4 40-bit; the PDF has a user and an
owner password and `Run` is given the user password. The scheme name is the test data, so no test
name contains a password.

**Expected**: Exit code is 0 and the log is empty for every scheme.

##### FileAssertPdfAssert_Run_OwnerPasswordAsPassword_NoError

**Scenario**: `Run` is given the owner password of a PDF that also has a user password.

**Expected**: Exit code is 0 and the log is empty.

##### FileAssertPdfAssert_Run_UnencryptedPdf_WithPassword_NoError

**Scenario**: `Run` is given a password for a PDF that is not encrypted.

**Expected**: Exit code is 0; the password is ignored.

**Boundary / error path**: Password that is not needed.

##### FileAssertPdfAssert_Run_OwnerPasswordOnlyPdf_WithOwnerPassword_NoError

**Scenario**: `Run` is given the owner password of a PDF that has only an owner password.

**Expected**: Exit code is 0 and the log is empty.

##### FileAssertPdfAssert_Run_UserPasswordPdf_EmptyPassword_TreatedAsNoPassword

**Scenario**: `Run` is given an empty password for a PDF that needs a user password.

**Expected**: Exit code is non-zero and the log says that the document is encrypted and requires a
password, the same as with no password.

**Boundary / error path**: Empty password.

##### FileAssertPdfAssert_Run_UserPasswordPdf_PasswordFromEnvironment_NoError

**Scenario**: The password is `${TEST_PDF_PASSWORD}` and the injected lookup defines that variable
as the user password of the document.

**Expected**: Exit code is 0 and the log is empty.

##### FileAssertPdfAssert_Run_UserPasswordPdf_ReferenceWithSurroundingText_NoError

**Scenario**: The password is `pre-${TEST_PDF_PART}-post`, and the variable holds the middle part
of the document's password.

**Expected**: Exit code is 0; the text around the reference is kept.

##### FileAssertPdfAssert_Run_UserPasswordPdf_EscapedDollarBrace_UsedAsLiteral_NoError

**Scenario**: The document password is the literal text `pw-${LITERAL}`, the configured password is
`pw-$${LITERAL}`, and the injected lookup throws if it is called.

**Expected**: Exit code is 0 and the lookup is never called; the escape gives the literal text.

##### FileAssertPdfAssert_Run_UserPasswordPdf_EmptyVariable_TreatedAsNoPassword

**Scenario**: The password is a reference to a variable that is defined as the empty string, for a
PDF that needs a user password.

**Expected**: Exit code is non-zero and the log says that the document requires a password.

**Boundary / error path**: Defined but empty variable.

##### FileAssertPdfAssert_Run_UserPasswordPdf_UndefinedVariable_WritesErrorNamingVariable

**Scenario**: The password is a reference to a variable that the injected lookup does not define.

**Expected**: Exit code is non-zero and the log says that environment variable
`TEST_PDF_MISSING` is not defined.

**Boundary / error path**: Undefined variable.

##### FileAssertPdfAssert_Create_MalformedPasswordReference_ThrowsInvalidOperationException

**Scenario**: A theory over passwords with an unterminated `${`, a `${` at the end, an empty name, a
name that starts with a digit, and a name with a space or a dash.

**Expected**: `Create` throws `InvalidOperationException` whose message says the reference is
malformed.

**Boundary / error path**: Malformed reference rejected at load time.

##### FileAssertPdfAssert_Create_ValidPasswordReference_CreatesPdfAssert

**Scenario**: `Create` is given a password with a valid reference and a lookup that throws when
called.

**Expected**: An instance is returned and the lookup is never called; the environment is read only
when the assertions run.

##### FileAssertPdfAssert_Run_UserPasswordPdf_NoPassword_WritesErrorWithHint

**Scenario**: `Run` is called on a PDF that needs a user password, with no password configured.

**Expected**: Exit code is non-zero and the log says that the document requires a password and names
the `password` option.

##### FileAssertPdfAssert_Run_UserPasswordPdf_WrongPassword_WritesIncorrectPasswordError

**Scenario**: `Run` is given a password that matches neither the user nor the owner password.

**Expected**: Exit code is non-zero and the log says that the password is incorrect, not that a
password is required.

##### FileAssertPdfAssert_Run_OwnerOnlyPdf_WrongPassword_IsReportedIncorrect

**Scenario**: `Run` is given a password that is not the owner password to a PDF that has only an owner password (an
empty user password).

**Expected**: Exit code is non-zero and the log says that the password is incorrect, so a configured password that
matches neither password is reported also when the document would open without one, and it contains the wrong
password nowhere.

**Boundary / error path**: Wrong password for an owner-only document.

##### FileAssertPdfAssert_Run_UserPasswordPdf_PasswordFailuresAreDistinct_NoSecretInLog

**Scenario**: A theory over the four encryption schemes; each document is read once with no password
and once with a wrong password.

**Expected**: The first log says a password is required, the second says it is incorrect, and
neither contains the document's password or the wrong password. This is the evidence that PdfKit
tells the two failures apart for every scheme.

##### FileAssertPdfAssert_Run_WrongPassword_LogDoesNotContainPassword

**Scenario**: The wrong password comes from an environment variable, and the document has its own
password.

**Expected**: The run fails and the log contains neither the configured nor the document's password.

##### FileAssertPdfAssert_Run_UndefinedVariable_LogDoesNotContainPasswordText

**Scenario**: The password is `prefix-secret-15-${TEST_PDF_GONE}-suffix` and the variable is not
defined.

**Expected**: The log names the variable and contains none of the text around the reference.

##### FileAssertPdfAssert_Create_MalformedPasswordReference_MessageOmitsPasswordText

**Scenario**: `Create` is given a password with secret text before a malformed reference.

**Expected**: The exception message contains neither the secret text nor the text of the reference.

##### FileAssertPdfAssert_Run_ValidPassword_LogIsEmpty

**Scenario**: `Run` opens a document with the right password.

**Expected**: Exit code is 0 and the log is empty.

##### FileAssertPdfAssert_Run_MetadataLanguage_Matches_NoError

**Scenario**: A document with its language set to `en-US` is asserted with a `Language` metadata rule
that matches `^en`.

**Expected**: Exit code is 0 and the log is empty.

##### FileAssertPdfAssert_Run_MetadataLanguage_NotSet_WritesError

**Scenario**: A document without a language is asserted with a `Language` metadata `contains` rule.

**Expected**: Exit code is 1 and the log says the `Language` metadata does not contain the text.

##### FileAssertPdfAssert_Run_MetadataMatchesRule_RegexTimesOut_WritesErrorAndContinues

**Scenario**: `Create` is given a regex timeout of 50 milliseconds. A `Title` `matches` rule with a
catastrophically backtracking pattern runs against a 41-character title, followed by a second rule that
fails.

**Expected**: Exit code is 1; the log says the first regular expression timed out and also reports the
second rule, so the remaining rules still run.

##### FileAssertPdfAssert_Run_TextMatchesRule_RegexTimesOut_WritesErrorAndContinues

**Scenario**: `Create` is given a regex timeout of 50 milliseconds. A body text `matches` rule with a
catastrophically backtracking pattern runs against a 41-character page text, followed by a `contains` rule that
fails.

**Expected**: Exit code is 1; the log says the first rule could not be evaluated (the timeout reaches the shared
text rules) and also reports the second rule, so the remaining rules still run.

##### FileAssertPdfAssert_RunDocumentAssertions_DisposedDocument_WritesErrorAndRunContinues

**Scenario**: A document that was disposed (so every read throws `ObjectDisposedException`) is passed to
`RunDocumentAssertions`, and then a good file is run with the same context.

**Expected**: The call does not throw; the log has exactly one failure, "could not be fully checked:
ObjectDisposedException", for the broken file; the good file adds no failure.

##### FileAssertPdfAssert_RunDocumentAssertions_FailureOnProtectedDocument_LogOmitsPassword

**Scenario**: A password-protected document opened with its password is disposed and passed to
`RunDocumentAssertions` with that password configured.

**Expected**: The failure is reported and the log does not contain the password.

##### FileAssertPdfAssert_DescribeFailure_PdfException_IncludesTypeAndMessage

**Scenario**: `DescribeFailure` is called with a `PdfFormatException`.

**Expected**: The text is the type name, a colon, and the message.

##### FileAssertPdfAssert_DescribeFailure_ControlCharacters_AreEscaped

**Scenario**: `DescribeFailure` is called with an exception whose message contains a line feed, a carriage return,
and a forged `File 'x' ...` line, and with one whose message is very long.

**Expected**: The text is a single line in which the control characters appear as escape sequences, and the long
message is cut to the bound of `MessageText.Sanitize`.

**Boundary / error path**: Hostile exception text.

##### FileAssertPdfAssert_Create_InvalidDocumentCheck_ThrowsInvalidOperationException

**Scenario**: `Create` is given data with a malformed `version` bound.

**Expected**: An `InvalidOperationException` is thrown, so the document checks are validated by `Create`.

##### FileAssertPdfAssert_Run_DocumentChecksWithTextRules_SharedLayout_NoError

**Scenario**: A tagged document with invisible text is asserted with `tagged`, `hidden-text: true`,
`text-complete`, `well-formed`, and a text rule.

**Expected**: Exit code is 0 and the log is empty: the checks and the text rules read one shared layout.

##### FileAssertPdfAssert_Run_OnlyDocumentChecks_NoTextWork_NoWarning

**Scenario**: A document with a page above the text analysis limit is asserted with `attachments` and
`encrypted` only.

**Expected**: Exit code is 0 and the log is empty: no text analysis ran, so there is no truncation warning.

##### FileAssertPdfAssert_Run_TextCompleteOnOversizedPage_WritesError

**Scenario**: The same oversized document is asserted with `text-complete`.

**Expected**: Exit code is 1 and the log says the text is not complete.

##### FileAssertPdfAssert_Run_SignatureChecks_ValidSignedPdf_NoError

**Scenario**: A document signed with a certificate created for the test is asserted with `signatures` `count`,
`valid`, `trusted`, and `covers-whole-file`, with a chain policy that trusts that certificate injected.

**Expected**: Exit code is 0 and the entry was opened twice: once for the document, once for the signatures.

##### FileAssertPdfAssert_Run_SignatureChecks_TamperedPdf_WritesError

**Scenario**: A signed document with a byte changed inside the signed range is asserted with `valid`.

**Expected**: Exit code is 1 and the log says the signatures are not valid.

##### FileAssertPdfAssert_Run_SignatureChecks_UntrustedSignedPdf_WritesError

**Scenario**: A self-signed document is asserted with `valid` and `trusted` under the default policy.

**Expected**: Exit code is 1 and the log says the signatures are not trusted, but not that they are not valid.

##### FileAssertPdfAssert_Run_NoSignaturesKey_EntryOpenedOnce

**Scenario**: A signed document is asserted with a page count only.

**Expected**: Exit code is 0 and the entry was opened once, so the signatures were not read.

##### FileAssertPdfAssert_Run_SignatureChecks_EntryOpenedTwice_PasswordPdf_NoError

**Scenario**: An encrypted document without signatures is asserted with its password and a `count` maximum of 0.

**Expected**: Exit code is 0 and the entry was opened twice, so the password also opened the second read.

##### FileAssertPdfAssert_RunSignatureChecks_OpenThrows_WritesCouldNotBeChecked_OtherChecksUnaffected

**Scenario**: `RunDocumentAssertions` is called, then `RunSignatureChecks` with an entry that cannot be opened.

**Expected**: The log has one failure that says the signatures could not be checked and names the exception,
and no failure about the document checks.

##### FileAssertPdfAssert_RunSignatureChecks_Failure_NoPasswordInLog

**Scenario**: `RunSignatureChecks` is given an encrypted document and a wrong password.

**Expected**: The log says the signatures could not be checked and names the password exception by its code;
it contains neither password.

##### FileAssertPdfAssert_Run_SignatureChecks_NonPdf_WritesParseErrorOnly

**Scenario**: A file that is not a PDF is asserted with `valid`.

**Expected**: The log has the parse error only, there is no message about signatures, and the entry was opened
once.

##### FileAssertPdfAssert_Run_FileOverSizeLimit_WritesLimitErrorOnce

**Scenario**: A synthetic file of one byte more than the small PDF limit (8 KiB) is asserted, with `pages` and
`signatures` configured, through a container that counts how often the entry is opened.

**Expected**: Exit code is 1; the log holds `could not be read: The PDF file exceeds the fixed limit of 8,192 bytes`
once, no parse error and no signature message, and the entry was opened once.

**Boundary / error path**: One byte beyond the limit.

**Requirement coverage**: `FileAssert-FileAssertPdfAssert-SizeLimit`.

##### FileAssertPdfAssert_Run_ZipEntryOverSizeLimit_WritesLimitError

**Scenario**: An in-memory archive holds one `inner.pdf` entry of 8,193 zero bytes (it compresses to almost nothing),
and the entry is asserted with the small limits.

**Expected**: Exit code is 1 and the log names the entry and the limit (`The PDF file exceeds the fixed limit of 8,192
bytes`), with no parse error.

**Requirement coverage**: `FileAssert-FileAssertPdfAssert-SizeLimit`.

##### FileAssertPdfAssert_Run_FileAtSizeLimit_IsAcceptedAndOneByteLessIsRejected

**Scenario**: A real PDF is asserted as a file and as an archive entry with a limit equal to its size, and as a file
with a limit one byte smaller.

**Expected**: Exit code 0 for both runs at the limit; exit code 1 with `exceeds the fixed limit of` for the smaller
limit.

**Boundary / error path**: Exactly at the limit, and one byte over.

**Requirement coverage**: `FileAssert-FileAssertPdfAssert-SizeLimit`.

##### FileAssertPdfAssert_RunSignatureChecks_OverSizeLimit_WritesLimitError

**Scenario**: `RunSignatureChecks` is given a stream of one byte more than the small limit, and an endless stream
that reports no length.

**Expected**: Each gives `PDF signatures could not be checked: The PDF file exceeds the fixed limit of 8,192 bytes`
and the exit code is 1: the second read is bounded by counting the bytes read.

**Requirement coverage**: `FileAssert-FileAssertPdfAssert-SizeLimit`.

##### FileAssertPdfAssert_Run_SignatureChecks_FileAtSizeLimit_NoError

**Scenario**: A real unsigned PDF is asserted with a `signatures` count maximum of 0 and a limit equal to its size.

**Expected**: Exit code is 0: both reads accept a file exactly at the limit.

**Requirement coverage**: `FileAssert-FileAssertPdfAssert-SizeLimit`.

##### FileAssertPdfAssert_Create_NoChecks_ThrowsInvalidOperationException

**Scenario**: `FileAssertPdfAssert.Create` is called with an empty `FileAssertPdfData`.

**Expected**: An `InvalidOperationException` with the message `PDF assertion must specify at least one check,
such as 'pages', 'metadata', 'text', or 'well-formed'`.

##### FileAssertPdfAssert_Create_PasswordOnly_ThrowsInvalidOperationException

**Scenario**: `Create` is called with data that sets only a `Password`.

**Expected**: The same `InvalidOperationException`, and the message does not contain the password: a password
opens the document but is not a check.

**Boundary / error path**: The block that opens the file and checks nothing.

##### FileAssertPdfAssert_Create_SingleCheck_CreatesPdfAssert

**Scenario**: A theory with one row for each kind of check as the only check of the block: `metadata`, `pages`,
`text`, `version`, `tagged`, `encrypted`, `conformance`, `pdfa-clean`, `pdfua-clean`, `signatures`, `attachments`,
`bookmarks`, `form-fields`, `well-formed`, `text-complete`, and `hidden-text`.

**Expected**: An instance is created for every row, so no kind of check is mistaken for "no check".

##### FileAssertPdfAssert_Create_EmptyList_ThrowsInvalidOperationException

**Scenario**: A theory with an empty `metadata` list and with an empty `text` list, each beside a real check.

**Expected**: An `InvalidOperationException` with the message `PDF 'metadata' must specify at least one rule` or
`PDF 'text' must specify at least one rule`.

##### FileAssertPdfAssert_Create_PagesWithoutBound_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a `pages` block that has neither `Min` nor `Max`.

**Expected**: An `InvalidOperationException` with the message `PDF 'pages' must specify at least one of 'min' or
'max'`.

##### FileAssertPdfAssert_Create_MetadataEmptyValue_ThrowsInvalidOperationException

**Scenario**: A theory with a metadata rule whose `Contains` is an empty string, and one whose `Matches` is an
empty string.

**Expected**: An `InvalidOperationException` with the message `PDF metadata rule for field 'Title' must not have
an empty 'contains' or 'matches'`.
