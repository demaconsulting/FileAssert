### FileAssertZipAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertZipAssert` class validates the contents of a zip archive by applying the full
FileAssert assertion suite to its entries. It accepts an `IFileContainer` and an entry path,
opens the entry as a zip archive, wraps it in a `ZipFileContainer`, and runs all configured
`FileAssertFile` assertions against the archive's contents using a scoped `IContext` for
breadcrumb-style error messages.

This design replaces the earlier glob-count-only approach; the full assertion suite (text, xml,
html, yaml, json, pdf, and recursive zip) is now available for zip entry validation.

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
`FileAssertFile` instance after validating that a pattern is specified. `testName` is forwarded to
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
| `InvalidOperationException` | A file entry has a null or whitespace pattern. |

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
   constructing the `ZipFileContainer`, writes the parse error and returns immediately. The stream is disposed in
   a nested `try` block even when the `ZipFileContainer` constructor throws.
5. For each name that more than one entry of the archive carries (`ZipFileContainer.DuplicateNames`), writes one
   warning through `context.WriteWarning`: `Zip archive '<displayPath>' holds <n> entries named '<name>'; every
   one is counted and checked`. The container has no context of its own, so this caller emits the warning. No
   entry is dropped; the warning does not change the exit code.
6. Runs each `FileAssertFile` in `Files` against the `ZipFileContainer` and context, using the overload
   `FileAssertFile.Run(context, container, displayPath)` so that a pattern that matches no entry names the archive.

###### Run Error Messages

```text
File '<displayPath>' could not be read as a zip archive
Error: pattern '<Pattern>' in test '<TestName>' matched no files in '<displayPath>'
Warning: Zip archive '<displayPath>' holds <n> entries named '<name>'; every one is counted and checked
```

The second message is written by the `FileAssertFile` instance of an entry that declares none of
`min`, `max`, and `count` and matches nothing in the archive. The warning is written by `Run` itself.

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
  (e.g., `"outer.zip > entry.xml"`) that `ZipFileContainer` embeds in error messages, giving users
  unambiguous context without requiring any formatting logic in the individual asserters.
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
and applying the full FileAssert assertion suite to its contents using a scoped context.

#### Data Model

| Property | Type | Description |
| :------- | :------------------------------ | :------------------------------------------- |
| `Files` | `IReadOnlyList<FileAssertFile>` | File assertions applied to the zip contents. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, testName = null, limits = null)` | Factory: builds `FileAssertFile` list from DTO. |
| `Run(IContext, IFileContainer, string)` | Opens zip entry in a container (within limits); runs assertions. |

#### Error Handling

| Scenario | Handling |
| :---------------------------------------------------------------------- | :----------------------------------------- |
| Null `data` passed to `Create` | `ArgumentNullException` thrown. |
| File entry with null or whitespace pattern in `Create` | `InvalidOperationException` thrown. |
| `IOException` opening entry as zip | Error written via `context.WriteError`; `Run` returns. |
| `InvalidDataException` opening entry as zip | `could not be read as a zip archive: {reason}` error; `Run` returns. |
| Entry or nested-archive limit exceeded | `could not be read as a zip archive: {reason}` error; `Run` returns. |
| Reads pass the expanded-bytes budget | The reading asserter reports it; later reads fail too. |
| `UnauthorizedAccessException` opening entry as zip | Error written via `context.WriteError`; `Run` returns. |
| An entry of the archive has corrupt data | The reading asserter reports it; other entries are checked. |
| Entry match count below `Min` | Reported by the `FileAssertFile` instance. |
| Entry match count above `Max` | Reported by the `FileAssertFile` instance. |
| Entry pattern matches nothing, no `Min`/`Max`/`Count` | `FileAssertFile` reports it, naming the archive. |

#### Dependencies

- **Delegates to**: `FileAssertFile.Run` with a `ZipFileContainer` and scoped `IContext`.
- **Utilities dependency**: `InputLimits` (the fixed limits, passed to `ZipFileContainer` and to nested entries).
- **OTS dependencies**:
  - `System.IO.Compression.ZipArchive` (BCL) via `ZipFileContainer`.
  - FileScope glob matching via `FileAssertFile`.
- **Configuration dependency**: `FileAssertZipData` and `FileAssertFileData` DTOs from the
  Configuration subsystem.

#### Callers

- **Caller**: `FileAssertFile.Run` calls `ZipAssert.Run(context, container, entryPath)` when the
  `zip:` assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertZipAssert.Create`.
