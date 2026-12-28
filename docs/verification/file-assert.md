# FileAssert System Verification

This document describes the system-level verification design for FileAssert. It defines the overall
verification strategy, test environments, interface simulation approach, and end-to-end integration
test scenarios that together demonstrate the system meets its requirements.

## Verification Strategy

System-level verification uses end-to-end integration tests that invoke the tool as a real process
via the `Runner.Run` helper in `IntegrationTests.cs`. Each test exercises the full stack — argument
parsing, dispatch, execution, and output — and validates both exit code and console output.

This approach ensures that system requirements are verified at the system boundary without assuming
any internal implementation detail. The tests treat the tool as a black box and assert on
observable outputs only.

**Note**: `Runner.Run` merges stdout and stderr into a single combined output string. Per-stream
assertions (e.g., "standard error is empty") are therefore not possible at the integration test
level; all assertions are made against the combined output. `Runner` waits at most five minutes
for a child process; a process that does not exit is killed (with its child processes) and the
test fails with the output captured so far, so a hung tool cannot hang the build. Tests that
depend on the working directory run the tool with `Runner.RunInDirectory` and never change the
current directory of the test process.

An error-path scenario asserts exit code 1 and the specific message of the failure, not only a
non-zero exit code: with the strict configuration a mistake in the test's own configuration also
exits with a non-zero code, so an exit code alone could pass for the wrong reason.

The help examples are verified with the example runner of HelpCards. It saves the source
examples of each help card to a fresh scratch folder and calls a delegate for each command
example; the delegate copies the files that the examples check into that folder and runs the
built tool there with `Runner.RunInDirectory`, and the runner compares the exit code and the
output with the `exit` and `expect` values of the example. The text files that the examples check
are test data in `TestData/HelpExamples/`; the PDF manual and the zip package are built by the
test, so that no binary file is checked in.

### Fuzz Testing

Integration tests prove the behavior that the requirements name; they cannot show that a parser survives
input that nobody thought of. The ten fuzz targets of `fuzz/DemaConsulting.FileAssert.Fuzz` drive the real code paths
with generated input (configuration, text, XML, HTML, JSON, YAML, zip, PDF, environment templates, and glob patterns)
in a scheduled campaign, and a defect that a campaign finds is kept as a regression seed in `fuzz/corpus`.
The system-level evidence in the build is the replay of every committed seed through its target by the xUnit tests in
`Fuzz/FuzzCorpusReplayTests.cs` on every build; the campaign is supplementary evidence outside the trace matrix.

## Test Environments

Integration tests are executed across the following environments to satisfy multi-runtime and
multi-platform requirements:

| Runtime | Platform |
| --- | --- |
| .NET 10.0 | Windows |
| .NET 10.0 | Linux |
| .NET 10.0 | macOS |
| .NET 11.0 | Windows |
| .NET 11.0 | Linux |
| .NET 11.0 | macOS |

All integration test scenarios are expected to produce identical results on all supported runtime
and platform combinations.

## Acceptance Criteria

The system-level verification is considered complete and passing when:

1. All integration test scenarios defined in `IntegrationTests.cs` execute and report
   a passing result in the CI pipeline across all supported runtime and platform combinations
   listed in the Test Environments table.
2. No integration test exits with an unexpected exit code or fails an assertion.
3. The `--validate` flag integration test passes, confirming that the installed tool
   is self-consistent.
4. The `help` command lists the topics with exit code 0, and exits with code 2 for an unknown
   topic.
5. Every command example in the help cards gives the exit code and output that its card states.
6. Missing folders of `--log` and `--results` files are created, a results file is written in one step, a log
   replaces the log of an earlier run, a link at either path is replaced and not written through, and a folder
   that cannot be created, an option given in place of a value, or a configuration file that is not valid YAML
   gives an `Error:` line and exit code 1.
7. Glob patterns select the same files on every platform (case ignored, dot files matched, `?` and bracket
   classes), cannot name a path outside the configuration folder by their text (a link inside the folder is
   followed, by design), and a malformed pattern gives an `Error:`
   line that names the pattern and the test and exit code 1.
8. A file or configuration beyond a fixed limit (text size, nesting depth, alias expansion, archive entry count,
   nested archive size) fails only its own test, or is a configuration error, with a message that names the limit
   and exit code 1, and the run completes. The limit on the expanded bytes of an archive (8 GiB) is verified by the
   unit tests with reduced limits, not at system level.

Failure of any single integration test scenario constitutes a system-level acceptance failure.

## External Interface Simulation

At the system level, no interfaces are mocked. All external interfaces are exercised with real
implementations:

- **Standard output / standard error** — Captured by `Runner.Run` and returned as a combined
  string for assertion.
- **File system** — Temporary files and directories are created and cleaned up within each test.
- **Process exit code** — Returned by `Runner.Run` and asserted directly.
- **Environment variables** — The password tests set the variable only in the environment of the
  child process, with `Runner.RunWithEnvironment`, so the environment of the test process is never
  changed.

## Integration Test Scenarios

The following integration test scenarios are defined in `IntegrationTests.cs`.

### IntegrationTest_VersionFlag_OutputsVersion

**Scenario**: The `--version` flag is passed as the sole argument.

**Expected**: Exit code 0; combined output contains a semantic version string.

### IntegrationTest_HelpFlag_OutputsUsageInformation

**Scenario**: The `--help` flag is passed as the sole argument.

**Expected**: Exit code 0; combined output contains the text "Usage".

### IntegrationTest_ValidateFlag_RunsValidation

**Scenario**: The `--validate` flag is passed as the sole argument.

**Expected**: Exit code 0; combined output contains "Total Tests:".

### IntegrationTest_ValidateWithResults_GeneratesTrxFile

**Scenario**: The `--validate` flag is combined with `--results <path>.trx`.

**Expected**: Exit code 0; a TRX file is created at the specified path containing a `<TestRun`
XML element.

### IntegrationTest_ValidateWithResults_GeneratesJUnitFile

**Scenario**: The `--validate` flag is combined with `--results <path>.xml`.

