### PathHelpers Design

![Utilities Structure](UtilitiesView.svg)

#### Overview

`PathHelpers` is a static utility class for file paths and output files. It provides a safe
path-combination method that protects callers against path-traversal attacks by verifying the resolved
combined path stays within the base directory, a method that writes a results file in one step, and a
method that opens the log file as a replace-at-open stream. Note that `Path.GetFullPath` normalizes
`.`/`..` segments but does not resolve symlinks or reparse points, so the containment check guards against
string-level traversal only.

#### Class Structure

##### SafePathCombine Method

```csharp
internal static string SafePathCombine(string basePath, string relativePath)
```

Combines `basePath` and `relativePath` safely, ensuring the resulting path remains within
the base directory.

**Validation steps:**

1. Reject null inputs via `ArgumentNullException.ThrowIfNull`.
2. Reject rooted relative paths via `Path.IsPathRooted(relativePath)` — a rooted second
   argument to `Path.Combine` replaces the base entirely, so any such input is invalid even
   when the rooted path resolves underneath `basePath`.
3. Combine the paths with `Path.Combine` to produce the candidate path (preserving the
   caller's relative/absolute style).
4. Resolve both `basePath` and the candidate to absolute form with `Path.GetFullPath`.
5. Compute `Path.GetRelativePath(absoluteBase, absoluteCombined)` and reject the input if
   the result is exactly `".."`, starts with `".."` followed by `Path.DirectorySeparatorChar`
   or `Path.AltDirectorySeparatorChar`, or is itself rooted (absolute), which would indicate
   the combined path escapes the base directory.

##### WriteOutputFile Method

```csharp
internal static void WriteOutputFile(string filePath, string content)
```

Writes a results file in one step. `filePath` is the path of the output file, absolute or relative to the
current directory; `content` is the complete text, written as UTF-8 without a byte-order mark.

**Steps:**

1. Reject a null, empty, or blank path via `ArgumentException.ThrowIfNullOrWhiteSpace`, and null content via
   `ArgumentNullException.ThrowIfNull`.
2. Open a FileScope trusted scope (`Scope.Trusted()`), which resolves a relative path against the working
   directory at the time of the call, follows links in the path, and enforces no roots.
3. Call `Scope.WriteAllText`, which creates every missing folder, writes the text to a temporary file beside
   the destination, and renames it over the destination. A reader sees the previous file or the complete
   new one, a crash cannot leave a partial file, and a link or hard link at the destination is replaced as a
   name, never written through. FileScope's default `Durable` setting, which FileAssert keeps, flushes the content
   before the replacement and, on Linux and macOS, the destination folder after it (and the parent of each folder
   the call created), so the replacement itself survives a power loss or an operating-system crash there; Windows
   flushes no folder.

##### OpenLogStream Method

```csharp
internal static Stream OpenLogStream(string filePath)
```

Opens the log file for writing and returns the stream; the caller owns and disposes it.

**Steps:**

1. Reject a null, empty, or blank path.
2. Open a FileScope trusted scope and call `Scope.CreateOrReplace`, which creates missing folders and replaces
   the previous file with a new empty one when the stream is opened (created as a temporary file and renamed
   into place at once), so a new run's log is never mixed with an old one. A link or hard link at the path is
   replaced as a name. With the default `Durable` setting, `CreateOrReplace` also flushes the folder on Linux and
   macOS after replacing the file, so the name survives a power loss there; the content stays the caller's to flush.
3. Return the write stream. A trusted scope holds no operating-system handle, so disposing it before the stream
   is used does not affect the stream.

The log is written message by message, so it cannot use the write-then-rename of `WriteOutputFile`; the caller
(`Context`) flushes after every message, so what was written before a crash is in the file. On Windows the open
stream holds delete access, so another process can read the log while it is open only when it shares read,
write, and delete access; a crash between creating the temporary file and renaming it can leave an empty
temporary file beside the log.

#### Design Decisions

- **`Path.GetRelativePath` for containment check**: Using `GetRelativePath` to verify
  containment handles root paths (e.g. `/`, `C:\`), platform case-sensitivity, and
  directory-separator normalization natively. The containment test should treat `..` as an
  escaping segment only when it is the entire relative result or is followed by a directory
  separator, avoiding false positives for valid in-base names such as `..data`.
- **Post-combine canonical-path check**: Resolving paths after combining handles all traversal
  patterns — `../`, embedded `/../`, absolute-path overrides, and platform edge cases —
  without fragile pre-combine string inspection of `relativePath`.
- **ArgumentException on invalid input**: Callers receive a specific `ArgumentException`
  identifying `relativePath` as the problematic parameter, making debugging straightforward.
- **No logging or error accumulation**: `SafePathCombine`, `WriteOutputFile`, and `OpenLogStream` throw on
  invalid input or failure; they do not interact with the `Context` or any output mechanism.
- **One output-file unit**: Every output file the tool writes passes through `WriteOutputFile` or
  `OpenLogStream`, so folder creation, atomic replacement, and failure handling live in one place.
- **Trusted scope, never contained**: The user names the output location, so no root restricts it. A contained
  scope would add handle-based walking that gives no benefit here, and the FileScope banned-API analyzer is not
  enabled.
- **Two methods for two lifetimes**: A results file is known in full when it is written, so it is replaced in one
  step. A log is written entry by entry and must survive a crash, so it is replaced at open time and flushed per
  entry.

#### Purpose

`PathHelpers` prepares file paths safely and writes the tool's output files. Its responsibilities are to prevent
path-traversal attacks by verifying that the resolved combined path remains within the specified base directory
before returning it, to write a results file so that it is never left partial, and to open the log file so that
it replaces the previous one and survives a crash.

#### Data Model

N/A — `PathHelpers` is a `static` class with no instance state or fields. `SafePathCombine`
performs no file-system I/O; `WriteOutputFile` and `OpenLogStream` create folders and files on the file system.

#### Key Methods

| Method |
| :--- |
| `SafePathCombine(string basePath, string relativePath)` |
| `WriteOutputFile(string filePath, string content)` |
| `OpenLogStream(string filePath)` |

**SafePathCombine algorithm:**

1. Reject null inputs via `ArgumentNullException.ThrowIfNull`.
2. Throw `ArgumentException` if `Path.IsPathRooted(relativePath)` returns true (rooted
   relative paths replace the base under `Path.Combine` semantics).
3. Produce `combinedPath = Path.Combine(basePath, relativePath)`.
4. Resolve both `basePath` and `combinedPath` to absolute form with `Path.GetFullPath`.
5. Compute `Path.GetRelativePath(absoluteBase, absoluteCombined)`.
6. Throw `ArgumentException` if the relative result equals `".."`, starts with `"../"` or
   `"..\\"`, or is itself rooted.

#### Error Handling

- **Null `basePath` or `relativePath`**: `ArgumentNullException` thrown immediately by
  `ArgumentNullException.ThrowIfNull`; not propagated further.
- **Combined path escapes base directory via `../` traversal**: `ArgumentException` thrown
  with message `"Invalid path component: {relativePath}"`; `relativePath` is named as the
  offending parameter so callers can identify the cause.
- **Path contains unsupported format**: `NotSupportedException` propagated from
  `Path.GetFullPath` or `Path.Combine`; not caught by this method.
- **Combined or resolved path exceeds system maximum length**: `PathTooLongException`
  propagated from `Path.GetFullPath`; not caught by this method.
- **`WriteOutputFile` and `OpenLogStream` input or write failure**: `ArgumentNullException` for a null path (or
  null content) and `ArgumentException` for an empty or blank path are thrown immediately. A file where a
  folder is expected raises `FileNotFoundException`; a folder at the destination raises FileScope's
  `PathAccessException`; an invalid path raises `PathException`; other operating-system errors raise
  `IOException` or `UnauthorizedAccessException`. The methods do not report errors themselves; callers turn
  these exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **OTS**: FileScope (`Scope.Trusted`, `Scope.WriteAllText`, `Scope.CreateOrReplace`); see *FileScope*, the OTS
  integration design. Other than that, `PathHelpers` is self-contained: it has no references to other units in
  the system and otherwise uses only .NET BCL types (`Path`).

#### Callers

- **Callers**:
  - `TemporaryDirectory` — uses `SafePathCombine(Environment.CurrentDirectory, guid-name)` to
    create a temp directory path, and `SafePathCombine(DirectoryPath, relativePath)` inside
    `GetFilePath`.
  - `Validation` built-in tests — uses `tempDir.GetFilePath(fileName)` (which internally calls
    `SafePathCombine`) to build fixture file paths; `Validation.WriteResultsFile` calls
    `WriteOutputFile` to write the results file.
  - `Context` — calls `OpenLogStream` to open the log file.
  - `FileAssertConfig` — calls `WriteOutputFile` to write the results file.
