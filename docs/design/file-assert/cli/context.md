### Context Design

![Cli Structure](CliView.svg)

#### Overview

`Context` is the command-line argument parser and I/O owner for FileAssert. It translates the
raw `string[]` argument array into named properties, manages the optional log file stream, and
provides a unified interface for writing output and errors throughout the tool's execution.

#### Class Structure

##### Properties

| Property | Type | Description |
| :--------------------- | :---------------------- | :------------------------------------------------------------ |
| `Version` | `bool` | Set when `--version` or `-v` is present. |
| `Help` | `bool` | Set when `--help`, `-h`, or `-?` is present. |
| `Silent` | `bool` | Set when `--silent` is present. |
| `Validate` | `bool` | Set when `--validate` is present. |
| `Depth` | `int` | Set via `--depth`; defaults to `1`. Range: 1–6. |
| `ResultsFile` | `string?` | Path provided via `--results` (or its alias `--result`), or null. |
| `ConfigFile` | `string` | Path provided via `--config`; defaults to `.fileassert.yaml`. |
| `IsConfigFileExplicit` | `bool` | True when `--config` was explicitly specified. |
| `Filters` | `IReadOnlyList<string>` | Positional arguments treated as test name or tag filters. |
| `ExitCode` | `int` | Returns `1` if any errors have been reported; otherwise `0`. |
| `ErrorCount` | `int` | Monotonically increasing count of `WriteError` calls. |
| `ErrorMessages` | `IReadOnlyList<string>` | Every `WriteError` and `WriteErrorNote` message, in the order reported. |
| `OutputLines` | `IReadOnlyList<string>` | Every `WriteLine` message, in the order written. |

##### Factory Method

```csharp
public static Context Create(string[] args)
```

Delegates argument parsing to the private `ArgumentParser` nested class. Opens a log file if
`--log` was specified; `OpenLogFile` opens the log through `PathHelpers.OpenLogStream`, which creates the
folders of a log file that does not exist yet and replaces a log from an earlier run when the file is opened
(a link at the path is replaced as a name), and wraps the stream in a `StreamWriter` with `AutoFlush = true`.
When the folder cannot be created or the file
cannot be opened (`IOException`, `UnauthorizedAccessException`, a FileScope path exception, or an invalid path),
`OpenLogFile` throws an
`InvalidOperationException` that `Program.Main` reports as `Error: Failed to open log file ...` with exit
code 1; resource exhaustion (`InputLimits.IsResourceFatal`) is not wrapped. The log path in the message is escaped and
bounded to `MessageText.MaxPathLength` (512) characters, and the exception text to `MessageText.MaxTextLength` (200).
Returns the fully initialized `Context` instance.

##### Output Methods

```csharp
public void WriteLine(string message)
public void WriteError(string message)
public void WriteErrorNote(string message)
public void WriteWarning(string message)
void IContext.WriteUnexpectedError(string message)   // default interface implementation, not overridden
```

`WriteUnexpectedError` is a member of `IContext` with a default implementation that calls `WriteError`; `Context` does
not override it, so it is reachable only through the interface (`IContext reporter = context`). It reports a failure
that no narrower handler expected (`FileAssertTest` and `FileAssertFile` use it for an exception that escapes a file
entry), and therefore behaves exactly like `WriteError`: the message is counted in `ErrorCount`, recorded in
`ErrorMessages`, written to stderr unless `--silent`, and written to the log file, and `ExitCode` becomes `1`. The
per-test results of a run depend on it.
`WriteLine` writes to stdout and the log file (unless `--silent` suppresses console output).
`WriteError` sets the internal error flag, writes to stderr in red (unless silent), and writes
to the log file. `WriteErrorNote` writes a line of failure output that is not an error (the failure header of a
test) the same way, through one private helper shared with `WriteError`, but touches neither the error flag nor
the error count, so it cannot change the exit code or a per-test outcome. `WriteWarning` writes `Warning: ` followed
by the message to stderr in yellow
(unless silent) and to the log file; it does not set the error flag or change the error count, so
the exit code is unaffected. `WriteLine` appends the message, unchanged, to `OutputLines`, and `WriteError` and
`WriteErrorNote` append it, unchanged, to `ErrorMessages`, whether or not `--silent` is set, so a caller can read back
what was reported while one test ran (a note comes before the errors it introduces). A warning is not recorded there
and is not written to the results file, which reports test outcomes.

