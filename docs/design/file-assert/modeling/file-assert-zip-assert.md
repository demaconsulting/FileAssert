### FileAssertZipAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertZipAssert` class validates the contents of a zip archive by applying the full
FileAssert assertion suite to its entries. It accepts an `IFileContainer` and an entry path,
opens the entry as a zip archive, wraps it in a `ZipFileContainer`, and runs all configured
`FileAssertFile` assertions against the archive's contents. The caller's `IContext` is passed through unchanged; the
breadcrumb-style messages come from the display path that `ZipFileContainer.GetDisplayPath` builds for an entry, and
from the `archive` argument (the display path of the archive) that `FileAssertFile` appends to its count messages.

The full assertion suite (text, xml, html, yaml, json, pdf, and recursive zip) is available for
zip entry validation.

#### Class Structure

##### Properties

| Property | Type | Description |
| :------- | :------------------------------ | :-------------------------------------------- |
| `Files` | `IReadOnlyList<FileAssertFile>` | The file assertions to apply to zip contents. |

##### Factory Method

```csharp
internal static FileAssertZipAssert Create(
    FileAssertZipData data, string? testName = null, InputLimits? limits = null)
```

Converts each `FileAssertFileData` DTO from `data.Files` into a
`FileAssertFile` instance. The unit rejects a null or empty `Files` list itself; the validation of each entry
(a missing pattern, a malformed pattern, an absolute, UNC, or drive-qualified pattern, and whatever the file-type
assertions that the entry declares reject) is done by `FileAssertFile.Create`, whose `InvalidOperationException`
passes through unchanged.
`testName` is forwarded to
`FileAssertFile.Create` for every entry so that a no-match message names the test. `limits` are the fixed limits
(null means `InputLimits.Default`; tests and the fuzz harness pass small ones); they are kept for the archives this unit
opens and forwarded to every nested entry, so the same limits apply at every level of nesting.

| Parameter | Description |
| :--- | :--- |
| `data` | The zip assertion DTO; must not be null. |
| `testName` | The owning test name; `null` omits it from messages. |
| `limits` | The fixed limits for every archive and nested entry; `null` means `InputLimits.Default`. |

| Return / Exception | Condition |
| :-------------------------- | :---------------------------------------------------------- |
| Returns | A new `FileAssertZipAssert` with all file assertions built. |
| `ArgumentNullException` | `data` is null. |
| `InvalidOperationException` | `data.Files` is null or empty, or `FileAssertFile.Create` rejects an entry. |

A zip block must declare at least one file assertion, so a null or empty `Files` list is rejected with the message
`Zip assertion must specify at least one entry under 'files:'`. `FileAssertFile.Create` rejects an entry with a null or
whitespace pattern, an invalid glob, an absolute or UNC pattern, or an invalid file-type assertion.

##### Run Method

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Opens the zip entry via `container.OpenEntry(entryPath)`, wraps it in a `ZipFileContainer`,
and runs all `FileAssertFile` assertions against the archive contents.

Execution proceeds in the following steps:

1. Calls `container.GetDisplayPath(entryPath)` to get the display path for breadcrumb use.
2. Opens the entry stream via `container.OpenEntry(entryPath)`.
3. Wraps the stream in a `ZipFileContainer(stream, displayPath, limits)`, which applies the fixed archive limits (the
   entry count, the buffer bound of a nested archive, and the expanded-bytes budget of the entry streams).
4. If `InputLimitException` is thrown constructing the `ZipFileContainer`, writes
   `could not be read as a zip archive: {limit message}` and returns immediately. If `InvalidDataException`
   is thrown, writes the same message with the reason. If `IOException` or `UnauthorizedAccessException` is thrown
   constructing the `ZipFileContainer`, writes the parse error (without a reason, so that no absolute path is
   disclosed) and returns immediately. The stream is disposed in
   a nested `try` block even when the `ZipFileContainer` constructor throws.
