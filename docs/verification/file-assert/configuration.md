## Configuration Subsystem Verification

This document describes the subsystem-level verification design for the `Configuration` subsystem.
It defines the integration test approach, subsystem boundary, mocking strategy, and test scenarios
that together verify the `Configuration` subsystem requirements.

### Verification Approach

The `Configuration` subsystem is verified by integration tests defined in `ConfigurationTests.cs`.
Each test exercises the full loading and execution pipeline — reading a YAML file, constructing
the test hierarchy, and running the resulting configuration — with a real `Context`.

### Dependencies and Mocking Strategy

All collaborators at the subsystem boundary (`Context`, `FileAssertConfig`, `PathHelpers`) use
their real implementations. Temporary directories are used for configuration files and test
artifacts so that tests remain isolated and leave no permanent file-system side-effects.

The tests also use the following items that are not collaborators of the subsystem, only helpers that read what
it produced:

- `Program.DescribeError` and `Program.IsExpectedError` (Cli) render a `YamlException` the way a user reads it
  and tell whether a failure is a documented configuration error.
- `ConfigTarget` and `TargetSupport` (the fuzz harness) are driven with in-memory text to show that the harness
  uses the same load path as a user.
- `FileAssertPdfSignatureChecksTests.BuildSignedPdf` (Modeling tests) builds the signed PDF that the signature
  scenario runs against, and `DemaConsulting.PdfKit` generates the other PDF documents.

### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner against
the .NET runtime specified by the build matrix. No special hardware, peripherals, or
environment configuration is required beyond the standard build toolchain.

### Acceptance Criteria

The Configuration subsystem verification passes when all test scenarios listed in
this document execute and pass in the CI pipeline without any test failures, unexpected
exceptions, or assertion errors. Each named scenario must pass on all supported runtime
and platform combinations.

### Test Scenarios

The following integration test scenarios are defined in `ConfigurationTests.cs`.

#### Configuration_LoadYaml_BuildsCompleteTestHierarchy

**Scenario**: A YAML configuration file with nested test, file, and rule entries is loaded using
`FileAssertConfig.ReadFromFile`.

**Expected**: The complete object hierarchy (tests → files → rules) is correctly constructed with
all properties populated.

#### Configuration_RunWithFilter_ExecutesOnlyMatchingTests

**Scenario**: A configuration with two tests is loaded. Only one file exists; a filter naming one
test is passed to `FileAssertConfig.Run`.

**Expected**: Only the named test runs; exit code is 0.

#### Configuration_RunWithTagFilter_ExecutesOnlyMatchingTests

**Scenario**: A configuration with two tests with different tags is loaded. Only one file exists;
a filter naming one tag is passed to `FileAssertConfig.Run`.

**Expected**: Only the test matching the tag runs; exit code is 0.

#### Configuration_LoadYaml_EmptySuite_ThrowsInvalidOperationException

**Scenario**: A configuration file with `tests: []` is loaded.

**Expected**: An `InvalidOperationException` that says at least one test is required is thrown.

#### Configuration_LoadYaml_TestWithoutFiles_ThrowsInvalidOperationException

**Scenario**: A configuration file with a named test and no `files` key is loaded.

**Expected**: An `InvalidOperationException` that names the test and says a `files:` entry is required is
thrown.

#### Configuration_LoadYaml_UnknownKey_NestedBlocks_ThrowsWithPathAndLocation

**Scenario** (negative): Configuration files are loaded that each place the same kind of misspelled key in
a different block: a file entry, a `text` rule, `pdf`, `pdf.signatures.count`, an `xml`, `html`, `yaml`, or
`json` query, and a file entry nested two levels deep in `zip`.

**Expected**: Each load throws an `InvalidOperationException` whose message names the path of its own block
(for example `tests[0].files[0].text[0]`) and the line of the key, so that no block of the schema ignores
a misspelled key silently.

#### Configuration_LoadYaml_AllKnownKeys_LoadsWithoutError

