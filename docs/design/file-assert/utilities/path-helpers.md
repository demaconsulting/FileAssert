### PathHelpers Design

![Utilities Structure](UtilitiesView.svg)

#### Overview

`PathHelpers` is a static utility class for file paths. It provides a safe path-combination
method that protects callers against path-traversal attacks by verifying the resolved combined
path stays within the base directory, and a method that creates the missing folder of an output
file before the file is written. Note that `Path.GetFullPath` normalizes `.`/`..` segments but
does not resolve symlinks or reparse points, so the containment check guards against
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

##### CreateParentDirectory Method

```csharp
internal static void CreateParentDirectory(string filePath)
```

Creates the folder that will hold an output file, when that folder does not exist. `filePath`
is the path of the output file, absolute or relative to the current directory; a bare file name
refers to the current folder, which already exists. The file itself is not created.

**Steps:**

1. Reject a null, empty, or blank path via `ArgumentException.ThrowIfNullOrWhiteSpace`.
2. Resolve the path with `Path.GetFullPath` and take its folder with `Path.GetDirectoryName`,
   returning when there is none (a root path).
3. Call `Directory.CreateDirectory`, which creates every missing folder and leaves an existing
   folder unchanged.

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
- **No logging or error accumulation**: `SafePathCombine` and `CreateParentDirectory` throw on
  invalid input or failure; they do not interact with the `Context` or any output mechanism.
- **One output-folder helper**: Every output path the tool writes passes through
  `CreateParentDirectory`, so a missing output folder is handled in one place.

#### Purpose

`PathHelpers` prepares file paths safely. Its responsibilities are to prevent path-traversal
attacks by verifying that the resolved combined path remains within the specified base
directory before returning it, and to create the missing folder of an output file before the
file is written.

#### Data Model

N/A — `PathHelpers` is a `static` class with no instance state or fields. `SafePathCombine`
performs no file-system I/O; `CreateParentDirectory` creates folders on the file system.

#### Key Methods

| Method |
| :--- |
| `SafePathCombine(string basePath, string relativePath)` |
| `CreateParentDirectory(string filePath)` |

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
- **`CreateParentDirectory` input or folder failure**: `ArgumentNullException` for a null path
  and `ArgumentException` for an empty or blank path are thrown immediately; `ArgumentException`
  (invalid path), `IOException` (for example, a file has the folder's name), and
  `UnauthorizedAccessException` propagate from the BCL. The method does not report errors itself;
  callers turn these exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **No internal FileAssert dependencies**: `PathHelpers` is a self-contained utility with no
  references to other units in the system; it uses only .NET BCL types (`Path`, `Directory`).

#### Callers

- **Callers**:
  - `TemporaryDirectory` — uses `SafePathCombine(Environment.CurrentDirectory, guid-name)` to
    create a temp directory path, and `SafePathCombine(DirectoryPath, relativePath)` inside
    `GetFilePath`.
  - `Validation` built-in tests — uses `tempDir.GetFilePath(fileName)` (which internally calls
    `SafePathCombine`) to build fixture file paths; `Validation.WriteResultsFile` calls
    `CreateParentDirectory` before writing the results file.
  - `Context` — calls `CreateParentDirectory` before opening the log file.
  - `FileAssertConfig` — calls `CreateParentDirectory` before writing the results file.
