### Context Verification

This document describes the unit-level verification design for the `Context` unit. It defines the
test scenarios and dependency usage for `Cli/Context.cs`.

#### Verification Approach

`Context` is verified with unit tests defined in `ContextTests.cs` and
`ContextNewPropertiesTests.cs`. `Context` depends on .NET base class library types
(`Console`, `StreamWriter`, `Path`) and on `PathHelpers` for opening the log file; these are
used as they are, so no mocking or test doubles are required. Tests call
`Context.Create` with controlled argument arrays, inspect the resulting properties and exit codes,
and verify output written to captured streams. The log-file scenarios use real folders below
the system temporary folder, with a unique name per test, a blocking file whose name is
taken where a folder must be created to exercise the failure path, a log from an earlier run, and a hard link
at the log path (created with the FileScope scratch fixture, which needs no privilege).

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Every public method on
`Context` exercised by the listed scenarios returns the documented value or sets `ExitCode`
to `1` when an error is reported. Every argument error message has no parameter-name suffix,
and an option of the tool given in place of a required value is rejected as a missing value.

#### Dependencies

`Context` uses `PathHelpers.OpenLogStream` (Utilities) to open the log file, `MessageText` (Utilities) to escape and
bound the argument, path, and exception text that an error echoes, and `InputLimits.IsResourceFatal` (Utilities) to
leave resource exhaustion unwrapped; all three are used as they are. All other dependencies are real .NET BCL types; no
mocking is needed at this level. The unexpected-error scenario calls the default `IContext.WriteUnexpectedError` member
through the interface type, because `Context` does not override it.

#### Test Scenarios

##### Context_Create_NoArguments_ReturnsDefaultContext

**Scenario**: `Context.Create` is called with an empty argument array.

**Expected**: All boolean flags are false; `ResultsFile` is null; exit code is 0.

##### Context_Create_VersionFlag_SetsVersionTrue

**Scenario**: `Context.Create` is called with `["--version"]`.

**Expected**: `Version` property is true.

##### Context_Create_ShortVersionFlag_SetsVersionTrue

**Scenario**: `Context.Create` is called with `["-v"]`.

**Expected**: `Version` property is true.

##### Context_Create_HelpFlag_SetsHelpTrue

**Scenario**: `Context.Create` is called with `["--help"]`.

**Expected**: `Help` property is true.

##### Context_Create_ShortHelpFlag_H_SetsHelpTrue

**Scenario**: `Context.Create` is called with `["-h"]`.

**Expected**: `Help` property is true.

##### Context_Create_ShortHelpFlag_Question_SetsHelpTrue

**Scenario**: `Context.Create` is called with `["-?"]`.

**Expected**: `Help` property is true.

##### Context_Create_SilentFlag_SetsSilentTrue

**Scenario**: `Context.Create` is called with `["--silent"]`.

**Expected**: `Silent` property is true.

##### Context_Create_ValidateFlag_SetsValidateTrue

**Scenario**: `Context.Create` is called with `["--validate"]`.

**Expected**: `Validate` property is true.

##### Context_Create_ResultsFlag_SetsResultsFile

**Scenario**: `Context.Create` is called with `["--results", "test.trx"]`.

**Expected**: `ResultsFile` property equals `"test.trx"`.

##### Context_Create_ResultAliasFlag_SetsResultsFile

**Scenario**: `Context.Create` is called with `["--result", "test.trx"]` (legacy alias).

**Expected**: `ResultsFile` property equals `"test.trx"`, identical to the `--results` flag.

##### Context_Create_LogFlag_OpensLogFile

**Scenario**: `Context.Create` is called with `["--log", "<tmp>.log"]`; `WriteLine` is then called
with a test message.

**Expected**: The log file is created; the test message is written to it.

##### Context_Create_UnknownArgument_ThrowsArgumentException

**Scenario**: `Context.Create` is called with an unrecognized argument (e.g., `["--unknown"]`).

**Expected**: An `ArgumentException` is thrown containing the text "Unsupported argument".

##### Context_Create_UnknownArgument_MessageHasNoParameterName

**Scenario**: `Context.Create` is called with `["--unknown"]`.

**Expected**: The `ArgumentException` message is exactly `Unsupported argument '--unknown'`, with
no `(Parameter 'args')` suffix.

##### Context_Create_OversizedUnknownArgument_MessageIsBounded

**Scenario**: `Context.Create` is called with an unknown option of 400 characters.

**Expected**: The `ArgumentException` message is `Unsupported argument '<first 200 characters>...'`.

**Boundary / error path**: An argument longer than the display bound.

##### Context_Create_UnknownArgumentWithControlCharacters_MessageEscapesThem

**Scenario**: `Context.Create` is called with an option that holds a line feed, an escape character, and a right-to-left
override.

**Expected**: The `ArgumentException` message is `Unsupported argument '--bad\n\u001B-opt\u202E'`, one line of escape
sequences.

##### Context_Create_LogFileCannotBeOpened_EscapesAndBoundsPath

**Scenario**: `Context.Create` is called with a `--log` path below an existing file, so that it cannot be opened, whose
folder name holds a control character, a right-to-left override, and 600 letters.

