# FileAssert System Design

![FileAssert System Structure](FileAssertView.svg)

## Overview

FileAssert is a .NET command-line tool for asserting file properties using YAML-defined test
suites. It is packaged as a .NET global tool and invoked as `fileassert`. The tool accepts a
configuration file, evaluates glob patterns against the file system, and reports failures when
files do not meet the declared constraints.

## System-Level Responsibilities

| Responsibility | Description |
| :---------------------- | :------------------------------------------------------------------------ |
| Argument parsing | Accept and validate command-line flags and positional filter arguments. |
| Configuration loading | Read and deserialize a YAML test-suite configuration file. |
| Configuration file path | Accept a custom configuration file path via `--config`. |
| Test filtering | Run only the tests whose name or tags match the positional filter args. |
| Test execution | Run selected tests, evaluating file patterns and content rules. |
| File-type parsing | Parse matched files as structured documents (PDF, XML, HTML, YAML, JSON) |
| | when file-type assertion blocks are declared; report an immediate error |
| | if the file cannot be parsed. |
| Output and logging | Report results to stdout/stderr and optionally to a log file. |
| Built-in help | Answer the `help` command from help cards embedded in the tool. |
| Self-validation | Verify core functionality at run time via built-in tests. |
| Validation output depth | Accept a `--depth` value (1-6) controlling the Markdown heading level of |
| | self-validation output, defaulting to 1. |
| Results serialization | Write test outcome records to TRX or JUnit XML format. |

## Software Item Hierarchy

The system is decomposed into one top-level unit (Program) and five subsystems, each containing
one or more units:

| Item | Level | Units contained |
| :------------ | :-------- | :---------------------------------------------------------------------------- |
| FileAssert | System | — |
| Program | Unit | — |
| Cli | Subsystem | IContext, Context, HelpCommand |
| Configuration | Subsystem | FileAssertConfig, FileAssertConfigSchema, FileAssertData |
| Modeling | Subsystem | FileAssertTest, FileAssertFile, FileAssertRule, |
| | | FileAssertTextAssert, FileAssertPdfAssert, FileAssertPdfDocumentChecks, |
| | | FileAssertPdfSignatureChecks, FileAssertXmlAssert, |
| | | FileAssertHtmlAssert, FileAssertYamlAssert, FileAssertJsonAssert, |
| | | FileAssertZipAssert |
| Utilities | Subsystem | IFileContainer, DirectoryFileContainer, ZipFileContainer, |
| | | PathHelpers, TemporaryDirectory, EnvironmentTemplate, InputLimits, |
| | | YamlLoader, MessageText |
| SelfTest | Subsystem | Validation |

## Execution Flow

The following sequence describes the normal execution path:

1. `Program.Main` offers the arguments to `HelpCommand.TryRun`. When the first argument is
   `help`, the help command builds the card catalog, writes its answer to the console without
   a banner, and `Program.Main` returns its exit code. Any other first argument returns at once
   without building the catalog, and `Program.Main` creates a `Context` instance by parsing the
   command-line arguments.
2. `Program.Run` inspects context flags in priority order:
   a. `--version` — prints the version string and exits.
   b. `--help` — prints usage information, ending with the pointer to the help command, and exits.
   c. `--validate` — delegates to `Validation.Run` for self-validation and exits. The optional
      `--depth` value (default 1, range 1-6) sets the Markdown heading level used for the
      self-validation report so it can be embedded at an appropriate level within a larger document.
   d. Default — delegates to `Program.RunToolLogic`.
3. `RunToolLogic` resolves the configuration file from `context.ConfigFile` (default:
   `.fileassert.yaml`; overridden by `--config`). If absent, it reports an error (the default
   path with guidance on creating a configuration file) and exits with code 1.
