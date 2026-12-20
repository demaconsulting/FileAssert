## Cli Subsystem Design

![Cli Structure](CliView.svg)

### Overview

The Cli subsystem is responsible for translating the raw command-line argument array into a
structured, immutable context object that the rest of the tool uses for output, configuration,
and execution decisions. It also answers the built-in `help` command from the help cards
embedded in the tool assembly.

### Subsystem Contents

| Unit | File | Responsibility |
| :--------- | :------------ | :------------------------------------------------------------------- |
| `IContext` | `IContext.cs` | Output contract interface for reporting messages and errors. |
| `Context` | `Context.cs` | Parses arguments and owns all I/O operations. |
| `HelpCommand` | `HelpCommand.cs` | Answers the `help` command from the built-in help cards. |

### Subsystem Responsibilities

- Parse all supported flags (`--version`/`-v`, `--help`/`-h`/`-?`, `--silent`, `--validate`, `--log`,
  `--results`/`--result`, `--config`, `--depth`) and positional filter arguments.
- Reject unknown or malformed arguments with a descriptive `ArgumentException`, including an option
  of the tool given in place of a required value.
- Open and manage a log file when `--log` is specified, creating its folder when it does not exist.
- Write output to stdout and the log file; write warnings and errors to stderr and the log file.
- Expose an exit code that reflects whether any errors have been reported.
- Answer the `help` command, given as the first argument, from the built-in help cards.

### Interfaces

The `IContext` interface exposes the following public members:

#### Methods

| Method | Signature | Description |
| :---------- | :--------------------------------- | :---------------------------------------------------------------- |
| `WriteLine` | `void WriteLine(string message)` | Writes an informational message. |
| `WriteError` | `void WriteError(string message)` | Writes an error message and marks the context as having errors. |
| `WriteWarning` | `void WriteWarning(string message)` | Writes a warning; does not mark the context as having errors. |
| `WriteErrorNote` | `void WriteErrorNote(string message)` | Writes failure output that is not an error. |

The `Context` unit exposes the following public interface:

#### Properties

| Property | Type | Description |
| :------------- | :---------------------- | :-------------------------------------------------------------- |
| `Silent` | `bool` | `true` when `--silent` was given; suppresses console output. |
| `Validate` | `bool` | `true` when `--validate` was specified. |
| `Version` | `bool` | `true` when `--version`/`-v` was specified. |
| `Help` | `bool` | `true` when `--help`/`-h`/`-?` was specified. |
| `Depth` | `int` | Heading depth for validation output (1–6, default 1). |
| `ConfigFile` | `string` | Configuration file path (default `.fileassert.yaml`). |
| `ResultsFile` | `string?` | Results file path; `null` if `--results` was not specified. |
| `Filters` | `IReadOnlyList<string>` | Positional name-or-tag filter arguments. |
| `ExitCode` | `int` | `0` when no errors have been reported; `1` otherwise. |

#### Context Methods

| Method | Signature | Description |
| :----------- | :------------------------------------- | :----------------------------------------------------------- |
| `Create` | `static Context Create(string[] args)` | Parses args; opens log file when `--log` is specified. |
| `WriteLine` | `void WriteLine(string message)` | Writes to stdout (unless silent) and to the log file. |
| `WriteError` | `void WriteError(string message)` | Sets `_hasErrors`; writes to stderr (unless silent) and log. |
| `WriteWarning` | `void WriteWarning(string message)` | Writes a `Warning: ` line to stderr and log; no error. |
| `WriteErrorNote` | `void WriteErrorNote(string message)` | Writes to stderr (unless silent) and log; no error state. |
| `Dispose` | `void Dispose()` | Closes the log file writer. |

#### Environmental Resources