**Expected**: Exit code 0; a JUnit XML file is created at the specified path containing a
`<testsuites` XML element.

### IntegrationTest_SilentFlag_SuppressesOutput

**Scenario**: The `--silent` flag is passed with a configuration whose only assertion passes.

**Expected**: Exit code 0; combined output is empty.

### IntegrationTest_LogFlag_WritesOutputToFile

**Scenario**: The `--log <path>` flag is passed with a configuration whose only assertion passes.

**Expected**: Exit code 0; the log file is created and contains output.

### IntegrationTest_UnknownArgument_ReturnsError

**Scenario**: An unrecognized argument is passed.

**Expected**: Exit code non-zero; combined output contains an error message.

### IntegrationTest_OutputFiles_MissingFolder_CreatesFolders

**Scenario**: The `--validate` flag is combined with `--log` and `--results` paths below folders
that do not exist.

**Expected**: Exit code 0; the log file and the TRX file are written into the newly created
folders.

### IntegrationTest_AssertionResults_MissingFolder_CreatesFolder

**Scenario**: A passing configuration file is run with a `--results <path>.xml` path below
folders that do not exist.

**Expected**: Exit code 0; the JUnit XML file is written into the newly created folder and
contains a `<testsuites` XML element.

### IntegrationTest_LogFlag_FolderCannotBeCreated_ReportsError

**Scenario**: The `--log` path names a folder that is an existing file.

**Expected**: Exit code 1; the combined output is a single `Error: Failed to open log file ...`
line with no `Unexpected error`.

### IntegrationTest_ResultsFlag_FolderCannotBeCreated_ReportsError

**Scenario**: The `--validate` flag is combined with a `--results` path whose folder is an
existing file.

**Expected**: Exit code 1; the self-tests run, and the combined output contains
`Error: Failed to write results file:` and no `Unexpected error`.

### IntegrationTest_ResultsFile_HardLinkAtPath_ReplacesLinkNotTarget

**Scenario**: The `--validate` flag is combined with a `--results` path that is a hard link of an existing file.

**Expected**: Exit code 0; the results path holds the TRX document and the other name of the file keeps its
content.

### IntegrationTest_ResultsFile_ExistingFile_IsFullyReplaced

**Scenario**: The `--validate` flag is combined with a `--results` path that is a long JUnit file from an
earlier run.

**Expected**: Exit code 0; the file holds only the new JUnit document, and the results file is the only file
in its folder (no temporary file is left).

### IntegrationTest_LogFile_PreviousLogReplaced

**Scenario**: The `--validate` flag is combined with a `--log` path that holds the log of an earlier run.

**Expected**: Exit code 0; the log contains this run's output and nothing of the earlier log.

### IntegrationTest_LogFile_HardLinkAtPath_ReplacesLinkNotTarget

**Scenario**: The `--validate` flag is combined with a `--log` path that is a hard link of an existing file.

**Expected**: Exit code 0; the log path holds the log and the other name of the file keeps its content.

### IntegrationTest_GlobPatterns_CaseInsensitiveAndDotFiles_MatchOnEveryPlatform

**Scenario**: A configuration whose patterns differ in case from the file names, match a dot file, use `?` and
a bracket class, and end in a slash, run against a folder with a Markdown file, a dot file, and a file in a
folder.

**Expected**: Exit code 0; every pattern matches exactly one file.

### IntegrationTest_GlobPatterns_OutsideConfigFolder_MatchNothing

**Scenario**: The configuration file is in a folder, and its pattern `../outer.txt` names a file that exists
beside that folder.

**Expected**: Exit code 1; the output reports that the pattern matched no files. This shows that the pattern
text cannot climb out of the folder; it does not say that a link inside the folder cannot reach outside (a link
is followed, by design; see `FileAssertFile_Run_GlobDirectory_LinkToOutsideTarget_IsFollowedAndRead`).

### IntegrationTest_InvalidPattern_ReportsErrorNamingPatternAndTest

**Scenario**: A configuration whose pattern is `**.txt`.

**Expected**: Exit code 1; the output contains `Invalid pattern '**.txt' in test 'Bad Pattern'` and no
`Unexpected error`.

### IntegrationTest_GlobPatterns_AbsoluteAndUncPatterns_AreConfigurationErrors

**Scenario**: Three configurations: one with the pattern `/a.txt` (a single leading slash), one with the UNC
pattern `\\server\share\a.txt`, and one with the drive pattern `C:/a.txt`, run against a folder that holds `a.txt`.

**Expected**: The single-slash configuration exits 0 (the pattern is anchored at the configuration folder). The other
two exit 1 with
`Error: Invalid pattern 'P' in test 'T': absolute and UNC paths are not supported; patterns are relative to the configuration folder`
on every operating system.

### IntegrationTest_LogFlag_FollowedByOption_ReportsMissingValue

**Scenario**: The arguments `--log --silent` are passed in an empty working folder.

**Expected**: Exit code 1; the combined output is exactly
`Error: --log requires a filename argument` (no parameter-name suffix), and no file is created.

### IntegrationTest_InvalidYamlConfig_ReportsError

**Scenario**: The `--config` flag names a configuration file that is not valid YAML.

**Expected**: Exit code 1; the combined output contains an `Error: ` line and no
`Unexpected error`, confirming the YAML parser failure is reported as an expected error.

### IntegrationTest_TestFiltering_OnlyRunsMatchingTests

**Scenario**: A configuration file with a passing test tagged `smoke` and a failing test tagged `regression` is
supplied; the tag `smoke` is passed as a positional filter argument.

**Expected**: Exit code 0; only the test with the tag is executed (the failing test is skipped).

### IntegrationTest_TestFiltering_ByName_OnlyRunsNamedTest

**Scenario**: A configuration file with a passing test `Passing Check` and a failing test `Failing Check` (no tags) is
supplied; the name `passing check` (a different case) is passed as a positional filter argument, with `--results` and
a `.trx` path.

**Expected**: Exit code 0; the results file holds only `Passing Check`, as `Passed`; the failing test is not
executed.

