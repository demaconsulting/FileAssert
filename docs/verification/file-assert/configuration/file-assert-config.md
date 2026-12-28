### FileAssertConfig Verification

This document describes the unit-level verification design for the `FileAssertConfig` unit. It
defines the test scenarios and dependency usage for
`Configuration/FileAssertConfig.cs`.

#### Verification Approach

`FileAssertConfig` is verified with unit tests defined in `FileAssertConfigTests.cs`. Tests supply
YAML configuration files in temporary directories and assert on the resulting object state, exit
codes, and results files.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertConfig.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ---------------- | -------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |
| `PathHelpers` | Used internally to create the folder of the results file; not mocked. |
| `FileAssertConfigSchema`, `YamlLoader`, `MessageText` | Used internally by every load; not mocked. |
| `BuildSignedPdf` (Modeling tests) | Builds the signed PDF of the signature scenario; a test helper. |
| `DemaConsulting.PdfKit` | Generates the PDF documents that the PDF scenarios run against. |

#### Test Scenarios

##### FileAssertConfig_ReadFromFile_ValidFile_ReturnsConfig

**Scenario**: `FileAssertConfig.ReadFromFile` is called with a valid YAML file path.

**Expected**: A non-null `FileAssertConfig` instance is returned with the correct properties.

##### FileAssertConfig_ReadFromFile_FileNotFound_ThrowsFileNotFoundException

**Scenario**: `FileAssertConfig.ReadFromFile` is called with a path that does not exist.

**Expected**: A `FileNotFoundException` is thrown.

**Boundary / error path**: Missing configuration file error path.

##### FileAssertConfig_ReadFromFile_NullPath_ThrowsArgumentNullException

**Scenario**: `FileAssertConfig.ReadFromFile` is called with `null` as the path.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null guard on the path parameter.

##### FileAssertConfig_Parse_ValidText_ReturnsConfig

**Scenario**: `FileAssertConfig.Parse` is called with a valid configuration text and the path of a file that does not
exist.

**Expected**: The tests of the text are returned, in order; no file is read.

##### FileAssertConfig_Parse_InvalidYaml_ThrowsYamlException

**Scenario**: `FileAssertConfig.Parse` is called with a text that is not valid YAML (an unterminated flow sequence).

**Expected**: A `YamlException` is thrown.

**Boundary / error path**: Syntax error path of the in-memory load.

##### FileAssertConfig_Parse_EquivalentToReadFromFile_SameResultAndSameError

**Scenario**: The same valid text, and the same text with an unknown key, is loaded with `ReadFromFile` and with
`Parse`.

**Expected**: Both return the same tests for the valid text, and both throw an `InvalidOperationException` with the same
message for the text with the unknown key.

##### FileAssertConfig_Parse_NullArguments_ThrowsArgumentNullException

**Scenario**: `FileAssertConfig.Parse` is called with a null text, and with a null path.

**Expected**: An `ArgumentNullException` is thrown each time.

**Boundary / error path**: Null guards on the parameters.

##### FileAssertConfig_Run_WithNoFilter_RunsAllTests

**Scenario**: `FileAssertConfig.Run` is called with an empty filter list.

**Expected**: All tests in the configuration are executed; exit code reflects pass or fail.

##### FileAssertConfig_Run_WithMatchingFilter_RunsMatchingTest

**Scenario**: `FileAssertConfig.Run` is called with a filter that matches one test name.

**Expected**: Only the matching test runs; exit code reflects the result of that test.

##### FileAssertConfig_Run_WithNonMatchingFilter_WritesError

**Scenario**: `FileAssertConfig.Run` is called with a filter that matches no tests.

**Expected**: `Error: no test matches '<filter>'` is written; no test runs; exit code is 1.

##### FileAssertConfig_Run_OneUnmatchedFilterAmongSeveral_WritesErrorAndRunsOthers

**Scenario**: `Run` is called with two filters: one selects a passing test and the other selects
nothing.

**Expected**: The error names only the unmatched filter; the selected test runs and a test that no
filter selects does not; exit code is 1.

