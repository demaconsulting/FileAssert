## Program Verification

This document describes the unit-level verification design for the `Program` unit. It defines the
test scenarios and dependency usage for `Program.cs`.

### Verification Approach

`Program` is verified with unit tests defined in `ProgramTests.cs`. Because `Program` directly
instantiates `Context` from real arguments and calls `Validation.Run` when needed, no mocking is
required. The tests pass controlled argument arrays and assert on captured console output and exit
codes. `Program.Execute` takes the program logic as a delegate, so a test can inject a delegate that throws an
exception of a chosen type and prove how `Execute` reports it and that nothing reaches the caller.

### Dependencies

| Dependency | Usage in Tests |
| -------------- | -------------------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created from the argument array under test. |
| `Validation` | Used directly (not mocked) — called when the validate flag is set. |
| `HelpCommand` | Used directly (not mocked) — answers the `help` command with the embedded cards. |
| `YamlLoader`, `MessageText` | Used directly (not mocked) — word a YAML failure and escape the unexpected-error text. |

No test doubles are introduced at the `Program` level, apart from the delegates that `Execute` accepts; all
collaborators execute their real logic.

### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner against
the .NET runtime specified by the build matrix. No special hardware, peripherals, or
environment configuration is required beyond the standard build toolchain.

### Acceptance Criteria

The Program unit verification passes when all test scenarios listed in
this document execute and pass in the CI pipeline without any test failures, unexpected
exceptions, or assertion errors. Each named scenario must pass on all supported runtime
and platform combinations. `Program.Main` must answer the `help` command before the options
are parsed, and the usage information must end with the pointer to the help command.
`Program.Main` must return exit code 1 and print one `Error:` line on standard error for an
invalid argument, a log file that cannot be opened, and a configuration file that is not valid
YAML. Argument, operation, file-system, bad-data, YAML, and PDF parser exceptions must be
classed as expected errors; other exceptions must not, and `Program.Execute` must report them as one escaped,
bounded `Error: Unexpected error:` line with exit code 1 and never re-throw them.

### Test Scenarios

#### Program_Run_WithVersionFlag_DisplaysVersionOnly

**Scenario**: `Program.Run` is called with a context created from `["--version"]`.

**Expected**: Standard output contains the version string; the word "Copyright" does not appear;
exit code is 0.

#### Program_Run_WithHelpFlag_DisplaysUsageInformation

**Scenario**: `Program.Run` is called with a context created from `["--help"]`.

**Expected**: Standard output contains "Usage:", "Options:", "--version", "--help", the
`--results <file>, --result <file>` option line, and the `fileassert help [topic]` usage line, and
ends with the pointer to the help command; exit code is 0.

#### Program_Main_WithHelpVerb_PrintsHelpIndex

**Scenario**: `Program.Main` is invoked with `["help"]`, which is not an option.

**Expected**: Standard output contains the help topic index (the "Help topics" heading and the
first root topic at the start of a line) and no banner; the return value is 0,
confirming the help command is answered before the options are parsed.

#### Program_Run_WithValidateFlag_RunsValidation

**Scenario**: `Program.Run` is called with a context created from `["--validate"]`.

**Expected**: Standard output contains "Total Tests:"; exit code is 0.

#### Program_Run_NoArguments_DisplaysDefaultBehavior

**Scenario**: `Program.Run` is called with a context created from an empty argument array while the
current working directory holds a `.fileassert.yaml` whose only assertion passes.

**Expected**: Standard output contains the tool name and copyright notice; exit code is 0.

#### Program_Run_NoArguments_MissingDefaultConfig_ReportsErrorWithGuidance

**Scenario**: `Program.Run` is called with a context created from an empty argument array while the
current working directory contains no `.fileassert.yaml`.

**Expected**: Standard error contains "No configuration file found at '.fileassert.yaml'" and the
guidance "specify one with `--config <file>`"; exit code is 1.

#### Program_Run_MissingDefaultConfig_MessageHasNoErrorPrefix

**Scenario**: `Program.Run` is called with a context created from an empty argument array while the
current working directory contains no `.fileassert.yaml`, and the messages that the context recorded are read.

**Expected**: Exactly one message is recorded; it starts with `No configuration file found at '.fileassert.yaml'. ` and
does not contain `Error:`, like the message for a missing explicit configuration file.

#### Program_Run_ExplicitConfigMissing_WritesError

**Scenario**: `Program.Run` is called with a context created from `["--config", <missing-path>]`
where `<missing-path>` refers to a file that does not exist.

**Expected**: Output contains "Configuration file not found"; exit code is 1.

#### Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName

**Scenario**: `Program.Main` is invoked with `["--invalid-argument"]`.

**Expected**: The return value is 1 and standard error is exactly
`Error: Unsupported argument '--invalid-argument'`, with no `(Parameter 'args')` suffix.

#### Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne

**Scenario**: `Program.Main` is invoked with a `--log` path whose folder name is taken by an
existing file.

**Expected**: The return value is 1 and standard error holds one line that starts with
`Error: Failed to open log file`, confirming a file failure goes through the expected-error catch
of `Main`.

#### Program_Main_WithInvalidYamlConfig_ReportsErrorAndReturnsOne

**Scenario**: `Program.Main` is invoked with `--config` naming a file that holds broken YAML.

**Expected**: The return value is 1 and standard error starts with `Error: ` and does not contain
`Unexpected error`, confirming the YAML parser exception goes through the expected-error catch of
`Main`.

#### Program_Main_WithInvalidYamlConfig_ReportsLineAndColumn

**Scenario**: `Program.Main` is invoked with `--config` naming a file whose YAML flow sequence is never
closed.