### IntegrationTest_ValidConfig_PassingAssertions_ReturnsZero

**Scenario**: A valid configuration file is supplied where all file assertions pass.

**Expected**: Exit code 0.

### IntegrationTest_ValidConfig_FailingAssertions_ReturnsNonZero

**Scenario**: A configuration file is supplied where a `text:` rule requires `Copyright` in a file that does not
contain it, and the tool is run with `--config` (without `--silent`, so the output is captured).

**Expected**: Exit code 1 (not just non-zero, so a configuration error cannot satisfy it); the output contains
`does not contain expected text 'Copyright'`.

### IntegrationTest_DefaultBehavior_RunsConfigFromWorkingDirectory_ReturnsZero

**Scenario**: The tool is invoked with no arguments from a working directory containing a
`.fileassert.yaml` file whose assertions are satisfied.

**Expected**: Exit code 0; the default-named configuration is loaded and executed from the
current working directory without an explicit `--config` argument.

### IntegrationTest_NoMatchingFiles_ReportsErrorAndReturnsNonZero

**Scenario**: A configuration file has a test whose pattern matches no file and declares none of
`min`, `max`, and `count`.

**Expected**: Exit code 1; the output contains `Error: pattern '<pattern>' in test '<name>' matched no
files`.

### IntegrationTest_NoMatchingFiles_CountZero_ReturnsZero

**Scenario**: A configuration file has patterns that match no file and declare `count: 0` and `max: 0`.

**Expected**: Exit code 0; no no-match message is written.

### IntegrationTest_ZipAssert_EntryPatternMatchesNothing_ReportsError

**Scenario**: A configuration file has a `zip:` block whose entry pattern matches nothing in the archive
and declares none of `min`, `max`, and `count`.

**Expected**: Exit code 1; the message names the pattern, the test, and the archive.

### IntegrationTest_EmptySuite_ReportsErrorAndReturnsNonZero

**Scenario**: A configuration file contains `tests: []`.

**Expected**: Exit code 1; the output contains `Error: Configuration must specify at least one test under
'tests:'`.

### IntegrationTest_TestWithoutFiles_ReportsErrorAndReturnsNonZero

**Scenario**: A configuration file has a named test with no `files` key.

**Expected**: Exit code 1; the output contains `Error: Test '<name>' must specify at least one entry under
'files:'`.

### IntegrationTest_NoMatchingTest_ReportsErrorAndReturnsNonZero

**Scenario**: A valid, passing configuration is run with a positional filter that names no test or tag.

**Expected**: Exit code 1; the output contains `Error: no test matches '<filter>'`.

### IntegrationTest_NoMatchingTest_FilterWithControlCharacters_IsEscaped

**Scenario**: A valid, passing configuration is run with `--log` and a positional filter that holds an escape character
(`\u001B[31m`) and a right-to-left override.

**Expected**: Exit code 1; the console and the log hold `Error: no test matches 'bad\u001B[0m\u202E'` with the
escapes written as text, and the log holds neither raw character.

**Requirement coverage**: `FileAssert-System-EscapedMessages`.

### IntegrationTest_UnknownKeyWithEscapedNewline_ReportsExactlyOneErrorLine

**Scenario**: A configuration whose only problem is the quoted key `"bad\nError: forged"` (a line feed, then text that
looks like an error line) is run with `--config`.

**Expected**: Exit code 1; exactly one output line starts with `Error: `, `Error: Unknown key 'bad\nError: forged' at
the top level (line 1, column 1) - remove it or turn it into a comment`, and only that line holds the text `forged`, so
the key cannot forge an `Error:` line.

**Requirement coverage**: `FileAssert-System-EscapedMessages`.

### IntegrationTest_FailingTestWithEscapeInDescription_HeaderIsEscaped

**Scenario**: A failing test has a description with an ANSI escape sequence and a line feed; the tool is run with
`--log`.

**Expected**: Exit code 1; the console and the log hold the header `Test 'Docs' failed - description: Red
\u001B[31mtext\u001B[0m second line` on one line, and the log holds no raw escape character.

**Requirement coverage**: `FileAssert-System-EscapedMessages`.

### IntegrationTest_FailingTestWithOversizedNameDescriptionAndPattern_MessagesAreBounded

**Scenario**: A failing test has a 250-character name, a description that folds to 499 characters, and a 256-character
pattern that matches nothing; the tool is run with `--log`, and then again with the full name as the filter.

**Expected**: Exit code 1; the console and the log hold the header `Test '<first 200 characters>...' failed -
description: <first 200 characters>...` and the error `Error: pattern '<first 200 characters>...' in test
'<first 200 characters>...' matched no files` on one line each. The run with the full name as the filter selects the
test (it runs and fails with the same header) and reports no `no test matches` error.

**Requirement coverage**: `FileAssert-System-EscapedMessages`.

### IntegrationTest_MissingConfigFileWithVeryLongPath_ErrorIsBounded

**Scenario**: `--config` names a file by a path of 700 characters that does not exist.

**Expected**: Exit code 1; the error is `Configuration file not found: '<first 512 characters>...'`.

**Requirement coverage**: `FileAssert-System-EscapedMessages`.

### IntegrationTest_MissingDefaultConfig_ReportsErrorAndReturnsNonZero

**Scenario**: The tool is invoked with no arguments from a working directory that has no
`.fileassert.yaml`.

**Expected**: Exit code 1; the output contains `No configuration file found at '.fileassert.yaml'`
and the guidance to specify a file with `--config`.

### IntegrationTest_UnknownKey_ReportsLocationAndSuggestion

