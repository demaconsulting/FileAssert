## Modeling Subsystem Verification

This document describes the subsystem-level verification design for the `Modeling` subsystem. It
defines the integration test approach, subsystem boundary, mocking strategy, and test scenarios
that together verify the `Modeling` subsystem requirements.

### Verification Approach

The `Modeling` subsystem is verified by integration tests defined in `ModelingTests.cs`. Each test
exercises the assertion execution pipeline — creating a `FileAssertTest`, resolving file patterns,
evaluating constraints, and reporting results through a real `Context`. All asserters and
`FileAssertFile` now accept `IContext` and `IFileContainer`, which are satisfied by the real
`Context` and `DirectoryFileContainer` implementations at the subsystem level. The password tests
build encrypted PDFs with PdfKit and take the password from a real environment variable with a
unique name, which is set and removed inside the test; this is safe because every test class is in
the sequential collection.

### Dependencies and Mocking Strategy

All collaborators at the subsystem boundary use their real implementations. Temporary directories
are used for test files so that tests remain isolated.

### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner against
the .NET runtime specified by the build matrix. No special hardware, peripherals, or
environment configuration is required beyond the standard build toolchain.

### Acceptance Criteria

The Modeling subsystem verification passes when all test scenarios listed in
this document execute and pass in the CI pipeline without any test failures, unexpected
exceptions, or assertion errors. Each named scenario must pass on all supported runtime
and platform combinations.

### Test Scenarios

The following integration test scenarios are defined in `ModelingTests.cs`.

#### Modeling_ExecuteChain_PassesWhenAllConstraintsMet

**Scenario**: A `FileAssertTest` is created with a configuration where all file pattern, count,
and content constraints are satisfied by the test files in a temporary directory.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_ExecuteChain_ReportsFailuresThroughContext

**Scenario**: A `FileAssertTest` is created with a configuration where at least one constraint
is not satisfied.

**Expected**: Errors are written to the context; exit code is non-zero.

#### Modeling_NoMatchingFiles_PatternMatchesNothing_ReportsError

**Scenario**: A `FileAssertTest` is created with a pattern that declares no `min`, `max`, or `count`
and is run against an empty directory.

**Expected**: `Error: pattern '<pattern>' in test '<name>' matched no files` is written to the context;
exit code is 1.

#### Modeling_NoMatchingFiles_ZipEntryPatternMatchesNothing_ReportsError

**Scenario**: A `FileAssertTest` has a `zip:` block whose entry pattern declares no `min`, `max`, or
`count` and matches nothing in the archive.

**Expected**: The message names the pattern, the test, and the archive; exit code is 1.

#### Modeling_MultiKeyRule_TextAndPdfText_ThrowsInvalidOperationException

**Scenario** (negative): `FileAssertTest.Create` is called with a rule that sets two keys (`contains` and
`matches`), once with the rule in `text`, once in `pdf.text`, and once in the `text` of an entry of a `zip:`
block.

**Expected**: Each call throws an `InvalidOperationException` whose message contains `Rule must specify only
one key, but specifies 'contains' and 'matches'`, wherever the rule is declared.

#### Modeling_NoMatchingQueries_AllKinds_ReportError

**Scenario**: A `FileAssertTest` has one `xml`, `html`, `json`, and `yaml` query, each for something absent from
its document and each declaring none of `count`, `min`, and `max`. The test is run, then run again with
`count: 0` on every query.

**Expected**: The first run exits with code 1 and its log names each query (`query '<query>' matched nothing`);
the second run exits with code 0.

#### Modeling_NoCheckSections_AreRejected

**Scenario** (negative): `FileAssertTest.Create` is called with one file entry for each section that would check
nothing: a `pdf` block with only a password, a `pdf.pages` block with no bound, an empty `text`, `xml`, `html`,
`json`, or `yaml` list, and a text rule with `contains: ""`.

**Expected**: Each call throws an `InvalidOperationException` whose message names what is missing, for example
`PDF assertion must specify at least one check`, `PDF 'pages' must specify at least one of 'min' or 'max'`,
`Text assertion must specify at least one rule`, and `Rule 'contains' must not be empty`.

#### Modeling_FileTypeParsing_InvalidXml_ReportsParseError

**Scenario**: A `FileAssertFile` with an XML assertion is configured to evaluate a file that is
not valid XML.

**Expected**: An error is written to the context; exit code is non-zero.

#### Modeling_FileTypeParsing_ValidPdf_ParsesAndAppliesPageCount_NoError