5. For each name that more than one entry of the archive carries (`ZipFileContainer.DuplicateNames`), in ordinal order
   of the names, writes one
   warning through `context.WriteWarning`: `Zip archive '<displayPath>' holds <n> entries named '<name>'; every
   one is counted and checked`, with the name escaped by `MessageText.Escape`. The container has no context of its
   own, so this caller emits the warning. No
   entry is dropped; the warning does not change the exit code.
6. Runs each `FileAssertFile` in `Files` against the `ZipFileContainer` and context, using the overload
   `FileAssertFile.Run(context, container, displayPath)` so that every count message (no match, minimum, maximum,
   exact) names the archive. For a nested archive the display path is already the full breadcrumb
   (`outer.zip > inner.zip`), because the inner `ZipFileContainer` is created with the display path of its entry.

###### Run Error Messages

```text
File '<displayPath>' could not be read as a zip archive
File '<displayPath>' could not be read as a zip archive: <reason>
Error: pattern '<Pattern>' in test '<TestName>' matched no files in '<displayPath>'
Pattern '<Pattern>' matched <n> file(s), but expected at least <Min> in '<displayPath>'
Warning: Zip archive '<displayPath>' holds <n> entries named '<name>'; every one is counted and checked
```

The first form is written for an `IOException` or `UnauthorizedAccessException`; the second for a limit
(`InputLimitException`) or for invalid data (`InvalidDataException`), where `<reason>` is the message of the
exception (it names the limit and its value, or the problem with the archive). The third and fourth messages are
written by the `FileAssertFile` instance of an entry: the third when the entry declares none of
`min`, `max`, and `count` and matches nothing in the archive, the fourth (and its maximum and exact variants) when a
declared count is not met. The warning is written by `Run` itself.

| Parameter | Description |
| :---------- | :------------------------------------------------------- |
| `context` | The `IContext` to report errors through. |
| `container` | The `IFileContainer` that owns the zip entry. |
| `entryPath` | The relative path of the zip entry within the container. |

#### YAML Configuration

Zip entry assertions are declared under the `zip:` key of a file entry, using the same
`files:` structure as top-level test files:

```yaml
files:
  - pattern: "output/package.zip"
    zip:
      files:
        - pattern: 'lib/net8.0/MyLib.dll'
          min: 1
          max: 1
        - pattern: 'lib/**/*.dll'
          min: 1
          text:
            - contains: "Copyright"
```

The file assertions inside a `zip:` block use the same `FileAssertFileData` schema as
top-level file assertions, enabling the full assertion suite (text, xml, html, yaml, json,
pdf, nested zip) against the archive contents.

#### Design Decisions

- **Full assertion suite in archives**: By wrapping the zip entry stream in a `ZipFileContainer`
  and running `FileAssertFile` assertions, every asserter (text, xml, html, yaml, json, pdf, and
  recursive zip) becomes available for archive entry validation without any per-asserter changes.
- **`IFileContainer` parameter**: Accepting `IFileContainer` rather than a file path allows zip
  entries within outer archives to be opened as streams and wrapped directly, enabling zip-in-zip
  assertion scenarios.
- **Stream disposal on `ZipArchive` constructor failure**: A nested `try` block ensures the entry
  stream is disposed even when the `ZipFileContainer` constructor throws `InvalidDataException`.
  Without this guard, the stream from `container.OpenEntry` would remain open, locking the
  underlying file or archive entry.
- **Breadcrumb display path**: `container.GetDisplayPath(entryPath)` computes a breadcrumb path
  (e.g., `"outer.zip > entry.xml"`). It is the name of the archive in every message of its entries: the
  `ZipFileContainer` embeds it in the display path of each entry, and `FileAssertFile` appends it to its count
  messages through the `archive` argument. The caller's `IContext` is not wrapped, so the individual asserters need
  no formatting logic.
- **Forward-slash normalization handled by `ZipFileContainer`**: Entry path normalization is the
  responsibility of `ZipFileContainer.GetEntries`, not `FileAssertZipAssert`. This keeps the
  asserter free of container-specific logic.