**Scenario**: A configuration whose file entry has a misspelled optional key (`szie` beside `pattern` and
`count`) is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Unknown key 'szie' in tests[0].files[0] (line 6,
column 9) - did you mean 'min-size'?`.

### IntegrationTest_UnknownTopLevelKey_MisspelledTests_ReportsUnknownKey

**Scenario**: A configuration whose only top-level key is the misspelled `teests` is run with `--config`.

**Expected**: Exit code 1; the output contains
`Error: Unknown key 'teests' at the top level (line 1, column 1) - did you mean 'tests'?` and does not contain the
missing tests list message.

### IntegrationTest_SeveralUnknownKeys_ReportsEachWithHintOrSuggestion

**Scenario**: A configuration with the misspelled test key `tag`, the misspelled file entry key `szie`, and the key
`description` on a file entry (which matches no key) is run with `--config`.

**Expected**: Exit code 1; the output has exactly three `Error:` lines, in the order of the file: `Unknown key 'tag' in
tests[0] (line 3, column 5) - did you mean 'tags'?`, `Unknown key 'szie' in tests[0].files[0] (line 6, column 9) -
did you mean 'min-size'?`, and `Unknown key 'description' in tests[0].files[0] (line 7, column 9) - remove it or turn
it into a comment`.

### IntegrationTest_MoreThanTwentyErrors_ReportsCapAndRemainder

**Scenario**: A configuration with 25 unknown keys in one file entry is run with `--config`.

**Expected**: Exit code 1; the output has 21 `Error:` lines: 20 unknown keys in document order (`bogus1` to `bogus20`)
and `Error: ... and 5 more`; `bogus21` is not named.

### IntegrationTest_YamlSyntaxError_ReportsOnlyYamlError

**Scenario**: A configuration with an unknown key followed by a flow sequence that is never closed is run with
`--config`.

**Expected**: Exit code 1; the output has a single `Error:` line, from the YAML parser, and no `Unknown key`.

### IntegrationTest_UnknownKeyWithTag_ReportsKeyAndTagInDocumentOrder

**Scenario**: A configuration with a top-level unknown key whose value carries an unsupported tag, and a file entry
whose `pdf:` value is `!other {}`, is run with `--config`.

**Expected**: Exit code 1; four `Error:` lines in the order of the file: the unknown key, the tag below it, the empty
section `pdf` (the key), and the tag of its value.

### IntegrationTest_MultiKeyRule_ReportsKeys

**Scenario**: A configuration whose `text` rule item sets both `contains` (which the file satisfies) and
`matches` (which it does not) is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Rule must specify only one key, but specifies
'contains' and 'matches'`, so the rule is refused and not partly applied.

### IntegrationTest_NoMatchingQuery_ReportsErrorAndReturnsNonZero

**Scenario**: A configuration has an `xml`, an `html`, a `json`, and a `yaml` query, each for something absent
from its document and each declaring none of `count`, `min`, and `max`.

**Expected**: Exit code 1; the output contains one message per query of the form `query '<query>' matched
nothing`, followed by `a query that declares none of count, min, or max must match at least once`.

### IntegrationTest_NoMatchingQuery_CountZero_ReturnsZero

**Scenario**: A configuration has queries for something absent that declare `count: 0` (xml), `max: 0` (json),
and `min: 0` (yaml).

**Expected**: Exit code 0; no `matched nothing` message is written.

### IntegrationTest_NoMatchingQuery_ResultsFilesCarryFailureMessage

**Scenario**: The configuration of an xml query that matches nothing is run twice with `--silent`, once with
`--results <path>.trx` and once with `--results <path>.xml`.

**Expected**: Exit code 1 for both; the TRX `Message` and the JUnit `failure` `message` attribute contain
`query '//missing' matched nothing`.

### IntegrationTest_EmptySection_ReportsLocationAndReturnsNonZero

**Scenario**: A configuration whose file entry has `text:` with no value is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Empty section 'text' in tests[0].files[0] (line 6,
column 9) - it would check nothing; add a check or remove it`.

### IntegrationTest_EmptyKey_ReportsNoValue

**Scenario**: A configuration whose file entry has `min-size:` with no value is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Key 'min-size' in tests[0].files[0] has no value (line
6, column 9) - give it a value or remove it`.

### IntegrationTest_EmptySection_WithResults_WritesNoResultsFile

**Scenario**: A configuration with `text: []` is run with `--results <path>.trx`.

**Expected**: Exit code 1; the output contains `Error: Empty section 'text'` and no results file exists,
because the configuration is rejected before any test runs.

**Boundary / error path**: Pins the documented behavior that a configuration error has no per-test result.

### IntegrationTest_PdfWithoutChecks_ReportsError

**Scenario**: A configuration whose `pdf` block holds only a `password` is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: PDF assertion must specify at least one check, such as
'pages', 'metadata', 'text', or 'well-formed'` and does not contain the password.

### IntegrationTest_EmptyRuleValue_ReportsError

**Scenario**: A configuration whose `text` rule has `contains: ""` is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Empty value for 'contains' in
tests[0].files[0].text[0] (line 7, column 13) - give it a value or remove it`.

### IntegrationTest_PassingAssertions_WritesTrxWithPassedResults

**Scenario**: All assertions pass and `--results <path>.trx` is specified.

**Expected**: Exit code 0; TRX file contains passing test results.

### IntegrationTest_FailingAssertions_WritesJUnitWithFailedResults

**Scenario**: At least one assertion fails and `--results <path>.xml` is specified.

**Expected**: Exit code non-zero; JUnit file contains failing test results.

### IntegrationTest_FailingAssertions_ResultsFilesCarryFailureMessage

**Scenario**: An assertion fails and the tool is run twice with `--silent`, once with
`--result <path>.trx` (the alias) and once with `--results <path>.xml`.

**Expected**: Exit code 1 both times; the TRX `<Message>` and the JUnit `<failure message>` both
contain the text that the failed assertion names. The password scenario
`IntegrationTest_PdfPassword_Secret_NeverInOutputLogOrResults` shows that the messages in the
results hold no secret.

### IntegrationTest_FailingDescribedTest_ShowsDescriptionOnConsoleAndLog

**Scenario**: A test with a description and two failing file entries is run with `--config` and `--log`.

**Expected**: Exit code 1; the console and the log both contain `Test 'Docs' failed - description: The documentation
files are generated`; the log holds it exactly once, directly before the first error line, and the second error line
follows the first.