4. `FileAssertConfig.ReadFromFile` checks the YAML text for unknown keys (`FileAssertConfigSchema`),
   then deserializes it into a hierarchy of
   `FileAssertTest`, `FileAssertFile`, `FileAssertTextAssert`, and `FileAssertRule` instances.
   An unknown key, a text rule with more than one key, a configuration with no test, and a test
   with no `files` entry are rejected here; the schema check reports every unknown key and empty section of the file
   at once (up to 20, then `... and N more`), each with a suggestion or advice. An unknown key is reported before a
   missing `tests` key.
5. `FileAssertConfig.Run` filters the test list against `context.Filters` (the positional
   name-or-tag arguments) and executes each matching test. An empty filter list runs all tests.
   Each filter that selects no test is reported as an error.
6. Each `FileAssertTest.Run` iterates its `FileAssertFile` list.
7. Each `FileAssertFile.Run` selects files by matching entry names against its compiled glob pattern, validates count constraints
   (a pattern that matches nothing and declares none of `min`, `max`, and `count` is an error),
   and per matched file:
   a. Validates size constraints (`MinSize`, `MaxSize`).
   b. If a `text:` block is defined, delegates to `FileAssertTextAssert` which reads the
      file as text and applies each `FileAssertRule`.
   c. If a `pdf:` block is defined, resolves its optional `password` (environment variable
      references are replaced at this point; an undefined variable fails the file), attempts to
      parse the file using PdfKit with that password; reports an immediate error if parsing fails,
      otherwise applies metadata, page, body text, and document-level assertions (version,
      tagging, encryption, claimed conformance, PDF/A and PDF/UA problem checks, attachments,
      bookmarks, form fields,
      well-formedness, text completeness, hidden text) and, when a `signatures` block is declared,
      verifies the digital signatures (count, validity, trust, and whether one covers the whole file).
      An error while one PDF is checked fails
      only that file.
   d. If an `xml:` block is defined, attempts to parse the file using `System.Xml.Linq`; reports
      an immediate error if parsing fails, otherwise applies XPath node count assertions.
   e. If an `html:` block is defined, attempts to parse the file using HtmlAgilityPack; reports
      an immediate error if parsing fails, otherwise applies XPath node count assertions.
   f. If a `yaml:` block is defined, attempts to parse the file using SharpYaml (through `YamlLoader`); reports an
      immediate error if parsing fails, otherwise applies dot-notation path count assertions.
   g. If a `json:` block is defined, attempts to parse the file using `System.Text.Json`; reports
      an immediate error if parsing fails, otherwise applies dot-notation path count assertions.
   h. If a `zip:` block is defined, attempts to open the file as a zip archive using
      `System.IO.Compression.ZipFile`; reports an immediate error if the archive cannot be
      opened, otherwise matches entry names against each configured glob pattern and enforces
      the declared count constraints.
8. Rule violations and parse failures are recorded via `context.WriteError`. The first error of a failed test is
   preceded by one failure header, written by `FileAssertTest.Run` through `context.WriteErrorNote`: `Test '<name>'
   failed`, followed by ` - description: <description>` (collapsed to one line) when the test has a description. The
   name and the folded one-line description are each escaped and bounded to 200 characters (with `...` when cut) by
   `MessageText.Sanitize`, so the header is one bounded line that holds no control or bidirectional character. The
   header is not an error, so it does not count and does not change the exit code; it is written once per failed test
   and never for a passing test. A condition that does
   not fail the file, such as a PDF page with too much text to analyze fully, is reported via
   `context.WriteWarning`, which does not change the exit code.
9. After all tests complete, if `context.ResultsFile` is set, `FileAssertConfig.Run` writes
   TRX or JUnit XML results (format determined by the file extension) to the specified path. A configuration that
   cannot be loaded never reaches this step: no results file is written, the error is printed, and the exit code is 1,
   with no pseudo test result.
   `context.ExitCode` reflects whether any errors occurred.
10. When `--validate` is used with `--results`, `Validation.Run` writes TRX or JUnit XML
    results to the file specified by `context.ResultsFile`.