**Scenario**: A configuration file that uses every block and key of the schema, with valid values, is loaded.

**Expected**: The load completes without an exception; the check for unknown keys has no false positives.

#### Configuration_LoadYaml_EmptySection_NestedBlocks_ThrowsWithPathAndLocation

**Scenario** (negative): Configuration files are loaded that each hold an empty section in a different block:
`text:` with no value, `text: []`, `pdf: {}`, `pdf.pages: {}`, `pdf.signatures.count: {}`, an `xml`, `html`,
`yaml`, or `json` list, `zip: {}`, and a `zip:` with no value inside a zip entry.

**Expected**: Each load throws an `InvalidOperationException` whose message starts with `Empty section '<key>' in
<path> (line ` for its own block, so that no block of the schema accepts a section that checks nothing.

#### Configuration_LoadYaml_EmptyKeyAndItem_ThrowsWithPathAndLocation

**Scenario** (negative): A configuration file with `min-size:` with no value is loaded, then one whose `text`
list has a null second item.

**Expected**: The first load throws `Key 'min-size' in tests[0].files[0] has no value (line 5, column 9) - give it
a value or remove it`; the second throws a message that starts with `Empty item in tests[0].files[0].text[1] (line
7, column `.

#### Configuration_LoadYaml_SeveralSchemaErrors_ReportsAllInOrder

**Scenario** (negative): A configuration file with an unknown key with a close match (`szie`), an empty section
(`text:`), a key with no value (`min-size:`), all in one file entry, and an unknown key in the second test is loaded.

**Expected**: One `InvalidOperationException` whose four lines name the four problems with their own paths and
positions, in the order of the file, across file entries and tests and across kinds of error.

#### Configuration_LoadYaml_KeyWithControlCharacters_ReportsOneEscapedFinding

**Scenario** (negative): A configuration file whose only problem is the key `"bad\nkey\u001B[0m\u202E"` (a quoted key
with escapes for a line feed, an escape character, and a right-to-left override); then a path with an escape character
that names no file is read.

**Expected**: A `ConfigurationFindingsException` with exactly one finding,
`Unknown key 'bad\nkey\u001B[0m\u202E' at the top level (line 1, column 1) - remove it or turn it into a comment`, whose
message is one line; the `FileNotFoundException` names the missing file with the escape as text and holds no raw escape
character.

#### Configuration_LoadYaml_UnknownKeyWithTag_ReportsKeyThenTagInDocumentOrder

**Scenario** (negative): A configuration file with an unknown key whose value carries an unsupported tag, and a file
entry whose `pdf:` value is `!other {}`, is loaded.

**Expected**: One `InvalidOperationException` of four lines in the order of the file: the unknown key, the tag below
it, the empty section `pdf` (the key comes first), and the tag of its value.

#### Configuration_LoadYaml_TestNameWithLineBreak_ThrowsWithLocation

**Scenario** (negative): A configuration file whose first test has a two-line block scalar as its name, followed by an
unknown key, is loaded.

**Expected**: One `InvalidOperationException` of two lines: `Test name in tests[0] (line 2, column 5) must be a single
line without control characters`, then the unknown key, in the order of the file.

#### Configuration_LoadYaml_UnknownKeyWithoutSuggestion_ReportsHint

**Scenario** (negative): A configuration file whose file entry has a `description` key, which no file entry key is
close to, is loaded.

**Expected**: `Unknown key 'description' in tests[0].files[0] (line 5, column 9) - remove it or turn it into a
comment`.

#### Configuration_LoadYaml_CloseKey_GivesSuggestionWithoutAdvice

**Scenario** (negative): A configuration file whose test has the key `tag`, one letter away from the known key
`tags`, is loaded.

**Expected**: One finding that holds `did you mean 'tags'?` and does not hold the advice `remove it`, so a key that
is close to a known key gets the suggestion and no advice.

#### Configuration_LoadYaml_BlankValueAndBlankTag_ThrowsWithPathAndLocation