### IntegrationTest_FailingTestWithoutDescription_ShowsNameOnlyHeader

**Scenario**: A test without a description and one failing file entry is run with `--config` and `--log`.

**Expected**: Exit code 1; the log has the line `Test 'Docs' failed` exactly, the error line follows it directly, no
line from the header to the end is empty, and neither the output nor the header mentions a description or a placeholder
such as `(none)`.

### IntegrationTest_PassingTest_ShowsNoHeader

**Scenario**: A test with a description and a test without one, both passing, are run with `--config`.

**Expected**: Exit code 0; the output contains neither `failed` nor the description.

### IntegrationTest_FailingDescribedTest_Silent_LogOnly

**Scenario**: A failing described test is run with `--silent`, `--config`, and `--log`.

**Expected**: Exit code 1; the console output is empty; the log contains the header.

### IntegrationTest_FailingDescribedTest_ResultsFilesCarryHeader

**Scenario**: A failing described test, a failing test without a description, and a passing described test are run twice
with `--silent`, once with `--results <path>.trx` and once with `--results <path>.xml`.

**Expected**: Exit code 1 both times; each file holds two failure messages, which start with
`Test 'Described' failed - description: The documentation files are generated` and `Test 'Plain' failed`; the passing
test has no message.

### IntegrationTest_MultiLineDescription_HeaderIsOneLine

**Scenario**: A test whose description is a double-quoted string folded over two lines fails, with `--silent` and
`--log`.

**Expected**: The log holds the header on one line with the two lines of the description joined by a single space.

### IntegrationTest_BlankDescription_ReportsLocation

**Scenario**: A test with `description: ""` is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Empty value for 'description' in tests[0] (line 3, column 5) -
give it a value or remove it`.

### IntegrationTest_MultiLineTestName_ReportsLocation

**Scenario**: A test whose `name` is a two-line block scalar is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Test name in tests[0] (line 2, column 5) must be a single line
without control characters`.

### IntegrationTest_DescriptionOnFileEntry_ReportsUnknownKey

**Scenario**: A file entry with a `description` key is run with `--config`.

**Expected**: Exit code 1; the output contains `Error: Unknown key 'description' in tests[0].files[0] (line 5, column
9) - remove it or turn it into a comment`.

### IntegrationTest_MinCountConstraint_TooFewFiles_ReturnsNonZero

**Scenario**: A `min: 1` constraint is configured for `*.txt` but no matching file exists.

**Expected**: Exit code 1; the output contains `matched 0 file(s), but expected at least 1`.

### IntegrationTest_MaxCountConstraint_TooManyFiles_ReturnsNonZero

**Scenario**: A `max: 1` constraint is configured for `*.txt` but two matching files exist.

**Expected**: Exit code 1; the output contains `matched 2 file(s), but expected at most 1`.

### IntegrationTest_RegexRule_MatchingContent_ReturnsZero

**Scenario**: A `matches` regex rule is configured and the file content matches the pattern.

**Expected**: Exit code 0.

### IntegrationTest_RegexRule_NonMatchingContent_ReturnsNonZero

**Scenario**: A `matches` regex rule for a version number (`\d+\.\d+\.\d+`) is configured and the file content
(`no version here`) does not match.

**Expected**: Exit code 1; the output contains `does not match pattern`.

### IntegrationTest_ExactCountConstraint_WrongCount_ReturnsNonZero

**Scenario**: An exact `count: 1` constraint is configured for `*.txt` but two matching files exist.

**Expected**: Exit code 1; the output contains `matched 2 file(s), but expected exactly 1`.

### IntegrationTest_FileSizeConstraints_TooSmall_ReturnsNonZero

**Scenario**: A `min-size: 10` constraint is configured and the only matching file is empty.

**Expected**: Exit code 1; the output contains `is 0 byte(s), which is less than the minimum 10 bytes`.

### IntegrationTest_FileSizeConstraints_TooLarge_ReturnsNonZero

**Scenario**: A `max-size: 5` constraint is configured and the matching file is larger than 5 bytes.

**Expected**: Exit code 1; the output contains `which exceeds the maximum 5 bytes`.

### IntegrationTest_DoesNotContainRule_ForbiddenTextPresent_ReturnsNonZero

**Scenario**: A `does-not-contain: password123` rule is configured and the file contains `password123`.

**Expected**: Exit code 1; the output contains `contains forbidden text 'password123'`.

### IntegrationTest_DoesNotContainRegexRule_ForbiddenPatternMatches_ReturnsNonZero

**Scenario**: A `does-not-contain-regex: FATAL|ERROR` rule is configured and the file contains `FATAL`.

**Expected**: Exit code 1; the output contains `matches forbidden pattern 'FATAL|ERROR'`.

### IntegrationTest_XmlAssert_PassingQuery_ReturnsZero

**Scenario**: An XML XPath assertion is configured and the query matches the expected result.

**Expected**: Exit code 0.

### IntegrationTest_XmlAssert_InvalidFile_ReturnsNonZero

**Scenario**: An XML assertion is configured but the target file (`this is not xml <<>>`) is not valid XML.

**Expected**: Exit code 1; the output contains `config.xml' could not be parsed as an XML document`.

### IntegrationTest_HtmlAssert_PassingQuery_ReturnsZero

**Scenario**: An HTML XPath assertion is configured and the query matches the expected result.

**Expected**: Exit code 0.

### IntegrationTest_YamlAssert_PassingQuery_ReturnsZero

**Scenario**: A YAML path assertion is configured and the query matches the expected result.

**Expected**: Exit code 0.

### IntegrationTest_JsonAssert_PassingQuery_ReturnsZero

**Scenario**: A JSON path assertion is configured and the query matches the expected result.

**Expected**: Exit code 0.

### IntegrationTest_PdfAssert_InvalidFile_ReturnsNonZero

**Scenario**: A PDF assertion is configured but the target file (`report.pdf`, holding the text `not a real pdf`) is
not a valid PDF.

**Expected**: Exit code 1; the output contains `report.pdf' could not be parsed as a PDF document`.