11. `Program.Main` (through `Program.Execute`) returns `context.ExitCode`. An expected failure that escapes to
    `Program.Execute` (an argument, operation, file-system, bad-data, YAML, or PDF parser exception; see
    `Program.IsExpectedError`) is written to stderr as `Error: {message}`, with `Error: ` in front of every line of a
    multi-line message, and with exactly one `Error: ` line for each finding of the configuration schema errors, which
    travel as separate items of a `ConfigurationFindingsException` (`Program.FormatError`); the text of the
    configuration file or the command line that a message echoes (a key, a tag, a name, a pattern, a filter, an
    argument) is escaped by `MessageText` first, so it can never start a line of its own. An expected failure causes
    exit code 1; any other exception is written as `Error: Unexpected error: {Type}: {Message}` and also causes exit
    code 1. Neither is re-thrown, so the process never ends with a runtime stack trace. A failure while one file is
    being checked does not escape at all (see *Failure Containment*).

## Failure Containment

A failure while checking one file fails only the test that checks it. The run continues with the next file and
the next test and still writes the results file, so one damaged or hostile file can never hide the outcome of
everything else. Containment has three tiers, from the most to the least specific:

1. **Specific handlers in each file-type assert unit.** Each unit catches the exceptions that its parser or reader
   is documented to raise (for example `InvalidDataException` for corrupt archive data, `XmlException`,
   `YamlException` (which also covers a document nested beyond the depth limit), a regular expression timeout) and
   writes a precise message that names the file and, for a new
   cause, the reason.
2. **A safety net per file in `FileAssertFile`.** Listing the matches, the size check, and every file-type assert
   run inside a guard. A read failure of the expected kind (I/O, access, invalid data) is written as
   `could not be completed` or `could not list files`; anything else is written as
   `... failed unexpectedly: {Type}: {Message}`, through `IContext.WriteUnexpectedError`. The constant
   `FileAssertFile.UnexpectedFailureMarker` holds that text. It marks a defect of the tool rather than a problem with
   the data. `WriteUnexpectedError` has a default implementation that behaves exactly like `WriteError`, so users
   see an ordinary failure; the fuzz harness overrides it and treats the call as a crash, so the net can never hide
   a defect from the fuzzer. The harness does not search the text for the marker, because the text can contain names
   taken from the file under test.
3. **A guard per file entry in `FileAssertTest`.** Anything that escapes tier 2 is written as
   `Test '{name}' pattern '{pattern}' failed unexpectedly: ...`, which fails the test, and the next file entry
   still runs.

`Program.Execute` is the last line of defense. A configuration problem (a bad argument, an unknown key, a
configuration nested too deeply) genuinely prevents a run, so it stays `Error: {message}` with exit code 1 and
nothing runs. Any other exception that reaches it is written as `Error: Unexpected error: {Type}: {Message}` with
exit code 1, without a stack trace and without re-throwing.

The generic `catch (Exception)` clauses of tiers 2 and 3, of `Program.Execute`, and around the HTML parser (which
throws a plain `System.Exception` for some documents) are deliberate and are listed in `.github/codeql-config.yml`.

**Resource exhaustion is never a parse error.** Every broad catch that turns "anything the parser throws" into an
ordinary failure of a file (the HTML parser, the PDF open and check handlers, the writing of the results and log files,
the self-test runner) excludes `OutOfMemoryException`, `InsufficientExecutionStackException`, and the other
resource-fatal types with `when (!InputLimits.IsResourceFatal(ex))`. Such an exception then reaches the safety net of
tier 2 (or, outside a file check, `Program.Execute`), which still contains it to the one file but reports it through
`WriteUnexpectedError` (or as `Unexpected error`), so it is seen as a defect and the fuzz harness treats it as a
crash. The safety nets themselves keep catching everything: they are the place where it is reported.

## Architecture

The FileAssert system contains one top-level unit and five subsystems. There is no
system-level code; the system boundary is defined by the combination of its parts.