##### Argument Parsing

The private nested class `ArgumentParser` processes each argument in order:

- Flag arguments (starting with `--` or `-`) are matched by a `switch` statement.
- Arguments requiring a value (`--log`, `--results` and its alias `--result`, `--config`, `--depth`) consume the next
  element
  from the argument array and throw `ArgumentException` ("{option} requires {description}") if no
  value follows. A next element that is one of the tool's own option names (an exact match against
  the parser's `KnownOptions` list) is treated as a missing value, so `--log --silent` is an error
  rather than a log file named `--silent`; any other value, including one that starts with `-`, is
  accepted.
- The `--depth` argument additionally validates that the value is an integer between 1 and 6.
- Unknown flag arguments (starting with `-`) throw `ArgumentException` ("Unsupported argument '{arg}'"); the argument
  comes from the command line, so it is escaped and bounded to 200 characters by `MessageText.Sanitize` (a line break,
  an escape character, or a bidirectional control is written as `\n` or `\uXXXX`, and a longer text ends with `...`).
  The path of a log file that cannot be opened is escaped in its message in the same way and bounded to
  `MessageText.MaxPathLength` (512) characters. Only the message is bounded; the argument itself is used as it was
  given.
- All other arguments are accumulated in the `Filters` list.
- Every `ArgumentException` is created without a parameter name, so its message is exactly the text
  above with no `(Parameter 'args')` suffix when `Program` prints it.

#### Design Decisions

- **Implements `IContext`**: `Context` implements the `IContext` interface. This allows all
  asserters to accept `IContext` rather than the concrete `Context`, decoupling their reporting
  logic from the concrete implementation.
- **Sealed with IDisposable**: The class is sealed to prevent inheritance of internal state, and
  implements `IDisposable` to ensure the log file stream is always closed.
- **Factory method**: The `Create` factory method is `public` so tests and the self-validation
  tests can construct a context directly without invoking `Main`.
- **Error flag over exception**: `WriteError` sets a flag rather than throwing, so the tool
  completes all assertions before reporting a final failure via the exit code.
- **ErrorCount for per-test tracking**: The `ErrorCount` property increments monotonically so
  that callers running multiple named tests can snapshot the count before each test and compare
  after to derive a per-test pass/fail outcome without requiring a separate context per test.
- **Messages recorded for per-test results**: `ErrorMessages` and `OutputLines` are append-only lists, so the caller
  snapshots their counts with `ErrorCount` and reads back the slice that one test produced. The messages are recorded as
  written, so they carry exactly the text of the console and the log: the assertion units already keep secrets such as a
  PDF password out of every message, so the record holds none either. Recording does not depend on `--silent`, which
  only hides the console.
- **Error notes are failure output that is not an error**: The header that introduces a failed test belongs to the
  failure report, so it follows `--silent` and `--log` and is recorded with the errors for the results file, but it is
  not a failure of its own. `WriteErrorNote` therefore records and emits like `WriteError` (one shared private helper
  writes the red console line and the log line) without setting `_hasErrors` or counting `_errorCount`, so the exit
  code and the per-test outcome, which are derived from the error count, are unchanged.
- **Warnings never affect the exit code**: `WriteWarning` touches neither the error flag nor
  the error count, so a notice cannot fail a run or a named test. The `Warning: ` prefix is added by `Context` so every
  warning is labeled the same way and the log tells it from an error. Warnings go to stderr like errors, so stdout stays
  clean for scripts; there is no warning counter because nothing needs one.

#### Purpose

`Context` is the single owner of all command-line argument state, log-file I/O, and
error-count bookkeeping for a FileAssert execution. It provides a unified output interface
so that every assertion unit writes errors through one reporting path rather than directly
to the console.

#### Data Model