- **Same limits at every level**: The limits are passed to every nested `FileAssertFile`, so an archive inside an
  archive is bounded exactly as the outer one is, each with its own entry count and expanded-bytes budget.
- **Entry patterns follow the file-pattern rule**: Entries run through the same `FileAssertFile` code
  path, so an entry with none of `min`, `max`, and `count` means `min: 1` and a pattern that matches
  no entry is an error; `count: 0` or `max: 0` states that an entry must be absent. The archive
  name is passed through the `Run` overload instead of a change to `IFileContainer`.

#### Purpose

`FileAssertZipAssert` is responsible for opening a zip archive entry from an `IFileContainer`
and applying the full FileAssert assertion suite to its contents.

#### Data Model

| Property | Type | Description |
| :------- | :------------------------------ | :------------------------------------------- |
| `Files` | `IReadOnlyList<FileAssertFile>` | File assertions applied to the zip contents. |
| `_limits` | `InputLimits` | The fixed limits for the archives this unit opens. |

Invariants, all established by `Create`: `Files` is never null and never empty, and `_limits` is never null
(`InputLimits.Default` unless a test or the fuzz harness passes smaller limits).

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, testName = null, limits = null)` | Factory: builds `FileAssertFile` list from DTO. |
| `Run(IContext, IFileContainer, string)` | Opens zip entry in a container (within limits); runs assertions. |

#### Error Handling

| Scenario | Handling |
| :---------------------------------------------------------------------- | :----------------------------------------- |
| Null `data` passed to `Create` | `ArgumentNullException` thrown. |
| Null or empty `Files` in `Create` | `InvalidOperationException` thrown. |
| Entry rejected by `FileAssertFile.Create` | `InvalidOperationException` thrown. |
| `IOException` opening entry as zip | Error written via `context.WriteError`; `Run` returns. |
| `InvalidDataException` opening entry as zip | `could not be read as a zip archive: {reason}` error; `Run` returns. |
| Entry or nested-archive limit exceeded | `could not be read as a zip archive: {reason}` error; `Run` returns. |
| Reads pass the expanded-bytes budget | The reading asserter reports it; later reads fail too. |
| `UnauthorizedAccessException` opening entry as zip | Error written via `context.WriteError`; `Run` returns. |
| Entry has corrupt data, is encrypted, or has an unsupported method | The reading asserter reports the reason. |
| Entry match count below `Min` | Reported by the `FileAssertFile` instance, naming the archive. |
| Entry match count above `Max` | Reported by the `FileAssertFile` instance, naming the archive. |
| Entry pattern matches nothing, no `Min`/`Max`/`Count` | `FileAssertFile` reports it, naming the archive. |

`ZipFileContainer.OpenEntry` throws `InvalidDataException` for an encrypted entry or one with an unsupported
compression method, which the reading asserters already report as a failure of that entry with its reason.

#### Dependencies

- **Delegates to**: `FileAssertFile.Run` with a `ZipFileContainer` and the caller's `IContext`.
- **Utilities dependencies**:
  - `ZipFileContainer` (wraps the entry stream, enumerates and opens the archive entries, reports `DuplicateNames`).
  - `IFileContainer` (the container that owns the zip entry, and the interface of the wrapped archive).
  - `InputLimits` (the fixed limits, passed to `ZipFileContainer` and to nested entries) and `InputLimitException`
    (caught and reported as an archive that could not be read).
  - `MessageText` (escapes the entry name in the duplicate-name warning).
- **OTS dependencies**:
  - `System.IO.Compression.ZipArchive` (BCL) via `ZipFileContainer`.
  - FileScope glob matching via `FileAssertFile`.
- **Configuration dependency**: `FileAssertZipData` and `FileAssertFileData` DTOs from the
  Configuration subsystem.

#### Callers

- **Caller**: `FileAssertFile.Run` calls `ZipAssert.Run(context, container, entryPath)` when the
  `zip:` assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertZipAssert.Create`.