### IntegrationTest_PdfAssert_FailingAssertion_ReturnsNonZero

**Scenario**: A `pdf:` block with `pages` `min: 2` is configured against a valid PDF that has one page.

**Expected**: Exit code 1; the output contains `PDF has 1 page(s) which is below the minimum of 2`.

### IntegrationTest_PdfDocumentChecks_AllChecksSatisfied_ReturnsZero

**Scenario**: One `pdf:` block declares `version`, `tagged`, `encrypted`, `conformance` (PDF/A-3B and
PDF/UA-1), `attachments`, `bookmarks`, `form-fields`, `well-formed`, `text-complete`, `hidden-text`, and a
`Language` metadata rule. It is run against a generated PDF that is tagged, claims PDF/UA-1 and PDF/A-3B,
and has a language, one attachment, and two bookmarks.

**Expected**: Exit code 0.

### IntegrationTest_PdfDocumentChecks_ViolatedChecks_ReportsEachFailure

**Scenario**: The same configuration is run against a plain PDF, and the log file is read.

**Expected**: Exit code non-zero and the log reports each violated key: not tagged, no PDF/A claim, no
PDF/UA claim, too few attachments, too few bookmarks, and the language that does not match.

### IntegrationTest_PdfDocumentChecks_InvalidConfiguration_ReportsConfigurationError

**Scenario**: The `version` minimum is the text `one.four`.

**Expected**: Exit code 1 and the output has an `Error:` line that says the version is not valid.

### IntegrationTest_PdfDocumentChecks_FailingFile_OtherTestsStillRun

**Scenario**: A configuration has two tests: the first asserts `tagged: true` on a plain PDF and fails;
the second asserts a tagged PDF and passes. Results are written with `--results`.

**Expected**: Exit code non-zero and the results file records both tests, one failed and one passed, so
a failure does not stop the run.

### IntegrationTest_PdfConformanceChecks_CleanDocuments_ReturnsZero

**Scenario**: One `pdf:` block declares `pdfa-clean: true` and `pdfua-clean: true`. It is run against a
generated blank-page PDF that is PDF/A-3B, tagged, and has a language and a title.

**Expected**: Exit code 0.

### IntegrationTest_PdfConformanceChecks_ProblemsFound_ReportsEachProblem

**Scenario**: The same configuration is run against a plain PDF, and the log file is read.

**Expected**: Exit code non-zero and the log reports that the PDF/A check and the PDF/UA check found
issues.

### IntegrationTest_PdfConformanceChecks_UnsupportedPdfaPart_ReportsCannotBeValidated

**Scenario**: The same configuration is run against a PDF whose XMP metadata claims PDF/A-1B.

**Expected**: Exit code non-zero and the log says that the PDF claims PDF/A-1B, that the check supports
only PDF/A-3, and that the document cannot be validated.

### IntegrationTest_PdfSignatureChecks_ValidSignature_ReturnsZero

**Scenario**: One `pdf:` block declares `signatures` with a `count` minimum of one, `valid`, and
`covers-whole-file`. It is run against a generated PDF that is signed with a certificate created for the test.

**Expected**: Exit code 0.

### IntegrationTest_PdfSignatureChecks_TamperedSignature_ReportsInvalid

**Scenario**: The same configuration is run against a signed PDF with a byte changed inside the signed range,
and the log file is read.

**Expected**: Exit code non-zero and the log says that the signatures are not valid and names the signature as
not intact.

### IntegrationTest_PdfSignatureChecks_SelfSignedCertificate_ReportsNotTrusted

**Scenario**: The configuration also declares `trusted` and is run against a self-signed PDF. The offline
operating system policy cannot trust a certificate that nobody installed, so the passing trust path is covered
by the unit tests with an injected policy.

**Expected**: Exit code non-zero and the log says that the signatures are not trusted, and not that they are
not valid.

### IntegrationTest_PdfSignatureChecks_InvalidConfiguration_ReportsConfigurationError

**Scenario**: The `signatures` block declares `valid: false`.

**Expected**: Exit code 1 and the output has an `Error:` line that says `signatures valid` must be true.

### IntegrationTest_PdfPassword_LiteralPassword_ReturnsZero

**Scenario**: A PDF assertion with a literal `password` is configured against an AES-256 encrypted
PDF that has a user password; metadata and text rules are asserted.

**Expected**: Exit code 0.

### IntegrationTest_PdfPassword_EnvironmentVariable_ReturnsZero

**Scenario**: The `password` is `'${FILEASSERT_TEST_PDF_PASSWORD}'`, and the variable is set in the
environment of the child process that runs the tool.

**Expected**: Exit code 0.

### IntegrationTest_PdfPassword_ZipEntryEnvironmentVariable_ReturnsZero

**Scenario**: A zip archive holds an encrypted PDF; a `zip:` assertion applies a `pdf:` assertion
whose `password` is an environment reference, set in the environment of the child process.

**Expected**: Exit code 0.

### IntegrationTest_PdfPassword_UndefinedVariable_NamesVariableAndFails

**Scenario**: The `password` refers to a variable that is removed from the environment of the child
process.

**Expected**: Exit code non-zero and the output says that the environment variable, named in the
message, is not defined.

### IntegrationTest_PdfPassword_WrongPassword_ReportsIncorrectPassword

**Scenario**: The `password` is not the password of the encrypted PDF.

**Expected**: Exit code non-zero and the output says that the document is encrypted and the password
is incorrect.

### IntegrationTest_PdfPassword_MissingPassword_ReportsHint

**Scenario**: No `password` is given for an encrypted PDF that needs a user password.

**Expected**: Exit code non-zero and the output says that the document requires a password and names
the `password` option.

### IntegrationTest_PdfPassword_MalformedReference_ReportsConfigurationError

**Scenario**: The `password` contains a `${` that is not closed.

**Expected**: Exit code non-zero and the output has an `Error:` line that says the environment
variable reference is malformed and does not contain the password text.

### IntegrationTest_PdfPassword_Secret_NeverInOutputLogOrResults

