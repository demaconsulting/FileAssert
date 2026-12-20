## Utilities Subsystem Design

![Utilities Structure](UtilitiesView.svg)

### Overview

The Utilities subsystem provides shared helper functionality used by other subsystems. It
contains security-sensitive or otherwise reusable operations that do not belong to any specific
domain subsystem.

### Subsystem Contents

| Unit | File | Responsibility |
| :---------------------- | :------------------------ | :------------------------------------------------------------- |
| `PathHelpers` | `PathHelpers.cs` | Safe path combination (no path traversal); output-folder creation. |
| `EnvironmentTemplate` | `EnvironmentTemplate.cs` | Text with `${NAME}` references, parsed once, resolved on demand. |
| `TemporaryDirectory` | `TemporaryDirectory.cs` | Temporary directory with safe path resolution, deleted on disposal. |
| `IFileContainer` | `IFileContainer.cs` | Uniform file-access interface over directories and zip archives. |
| `DirectoryFileContainer` | `DirectoryFileContainer.cs` | IFileContainer implementation backed by a local directory. |
| `ZipFileContainer` | `ZipFileContainer.cs` | IFileContainer implementation backed by a ZipArchive stream. |
| `InputLimits` | `InputLimits.cs` | Fixed resource limits and the bounded-read helpers that enforce them. |
| `MessageText` | `MessageText.cs` | Escapes and bounds text from a file under test for one-line messages. |
| `YamlLoader` | `YamlLoader.cs` | Loads YAML through bounded APIs only (limits, aliases, repeated keys). |

### Subsystem Responsibilities

- Provide path utilities that safely combine paths while preventing path-traversal attacks.
- Reject relative paths containing `..` or absolute paths when a relative path is expected.
- Write an output file the tool produces (the results files and the log) through one unit: a results file in one
  step so it is never left partial, a log replaced when it is opened, missing folders created, and a link at
  the output path replaced as a name rather than written through.
- Create uniquely-named temporary directories and delete them automatically on disposal.
- Substitute `${NAME}` environment variable references in a text value, so a secret can come from the
  environment instead of a configuration file, without any message repeating the text.
- Ensure all file paths within a temporary directory remain within its boundary.
- Provide a uniform `IFileContainer` abstraction for enumerating, opening, and measuring file
  entries regardless of whether they reside on disk or inside a zip archive.
- Expose local filesystem directories as `IFileContainer` instances via `DirectoryFileContainer`.
- Expose zip archive streams as `IFileContainer` instances via `ZipFileContainer`, enabling the
  full assertion suite to be applied to zip entry contents.
- Hold the fixed resource limits (content size, archive entries, expanded bytes, nested archive size, element
  nesting) in `InputLimits` and enforce them on the bytes actually read, so that an oversize or hostile file fails
  with a message that names the limit instead of exhausting the machine.
- Make text that comes from a file under test (an archive entry name, a parser message, a document field) safe to echo
  in a one-line message through `MessageText`, which escapes control characters and bounds the length, so a hostile
  name or message cannot forge or disguise a message line.
- Load YAML through `YamlLoader`, which uses only the bounded SharpYaml APIs and refuses, as an ordinary YAML error with
  a position, a document nested beyond 64 levels, a document whose aliases expand beyond 100,000 nodes, an alias that
  cannot be resolved, a repeated key, and (where one document is required) a second document, because a stack overflow
  ends the process and an alias bomb exhausts memory.

### Interfaces

#### Exposed