##### FileAssertConfig_Run_NonMatchingTag_WritesError

**Scenario**: `Run` is called with a tag that a test has, and then with a tag that no test has.

**Expected**: The known tag selects the test with exit code 0; the unknown tag is reported as
`Error: no test matches '<tag>'` with exit code 1.

##### FileAssertConfig_Run_NonMatchingFilter_StillWritesResultsFile

**Scenario**: `Run` is called with a filter that matches no test and a `--results` path.

**Expected**: The results file is still written.

##### FileAssertConfig_Run_FilterWithControlCharacters_ErrorEscapesIt

**Scenario**: `Run` is called with the filter `bad`, a line feed, `\u001B[0m`, and a right-to-left override, which
selects no test.

**Expected**: The log holds exactly one `no test matches` line,
`Error: no test matches 'bad\n\u001B[0m\u202E'`, and neither the escape character nor the override.

**Boundary / error path**: A filter from the command line is echoed escaped.

##### FileAssertConfig_Run_OversizedFilter_ErrorIsBoundedAndMatchingUsesFullValue

**Scenario**: A test with a 300-character name is run with a filter that differs from the name in its last character,
and then with a filter equal to the full name.

**Expected**: The first run reports `Error: no test matches '<first 200 characters>...'` and the log holds no longer run
of the name; the second run selects the test, so no such error is reported and the exit code is 0.

**Boundary / error path**: A filter longer than the display bound; matching uses the full value.

##### FileAssertConfig_ReadFromFile_MissingFileWithVeryLongPath_MessageIsBounded

**Scenario**: `ReadFromFile` is called with a path of more than 700 characters that names no file.

**Expected**: The `FileNotFoundException` message is `Configuration file not found: ` followed by the first
`MessageText.MaxPathLength` (512) characters of the path and `...`.

**Boundary / error path**: A path longer than the path bound.

##### FileAssertConfig_ReadFromFile_MissingFileWithControlCharacter_MessageEscapesPath

**Scenario**: `ReadFromFile` is called with a path that holds an escape character and names no file.

**Expected**: The `FileNotFoundException` message ends with `missing\u001B.yaml`, written with the escape as text.

##### FileAssertConfig_Run_UnsupportedResultsExtensionWithControlCharacters_IsEscaped

**Scenario**: `Run` is called with a `--results` path whose extension holds a control character, a right-to-left
override, and 300 more characters, so that it is neither `.trx` nor `.xml`.

**Expected**: One `Unsupported results file format` error whose text shows the control character and the override as
escape sequences (`\u0001\u202E`), holds neither raw character, is cut with `...`, and is shorter than 200 characters;
no results file is written.

**Boundary / error path**: An extension from the command line is echoed escaped and bounded to the name bound.

##### FileAssertConfig_Run_ResultsWriteFailureWithLongPath_IsBoundedAndEscaped

**Scenario**: `Run` is called with a `.trx` results path below an existing file, with a 700-character folder name, so
that the folder cannot be created.

**Expected**: The exit code is 1; one `Error: Failed to write results file: ` message, on one line, whose detail is
no longer than `MessageText.MaxPathLength` (512) characters plus the three characters of `...`.

**Boundary / error path**: The exception text of a failed results write embeds the path and is bounded.

##### FileAssertConfig_ReadFromFile_NoTestsKey_ThrowsInvalidOperationException

**Scenario**: `ReadFromFile` is called with a file that has content but no `tests` key.

**Expected**: An `InvalidOperationException` with `Configuration must specify at least one test under
'tests:'` is thrown.

**Boundary / error path**: A misspelled or missing top-level key.

##### FileAssertConfig_ReadFromFile_EmptyTestsList_ThrowsInvalidOperationException

**Scenario**: `ReadFromFile` is called with `tests: []` and with `tests:` that has no value.

**Expected**: The same `InvalidOperationException` is thrown for both.

##### FileAssertConfig_ReadFromFile_EmptyFile_ThrowsInvalidOperationException

**Scenario**: `ReadFromFile` is called with an empty file.

**Expected**: The same `InvalidOperationException` is thrown.