**Scenario** (negative): A configuration file whose text rule has `contains: ""` is loaded, then one whose test has
`tags: [a, ' ']`.

**Expected**: The first load throws `Empty value for 'contains' in tests[0].files[0].text[0] (line 6, column 13) -
give it a value or remove it`; the second throws `Empty item in tests[0].tags[1] (line 3, column 15) - give it a
value or remove it`. An empty or blank string is reported with its location like every other configuration error.

#### Configuration_LoadYaml_ContainerLists_KeepOwnMessages

**Scenario** (negative): A file with `tests:` and no value is loaded, then a test whose `files` list is `[]` and
one whose `files` has no value.

**Expected**: The first load throws `Configuration must specify at least one test under 'tests:'`; the others
throw `Test 'Alpha' must specify at least one entry under 'files:'`. These lists keep the messages that existed
before the check for empty sections.

#### Configuration_Run_NoMatchingFilter_ReportsError

**Scenario**: A valid configuration is loaded and run with a filter that names no test or tag.

**Expected**: `Error: no test matches '<filter>'` is written; exit code is 1.

#### Configuration_Run_WithResultsFile_WritesTrxResultsFile

**Scenario**: A configuration file with one test is loaded. A results file path with a `.trx`
extension is provided to the context via `--results`.

**Expected**: `FileAssertConfig.Run` completes and a TRX results file is written to the specified
path.

#### Configuration_Run_WithResultsFile_WritesJUnitResultsFile

**Scenario**: A configuration file with one test is loaded. A results file path with an `.xml`
extension is provided to the context via `--results`.

**Expected**: `FileAssertConfig.Run` completes and a JUnit XML results file (containing a
`<testsuites` root element) is written to the specified path. This confirms the subsystem selects
the JUnit format from the file extension, complementing the TRX scenario above.

#### Configuration_Run_FailingTest_ResultsFilesCarryFailureMessage

**Scenario**: A configuration file with one test whose text assertion fails is run twice with a silent
context, once with a `.trx` results path and once with an `.xml` results path.

**Expected**: The `<Message>` of the TRX file and the `message` attribute of the JUnit `<failure>`
element both contain the text that the failed assertion names.

#### Configuration_Run_FailingTests_ResultsFilesCarryHeaders

**Scenario**: A configuration file with a failing test that has a description and a failing test without one is run
twice with a silent context, once with a `.trx` results path and once with an `.xml` results path.

**Expected**: The exit code is 1 and two errors are counted. In both files the message of the first test starts with
`Test 'Described' failed - description: Why this test exists`, and the message of the second starts with `Test 'Plain'
failed` and does not mention a description, so each test carries only its own header.

#### Configuration_LoadYaml_TestDescription_BuildsTestWithDescription

**Scenario**: A configuration file with one test that has a `description` and one that has none is loaded with
`FileAssertConfig.ReadFromFile`.

**Expected**: The first test has the description, and the second has none (`null`).

#### Configuration_LoadYaml_BlankDescription_ReportsConfigurationError

**Scenario** (negative): A configuration file whose test has a blank `description` (quoted white space), followed by
an unknown key in the same test, is loaded.

**Expected**: Two findings in document order: `Empty value for 'description' in tests[0] (line 3, column 5) - give it
a value or remove it`, then the unknown key `bogus` at line 4, column 5.

#### Configuration_LoadYaml_DescriptionOnNonTestBlock_ReportsConfigurationError

**Scenario** (negative): A configuration file with a `description` key at the top level, on a file entry, and on a
`pdf:` block is loaded.

**Expected**: Three `Unknown key 'description'` findings, in document order, for the top level (line 1, column 1),
`tests[0].files[0]` (line 6, column 9), and `tests[0].files[0].pdf` (line 8, column 11), so a description is accepted
on a test only.

#### Configuration_LoadYaml_PdfPassword_OpensProtectedPdf_NoError