| Class / Member | Description |
| :------------------------------------- | :-------------------------------------------------------------------------- |
| `PathHelpers.SafePathCombine(base, relative)` | Joins paths; throws `ArgumentException` if result escapes `base`. |
| `PathHelpers.WriteOutputFile(filePath, content)` | Writes a results file in one step, creating missing folders. |
| `PathHelpers.OpenLogStream(filePath)` | Opens the log as a replace-at-open write stream, creating folders. |
| `TemporaryDirectory` *(constructor)* | Creates a uniquely-named subdirectory under `Environment.CurrentDirectory`. |
| `TemporaryDirectory.DirectoryPath` | Full path to the temporary directory. |
| `TemporaryDirectory.GetFilePath(relative)` | Resolves `relative` in the directory; creates intermediate directories. |
| `TemporaryDirectory.Dispose()` | Deletes the temporary directory and all its contents. |
| `EnvironmentTemplate.Parse(text)` | Parses `${NAME}` references; throws `FormatException` for a malformed one. |
| `EnvironmentTemplate.TryResolve(lookup, ...)` | Substitutes the values; names the first undefined variable. |
| `IFileContainer.GetEntries()` | Returns all relative entry paths with forward-slash separators. |
| `IFileContainer.OpenEntry(entryPath)` | Opens the named entry as a readable stream; throws `IOException` on failure. |
| `IFileContainer.GetEntrySize(entryPath)` | Returns the uncompressed byte length of the named entry. |
| `IFileContainer.GetDisplayPath(entryPath)` | Returns a human-readable display path for use in error messages. |
| `DirectoryFileContainer(basePath)` | IFileContainer over a local filesystem directory. |
| `ZipFileContainer(stream, displayName, limits)` | IFileContainer over a zip stream; nested zips; fixed limits. |
| `InputLimits.Default` / `Small` / `Fuzz` | The fixed limits of a run; the small limits of tests; the fuzz limits. |
| `InputLimits.ReadAllBytes(stream, max, what)` | Reads a stream into memory; `InputLimitException` beyond `max`. |
| `InputLimits.OpenReader(stream, max, what)` | Text reader over a stream that fails beyond `max` bytes. |
| `InputLimits.OpenBounded(stream, max, what)` | Stream wrapper that fails beyond `max` bytes. |
| `MessageText.Escape(text)` | The text with control characters escaped; never shortened; null is empty. |
| `MessageText.Sanitize(text, maxLength)` | The escaped text cut at `maxLength` with an ellipsis. |
| `MessageText.DescribeList(items, maxItems, maxLength)` | The first items, sanitized, then `and N more`. |
| `YamlLoader.Load(text, singleDocument)` | Loads the first YAML document as a node tree; `YamlException` if risky. |
| `YamlLoader.CreateOptions(unmapped)` | The fixed options (Core schema, nesting 64, alias expansion 100,000). |
| `YamlLoader.Describe(exception)` | The reason of a `YamlException` and its position, counted from one. |
| `YamlLoader.PositionOf(node)` | The line and column of a node, counted from one. |

#### Consumed

| Dependency | Usage |
| :--------------------------------------- | :------------------------------------------------------------------------ |
| .NET BCL (`Path`, `Directory`, `File`) | All path manipulation and file-system operations. |
| `System.IO.Compression.ZipArchive` | Zip archive access in `ZipFileContainer`. |
| SharpYaml (OTS) | The parser, the bounded deserializer, and the node tree that `YamlLoader` loads through. |
| FileScope (OTS) | Atomic writing of the results file and replace-at-open log stream in `PathHelpers`. |

### Design

`PathHelpers` and `TemporaryDirectory` collaborate in a layered pattern:

1. `TemporaryDirectory` delegates all path construction to `PathHelpers.SafePathCombine`, ensuring
   that both the directory name itself and every relative path passed to `GetFilePath` are safe.
2. `PathHelpers` performs validation independently of `TemporaryDirectory`, so it can be used
   directly by other subsystems (such as `SelfTest`) without going through `TemporaryDirectory`.

`PathHelpers.WriteOutputFile` and `PathHelpers.OpenLogStream` are the one place that writes an output
file: every output file the tool writes (the `--log` file opened by `Context`, and the `--results` file
written by `FileAssertConfig` or `Validation`) goes through one of them, so folders are created, a link at the
path is replaced, and a failure is reported the same way everywhere. Both use a FileScope trusted scope (see
*FileScope*, the OTS integration design). They throw `ArgumentNullException` for a null path,
`ArgumentException` for an empty or blank path, and propagate the FileScope path exceptions, `IOException`, and
`UnauthorizedAccessException` when a folder or the file cannot be written; callers report these as errors.

`IFileContainer` and its two implementations provide a uniform virtual-file-system API:

1. `DirectoryFileContainer` wraps a local directory path; `GetEntries` enumerates files
   recursively, normalizes separators to forward slashes, and returns empty for non-existent
   directories. `GetDisplayPath` returns the full on-disk path.
2. `ZipFileContainer` wraps a `ZipArchive` opened from a caller-supplied `Stream`; `GetEntries`
   filters out directory marker entries and reports each name as the archive stores it with only backslashes
   replaced by forward slashes; `OpenEntry` and `GetEntrySize` find an entry by that reported name, so every
   listed entry can be opened (including entries stored with backslashes or `..`). `GetDisplayPath` returns
   `"{displayName} > {entryPath}"`, enabling breadcrumb-style paths in nested zip scenarios. `OpenEntry`
   throws `IOException` when the requested entry is not present.
3. Both implementations are `IDisposable`; `DirectoryFileContainer.Dispose` is a no-op while
   `ZipFileContainer.Dispose` closes the underlying archive and stream.

`InputLimits` is the one place that defines and enforces the fixed resource limits. A consumer passes the limits
down (a null `limits` parameter means `InputLimits.Default`) and reads through the bounded-read helpers, which count
the bytes actually read and throw an `InputLimitException` that names the limit. `ZipFileContainer` is the only
container unit that applies them (the entry count, the expanded-bytes budget shared by the entry streams, and the
nested-archive buffer bound); the content limits are applied by the Modeling units that read the entries. Nothing in
the subsystem makes a limit configurable.