##### FileAssertConfig_ReadFromFile_UnknownKey_ThrowsWithPathAndLocation

**Scenario**: `ReadFromFile` is called with a file whose file entry has a misspelled optional key
(`szie` beside `pattern`).

**Expected**: An `InvalidOperationException` is thrown with the message `Unknown key 'szie' in
tests[0].files[0] (line 5, column 9) - did you mean 'min-size'?`, which gives the path, the position, and a
suggestion.

**Boundary / error path**: A key that the deserializer would otherwise ignore silently.

##### FileAssertConfig_ReadFromFile_MisspelledTests_ReportsUnknownKeyNotMissingTests

**Scenario**: `ReadFromFile` is called with a file whose only top-level key is the misspelled `teests`, so
the file also has no `tests` key.

**Expected**: An `InvalidOperationException` is thrown with the message `Unknown key 'teests' at the top
level (line 1, column 1) - did you mean 'tests'?`, and not the missing or empty tests list message.

**Boundary / error path**: Order of checks; unknown keys are reported before a missing tests list.

##### FileAssertConfig_ReadFromFile_EmptySection_ThrowsWithPathAndLocation

**Scenario**: `ReadFromFile` is called with a file whose file entry has `text:` with no value.

**Expected**: An `InvalidOperationException` is thrown with the message `Empty section 'text' in
tests[0].files[0] (line 5, column 9) - it would check nothing; add a check or remove it`.

**Boundary / error path**: A key that the deserializer reads as an absent key.

##### FileAssertConfig_ReadFromFile_EmptySectionAndUnknownKey_ReportsBothInDocumentOrder

**Scenario**: `ReadFromFile` is called with two files: one whose entry has `pdf: {}` before a misspelled key,
and one with the misspelled key before `pdf: {}`.

**Expected**: Each file reports both problems in a two-line message, in the order of the file: the first file
`Empty section 'pdf'` then `Unknown key 'szie'`, the second the reverse.

##### FileAssertConfig_Parse_SeveralSchemaErrors_ThrowsOneMessageWithEveryError

**Scenario**: `Parse` is called with a text that has the misspelled top-level key `teests` and two other unknown keys,
and no `tests`.

**Expected**: One `InvalidOperationException` whose three lines are the three unknown keys, the first with the
suggestion `tests` and the other two with the advice to remove the key or turn it into a comment; the missing tests
list is not reported, because the schema check comes first.

##### FileAssertConfig_ReadFromFile_NullTag_ThrowsEmptyItemWithLocation

**Scenario**: `ReadFromFile` is called with a file whose test has `tags: [null]`.

**Expected**: An `InvalidOperationException` whose message starts with `Empty item in tests[0].tags[0] (line 3,
column ` and ends with `- give it a value or remove it`. The configuration is rejected when it is loaded, so a
filtered run never meets a null tag.

##### FileAssertConfig_ReadFromFile_NullScalar_ThrowsNoValueWithLocation

**Scenario**: A theory with one row for each scalar key of the format at every level, each written as `~`, `null`,
or `!!null`: `name`, `pattern`, `min`, `max-size`, the `contains`, `does-not-contain`, `matches`, and
`does-not-contain-regex` of a text rule, the `query` of an `xml`, `html`, `yaml`, and `json` entry, the `count` of
a query, the `field`, `contains`, and `matches` of a PDF metadata rule, and the `password`, `pages.max`,
`version.min`, `conformance.pdfa`, `conformance.pdfua`, `well-formed`, and `signatures.trusted` keys of a `pdf`
block, and the `pattern` of a zip entry.

**Expected**: `ReadFromFile` throws an `InvalidOperationException` whose message starts with `Key '<key>' in <path>
has no value (line L`, never a `NullReferenceException` or an `ArgumentNullException`.

**Boundary / error path**: The null reaches no code that dereferences it.

##### FileAssertConfig_ReadFromFile_BlankString_ThrowsEmptyValueWithLocation