**Scenario**: A YAML file with a `pdf:` block whose `password` refers to a unique environment
variable is loaded with `FileAssertConfig.ReadFromFile` and run against an encrypted PDF. The test
sets the variable in the real process environment (the test collection is sequential) and removes it
in a `finally` block.

**Expected**: The hierarchy runs without errors; exit code is 0.

#### Configuration_LoadYaml_MalformedPasswordReference_ReportsConfigurationError

**Scenario** (negative): A YAML file with a `pdf:` block whose `password` holds an unterminated environment variable
reference is loaded.

**Expected**: `FileAssertConfig.ReadFromFile` throws an `InvalidOperationException` that says `malformed environment
variable reference` and does not hold the password text, so the mistake is found at load time and the password is
never echoed.

#### Configuration_LoadYaml_PdfDocumentChecks_BuildsAndRuns_NoError

**Scenario**: A YAML file with a `pdf:` block that declares `version`, `encrypted`, `conformance` (an
unquoted `3`), `attachments`, `form-fields`, `well-formed`, and a `Language` metadata rule is loaded and
run against a generated PDF/A-3B document.

**Expected**: The hierarchy runs without errors; exit code is 0.

#### Configuration_LoadYaml_PdfConformanceChecks_BuildsAndRuns_NoError

**Scenario**: A YAML file with a `pdf:` block that declares `pdfa-clean: true` and `pdfua-clean: false` is
loaded and run against a generated blank-page PDF/A-3B document.

**Expected**: The hierarchy runs without errors; exit code is 0.

#### Configuration_LoadYaml_PdfSignatureChecks_BuildsAndRuns_NoError

**Scenario**: A YAML file with a `pdf:` block that declares `signatures` with `count` (`min` and `max`), `valid`,
and `covers-whole-file` is loaded and run against a generated signed PDF.

**Expected**: The hierarchy runs without errors; exit code is 0.

#### Configuration_LoadYaml_PdfSignatureChecksInvalid_ThrowsInvalidOperationException

**Scenario** (negative): A YAML file with `signatures` that declares `trusted: false` is loaded.

**Expected**: `FileAssertConfig.ReadFromFile` throws an `InvalidOperationException` that names the key, so
the mistake is a configuration error found at load time.

#### Configuration_LoadYaml_PdfDocumentChecksInvalidValue_ThrowsInvalidOperationException

**Scenario** (negative): A YAML file with an `attachments` range whose minimum is greater than its
maximum is loaded.

**Expected**: `FileAssertConfig.ReadFromFile` throws an `InvalidOperationException` that names the key, so
the mistake is a configuration error found at load time.

#### Configuration_ReadFromFile_InvalidYaml_ThrowsException

**Scenario** (negative): A YAML file containing syntactically invalid YAML (an unclosed flow sequence) is supplied to
`FileAssertConfig.ReadFromFile`.

**Expected**: `FileAssertConfig.ReadFromFile` throws a `SharpYaml.YamlException` (surfaced through the loader) and
does not return a partially-constructed configuration; no test hierarchy is constructed and no assertions are
executed. The caller is responsible for translating the exception into the appropriate non-zero exit code.

#### Configuration_LoadYaml_SyntaxError_ReportedAlone

**Scenario** (negative): A configuration file with an unknown key followed by an unterminated flow sequence is loaded.

**Expected**: A `YamlException` with a position (line 1 or later) whose rendered text names no unknown key, not a
`ConfigurationFindingsException`, so the syntax error is reported alone.

#### Configuration_LoadYaml_MoreThanTwentyErrors_ReportsTwentyAndCount

**Scenario** (negative): A configuration file whose file entry has twenty-five unknown keys is loaded.

**Expected**: A `ConfigurationFindingsException` with exactly twenty findings, each an unknown key; its message has
twenty-one lines, the last being `... and 5 more`.

#### Configuration_HostileConfig_AliasExpansionBeyondLimit_ReportsYamlError