`EnvironmentTemplate` is independent of the other units. It separates parsing from resolving: the
syntax is checked once by `Parse` (so a caller can reject a malformed reference when a configuration
is loaded), and `TryResolve` reads variables only through a lookup the caller supplies (so the
process environment is read only when the value is needed, and tests need not change it). Nothing it
reports contains the text or a resolved value, because the text may be a secret.

Neither `PathHelpers` nor `TemporaryDirectory` holds references to `Context` or any other
subsystem; they are pure utilities with no awareness of the tool's execution state.
`IFileContainer` and its implementations are similarly isolated, depending only on .NET BCL
file-system and compression APIs.

### Dependencies

- FileScope (OTS), used only by `PathHelpers` for output files; see *FileScope*, the OTS integration design.
- SharpYaml (OTS), used only by `YamlLoader`; see *SharpYaml*, the OTS integration design.

### Callers

| Consumer | Usage |
| :-------- | :---------------------------------------------------------------------------------------- |
| SelfTest | Uses `TemporaryDirectory` and `PathHelpers.SafePathCombine` for fixture file management, |
| | and `PathHelpers.WriteOutputFile` to write the results file. |
| Cli | `Context` uses `PathHelpers.OpenLogStream` to open the log file. |
| Configuration | `FileAssertConfig` uses `PathHelpers.WriteOutputFile` for the results file. |
| Modeling | Uses `IFileContainer`, `DirectoryFileContainer`, and `ZipFileContainer` to abstract file |
| | access across asserters, enabling the full assertion suite for both on-disk and zip files. |
| | The text, JSON, YAML, XML, HTML, and zip asserters read through `InputLimits` and take its limits. |
| | The text, JSON, XML, and HTML asserters echo a parser or archive reason only through `MessageText`. |
| | `FileAssertYamlAssert` loads through `YamlLoader`. |
| | `FileAssertPdfAssert` uses `EnvironmentTemplate` to resolve the `password` of a `pdf:` block. |
| Configuration | `FileAssertConfigSchema` and `FileAssertConfig` load the configuration through `YamlLoader`. |
| Tests | Uses `TemporaryDirectory` for isolated file-system fixtures in all test projects. |

### Design Decisions

- **Static class for PathHelpers**: `PathHelpers` is a static utility class with no instance state, suitable
  for use anywhere in the codebase without injection.
- **Defense-in-depth validation**: Path safety is validated both before and after combining
  paths, guarding against edge cases that might bypass the initial checks.
- **`Environment.CurrentDirectory` over `Path.GetTempPath()`**: On macOS, `/tmp` is a symlink
  to `/private/tmp`. Using the current directory avoids path-comparison failures caused by
  symlink resolution. See *TemporaryDirectory Design* for details.
- **`IFileContainer` over direct file paths in asserters**: Accepting an `IFileContainer`
  interface rather than a file path string allows asserters to be reused unchanged for both
  on-disk files and zip archive entries, without any conditional logic in the asserter.
- **`IOException` from `ZipFileContainer.OpenEntry`**: Using the parent class rather than
  `FileNotFoundException` avoids conflating file-system semantics with archive-entry semantics.
  All asserter catch clauses handle `IOException` uniformly.
- **`EnvironmentTemplate` in Utilities, with an injected lookup**: Substitution is a generic text
  operation with no dependency on Configuration or Modeling, so it lives with the shared helpers. The
  caller supplies the variable lookup instead of the unit reading the environment, which keeps the
  unit deterministic and testable and lets the caller decide when the environment is read.
- **`InputLimits` in Utilities, fixed and passed down**: The limits are one shared concern of every unit that reads a
  file, so they live in one unit with the bounded-read helpers; they are constants (never configuration) so a
  configuration cannot disable the protection, and are passed down as an optional trailing parameter (the precedent
  of the regular expression timeout) so that tests and the fuzz harness use small values without a large input.
- **`YamlLoader` in Utilities**: The configuration check, the typed configuration load, and the YAML asserter all read
  YAML, and an unbounded load would end the process (stack overflow) or exhaust memory (alias bomb) for a hostile file,
  so the bounded options, the alias and duplicate-key checks, and the position conversion live in one unit that all of
  them call. The limits are constants and no configuration can raise them.
- **`MessageText` in Utilities, applied at the source**: A message line is the unit of the log, and the text of an
  archive entry or of a third-party parser message is not under the control of the tool; the same holds for the text of
  the configuration file (a quoted key can hold a line break) and of the command line (a filter, an argument), which the
  Configuration, Modeling, and Cli subsystems echo through the same unit. Escaping it once, where the
  message is built, covers every sink (console, log file, results) without changing the sinks, and one unit gives every
  subsystem the same rule and the same length bounds.
