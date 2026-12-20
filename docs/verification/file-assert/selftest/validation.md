### Validation Verification

This document describes the unit-level verification design for the `Validation` unit. It defines
the test scenarios, dependency usage, and requirement coverage for `SelfTest/Validation.cs`.

#### Verification Approach

`Validation` is verified with unit tests defined in `ValidationTests.cs`. Tests supply a real
`Context` object (not mocked) with a controlled argument set and assert on exit codes, output
content, and result files. Temporary directories are used for result file paths to keep tests
isolated.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `Validation.cs`
meets the project minimum threshold. Every line of the validation information table (header,
separator, and rows) has the same width, the folder of a results file is created when it does
not exist, and a results folder that cannot be created is reported as an error with exit code 1.

#### Dependencies

| Dependency | Usage in Tests |
| ------------------------------ | --------------------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags for each test. |
| `PathHelpers` | Used internally by `Validation` for temp-path construction and results-folder creation; not mocked. |
| `DemaConsulting.TestResults` | Real TRX/JUnit serializers; their output files are inspected by tests. |

No test doubles are introduced at the `Validation` unit level.

#### Test Scenarios

##### Validation_Run_NullContext_ThrowsArgumentNullException

**Scenario**: `Validation.Run` is called with a `null` context argument.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null guard at the unit boundary.

##### Validation_Run_WithSilentContext_PrintsSummary

**Scenario**: `Validation.Run` is called with a silent context (output captured separately).

**Expected**: Summary output contains "Total Tests:", "Passed:", and "Failed:".

##### Validation_Run_InformationTable_AllRowsHaveSameWidth

**Scenario**: `Validation.Run` is called with a silent context and a log file.

**Expected**: The information table in the log has seven lines (header, separator, and five
values, including the time stamp), the header starts with `| Information` and the separator with
`| :`, and every line has the same width.

##### Validation_Run_WithSilentContext_ExitCodeIsZero

**Scenario**: `Validation.Run` is called with a silent context.

**Expected**: `context.ExitCode` is 0 after the run, confirming all sub-tests pass.

##### Validation_Run_WithTrxResultsFile_WritesTrxFile

**Scenario**: `Validation.Run` is called with a context whose `ResultsFile` points to a temporary
`.trx` path.

**Expected**: The file is created at the specified path; it contains a `<TestRun` XML element;
exit code is 0 (the validation suite itself passes).

##### Validation_Run_WithXmlResultsFile_WritesXmlFile

**Scenario**: `Validation.Run` is called with a context whose `ResultsFile` points to a temporary
`.xml` path.

**Expected**: The file is created at the specified path; it contains a `<testsuites` XML element.

##### Validation_Run_WithResultsFileInMissingFolder_WritesFile

**Scenario**: `Validation.Run` is called with a context whose `ResultsFile` is a `.trx` path below
a folder that does not exist.

**Expected**: The folder is created, the file contains a `<TestRun` XML element, and
`context.ExitCode` is 0.

##### Validation_Run_WithResultsFolderBlockedByFile_ReportsError

**Scenario**: `Validation.Run` is called with a silent context, a log file, and a `.trx` results
path whose folder name is taken by an existing file.

**Expected**: `context.ExitCode` is 1 and the log contains `Error: Failed to write results file:`.

**Boundary / error path**: Tests the results-folder failure path.

##### Validation_Run_WithResultsFileAtHardLink_ReplacesLinkNotTarget

**Scenario**: `Validation.Run` is called with a `.trx` results path that is a hard link of an existing file.

**Expected**: The results path holds the TRX document, the other name keeps its content, and
`context.ExitCode` is 0.

**Requirement coverage**: `FileAssert-Validation-ResultsAtomic`.

##### Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile

**Scenario**: `Validation.Run` is called with a context whose `ResultsFile` has a `.json`
extension (an unsupported format).

**Expected**: No file is created at the specified path; no exception is thrown; an error message
is written to `context` indicating the unsupported format.

**Boundary / error path**: Tests the unsupported-format error path.