**Scenario** (negative): `FileAssertConfig.Parse` is called with a configuration that the test builds in a loop, in
which each level holds nine aliases of the level below, six levels deep, so that the aliases expand beyond the fixed
bound.

**Expected**: A `YamlException` whose reason is `The aliases of the document expand to more than 100,000 nodes` and
whose rendered text carries a position, so the error names the bound instead of exhausting memory.

#### Configuration_Run_UnmatchedFilterWithControlCharacters_IsEscaped

**Scenario** (negative): A valid configuration is loaded and run with one filter that holds a line break, an escape
character, and a right-to-left override and selects no test.

**Expected**: Exactly one error, `Error: no test matches 'night\nly\u001B[0m\u202E'`, with the control characters as
escape sequences, so the filter cannot split or disguise the message.

#### Configuration_LoadYaml_TagWithControlCharacters_IsEscaped

**Scenario** (negative): A configuration file whose test name carries a verbatim tag that decodes to text with a
right-to-left override is loaded.

**Expected**: One finding that starts with `Unknown tag 'tag:bad\u202Etag' in tests[0].name`, and a message that holds
no raw override character.

#### Configuration_HostileConfig_DeepNestingAndHugeKey_ReportConfigurationError

**Scenario** (negative): `FileAssertConfig.Parse` is called with a configuration of 100,000 nested flow sequences,
and with a configuration whose only key is an unknown key of one million characters.

**Expected**: The first call throws a `YamlException` whose description names `maximum nesting depth of 64`; the
second throws an `InvalidOperationException` that starts with `Unknown key '` and is shorter than 200 characters, so
the key is not echoed whole.

#### Configuration_LoadYaml_Yaml12Rules_ReportConfigurationErrors

**Scenario** (negative): `FileAssertConfig.Parse` is called with six configurations: a boolean `tagged` written as
`yes`, a `min-size` written with the tag `!custom`, a file entry that repeats `pattern`, a second YAML document after
a `---` marker, `min` written as the word `five`, and 100 nested flow sequences.

**Expected**: Each call throws with its reason and position:
`Value of 'tagged' in tests[0].files[0].pdf (line 6, column 19) must be plain true or false`; `Unknown tag '!custom'` at
line 5, column 19; `Duplicate key pattern (line 5, column 9)`;
`The configuration holds more than one YAML document (line 5, column 1)`;
`Value of 'min' in tests[0].files[0] (line 5, column 14) must be a plain decimal integer`; and
`maximum nesting depth of 64`.

#### Configuration_EveryEntryPoint_UnsafeYaml_IsRefused

**Scenario** (negative): A valid configuration followed by a file entry that repeats `pattern`, by a second document
that is valid, by a second document with a syntax error, and by a second document with an alias that has no anchor,
is loaded with every way to load a configuration: `FileAssertConfig.ReadFromFile`, `Parse`, `LoadData`,
`FileAssertConfigSchema.Validate`, and the fuzz harness's `TargetSupport.LoadFileData`.

**Expected**: Every entry point throws a `YamlException` whose description starts with `Duplicate key pattern` for the
repeated key and with `The configuration holds more than one YAML document` for the three others, so no entry point
skips the safeguards of `YamlLoader`.

#### Configuration_FuzzConfigTarget_UnsafeYaml_IsTheSameConfigurationError

**Scenario** (negative): The same three kinds of refused text (a repeated key, a second document, a syntax error in a
second document) are loaded with `FileAssertConfig.Parse` and run through the fuzz configuration target.

**Expected**: The failure of `Parse` is a documented configuration error (`Program.IsExpectedError`) and the target
handles the text without reporting a crash, so the fuzzer sees the same errors that a user sees.

#### Configuration_FuzzLoadFileData_FixedConfiguration_UsesTheSafeLoadPath

**Scenario**: The fuzz harness reads a valid fixed configuration and one that repeats `pattern` with
`TargetSupport.LoadFileData`.

**Expected**: The valid one gives its first file entry (`a.txt`); the other throws a `YamlException` that starts with
`Duplicate key pattern`.