**Scenario**: A `FileAssertFile` with a `pdf:` assertion is configured against a generated
single-page PDF. The subsystem parses the file as a PDF (a file-type parse distinct from a query
assertion) and applies a page-count constraint.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_PasswordProtectedPdf_PasswordFromEnvironment_OpensAndAsserts_NoError

**Scenario**: A `FileAssertFile` with a `pdf:` assertion is configured against an AES-256 encrypted
PDF. Its `password` refers to a unique environment variable that the test sets in the real process
environment (the test collection is sequential) and removes in a `finally` block. Metadata and text
rules are applied.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_PasswordProtectedPdf_ZipEntry_OpensAndAsserts_NoError

**Scenario**: A zip archive holds an encrypted PDF, and a `zip:` assertion applies a `pdf:` assertion
with an environment-variable password to the entry.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_PasswordProtectedPdf_WrongPassword_ReportsFailureWithoutPassword

**Scenario**: An encrypted PDF is asserted with a wrong literal password, and the log file of the
context is read.

**Expected**: Exit code is 1, the log says that the password is incorrect, and the log contains
neither the configured nor the document's password.

#### Modeling_PdfDocumentChecks_FileAssertFile_AppliesChecks_NoError

**Scenario**: A `FileAssertFile` with a `pdf:` assertion that declares `version`, `tagged`, `encrypted`,
`conformance`, `bookmarks`, `well-formed`, and a `Language` metadata rule is run against a generated
PDF/A-3B document with a language and a bookmark.

**Expected**: Exit code is 0.

#### Modeling_PdfConformanceChecks_FileAssertFile_AppliesChecks_NoError

**Scenario**: A `FileAssertFile` with a `pdf:` assertion that declares `pdfa-clean: true` and
`pdfua-clean: false` is run against a generated blank-page PDF/A-3B document.

**Expected**: Exit code is 0.

#### Modeling_PdfSignatureChecks_FileAssertFile_AppliesChecks_NoError

**Scenario**: A `FileAssertFile` with a `pdf:` assertion that declares `signatures` with a `count` of one,
`valid`, and `covers-whole-file` is run against a generated PDF that is signed with a certificate created for
the test.

**Expected**: Exit code is 0.

#### Modeling_PdfSignatureChecks_TamperedSignature_FailsOnlyThatFile_OtherFilesChecked

**Scenario**: Three signed PDFs are matched by one pattern with `valid`; the first and the last have a byte
changed inside the signed range and the one between is intact. The log file of the context is read.

**Expected**: Exit code is 1, the log names the first and the last file (so the run went on after the first
failure) and does not name the one in the middle.

#### Modeling_PdfCheckFailure_FailsOnlyThatFile_OtherFilesChecked

**Scenario**: Three PDFs are matched by one pattern with an `attachments` minimum of 1; the first and the
last have no attachment and the one between has one. The log file of the context is read.

**Expected**: Exit code is 1, the log names the first and the last file (so the run went on after the first
failure) and does not name the one in the middle.

#### Modeling_QueryAssertions_XmlQueryMeetsCount_NoError

**Scenario**: A `FileAssertFile` with an XML XPath assertion is configured and a valid XML file
satisfying the query and count constraints is provided.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_QueryAssertions_HtmlQueryMeetsCount_NoError

**Scenario**: A `FileAssertFile` with an `html:` XPath assertion is configured and a valid HTML file
satisfying the node-count constraint is provided.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_QueryAssertions_YamlQueryMeetsCount_NoError

**Scenario**: A `FileAssertFile` with a `yaml:` dot-notation assertion is configured and a valid
YAML file satisfying the count constraint is provided.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_QueryAssertions_JsonQueryMeetsCount_NoError

**Scenario**: A `FileAssertFile` with a `json:` dot-notation assertion is configured and a valid
JSON file satisfying the count constraint is provided.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_ZipEntryContentAssertions_TextContentPassesWhenConstraintsMet

**Scenario**: A `FileAssertTest` is configured with a zip archive pattern and a `zip: files:` block
matching a text entry with a `text: contains:` rule. The zip archive in the temporary directory
contains the entry with content that satisfies the constraint.

**Expected**: No errors are written to the context; exit code is 0.

#### Modeling_ZipEntryContentAssertions_FailureReportsWithBreadcrumbs

**Scenario**: A `FileAssertTest` is configured with a zip archive pattern and a `text: contains:`
rule that the zip entry content does not satisfy. The context is created with a log file to capture
error messages.

**Expected**: An error is written to the context; exit code is non-zero; the error message in the
log file contains both the zip filename and the entry name as breadcrumbs.

#### Modeling_FileFailure_CorruptZipEntry_FailsThatFileOnly_OthersStillChecked