| Item | Level | Responsibility |
| :------------ | :-------- | :---------------------------------------------------------------------------------- |
| Program | Unit | Entry point; offers `help` to `HelpCommand`; creates `Context`; dispatches. |
| Cli | Subsystem | Contains `IContext`/`Context`; owns arg parsing, I/O references, filter list, exit. |
| | | Contains `HelpCommand`; answers the `help` command from the built-in help cards. |
| Configuration | Subsystem | Contains `FileAssertConfig`, `FileAssertConfigSchema`, `FileAssertData`; reads YAML. |
| Modeling | Subsystem | Contains assertion classes; pure domain objects evaluating file rules. |
| Utilities | Subsystem | Contains `IFileContainer`, `DirectoryFileContainer`, `ZipFileContainer`, |
| | | `PathHelpers`, `TemporaryDirectory`, `EnvironmentTemplate`, `InputLimits`, |
| | | `YamlLoader`, and `MessageText`; shared utilities. |
| SelfTest | Subsystem | Contains `Validation`; runs built-in assertions when `--validate` passed. |

All subsystems receive a `Context` instance (created by `Program`) rather than reading
command-line arguments directly. This removes argument-parsing concerns from every
subsystem and makes error recording consistent — all violations flow through `Context.WriteError`.

## External Interfaces

| Interface | Direction | Description |
| :--------------------------- | :-------- | :----------------------------------------------------------------------- |
| Command-line arguments | Input | POSIX flags and positional filters; unrecognized flags produce an error. |
| Help command | Input/Output | `fileassert help [topic]`; prints help cards to stdout; see Help Command. |
| YAML configuration file | Input | YAML matching `FileAssertData` schema; default `.fileassert.yaml`. |
| File system (asserted files) | Input | Any file type; glob patterns relative to config file. Read-only. |
| Environment variables | Input | Read on demand, only for a `${VAR}` reference in a `pdf.password`; never echoed. |
| Results file | Output | TRX or JUnit XML with `--results`; written in one step; folders created. |
| Standard output | Output | UTF-8 text; one line per test pass or summary. |
| Standard error | Output | UTF-8 text; one line per error or warning; see *Error reporting* below. |
| Log file | Output | Copy of stdout/stderr with `--log`; replaces the old log; folders created. |

*Environment variables*: the only environment input is the reference `${VAR}` in the `password` of a `pdf:`
block. A syntax error in the reference is a configuration error, reported when the configuration is loaded. The
variables are read through `EnvironmentTemplate` only when the file with the block is checked, never at start-up
and never for a configuration without such a reference. An undefined variable fails that file with a message that
names the variable (cut at 80 characters), and the other tests still run. The value is a secret: it is never
echoed or logged, written to the results files, or placed in an exception message (see *Secret handling*).

*Error reporting and `--silent`/`--log`*: argument errors (an unknown option, an option without
its value or with another option of the tool in place of its value, a `--depth` outside 1-6), and
a log file that cannot be opened, are found while the `Context` is being created, before
`--silent` and `--log` take effect, so they are always printed to stderr and never logged. Every
error found after that (a rule violation, a parse failure, a results file that cannot be written)
is reported through `Context.WriteError`: `--silent` hides it from the console, `--log` records
it, and the exit code is 1 either way. The failure header that introduces a failed test is reported through
`Context.WriteErrorNote`, which follows `--silent` and `--log` in the same way but is not an error and does not
change the exit code. An expected failure that escapes to `Program.Main` instead
of being reported through the context (such as a configuration file that is not valid YAML) is
printed to stderr as `Error: {message}` like an argument error: it is always printed, never
logged, and gives exit code 1.

A warning (`Context.WriteWarning`, for a condition that does not fail the file, such as a PDF page
with too much text to analyze fully) is printed to stderr with a `Warning: ` prefix; `--silent`
hides it, `--log` records it, and it never changes the exit code. Warnings are not written to the
results file, which reports test outcomes.