**Scenario**: A theory with a quoted empty or blank string where a value is required: the test `name`, the file
`pattern` (also in a zip entry), a tag (empty or blank, after a valid tag), the `query` of an `xml`, `html`,
`yaml`, and `json` entry, the `field`, `contains`, and `matches` of a PDF metadata rule, the `contains` of a
`pdf.text[]` rule, the `pdf.version.min`, and the `pdf.conformance.pdfa`.

**Expected**: `ReadFromFile` throws an `InvalidOperationException` with the exact message, including the line and
column: `Empty value for '<key>' in <path> (line L, column C) - give it a value or remove it`, or
`Empty item in tests[0].tags[<i>] (line L, column C) - give it a value or remove it` for a tag.

**Boundary / error path**: The schema walk reports the value before the modeling classes, which keep their own
checks only as a backstop for objects built without a file, so every error from a value in the file has a location.

##### FileAssertConfig_ReadFromFile_LegitimateBlankValue_Accepted

**Scenario**: A theory with whitespace-only `contains` and `does-not-contain` text rule values, a blank PDF
`password` (empty and a single space), and a whitespace-only `contains` of a PDF metadata rule.

**Expected**: `ReadFromFile` loads the file and returns its test: a whitespace-only text is something to look for
and a blank password is the empty user password.

##### FileAssertConfig_ReadFromFile_PdfSignatureChecksEmpty_ThrowsInvalidOperationException

**Scenario**: `ReadFromFile` is called with a file whose `pdf` block has `signatures: {}`.

**Expected**: An `InvalidOperationException` whose message starts with `Empty section 'signatures' in
tests[0].files[0].pdf (line 6`, because the schema walk reports the empty section before the modeling check
for a `signatures` block with no check can run.

##### FileAssertConfig_ReadFromFile_PdfWithoutCheck_ThrowsInvalidOperationException

**Scenario**: `ReadFromFile` is called with a file whose `pdf` block holds only a `password`.

**Expected**: An `InvalidOperationException` with the message `PDF assertion must specify at least one check,
such as 'pages', 'metadata', 'text', or 'well-formed'`.

##### FileAssertConfig_ReadFromFile_EmptyRuleValue_ThrowsEmptyValueWithLocation

**Scenario**: A theory with one file per rule key, each with a quoted empty string as the value.

**Expected**: An `InvalidOperationException` with the message `Empty value for '<key>' in
tests[0].files[0].text[0] (line 6, column 13) - give it a value or remove it`. The schema walk reports it with its
position; the rule factory's `Rule '<key>' must not be empty` stays as the backstop for programmatic construction.

##### FileAssertConfig_ReadFromFile_MultiKeyRule_ThrowsNamingKeys

**Scenario**: `ReadFromFile` is called with a file whose `text` rule item sets two keys (`contains` and
`matches`).

**Expected**: An `InvalidOperationException` is thrown with the message `Rule must specify only one key, but
specifies 'contains' and 'matches'`, so the whole file fails to load.

**Boundary / error path**: A rule item with more than one key.

##### FileAssertConfig_ReadFromFile_WrongShape_ThrowsYamlException

**Scenario**: `ReadFromFile` is called with a file in which `files` is a scalar (`files: foo`) and not a
list.

**Expected**: A `SharpYaml.YamlException` (or a derived type) is thrown by the deserializer; the
key check does not replace the error for a value of the wrong shape.

**Boundary / error path**: Value of the wrong shape, as opposed to an unknown key.

##### FileAssertConfig_Parse_BooleanSpelledYes_ThrowsFindingWithLocation

**Scenario**: `Parse` is called with a `pdf:` block whose boolean key `tagged` is written `yes`, `no`, `on`, `off`,
`Yes`, `Y`, or `n`.

**Expected**: A `ConfigurationFindingsException` whose message starts with
`Value of 'tagged' in tests[0].files[0].pdf (line 6, column 19) must be plain true or false`: YAML 1.2 reads these as
text.

##### FileAssertConfig_Parse_BooleanTrueSpellings_AreAccepted

**Scenario**: `Parse` is called with `tagged` written `true`, `True`, `TRUE`, and `false`.