**Expected**: An `InvalidOperationException` whose message starts with `Failed to open log file '`, holds neither the
control character, the override, a line feed, nor the 600 letters, shows the path cut with `...'`, and is no longer than
the two bounds (path 512, exception text 200) plus their ellipses and the fixed text.

**Boundary / error path**: A path longer than the path bound, with characters that could forge a line.

##### Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--log", "--silent"]`.

**Expected**: `--silent` is not taken as the file name; an `ArgumentException` with the message
`--log requires a filename argument` is thrown.

##### Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--results", "--validate"]`.

**Expected**: An `ArgumentException` with the message
`--results requires a results filename argument` is thrown.

##### Context_Create_ConfigFlag_FollowedByOption_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--config", "--log"]`.

**Expected**: An `ArgumentException` with the message `--config requires a filename argument`
is thrown.

##### Context_Create_DepthFlag_FollowedByOption_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--depth", "--help"]`.

**Expected**: An `ArgumentException` with the message
`--depth requires a numeric depth argument` is thrown.

##### Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile

**Scenario**: `Context.Create` is called with `["--results", "-results.trx"]`.

**Expected**: A value that starts with `-` but is not an option of the tool is accepted;
`ResultsFile` equals `"-results.trx"` and the exit code is 0.

##### Context_Create_LogFlag_WithoutValue_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--log"]` (value missing).

**Expected**: An `ArgumentException` is thrown.

##### Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--results"]` (value missing).

**Expected**: An `ArgumentException` is thrown.

##### Context_WriteLine_NotSilent_WritesToConsole

**Scenario**: A non-silent `Context` is created and `WriteLine` is called with a test message.

**Expected**: The test message appears on standard output.

##### Context_WriteLine_Silent_DoesNotWriteToConsole

**Scenario**: A silent `Context` (created with `["--silent"]`) calls `WriteLine`.

**Expected**: Standard output receives nothing.

##### Context_WriteError_Silent_DoesNotWriteToConsole

**Scenario**: A silent `Context` calls `WriteError`.

**Expected**: Standard error receives nothing.

##### Context_WriteError_SetsErrorExitCode

**Scenario**: A `Context` calls `WriteError`.

**Expected**: `ExitCode` is 1 after the call.

##### Context_WriteError_NotSilent_WritesToConsole

**Scenario**: A non-silent `Context` calls `WriteError` with a test message.

**Expected**: The test message appears on standard error.

##### Context_WriteError_WritesToLogFile

**Scenario**: A `Context` created with `["--silent", "--log", "<tmp>.log"]` calls `WriteError`
with a test message.

**Expected**: The test message appears in the log file.

##### Context_WriteWarning_NotSilent_WritesToConsole

**Scenario**: A non-silent `Context` calls `WriteWarning` with a test message.

**Expected**: Standard error receives `Warning: ` followed by the test message.

##### Context_WriteWarning_Silent_DoesNotWriteToConsole

**Scenario**: A silent `Context` calls `WriteWarning`.

**Expected**: Standard error receives nothing.

##### Context_WriteWarning_WritesToLogFile

**Scenario**: A `Context` created with `["--silent", "--log", "<tmp>.log"]` calls `WriteWarning`
with a test message.

**Expected**: `Warning: ` followed by the test message appears in the log file.

##### Context_WriteWarning_DoesNotChangeExitCodeOrErrorCount

**Scenario**: A `Context` calls `WriteWarning`.

**Expected**: `ExitCode` is 0 and `ErrorCount` is 0 after the call.

##### Context_Create_LogFlag_MissingFolder_CreatesLogFile

**Scenario**: `Context.Create` is called with a `--log` path below a folder that does not exist,
and `WriteLine` is called.

**Expected**: The folder is created and the log file contains the message.

##### Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException

**Scenario**: `Context.Create` is called with a `--log` path whose folder name is taken by an
existing file.

**Expected**: An `InvalidOperationException` whose message starts with `Failed to open log file`
is thrown.

##### Context_Create_LogFlag_ExistingLog_IsReplacedNotAppended

**Scenario**: A log from an earlier run exists; `Context.Create` is called with `--log` on it, `WriteLine` is
called once, and the context is disposed.

**Expected**: The log contains only this run's message.

##### Context_WriteLine_LogFlag_MessageIsInFileBeforeDispose

**Scenario**: `WriteLine` is called on a context with `--log`, and the log is read, with a reader that shares
read, write, and delete access, before the context is disposed.

**Expected**: The message is already in the file.

##### Context_Create_LogFlag_HardLinkAtPath_ReplacesLinkNotTarget

**Scenario**: The `--log` path is a hard link of an existing file.

**Expected**: The log path holds the log and the other name keeps its content.

##### Context_WriteUnexpectedError_CountsRecordsAndSetsExitCode

**Scenario**: A silent `Context` with a log file is used through the `IContext` interface type, and
`WriteUnexpectedError("unexpected failure")` is called.

**Expected**: `ErrorCount` is 1, `ErrorMessages` holds exactly that message, `ExitCode` is 1, `OutputLines` is empty,
and the log file contains the message after the context is disposed.