**Scenario**: The tool runs six configurations (literal and environment passwords that are right,
a wrong environment password, a wrong literal password, an undefined variable inside a longer
password, and a malformed reference), each with `--log` and once with a TRX and once with a JUnit
results file.

**Expected**: Each run gives the expected exit code, and neither the console output, the log file,
nor the results file contains any password or any text of a password around a reference.

### IntegrationTest_ZipAssert_PassingQuery_ReturnsZero

**Scenario**: A zip assertion is configured and the archive contains entries that satisfy
the declared constraints.

**Expected**: Exit code 0.

### IntegrationTest_ZipAssert_InvalidFile_ReturnsNonZero

**Scenario**: A zip assertion is configured but the target file (`invalid.zip`, holding the text `this is not a zip
file`) is not a valid zip archive.

**Expected**: Exit code 1; the output contains `invalid.zip' could not be read as a zip archive`.

### IntegrationTest_ZipAssert_TextAssertionPassing_ReturnsZero

**Scenario**: A zip assertion declares a text content rule against an entry whose content
satisfies the rule.

**Expected**: Exit code 0.

### IntegrationTest_ZipAssert_TextAssertionFailing_ReturnsNonZero

**Scenario**: A zip assertion declares a text content rule (`contains: not-present`) against the entry `readme.txt`
of `archive.zip`, whose content (`goodbye world`) does not satisfy the rule.

**Expected**: Exit code 1; the output contains the entry path `archive.zip > readme.txt` and
`does not contain expected text 'not-present'`.

### IntegrationTest_ZipAssert_XmlAssertionPassing_ReturnsZero

**Scenario**: A zip assertion declares an XML XPath assertion against a zip entry whose XML
satisfies the query constraint.

**Expected**: Exit code 0.

### IntegrationTest_ZipAssert_NestedZipTextContent_ReturnsZero

**Scenario**: A zip assertion targets an entry that is itself a zip archive (zip-in-zip), and a
text content rule against the nested entry is satisfied.

**Expected**: Exit code 0.

### IntegrationTest_ZipAssert_FailingContentAssertion_ErrorContainsEntryPath

**Scenario**: A zip assertion's content rule fails for an entry inside the archive.

**Expected**: Exit code non-zero; the error message contains the breadcrumb-style entry path
identifying the enclosing archive and the failing entry.

### IntegrationTest_CorruptZipEntry_FailsOnlyThatTest_RunContinues

**Scenario**: A configuration holds two tests. The first checks an archive that opens correctly but whose only
entry has a damaged local file header; the second checks a healthy text file. The tool is run with `--results` and a
`.trx` path.

**Expected**: Exit code 1; the output names the damaged entry (`archive.zip > inner.txt`) and says that it could
not be read as text; the output contains neither `Unhandled exception` nor `Unexpected error`; the results file
records the first test as `Failed` and the second as `Passed`, proving that the failure was contained to its test
and that the run continued and wrote its results.

### IntegrationTest_HostileFiles_ReportFailuresAndNeverCrash

**Scenario**: A configuration holds six tests, each over one file: an archive with a damaged entry, an XML document
whose DTD defines nested entities (an entity-expansion bomb), an XML document queried with `count(//a)`, a YAML
file of 100,000 nested sequences, JSON with an escaped lone surrogate in a property name, and a healthy text file.

**Expected**: Exit code 1; the run completes; the output contains none of `Unhandled exception`,
`Unexpected error`, or `failed unexpectedly`; each hostile file is named with its own failure message (the entry
could not be read, the XML could not be parsed, the query must select elements, the YAML could not be parsed, the
query could not be evaluated); the results file records the five hostile tests as `Failed` and the healthy test as
`Passed`. The deeply nested XML and HTML cases and the oversize content belong to the fixed-limits scenarios below and
are not part of this scenario.

### IntegrationTest_OversizeContent_FailsWithLimitMessage

**Scenario**: A configuration holds three tests: a `text:` check of a 65 MiB file of zero bytes (written as a sparse
file), a `zip:` block with a `text:` check of an archive entry that expands to 65 MiB (a zip bomb in miniature, about 65
KiB on disk), and a healthy text file.

**Expected**: Exit code 1; the run completes with none of `Unhandled exception` or `failed unexpectedly`; both oversize
files are named with `could not be read as text: The text content exceeds the fixed limit of 67,108,864 bytes`; the
results file records the two oversize tests as `Failed` and the healthy test as `Passed`.

### IntegrationTest_DeeplyNestedMarkup_FailsWithLimitMessage

**Scenario**: A configuration holds three tests: an `xml:` check of a document of 100,000 unclosed nested elements, an
`html:` check of a page of 100,000 unclosed nested `div` elements, and a healthy text file. Without the fixed nesting
limit each of the two documents takes the parser from half a minute to minutes.

**Expected**: Exit code 1; the run completes with none of `Unhandled exception` or `failed unexpectedly`; the XML file
fails with `The XML document is nested deeper than the fixed limit of 1,000 levels`; the HTML file fails with the
parser's message naming the limit of 1000 nested tags; the results file records the two tests as `Failed` and the
healthy test as `Passed`. The test asserts no time budget: the nesting limit makes it fast, and a regression would make
it very slow.

### IntegrationTest_AliasExpansionBeyondLimit_FailsConfigWithoutCrash

**Scenario**: The configuration file is a document whose aliases expand to far more than 100,000 nodes (an
alias-expansion limit probe, built by code in the test: six levels of nine aliases of the level below).

**Expected**: Exit code 1; the output holds
`Error: The aliases of the document expand to more than 100,000 nodes (line ` with a position; the output contains
neither `Unhandled exception` nor `failed unexpectedly`.

### IntegrationTest_ZipAnnouncingTooManyEntries_FailsWithLimitMessage

**Scenario**: A configuration holds two tests: a `zip:` check of a small valid archive whose ZIP64 end record
announces 500,001 entries, and a healthy text file. The archive stays a few hundred bytes on disk.