**Expected**: The return value is 1 and the `Error:` line ends with `(line 4, column 1)`, the position where
the YAML parser found the problem.

#### Program_DescribeError_YamlException_UsesReasonAndOneBasedPosition

**Scenario**: `Program.DescribeError` is called with a `YamlException` whose reason is `Something is wrong` and whose
zero-based start is line 2, column 4.

**Expected**: `Something is wrong (line 3, column 5)`: the reason and the position counted from one, without the
position prefix of the SharpYaml message.

#### Program_DescribeError_OtherFailure_UsesMessage

**Scenario**: `Program.DescribeError` is called with an `InvalidOperationException` whose message is `message`.

**Expected**: `message`.

#### Program_Main_SeveralConfigurationErrors_PrefixesEveryLine

**Scenario**: `Program.Main` is invoked with `--config` naming a file whose file entry has 22 unknown keys.

**Expected**: The return value is 1 and standard error has 21 lines, each starting with `Error: `: the first 20
unknown keys (`bogus1` first) and `Error: ... and 2 more`.

#### Program_FormatError_SingleLine_IsErrorPrefixed

**Scenario**: `Program.FormatError` is called with an `InvalidOperationException` whose message is one line.

**Expected**: The result is `Error: message`, the same as before multi-line messages were prefixed.

#### Program_FormatError_CrLfMessage_PrefixesEachLine

**Scenario**: `Program.FormatError` is called with messages whose two lines are separated by a carriage return and a
line feed, and by a line feed only.

**Expected**: Both give `Error: one` and `Error: two` joined by the platform line break, with no carriage return left
in a line.

#### Program_FormatError_ConfigurationFindings_OneErrorLineForEachItem

**Scenario**: `Program.FormatError` is called with a `ConfigurationFindingsException` that carries two findings and a
count of three.

**Expected**: `Error: first finding`, `Error: second finding`, and `Error: ... and 3 more`, joined by the platform line
break.

#### Program_FormatError_ConfigurationFindingWithLineBreak_StaysOneErrorLine

**Scenario**: `Program.FormatError` is called with a finding that holds a line feed followed by the text
`Error: forged`.

**Expected**: One line, `Error: Unknown key 'a\nError: forged'`, with the line feed written as the two characters `\n`.

**Boundary / error path**: Text of a finding cannot start an `Error:` line of its own.

#### Program_Main_KeyWithEscapedNewline_ReportsOneErrorLine

**Scenario**: `Program.Main` is invoked with `--config` naming a file whose only problem is the key `"bad\nkey"`.

**Expected**: The return value is 1 and standard error is exactly one line, `Error: Unknown key 'bad\nkey' at the top
level (line 1, column 1) - remove it or turn it into a comment`.

#### Program_IsExpectedError_ExpectedFailure_ReturnsTrue

**Scenario**: `Program.IsExpectedError` is called with an `ArgumentException`,
`InvalidOperationException`, `IOException`, `FileNotFoundException`,
`DirectoryNotFoundException`, `UnauthorizedAccessException`, `FormatException`,
`InvalidDataException`, `YamlException`, and `PdfException`.

**Expected**: It returns true for each. This verifies only the classification: these types take
the expected-error catch of `Program.Main`, whose report and exit code are verified end to end by
the three `Program_Main_*` error scenarios, because the other types have no simple real input
that raises them.

#### Program_IsExpectedError_UnexpectedFailure_ReturnsFalse

**Scenario**: `Program.IsExpectedError` is called with a `NullReferenceException`.

**Expected**: It returns false, so the failure is not classed as expected and stays on the
unexpected-error path.

#### Program_Version_ReturnsNonEmptyString

**Scenario**: The `Program.Version` static property is read.

**Expected**: The returned string is non-empty and non-null.

#### Program_Execute_UnexpectedFailure_ReportsErrorAndReturnsOneWithoutRethrow

**Scenario**: `Program.Execute` is called with `["--silent"]` and a delegate that throws a
`NotSupportedException` (a type that `IsExpectedError` does not accept), with standard error captured.

**Expected**: The call returns 1 without throwing, and standard error is exactly
`Error: Unexpected error: NotSupportedException: boom`.

#### Program_Execute_UnexpectedErrorMultiLineMessage_PrintsOneEscapedLine

**Scenario**: `Program.Execute` is called with a delegate that throws a `NotSupportedException` whose message holds a
line feed, the text `Error: forged`, and an escape character.

**Expected**: The call returns 1 and standard error is exactly one line,
`Error: Unexpected error: NotSupportedException: a\nError: forged\u001B[31m`, with the line feed and the escape
character written as escapes and none left raw.

**Boundary / error path**: The message of an unexpected failure cannot add a forged `Error:` line.

#### Program_Execute_UnexpectedErrorLongMessage_IsBounded

**Scenario**: `Program.Execute` is called with a delegate that throws a `NotSupportedException` whose message is
10,000 characters long.

**Expected**: The call returns 1 and the line holds the first 200 characters of the message
(`MessageText.MaxTextLength`) followed by `...`.

#### Program_Execute_ExpectedErrorMultiLineMessage_PrefixesEveryLine

**Scenario**: `Program.Execute` is called with a delegate that throws an `InvalidDataException` whose message has three
lines, separated by a line feed and by a carriage return and a line feed.

**Expected**: The call returns 1 and standard error has the three lines `Error: first`, `Error: second`, and
`Error: third`.

#### Program_Execute_ExpectedFailure_ReportsErrorAndReturnsOne

**Scenario**: `Program.Execute` is called with `["--silent"]` and a delegate that throws an
`InvalidDataException`, with standard error captured.

**Expected**: The call returns 1 and standard error is exactly `Error: bad data`, without the unexpected-error wording.
