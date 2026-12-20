## Cli Subsystem Verification

This document describes the subsystem-level verification design for the `Cli` subsystem. It
defines the integration test approach, subsystem boundary, mocking strategy, and test scenarios
that together verify the `Cli` subsystem requirements.

### Verification Approach

The `Cli` subsystem boundary is verified by integration tests defined in `CliTests.cs`. Each
test exercises the `Cli` subsystem's public surface — primarily `Context.Create` and the
`Context` instance methods (`WriteLine`, `WriteWarning`, `WriteError`) — rather than
`Program.Run`. Tests pass controlled argument arrays and assert on captured console output,
file system side-effects, and exit codes.

The help command is verified through `HelpCommand.Create`, which writes to in-memory writers.

### Dependencies and Mocking Strategy

At the subsystem boundary, `Validation` (part of the `SelfTest` subsystem) is the only external
collaborator that `Program` calls. In scenarios that exercise the `--validate` path, `Validation`
executes its real logic rather than being stubbed. Scenarios that do not involve `--validate` do
not reach `Validation` at all.

No mocking is applied at this level; all collaborators within and directly adjacent to the
subsystem use their real implementations.

### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner against
the .NET runtime specified by the build matrix. No special hardware, peripherals, or
environment configuration is required beyond the standard build toolchain.

### Acceptance Criteria

The Cli subsystem verification passes when all test scenarios listed in
this document execute and pass in the CI pipeline without any test failures, unexpected
exceptions, or assertion errors. Each named scenario must pass on all supported runtime
and platform combinations. The `help` command must print a requested topic from the built-in
help cards.

### Test Scenarios

The following integration test scenarios are defined in `CliTests.cs`.

#### Cli_CreateContext_ParsesSilentValidateAndLogFlags

**Scenario**: Arguments containing `--silent`, `--validate`, and `--log <path>` flags are passed
through `Context.Create`.

**Expected**: All three flags are correctly parsed; exit code is 0.

#### Cli_CreateContext_ParsesVersionHelpConfigResultsFlags

**Scenario**: Arguments containing `--version`, `--help`, `--config <path>`, and
`--results <path>` flags are passed through `Context.Create`.

**Expected**: All four flags are correctly parsed; exit code is 0.

#### Cli_CreateContext_WithFilters_ParsesPositionalArguments

**Scenario**: Positional arguments (test filters) are passed through `Context.Create`.

**Expected**: The filters list contains the expected values; exit code is 0.

#### Cli_CreateContext_UnknownArgument_ThrowsArgumentException

**Scenario**: An unrecognized argument is passed through `Context.Create`.

**Expected**: An `ArgumentException` is thrown.

#### Cli_WriteError_AfterSuccessfulCreate_ChangesExitCodeToOne

**Scenario**: `Context.WriteError` is called with an error message.

**Expected**: `ExitCode` becomes 1 after the call.

#### Cli_OutputPipeline_WithLogPathAndSilentFlag_WritesMessagesToLogFile

**Scenario**: A context with both `--silent` and `--log <path>` flags is created;
`Context.WriteLine` is called with a message.

**Expected**: The message appears in the log file; exit code is 0.

#### Cli_LogFile_MissingFolder_CreatesFolderAndWritesLog

**Scenario**: A silent context is created with `--log` naming a file below folders that do not exist, a message is
written, and the context is disposed.

**Expected**: The folders are created and the log file holds the message.

#### Cli_LogFile_ExistingLog_IsReplaced

**Scenario**: A log file with the message of an earlier run exists; a silent context is created with `--log` naming it,
a new message is written, and the context is disposed.

**Expected**: The log holds the new message and no longer holds the message of the earlier run.

#### Cli_CreateContext_ParsesDepthFlag

**Scenario**: Arguments containing `--depth 3` are passed through `Context.Create`.

**Expected**: The `Depth` property is set to `3`; exit code is 0.

#### Cli_OutputPipeline_WithoutSilentFlag_WritesMessagesToConsole

**Scenario**: A context without the `--silent` flag is created; `Context.WriteLine` is
called with a message.

**Expected**: The message appears on standard output; exit code is 0.

#### Cli_ErrorNote_FollowsSilentAndLog_AndDoesNotFailRun

**Scenario**: A context with `--silent` and `--log <path>` is created and `WriteErrorNote` is called with
`Test 'A' failed - description: Why`.

**Expected**: The log file contains the line and `ExitCode` is still 0.

**Requirement coverage**: `FileAssert-Cli-ErrorNotes`.

#### Cli_UnsupportedArgumentWithControlCharacters_MessageIsEscaped

**Scenario**: `Context.Create` is called with an option that holds a line feed, an escape character, and a right-to-left
override.

**Expected**: The `ArgumentException` message is `Unsupported argument '--bad\n\u001B-opt\u202E'`, one line.

**Requirement coverage**: `FileAssert-Cli-EscapedArgument`.

#### Cli_HelpCommand_TopicRequested_PrintsTopic

**Scenario**: Arguments `["help", "command-line"]` are offered to `HelpCommand.TryRun` on a help
command created with in-memory writers.

**Expected**: The command answers with the command-line topic (`# Command-line options`); exit
code is 0.