| Resource | Direction | Description |
| :-------------------- | :-------- | :-------------------------------------------------------------------- |
| Standard output | Output | Receives all `WriteLine` messages when `--silent` is not set. |
| Standard error | Output | Receives `WriteError`, `WriteErrorNote`, and `WriteWarning` messages unless `--silent`. |
| Command-line arguments | Input | Parsed by the internal `ArgumentParser` nested class. |
| File system (log) | Output | Log file opened for writing when `--log <path>` is specified; its folder is created. |
| File system (config) | Input | Configuration file path resolved from `--config` or default. |
| File system (results) | Output | Results file path; written by the Configuration subsystem. |

The `HelpCommand` unit exposes the following interface to `Program`:

#### HelpCommand Members

| Member | Signature | Description |
| :--- | :--- | :--- |
| `TryRun` | `bool TryRun(string[] args, out int exitCode)` | Answers `help`; `false` and no output otherwise. |
| `Footer` | `string Footer { get; }` | The pointer to the help command; never builds the catalog. |

`TryRun` is called on the shared `HelpCommand.Default` instance, does not throw for user input,
and does not use `Context`; its exit codes are described under *Help Command* in the system
design.

### Design

The `Context` and `HelpCommand` units do not call each other. `Program.Main` offers the
arguments to `HelpCommand.TryRun` first; when the help command answers, the invocation ends with
its exit code and no `Context` is created. `HelpCommand` writes its answers to the console
itself, the one exception to `Context` owning all output, because the `help` command is answered
before a `Context` exists.

The `Context` class uses the following collaboration flow:

1. `Context.Create` is called with the raw `string[]` argument array.
2. An internal `ArgumentParser` instance iterates the array, setting boolean flags
   (`Silent`, `Validate`, `Version`, `Help`) and collecting string values (`ConfigFile`,
   `ResultsFile`, `LogFile`) and positional filter arguments.
3. All recognized values are transferred to the immutable `Context` instance via
   `private init` property accessors; unrecognized flags starting with `-` throw
   an `ArgumentException`. An option that takes a value treats another option of the tool in
   place of its value as a missing value, so `--log --silent` is an error rather than a log file
   named `--silent`. Argument exceptions carry no parameter name, so the message `Program`
   prints has no `(Parameter 'args')` suffix.
4. If a log file path was provided, `OpenLogFile` calls `PathHelpers.OpenLogStream`, which creates the
   folders of the log file when they do not exist and replaces a log from an earlier run when the file is
   opened, then wraps the stream in a `StreamWriter` with `AutoFlush = true`. A folder or file that cannot be
   created raises an `InvalidOperationException`.
5. All subsequent output dispatches through `WriteLine`, `WriteWarning`, `WriteErrorNote`, and `WriteError`:
   - If `Silent` is `false`, messages are written to `Console.Out` / `Console.Error`.
   - If a log writer is open, messages are always written to it regardless of `Silent`.
6. `WriteError` additionally sets the internal `_hasErrors` flag, causing `ExitCode`
   to return `1` for the remainder of the context's lifetime. `WriteWarning` and `WriteErrorNote` do not.

### Dependencies

- **HelpCards** (OTS) — used by `HelpCommand` to load, validate, and serve the help cards.
- **Program** — `HelpCommand` reads the tool version from `Program.Version`.
- **Utilities** — `Context` calls `PathHelpers.OpenLogStream` to open the log file.

### Callers

| Consumer | Usage |
| :---------------- | :------------------------------------------------------------------- |
| Program | Calls `HelpCommand.Default.TryRun` and `Footer`; creates a `Context` for all other runs. |
| Configuration | Receives a `Context` to report errors and write progress output. |
| Modeling | Receives a `Context` to write error messages for assertion failures. |
| SelfTest | Receives a `Context` to write validation results and errors. |

### Design Decisions

- **Immutable context object**: Properties are set once via `private init` accessors, preventing
  accidental mutation after the context is created.
- **Internal ArgumentParser helper**: Argument parsing is encapsulated in a private nested
  class, keeping the public `Context` interface focused on output and state rather than parsing.
- **AutoFlush log writer**: The log file stream is opened with `AutoFlush = true` so that log
  entries are written to disk immediately, even if the process terminates unexpectedly.