##### Context_ErrorCount_IncrementsOnEachWriteError

**Scenario**: `WriteError` is called multiple times on the same `Context`.

**Expected**: `ErrorCount` increments by one for each call.

##### Context_Messages_Silent_AreRecordedInOrder

**Scenario**: A silent `Context` receives `WriteLine("Line one")`, `WriteError("First error")`,
`WriteLine("Line two")`, and `WriteError("Second error")`.

**Expected**: `ErrorMessages` holds the two error messages and `OutputLines` the two output lines,
each in the order written and unchanged, although nothing reached the console.

##### Context_Messages_Warning_IsNotRecorded

**Scenario**: A silent `Context` receives `WriteWarning("Something to note")`.

**Expected**: Both `ErrorMessages` and `OutputLines` are empty.

**Boundary / error path**: A warning is not a failure reason.

##### Context_Create_DepthFlag_SetsDepth

**Scenario**: `Context.Create` is called with `["--depth", "3"]`.

**Expected**: `Depth` property equals 3.

##### Context_Create_NoArguments_DepthDefaultsToOne

**Scenario**: `Context.Create` is called with an empty argument array.

**Expected**: `Depth` property equals 1 (the default).

##### Context_Create_DepthBoundaries_AreAccepted

**Scenario**: A theory calls `Context.Create` with `["--depth", "1"]` and with `["--depth", "6"]`.

**Expected**: `Depth` equals the given value in both cases: the lowest and the highest allowed depth are accepted.

**Boundary / error path**: The two values on the edge of the allowed range, next to the rejected 0 and 7.

##### Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--depth"]` (value missing).

**Expected**: An `ArgumentException` is thrown.

##### Context_Create_DepthFlag_NonNumeric_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--depth", "abc"]`.

**Expected**: An `ArgumentException` is thrown.

##### Context_Create_DepthFlag_Zero_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--depth", "0"]` (below minimum of 1).

**Expected**: An `ArgumentException` is thrown.

##### Context_Create_DepthFlag_AboveSix_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--depth", "7"]` (above maximum of 6).

**Expected**: An `ArgumentException` is thrown.

##### Context_Create_NoArguments_ConfigFileHasDefaultValue

**Scenario**: `Context.Create` is called with an empty argument array.

**Expected**: `ConfigFile` property has the default value.

##### Context_Create_NoArguments_FiltersIsEmpty

**Scenario**: `Context.Create` is called with an empty argument array.

**Expected**: `Filters` collection is empty.

##### Context_Create_ConfigFlag_SetsConfigFile

**Scenario**: `Context.Create` is called with `["--config", "my-tests.yaml"]`.

**Expected**: `ConfigFile` property equals `"my-tests.yaml"`.

##### Context_Create_IsConfigFileExplicit_ReflectsConfigOption

**Scenario**: One `Context` is created with `["--config", "my-tests.yaml"]` and one with no arguments.

**Expected**: `IsConfigFileExplicit` is true for the first and false for the second, which is how `Program` tells a
missing explicit configuration file from a missing default.

##### Context_Create_PositionalArguments_AddedToFilters

**Scenario**: `Context.Create` is called with positional arguments (e.g., `["TestA", "TestB"]`).

**Expected**: `Filters` contains `["TestA", "TestB"]`.

##### Context_Create_MixedArguments_ParsesCorrectly

**Scenario**: `Context.Create` is called with a mix of flags and positional arguments.

**Expected**: All flags and positional arguments are correctly parsed.

##### Context_Create_UnknownFlagWithDash_ThrowsArgumentException

**Scenario**: `Context.Create` is called with an unrecognized flag starting with `--`.

**Expected**: An `ArgumentException` is thrown.

##### Context_Create_ConfigFlag_WithoutValue_ThrowsArgumentException

**Scenario**: `Context.Create` is called with `["--config"]` (value missing).

**Expected**: An `ArgumentException` is thrown.

##### Context_WriteErrorNote_NotSilent_WritesToErrorConsole

**Scenario**: `WriteErrorNote("Test 'A' failed")` is called on a context created without `--silent`, with the error
stream redirected.

**Expected**: The error stream contains the line.

##### Context_WriteErrorNote_Silent_DoesNotWriteToConsole

**Scenario**: `WriteErrorNote` is called on a context created with `--silent`, with the output and error streams
redirected.

**Expected**: Neither stream contains the line.

##### Context_WriteErrorNote_WritesToLogFile

**Scenario**: `WriteErrorNote` is called on a silent context that has a log file.

**Expected**: The log file contains the line.

##### Context_WriteErrorNote_DoesNotChangeExitCodeOrErrorCount

**Scenario**: `WriteErrorNote` is called on a fresh silent context.

**Expected**: `ExitCode` is 0 and `ErrorCount` is 0.

##### Context_WriteErrorNote_IsRecordedInErrorMessagesAndNotOutputLines

**Scenario**: `WriteErrorNote("Test 'A' failed")` and then `WriteError("File 'x' is missing")` are called on a silent
context.

**Expected**: `ErrorMessages` holds both lines in that order, `ErrorCount` is 1 (only the error), and `OutputLines`
is empty.