**Expected**: The configuration loads.

##### FileAssertConfig_LoadData_LeadingZeroInteger_IsDecimal

**Scenario**: `FileAssertConfig.LoadData` is called with `min: 010`.

**Expected**: The value is 10, not 8.

##### FileAssertConfig_LoadData_EmptyDocument_ReturnsEmptyDataAndNullThrows

**Scenario**: `LoadData` is called with an empty text, a comment-only text, and a null text.

**Expected**: The first two return empty data (no `Tests`); the null text throws an `ArgumentNullException`.

**Boundary / error path**: Empty document and null guard of the single safe load path.

##### FileAssertConfig_LoadData_UnknownKey_ThrowsInvalidOperationExceptionWithLocation

**Scenario**: `LoadData` is called with the misspelled key `teests`.

**Expected**: An `InvalidOperationException` that names `Unknown key 'teests'`, so the schema check runs before the
deserializer.

##### FileAssertConfig_Parse_WrongTypeValue_ThrowsFindingWithLocation

**Scenario**: `Parse` is called with `min: abc`, `min: 1.5`, `min: 0x1F`, and `min: 1_000`.

**Expected**: A `ConfigurationFindingsException` whose message starts with
`Value of 'min' in tests[0].files[0] (line 5, column 14) must be a plain decimal integer`.

##### FileAssertConfig_Parse_DuplicateKey_ThrowsWithLocation

**Scenario**: `Parse` is called with a test that has the key `name` twice.

**Expected**: A `YamlException` whose reason is `Duplicate key name` at line 3, column 5.

##### FileAssertConfig_Parse_MultipleDocuments_ThrowsWithLocation

**Scenario**: `Parse` is called with a configuration followed by `---` and a second document.

**Expected**: A `YamlException` whose reason is `The configuration holds more than one YAML document` at line 8,
column 1.

##### FileAssertConfig_Parse_UnknownTag_ThrowsConfigurationError

**Scenario**: `Parse` is called with a test name written with the tag `!custom`.

**Expected**: An `InvalidOperationException` that starts with
`Unknown tag '!custom' in tests[0].name (line 2, column 11)`.

##### FileAssertConfig_ReadFromFile_InvalidUtf8InValue_LoadsWithReplacementCharacter

**Scenario**: `ReadFromFile` is called with a file whose test name holds the byte `0xFF`.

**Expected**: The configuration loads and the name ends with U+FFFD.

##### FileAssertConfig_Run_WithResultsFile_WritesTrxWithPassedOutcome

**Scenario**: `FileAssertConfig.Run` is called with a context whose `ResultsFile` points to a
temporary `.trx` path, and all assertions pass.

**Expected**: A TRX file is created; it contains a passing result entry.

##### FileAssertConfig_Run_WithResultsFile_WritesJUnitWithFailedOutcome

**Scenario**: `FileAssertConfig.Run` is called with a context whose `ResultsFile` points to a
temporary `.xml` path, and at least one assertion fails.

**Expected**: A JUnit XML file is created; it contains a failing result entry.

##### FileAssertConfig_Run_FailingTest_WritesFailureMessageToTrx

**Scenario**: `FileAssertConfig.Run` is called with a silent context whose `ResultsFile` is a `.trx`
path, for one test whose text assertion fails.

**Expected**: The exit code is 1, and the `<Message>` of the TRX `<Output>` starts with the failure header
(`Test 'LicenseCheck' failed`) and contains the error message
the context recorded for the test, which names the missing text.

**Boundary / error path**: The silent flag does not remove the message from the file.

##### FileAssertConfig_Run_FailingTest_WritesFailureMessageToJUnit

**Scenario**: The same failing test is run with a `.xml` results path.

**Expected**: The exit code is 1, and the single `<failure>` element has a non-empty `message`
attribute that contains the failure header and the error message the context recorded for the test.

##### FileAssertConfig_Run_FailingDescribedTest_TrxMessageStartsWithDescriptionHeader

**Scenario**: `FileAssertConfig.Run` is called with a silent context whose `ResultsFile` is a `.trx` path, for a
failing test with a description and a passing test with a description.