**Scenario**: A `FileAssertTest` holds two file assertions: the first checks an archive whose only entry has a
damaged local file header, the second checks a healthy file with a rule it does not satisfy.

**Expected**: `Run` does not throw; the test's failure header (`Test 'Mixed' failed`) is written first, then exactly two
errors: the damaged entry could not be read as text
(with the reason), then the healthy file's own rule failure, proving the later file was still checked; no message
carries the unexpected-failure marker.

#### Modeling_HostileContent_DeepAndMalformedInputs_FailCleanly

**Scenario**: A `FileAssertTest` holds five file assertions over an entity-expansion XML document, an XML document
queried with `count(//a)`, a YAML file of 100,000 nested sequences, JSON with an escaped lone surrogate in a property
name, and an HTML page queried with `count(//p)`.

**Expected**: `Run` does not throw; the failure header (`Test 'Hostile' failed`) is written first, then exactly one
error for each file, in order, each naming the file or
query and its cause; none carries the unexpected-failure marker.

#### Modeling_YamlContentSemantics_TagsDocumentsAndDuplicateKeys_BehaveAsDocumented

**Scenario**: A `FileAssertTest` holds four `yaml:` file assertions: a file whose values carry the tags `!!str` and
`!custom`, a file that repeats the key `a`, a file of two documents queried for the key of the first and (with `count:
0`) for the key of the second, and a file with the value `yes`.

**Expected**: `Run` does not throw; the failure header (`Test 'YamlContent' failed`) is written first, then exactly one
error, for the file that repeats the key, and it holds
`could not be parsed as a YAML document` and `Duplicate key a (line 2, column 1)`; the tagged file, the two-document
file, and the `yes` file are checked without error.

**Requirement coverage**: `FileAssert-Modeling-YamlContentSemantics`.

#### Modeling_ContentLimits_OversizeAndOverNested_FailThatFileOnly

**Scenario**: A `FileAssertTest` is created with small limits (1 KiB of document, 32 KiB of content, five levels of
nesting, eight entries, 16 KiB expanded) and holds six file assertions: a 40,000-byte text file, a 2 KiB XML document,
an XML document nested 20 levels deep, an archive of nine entries, an archive of three 10 KiB text entries, and a
healthy file that does not satisfy its rule.

**Expected**: `Run` does not throw; the failure header (`Test 'Limits' failed`) is written first, then seven errors in
order, each naming its limit and its value: the text
content, the XML document size, the XML nesting, the entry count, the second and third entry of the bomb archive (the
expanded-bytes budget is spent after the first), and the rule failure of the healthy file, proving the file after the
limits was still checked; none carries the unexpected-failure marker.

#### Modeling_PdfSizeLimit_OversizeOnDiskAndInZip_FailThatFileOnly

**Scenario**: A `FileAssertTest` is created with the small limits (8 KiB of PDF file) and holds three file assertions:
a PDF file of 8,193 zero bytes, an archive whose `inner.pdf` entry has the same size, and a healthy text file that
does not satisfy its rule.

**Expected**: `Run` does not throw and the exit code is 1; the failure header is written first, then three errors in
order: the file on disk and the archive entry, each `could not be read: The PDF file exceeds the fixed limit of 8,192
bytes`, and the rule failure of the healthy file, proving the file after the oversize ones was still checked; none
carries the unexpected-failure marker.

**Requirement coverage**: `FileAssert-FileAssertPdfAssert-SizeLimit` (through `FileAssert-Modeling-ContentLimits`).

#### Modeling_FailingTest_ReportsHeaderOnce_WithOrWithoutDescription

**Scenario**: A described test with two failing entries, a test without a description with one failing entry, and a
described test that passes are run one after another on one context.

**Expected**: Three errors are counted but five messages are recorded: `Test 'Described' failed - description: Why this
test exists` is the first message, `Test 'Plain' failed` is the fourth (each directly before the errors of its own
test), and nothing mentions the passing test.

**Requirement coverage**: `FileAssert-Modeling-FailureHeader`.

#### Modeling_FailingTest_ConfigurationTextWithControlCharacters_IsEscapedInEveryMessage

**Scenario**: A failing test whose name holds a right-to-left override, whose description holds an escape sequence and a
line feed, and whose pattern holds an escape character is run on a real silent context.

**Expected**: Two messages: `Test 'Do\u202Ecs' failed - description: Red \u001B[31mtext\u001B[0m second line` and
`Error: pattern 'a\u001B-*.none' in test 'Do\u202Ecs' matched no files`; no message holds a control character.

**Requirement coverage**: `FileAssert-Modeling-EscapedMessageText`.