**Help Command**: Built-in help, answered from help cards embedded in the tool assembly.

- *Type*: CLI.
- *Role*: Provider.
- *Contract*: `fileassert help` prints the topic index and `fileassert help <topic>` prints a
  topic card with its examples; HelpCards adds `--example`, `--search`, and `--json`. Returns exit
  code 0 for success, 2 for a wrong help argument or an unknown topic, and 70 for a defective card
  catalog.
- *Constraints*: `help` must be the first argument. It is answered before the options are parsed,
  so `--silent` and `--log` do not apply and no banner is printed. A test or tag named `help` is
  selected only when another argument comes first, such as `--config <file> help`.

## Dependencies

Runtime library dependencies used by the FileAssert system:

- **SharpYaml**: YAML configuration file deserialization and YAML-document content assertions, always through
  `YamlLoader` (see *SharpYaml*, the OTS integration design).
- **PdfKit.Core**: PDF document parsing (with an optional password) for metadata, page count, version,
  language, tagging, XMP conformance identification, encryption, attachments, bookmarks, form fields, and
  repair status, and PDF creation for the self-test (see *PdfKit.Core*, the OTS integration design).
- **PdfKit.Layout**: reading-order body text extraction and text statistics (unmapped and hidden text) from
  PDF documents (see *PdfKit.Layout*, the OTS integration design).
- **PdfKit.Signing**: verification of the digital signatures of PDF documents (integrity, later changes,
  and signer trust under an offline chain policy); it also signs the documents of the test fixtures (see
  *PdfKit.Signing*, the OTS integration design).
- **HtmlAgilityPack**: lenient HTML document parsing for XPath node-count assertions (see *HtmlAgilityPack*,
  the OTS integration design).
- **FileScope**: in-memory glob pattern matching for file selection (directory and zip entries) and atomic
  writing of the results and log files (see *FileScope*, the OTS integration design).
- **TestResults**: serialization of test results to TRX and JUnit XML formats (see *TestResults*, the OTS
  integration design).
- **HelpCards**: loads, validates, and serves the built-in help cards for the
  `help` command (see *HelpCards*, the OTS integration design).
- **System.Xml.Linq / System.Xml.XPath** (.NET BCL): XML document parsing and XPath node-count assertions.
- **System.Text.Json** (.NET BCL): JSON document parsing for dot-notation path assertions.
- **System.IO.Compression** (.NET BCL): zip archive entry enumeration and glob-based count assertions.

The build, test, and documentation tools (including xUnit) never ship; they are parts of the `Toolchain`
described in *OTS Integration Design*.

## Risk Control Measures

N/A — FileAssert is a development and CI tool. It carries no safety-critical function
and has no requirement for hardware or software item segregation for risk control
purposes. The tool runs with standard user-level operating-system permissions and
imposes no memory or process isolation boundaries beyond standard .NET process containment.

The files that the tool reads may be damaged or deliberately constructed, so the tool treats them as untrusted
data. The measures are: failure containment per file (see *Failure Containment*), a timeout on every regular
expression (10 seconds), parsing XML with its document type declaration ignored and no resolver so that no entity
is expanded and no external resource is fetched, the parsers' own depth limits for JSON (64 levels), the fixed YAML
nesting (64 levels) and alias expansion (100,000 nodes) limits of `YamlLoader`, a
bound on the length of an unknown configuration key that is compared for a suggestion (64 characters), and the
fixed resource limits of `InputLimits` (see *Fixed Resource Limits*).

## Fixed Resource Limits

A file can be far larger, deeper, or more expanded than any real file, and a parser turns a small input into a very
large structure. The `InputLimits` unit holds fixed limits, enforced on the bytes actually read and never on a size
that a header claims, so that such a file fails its own test with a message that names the limit instead of
exhausting the machine. No configuration key or option changes them.