**Expected**: Exit code 1; the run completes with none of `Unhandled exception` or `failed unexpectedly`; the archive
is named with `could not be read as a zip archive: The zip archive holds 500,001 entries, more than the fixed limit of
500,000 entries`; the results file records the first test as `Failed` and the healthy test as `Passed`.

### IntegrationTest_NestedArchiveOverLimit_FailsWithLimitMessage

**Scenario**: A configuration holds two tests: a `zip:` check of an archive whose entry `inner.zip`, itself checked as
a zip archive, holds 257 MiB of zero bytes (about 260 KiB on disk), and a healthy text file.

**Expected**: Exit code 1; the run completes with none of `Unhandled exception` or `failed unexpectedly`; the inner
archive is named (`outer.zip > inner.zip`) with `A nested zip archive exceeds the fixed limit of 268,435,456 bytes`; the
results file records the first test as `Failed` and the healthy test as `Passed`. The fixed limit on expanded bytes (8
GiB) is not exercised at system level, because a run would have to decode more than 8 GiB; the unit tests cover it with
reduced limits.

### IntegrationTest_ForwardAliasKeyYaml_FailsFileWithoutCrash

**Scenario**: A configuration holds two tests: a `yaml:` check of a file whose mapping key is an alias of an anchor that
is defined later in the document, and a healthy text file. Such a document cannot be resolved; the fuzz campaign found
the shape, which once ended the process with a stack overflow in another YAML library.

**Expected**: Exit code 1; the run completes with none of `Stack overflow` or `failed unexpectedly`; the YAML file
fails with `could not be parsed as a YAML document`; the results file records the first test as `Failed` and the
healthy test as `Passed`.

### IntegrationTest_ConfigBooleanSpelledYes_ReportsErrorWithLocation

**Scenario**: A configuration writes the boolean key `tagged` of a `pdf:` block as `yes`.

**Expected**: Exit code 1 and
`Error: Value of 'tagged' in tests[0].files[0].pdf (line 6, column 19) must be plain true or false`: YAML 1.2 reads
`yes` as text.

**Requirement coverage**: `FileAssert-System-YamlSyntax`.

### IntegrationTest_ConfigUnknownTag_ReportsErrorWithLocation

**Scenario**: A configuration writes a test name with the tag `!custom`.

**Expected**: Exit code 1 and `Error: Unknown tag '!custom' in tests[0].name (line 2, column 11) - remove the tag`.

**Requirement coverage**: `FileAssert-System-YamlSyntax`.

### IntegrationTest_ConfigMultipleDocuments_ReportsErrorWithLocation

**Scenario**: A configuration has a second YAML document after a `---` marker.

**Expected**: Exit code 1 and `Error: The configuration holds more than one YAML document (line 5, column 1)`.

**Requirement coverage**: `FileAssert-System-YamlSyntax`.

### IntegrationTest_ConfigDuplicateKey_ReportsErrorWithLocation

**Scenario**: A test in the configuration has the key `name` twice.

**Expected**: Exit code 1 and `Error: Duplicate key name (line 3, column 5)`, the position of the second key.

**Requirement coverage**: `FileAssert-System-YamlSyntax`.

### IntegrationTest_ConfigNestingBeyondLimit_ReportsErrorWithLocation

**Scenario**: The configuration is 100,000 nested flow sequences.

**Expected**: Exit code 1 and `Error: The maximum nesting depth of 64 has been exceeded. (line 1, column 65)`, in
bounded time, with no stack overflow.

**Requirement coverage**: `FileAssert-System-YamlSyntax`, `FileAssert-System-NestingLimits`.

### IntegrationTest_HtmlAssert_ZeroMatchingElements_ReturnsNonZero

**Scenario**: An HTML assertion is configured with the XPath query `//nonexistentElement` and a `min: 1`
constraint against a valid page, so the query yields no matching element. The assertion-failure path is exercised
here, not a parse failure; a document that cannot be parsed fails with its own message (see
`IntegrationTest_DeeplyNestedMarkup_FailsWithLimitMessage`).

**Expected**: Exit code 1; the output contains
`query '//nonexistentElement' returned 0 result(s) which is below the minimum of 1`.

### IntegrationTest_YamlAssert_InvalidFile_ReturnsNonZero

**Scenario**: A YAML assertion is configured but the target file (`invalid.yaml`, with a flow sequence that is never
closed) is not valid YAML.

**Expected**: Exit code 1; the output contains `invalid.yaml' could not be parsed as a YAML document`.

### IntegrationTest_JsonAssert_InvalidFile_ReturnsNonZero

**Scenario**: A JSON assertion is configured but the target file (`invalid.json`, holding `{invalid json`) is not
valid JSON.

**Expected**: Exit code 1; the output contains `invalid.json' could not be parsed as a JSON document`.

### IntegrationTest_DepthFlag_ProducesHeadingsAtSpecifiedDepth

**Scenario**: The tool is invoked with `--validate --depth 3` so that the self-validation report is
emitted with its headings shifted to the requested depth. The combined output is captured.

**Expected**: Exit code 0; the combined output contains the top-level validation heading at the
requested depth (`### DEMA Consulting FileAssert`), confirming the `--depth` flag is recognized at
the system boundary and applied to the validation output.

### IntegrationTest_HelpTopics_HelpVerb_ListsTopics

**Scenario**: The `help` command is passed as the sole argument.

**Expected**: Exit code 0; the combined output lists every root topic at the start of a line under
the "Help topics" heading and contains no banner.

### IntegrationTest_HelpTopics_UnknownTopic_ReturnsUsageError

**Scenario**: The arguments `help no-such-topic` name a topic that does not exist.

**Expected**: Exit code 2; the combined output names the topic.

### IntegrationTest_HelpExamples_AllCommandExamples_GiveStatedResults

**Scenario**: The catalog that the tool ships is built, and every command example of every card
is run against the built tool in a scratch folder that holds the source examples of the card and
the files that the examples check.

**Expected**: At least one command example exists, and each run gives the exit code and output
fragments that its card states.