**Expected**: The exit code is 1 and one error is counted (the header is not an error). The `<Message>` of the failing
result starts with `Test 'Failing' failed - description: The license header is present` on its own line followed by the
error text; the passing result has no `<Message>`.

##### FileAssertConfig_Run_FailingDescribedTest_JUnitMessageCarriesDescriptionHeader

**Scenario**: The failing described test is run with a `.xml` results path.

**Expected**: The exit code is 1, and the `<failure>` element's message (and text) contains `Test 'Failing' failed -
description: The license header is present`.

##### FileAssertConfig_Run_MixedTests_MessagesBelongToTheirTest

**Scenario**: A failing test is followed by a passing test, and the results go to a `.xml` file.

**Expected**: The first `<testcase>` has one `<failure>` element and the second has none, so a test
carries only the messages raised while it ran.

##### FileAssertConfig_CreateResult_OutputLines_AreSerializedAsStandardOutput

**Scenario**: No assertion writes output, so a context records `WriteLine` lines directly: one before the
test and two after the counts are snapshotted. `FileAssertConfig.CreateResult` builds the result, and
both serializers write it.

**Expected**: The result is passed with an empty message, and its `SystemOutput` is the two later lines.
The TRX `<StdOut>` equals them, the JUnit `<system-out>` contains them, and the earlier line appears in
neither file.

##### FileAssertConfig_Run_WithResultsFileInMissingFolder_WritesFile

**Scenario**: `FileAssertConfig.Run` is called for passing tests with a context whose
`ResultsFile` is a `.trx` path below folders that do not exist.

**Expected**: The folders are created, the TRX file contains a `<TestRun` XML element, and the
exit code is 0.

##### FileAssertConfig_Run_WithResultsFolderBlockedByFile_ReportsError

**Scenario**: `FileAssertConfig.Run` is called for passing tests with a silent context, a log
file, and a `.trx` results path whose folder name is taken by an existing file.

**Expected**: The exit code is 1 and the log contains `Error: Failed to write results file:`.

**Boundary / error path**: Results folder that cannot be created.

##### FileAssertConfig_Run_WithResultsFileAtHardLink_ReplacesLinkNotTarget

**Scenario**: `FileAssertConfig.Run` is called for passing tests with a `.trx` results path that is a hard link
of an existing file.

**Expected**: The results path holds the TRX document, the other name keeps its content, and the exit code is 0.

##### FileAssertConfig_ReadFromFile_PdfAssertConfig_ParsesCorrectly

**Scenario**: `FileAssertConfig.ReadFromFile` is called with a YAML file that includes PDF
assertion configuration (pages, metadata, text rules).

**Expected**: The PDF assertion config is correctly deserialized with all fields populated.

##### FileAssertConfig_ReadFromFile_TestDescription_ParsesFoldedMultiLineText

**Scenario**: `FileAssertConfig.ReadFromFile` is called with a YAML file whose first test has a folded double-quoted
description over two lines and whose second test has a `|` block scalar description.

**Expected**: The first description is `First part and second part`, and the second holds its two lines.

##### FileAssertConfig_Parse_NoDescription_DescriptionIsNull

**Scenario**: `FileAssertConfig.Parse` is called with a configuration whose tests have no `description`.

**Expected**: Every test has a `null` description.

##### FileAssertConfig_ReadFromFile_PdfPassword_OpensProtectedPdf_NoError

**Scenario**: `ReadFromFile` is called with a file whose first test has a quoted literal `password` and whose second
test has an unquoted `${...}` environment variable reference as its `password`, both for an encrypted PDF. The test
sets the variable in the process environment (the test collection is sequential) and removes it in a `finally` block,
and `Run` is called.

**Expected**: Both tests are built and run without an error; the exit code is 0.

##### FileAssertConfig_ReadFromFile_PdfPasswordMalformedReference_ThrowsInvalidOperationException

**Scenario** (negative): `ReadFromFile` is called with a `password` that holds an unterminated `${` reference.

**Expected**: An `InvalidOperationException` that says `malformed environment variable reference` and does not hold
the password text.

##### FileAssertConfig_ReadFromFile_PdfDocumentChecks_ParsesAllKeys_NoError

**Scenario**: `ReadFromFile` is called with a `pdf:` block that sets `version` (an unquoted `1.4` and `2.0`), `tagged`,
`encrypted`, `conformance.pdfa` (an unquoted `3b`), `attachments`, `bookmarks`, `form-fields`, `well-formed`,
`text-complete`, and `hidden-text`, and `Run` is called against a generated PDF/A-3B document with a language, one
attachment, and two bookmarks.

**Expected**: The PDF assertion is built and the exit code is 0, so a document that satisfies every key passes. The
value that each key carries into the data is asserted by `FileAssertConfig_LoadData_PdfDocumentChecks_MapsEveryKey`.

##### FileAssertConfig_ReadFromFile_PdfConformanceChecks_ParsesKeys_NoError

**Scenario**: `ReadFromFile` is called with `pdfa-clean: true` and `pdfua-clean: false`, and `Run` is called against a
generated blank-page PDF/A-3B document.

**Expected**: The PDF assertion is built and the exit code is 0.

##### FileAssertConfig_ReadFromFile_PdfSignatureChecks_ParsesAllKeys_ReportsOnlyUntrusted

**Scenario**: `ReadFromFile` is called with a `signatures` block that sets `count`, `valid`, `trusted`, and
`covers-whole-file`, and `Run` is called against a generated signed PDF whose self-signed signature is valid and covers
the file.

**Expected**: The exit code is 1 and exactly one error is counted (the signature is not trusted), so the other keys
were read and satisfied.

##### FileAssertConfig_ReadFromFile_PdfDocumentChecksInvalidVersion_ThrowsInvalidOperationException

**Scenario** (negative): `ReadFromFile` is called with `version.min: "seven"`.

**Expected**: An `InvalidOperationException` whose message contains `'seven' is not a valid version`.

##### FileAssertConfig_ReadFromFile_PdfDocumentChecksInvalidPdfa_ThrowsInvalidOperationException

**Scenario** (negative): `ReadFromFile` is called with `conformance.pdfa: 5z`.

**Expected**: An `InvalidOperationException` whose message contains `pdfa '5z' is not valid`.

##### FileAssertConfig_LoadData_PdfDocumentChecks_MapsEveryKey

**Scenario**: `LoadData` is called with a `pdf:` block that gives each document-level key a different value (`version`
1.4 to 2.0, `tagged: false`, `encrypted: true`, `conformance` 3b and 2, and distinct ranges for `attachments`,
`bookmarks`, and `form-fields`, `well-formed`, `text-complete`, `hidden-text`).

**Expected**: Each property of the data holds the value that was written for its own key, so a key cannot be read into
the wrong member.

##### FileAssertConfig_LoadData_PdfConformanceChecks_MapsEveryKey

**Scenario**: `LoadData` is called with `pdfa-clean: true` and `pdfua-clean: false`.

**Expected**: `PdfaClean` is true and `PdfuaClean` is false.

##### FileAssertConfig_LoadData_PdfSignatureChecks_MapsEveryKey

**Scenario**: `LoadData` is called with a `signatures` block (`count` 1 to 2, `valid: true`, `trusted: false`,
`covers-whole-file: true`).

**Expected**: `Count`, `Valid`, `Trusted`, and `CoversWholeFile` hold the written values.

##### FileAssertConfig_LoadData_FullConfiguration_MapsEveryProperty

**Scenario**: `LoadData` is called with a configuration that uses every key of the format: the test (`name`,
`description`, `tags`), the file entry (`pattern`, `min`, `max`, `count`, `min-size`, `max-size`), the four text rule
kinds, the `xml`, `html`, `yaml`, and `json` queries with a different `count`, `min`, and `max` each, a `zip` block
with a nested file entry, and a `pdf` block (`password`, two `metadata` rules, `pages`, a `text` rule).

**Expected**: Every property of the data holds the value that was written for its own key.