| Limit | Value | Applies to |
| :---- | :---- | :--------- |
| Text and JSON content | 64 MiB | Bytes read for a `text:` or `json:` check. |
| XML, HTML, YAML content | 16 MiB | Bytes read for an `xml:`, `html:`, or `yaml:` check. |
| PDF file | 256 MiB | Bytes buffered for a `pdf:` check, on disk or an archive entry, each time the file is read. |
| Nested archive | 256 MiB | Bytes buffered for a zip inside a zip (no seeking). |
| Expanded bytes per archive | 8 GiB | Bytes read from all entries of one archive. |
| Entries per archive | 500,000 | Checked on the announced count before the directory is read, and again after. |
| Central directory per archive | 128 MiB | Checked on the announced size before the directory is read. |
| XML and HTML nesting | 1,000 levels | Scan for XML; the parser's option for HTML. |
| JSON nesting | 64 levels | The limit of `System.Text.Json` (existing). |
| YAML nesting | 64 levels | A deeper document fails the file (`YamlLoader`). |
| YAML alias expansion | 100,000 nodes | Aliases that expand further fail the file (`YamlLoader`). |

The XML, HTML, and YAML limit is lower because those parsers build trees 10 to 100 times the size of the input. The YAML
limits are the same for the configuration, which can therefore nest about 19 `zip` blocks (each costs 3 levels).

A limit that is exceeded fails only the file (or archive) that exceeds it, is reported as an
`InputLimitException` whose message names the limit and its value, and never truncates content silently. The
residual risks are stated in the user guide: the parsers' memory use for a document near its limit is not
separately capped, the central directory of an archive is read by the archive reader before its real entry count can
be checked (the end record's announced count and directory size are checked first, so the directory is bounded by
128 MiB), and a failure inside a third-party parser that cannot be caught (a stack
overflow, an out-of-memory kill) is found by the fuzz campaign, not prevented here.

## Data Flow

```text
Inputs:
  Command-line arguments ─────────────────────────────────► Context
  .fileassert.yaml (or --config) ──────────────────────────► FileAssertConfig
  Asserted files (read-only, glob selected) ───────────────► FileAssertFile
  Environment variables (only for a pdf.password ${VAR}) ──► EnvironmentTemplate (read on demand)

Command-line arguments
  ├─► help [topic] (first argument) ─► HelpCommand ──────────► stdout/stderr → exit 0, 2 or 70
  │
  └─► Context (parsed flags, filter list, ResultsFile path, optional --log file opened here)
        │
        ├─► --version / --help ──────────────────────────────► stdout → exit 0
        │
        ├─► --validate ──────────────────────────────────────► Validation.Run
        │                                                           │
        │                                                           └─► (same assertion pipeline below)
        │
        └─► RunToolLogic
              │
              ├─► config file path (from Context.ConfigFile)
              │
              └─► FileAssertConfig.ReadFromFile
                    │   YAML file ──► FileAssertConfigSchema (unknown-key check)
                    │        └──────────────────────────────► FileAssertData deserialization
                    │                                              │
                    │                              FileAssertTest[] hierarchy
                    │
                    └─► FileAssertConfig.Run (filtered by Context.Filters)
                          │
                          └─► per test: FileAssertTest.Run
                                │   (wraps the context: the failure header is built lazily and
                                │    written once, through WriteErrorNote, before the first error)
                                │
                                └─► per file pattern: FileAssertFile.Run
                                      │
                                      ├─► glob match ──────► file system (read-only)
                                      │                           │
                                      │                       matched file paths
                                      │
                                      ├─► size check ──────► Context.WriteError (on violation)
                                      └─► content assertion (text / pdf / xml / html / yaml /
                                          json / zip) ──────► Context.WriteError (on violation)
                                                              Context.WriteWarning (no violation)

Outputs (every channel follows --silent on the console; --log records stderr and stdout lines alike):
  Context.WriteError ─────────────────────────────────────► stderr (per violation); exit code 1
  Context.WriteErrorNote (failure header) ────────────────► stderr; not an error, exit code unchanged
  Context.WriteWarning ───────────────────────────────────► stderr with "Warning: "; exit code unchanged
  pass/fail lines (Context.WriteLine) ────────────────────► stdout
  --log file ─────────────────────────────────────────────► copy of all of the above, replaced per run
  Context.ResultsFile (optional) ──────────────────────────► TRX or JUnit XML file (outcomes and the
                                                              failure messages, header first; no warnings)
  Program.Execute (expected or unexpected failure) ───────► stderr as "Error: ..."; never logged; exit code 1
  Context.ExitCode ────────────────────────────────────────► process exit code (0 = pass, 1 = fail)
```