| Field / Property | Type | Description |
| :--------------------- | :---------------------- | :------------------------------------------------------------ |
| `_logWriter` | `StreamWriter?` | Open log-file stream; `null` when `--log` was not specified. |
| `_hasErrors` | `bool` | Set on the first `WriteError` call; drives `ExitCode`. |
| `_errorCount` | `int` | Monotonically increasing count of `WriteError` calls. |
| `_errorMessages` | `List<string>` | Messages passed to `WriteError` and `WriteErrorNote`, in order. |
| `_outputLines` | `List<string>` | Messages passed to `WriteLine`, in order. |
| `Version` | `bool` | `true` when `--version` / `-v` is present. |
| `Help` | `bool` | `true` when `--help` / `-h` / `-?` is present. |
| `Silent` | `bool` | `true` when `--silent` is present. |
| `Validate` | `bool` | `true` when `--validate` is present. |
| `Depth` | `int` | Markdown heading depth; defaults to `1`. |
| `ResultsFile` | `string?` | Path for TRX/JUnit results output (`--results` or `--result`); `null` if not specified. |
| `ConfigFile` | `string` | Config file path; defaults to `.fileassert.yaml`. |
| `IsConfigFileExplicit` | `bool` | `true` when `--config` was explicitly provided. |
| `Filters` | `IReadOnlyList<string>` | Positional arguments treated as test name/tag filters. |
| `ExitCode` | `int` | `1` if any errors have been reported; otherwise `0`. |
| `ErrorCount` | `int` | Read-only view of `_errorCount`. |

#### Key Methods

| Method | Purpose |
| :---------------------------------------- | :------------------------------------------------------------------ |
| `Context.Create(string[])` | Factory: parses args, opens log file, returns initialized instance. |
| `WriteLine(string)` | Writes to stdout (unless silent) and log file. |
| `WriteError(string)` | Sets error flag and counter; writes to stderr/log (unless silent). |
| `WriteErrorNote(string)` | Records and writes like an error; sets no error flag and no counter. |
| `WriteWarning(string)` | Writes `Warning: ` and the message to stderr/log (unless silent); no error state. |
| `IContext.WriteUnexpectedError(string)` | Default interface member: calls `WriteError`; counts, records, logs. |
| `Dispose()` | Closes and disposes the log-file stream writer. |
| `ArgumentParser.ParseArguments(string[])` | Inner class: translates argument array into named parser state. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| Null `args` passed to `Create` | `ArgumentNullException` thrown before parsing begins. |
| Unknown flag argument (starts with `-`) | `ArgumentException` propagated to the caller of `Create`. |
| Value-requiring flag with no value | `ArgumentException` propagated to the caller of `Create`. |
| Value flag followed by an option of the tool | `ArgumentException` (missing value) propagated to the caller. |
| `--depth` value not in 1–6 range | `ArgumentException` propagated to the caller of `Create`. |
| Log folder or log file cannot be created | `InvalidOperationException` wrapping the I/O failure. |
| Log writer fails after the file was opened | `IOException` propagates from the output method (see below). |
| Assertion or rule failure at runtime | Handled by `WriteError`; no throw — errors in `_errorCount`. |
| Unexpected failure at runtime | Reported through `IContext.WriteUnexpectedError` (like `WriteError`); no throw. |
| Non-failing condition at runtime | Handled by `WriteWarning`; no throw, no error state change. |

A failure of the log writer after the file was opened (a full disk, a removed device) propagates as an `IOException`
from the output method that was writing (`WriteLine`, `WriteError`, `WriteErrorNote`, `WriteWarning`) to its caller; it
is not caught, because a log that can no longer be written must not be ignored. A context is used by one thread at a
time; its output methods are not synchronized.

#### Dependencies

- **Internal dependency**: `ArgumentParser` (private nested class) is used exclusively by
  `Context.Create`.
- **PathHelpers** — `OpenLogStream` opens the log file, replacing the previous log and creating its folders.
- **MessageText** — escapes and bounds the unsupported argument, the log path, and the exception text that an error
  message echoes.
- **InputLimits** — `IsResourceFatal` keeps resource exhaustion from being wrapped as a log-open failure.
- **IContext** — the interface that `Context` implements, including the default `WriteErrorNote` and
  `WriteUnexpectedError` members.

#### Callers

- **Callers**: `Program.Execute` (the entry point) constructs a `Context` via `Context.Create` and passes it to all
  execution paths. The `Validation*` units of the SelfTest subsystem construct additional `Context` instances to drive
  self-test scenarios.
- **Consumers**: `FileAssertConfig.Run`, `FileAssertTest.Run`, `FileAssertFile.Run`, and every
  assert unit (`FileAssertTextAssert`, `FileAssertPdfAssert`, `FileAssertXmlAssert`,
  `FileAssertHtmlAssert`, `FileAssertYamlAssert`, `FileAssertJsonAssert`, `FileAssertZipAssert`)
  receive an `IContext` reference and call `WriteLine` / `WriteWarning` / `WriteError` to report results.