(boundary condition: unsupported extension is rejected without creating a file).

##### Validation_Run_WithSilentContext_LogContainsFileAssertResults

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains FileAssert results output.

##### Validation_Run_WithSilentContext_LogContainsFileAssertFile

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_File` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertText

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_Text` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertHtml

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_Html` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertXml

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_Xml` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertYaml

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_Yaml` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertJson

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_Json` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertPdf

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_Pdf` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertZip

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log contains output from the `FileAssert_Zip` self-validation test.

##### Validation_Run_WithSilentContext_LogContainsFileAssertNoMatchingFiles

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_NoMatchingFiles` self-validation test as passed, which
means a pattern that matches no file (top level and inside a zip archive) failed with exit code 1
and the message `matched no files`, and the same pattern with `count: 0` passed.

##### Validation_Run_WithSilentContext_LogContainsFileAssertNoMatchingQuery

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_NoMatchingQuery` self-validation test as passed, which means an
XML query with no `count`, `min`, or `max` for an element that the document lacks failed with exit code 1 and
`query '//missing' matched nothing`, and the same query with `count: 0` passed.

##### Validation_Run_WithSilentContext_LogContainsFileAssertEmptySuite

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_EmptySuite` self-validation test as passed, which means an
empty `tests` list, a test without `files`, and a file without a `tests` key each failed with exit code 1.

##### Validation_Run_WithSilentContext_LogContainsFileAssertNoMatchingTest

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_NoMatchingTest` self-validation test as passed, which means
a filter that names no test failed with exit code 1 and `no test matches 'nonexistent'`.

##### Validation_Run_WithSilentContext_LogContainsFileAssertMissingConfig

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_MissingConfig` self-validation test as passed, which means a
run from an empty folder with no `--config` failed with exit code 1 and `No configuration file found`.

##### Validation_Run_WithSilentContext_LogContainsFileAssertUnknownKey

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_UnknownKey` self-validation test as passed, which means a
misspelled key in a file entry and a misspelled top-level key each failed with exit code 1 and an error that
names the key, its position, and the key that was probably meant, and a file entry with a misspelled key and a key
that matches nothing failed with both errors, in the order of the file, each line starting with `Error: `, the
second one ending with `- remove it or turn it into a comment`.

##### Validation_Run_WithSilentContext_LogContainsFileAssertMultiKeyRule

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_MultiKeyRule` self-validation test as passed, which means a
text rule that sets `contains` and `matches`, in either order, failed with exit code 1 and `Rule must specify
only one key, but specifies 'contains' and 'matches'`.

##### Validation_Run_WithSilentContext_LogContainsFileAssertEmptySection

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_EmptySection` self-validation test as passed, which means `text:`
with no value and `pdf: {}` each failed with exit code 1 and `Empty section '<key>' in tests[0].files[0] (line 5,
column 9)`.

##### Validation_Run_WithSilentContext_LogContainsFileAssertTestDescription

**Scenario**: `Validation.Run` is called with a context that has logging enabled.

**Expected**: The log reports the `FileAssert_TestDescription` self-validation test as passed, which means a failing
test with a description was introduced by `Test '<name>' failed - description: <description>`, a failing test without
one by `Test '<name>' failed` on a line of its own, and a passing test wrote no `failed` text and exited with code 0.

##### Validation_Run_WithDepth_UsesSpecifiedHeadingDepth

**Scenario**: `Validation.Run` is called with a context created with `["--depth", "3"]`.

**Expected**: The output uses headings at the specified depth level.

##### Validation_Run_HeaderFields

**Scenario**: `Validation.Run` is called with a real context.

**Expected**: The captured output contains the system information header. Only the "FileAssert"
banner and copyright lines are asserted directly; the additional header fields produced by the
implementation (such as `DotNet Runtime` and `Time Stamp`) are observable in the log but are not
individually asserted because their values are environment-dependent. This is documented here so
that reviewers know the verification covers a representative subset rather than an exhaustive
match of every header field.