## Design Constraints

- **Platform**: .NET (cross-platform); supported on Windows, macOS, and Linux via the .NET runtime. No
  platform-specific code paths; all file system operations use `Path.Combine` and FileScope, which give a
  glob pattern the same meaning on every platform.
- **Distribution**: packaged as a .NET global tool; installed with `dotnet tool install` and invoked
  as `fileassert` on the `PATH`.
- **Assembly scope**: all production logic is compiled into a single assembly. No external native DLLs
  beyond those shipped with the .NET runtime.
- **Permissions**: runs with standard user-level operating-system permissions. Does not require
  elevated privileges.
- **File system access**: read-only for the configuration file and all asserted files. Write access is
  required only for the optional results file and optional log file.
- **Secret handling**: The password of a `pdf:` block is a secret. It can be supplied through
  environment variable references so it need not be written in the configuration file. It is
  resolved only when needed, held only in a local variable that is handed to PdfKit, and never
  written to the console, the `--log` file, the TRX or JUnit results, an exception message, or the
  help and validation output. Messages name the file and, for an undefined variable, the variable,
  never the password.
- **Output files**: every output file is written through `PathHelpers`, which uses a FileScope trusted scope.
  The `--results` file (written by `FileAssertConfig` or `Validation`) is written in one step, so a reader sees
  the previous file or the complete new one and a crash cannot leave a partial file. The `--log` file (opened by
  `Context`) is replaced when it is opened and flushed after every message, so it survives a crash. For both, a
  link or hard link at the path is replaced as a name and never written through, and a missing folder is
  created the same way.
- **Known limitation, link cycles**: matched files are listed with `System.IO`, which follows links to
  folders, so a link cycle below the configuration folder is not detected. The on-disk traversal that
  FileScope offers would detect it but was measured 2.2 to 4.3 times slower and is not adopted; see the
  *FileAssertFile* design (*Known Limitation and Deferred Decision*).
- **Performance**: selecting files costs a directory listing plus one in-memory comparison per name, measured at
  the cost of the previous engine for a 5,000-file tree (see the *FileAssertFile* design, *Performance*).
- **Memory**: the content read for each file is bounded by the fixed limits (see *Fixed Resource Limits*): 64 MiB
  of text or JSON, 16 MiB of XML, HTML, or YAML, and 256 MiB of a PDF file, with the nesting of XML and HTML bounded
  at 1,000 levels and
  every archive bounded in entries and expanded bytes. The limits are fixed and not configurable. The memory
  that a parser uses for a document near its limit is not separately capped, and the PDF library also applies its
  own input limits to a file within the limit; both are accepted limitations, to be measured in the fuzz campaign.
- **Exit code contract**: `0` when all assertions pass or `--help`/`--version` is used; `1` when at
  least one assertion violation or self-validation failure is recorded, or when a run checked
  nothing (see Nothing-checked policy below). The `help` command has its
  own exit codes; see Help Command under External Interfaces.
- **Nothing-checked policy**: A run that checks nothing is an error, never a pass, and there is no
  option to turn that off. A file pattern that matches no file, in a test or in a `zip:` block, is an
  error unless its entry declares `min`, `max`, or `count` (an entry with none of them means `min: 1`;
  `count: 0` or `max: 0` states that no file is expected). A configuration with no `tests`, and a test
  with no `files`, are rejected when the file is loaded. Each name-or-tag filter that selects no test is
  reported. A missing default configuration file is an error as well. A query of an `xml`, `html`, `json`,
  or `yaml` block follows the same rule as a pattern: a query with none of `count`, `min`, and `max` means
  `min: 1`, so a query that matches nothing is an error that names the file and the query. A section, key,
  or list item written with no value, as `[]`, or as `{}` is rejected when the file is loaded, and so are
  a `pdf` block with no check (a `password` is not a check), a `pdf.pages` block with no bound, and an
  empty rule value.
- **Missing default configuration file**: When no `--config` flag is provided and the
  default `.fileassert.yaml` file does not exist, the tool reports an error that keeps the guidance
  on creating a configuration file, and exits with code 1, so a CI step run from the wrong folder
  does not stay green. When an explicit `--config` path is missing, the tool
  reports an error and exits with code 1.

## Design Decisions

- **Cross-platform portability**: All file system operations use `Path.Combine`, `Path.GetFullPath`,
  and FileScope, which give glob patterns and output files the same behavior on every platform.
  No `OperatingSystem.IsWindows()` or similar guards appear in production code; platform differences
  are handled entirely by the BCL and the .NET runtime.
- **Single-assembly tool**: All logic is compiled into one assembly and published as a .NET
  global tool, simplifying installation and avoiding DLL management.
- **YAML configuration**: YAML is human-readable, widely supported, and handled by SharpYaml as YAML 1.2 (Core
  schema): `yes` and `no` are text, a tag that the schema does not know is refused, and a configuration is exactly one
  document. Unknown keys are errors, not ignored: a misspelled key would otherwise drop the check
  that it names, and every such problem of a file is reported in one run (see *FileAssertConfigSchema Design*).
- **Internal visibility**: All classes except test-facing members are `internal`, limiting the
  public API surface to what is strictly necessary.
- **Error accumulation**: Failures are accumulated via `Context.WriteError` rather than
  exceptions, so all assertions in a run are reported in a single pass.
- **One header per failed test**: A failed test is introduced by a single header line that names it and carries its
  optional description (see *FileAssertTest Design*), so the failure output explains itself. The header is an error
  note, not an error, so it cannot change the exit code or the outcome of a test.
- **No results file without a loadable configuration**: When the configuration cannot be loaded no test has run, so
  the tool prints the error and exits 1 and writes neither a results file nor a pseudo test result. The exit code and
  the console error are the failure signal; a pipeline that continues after a failed step handles the missing file.
- **Lazy file-type parsing**: A file is only parsed as a structured document (PDF, XML, HTML,
  YAML, JSON, or zip archive) if the corresponding assertion block is declared in the YAML configuration.
  This avoids unnecessary I/O and third-party library invocations for files that are only
  checked for size or text content.
- **Immediate failure on parse error**: If a file-type assertion block is declared and the file
  cannot be parsed as the declared format, an error is written immediately and no further
  assertions for that file are evaluated. This prevents misleading partial results.
- **Library selection**: PdfKit is chosen for PDF parsing because it exposes metadata, pages,
  document properties, and reading-order text with a managed .NET API. `System.Xml.Linq` and `System.Xml.XPath` are
  used for XML because they are part of the .NET BCL and require no additional dependencies.
  HtmlAgilityPack is chosen for HTML because it is the de-facto standard for lenient HTML parsing
  in .NET. SharpYaml is chosen for YAML because it reads YAML 1.2, bounds the nesting and alias expansion of a
  document, and exposes the position of every node; it is used only through `YamlLoader`.
  `System.Text.Json` is part of the .NET BCL and is used for JSON parsing.
- **Zip archive inspection**: `System.IO.Compression.ZipFile` is part of the .NET BCL and is used
  to open zip archives and enumerate their entries, requiring no additional dependencies.
