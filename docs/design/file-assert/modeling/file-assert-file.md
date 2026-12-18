### FileAssertFile Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertFile` class locates files on disk using a glob pattern, enforces
optional minimum and maximum count constraints, and delegates per-file assertions to
file-type-specific assert units.

#### Class Structure

##### Properties

| Property | Type | Description |
| :----------- | :------------------------------- | :------------------------------------------------ |
| `Pattern` | `string` | Glob pattern used to locate files. |
| `TestName` | `string?` | Name of the owning test, used in messages; `null` when created without one. |
| `Min` | `int?` | Optional minimum number of matching files. |
| `Max` | `int?` | Optional maximum number of matching files. |
| `Count` | `int?` | Optional exact number of matching files. |
| `MinSize` | `long?` | Optional minimum file size in bytes per file. |
| `MaxSize` | `long?` | Optional maximum file size in bytes per file. |
| `TextAssert` | `FileAssertTextAssert?` | Text content assertions (null if not declared). |
| `PdfAssert` | `FileAssertPdfAssert?` | PDF document assertions (null if not declared). |
| `XmlAssert` | `FileAssertXmlAssert?` | XML node assertions (null if not declared). |
| `HtmlAssert` | `FileAssertHtmlAssert?` | HTML node assertions (null if not declared). |
| `YamlAssert` | `FileAssertYamlAssert?` | YAML node assertions (null if not declared). |
| `JsonAssert` | `FileAssertJsonAssert?` | JSON node assertions (null if not declared). |
| `ZipAssert` | `FileAssertZipAssert?` | Zip archive entry assertions; `null` if absent. |

##### Factory Method

```csharp
internal static FileAssertFile Create(FileAssertFileData data, string? testName = null)
```

The factory validates that `Pattern` is not null or whitespace before constructing
the instance. Each file-type assert is created from the corresponding data block when
that block is present. `testName` is stored in `TestName` and forwarded to the nested
`FileAssertZipAssert.Create`; it is passed at creation, not at run time, so that the
`Run` signature stays unchanged. A `null` `testName` (a unit created directly, as in
unit tests) omits the test name from messages.

##### Execution Method

```csharp
internal void Run(IContext context, IFileContainer container)
internal void Run(IContext context, IFileContainer container, string? archive)
```

The two-argument overload delegates to the three-argument overload with `archive` set to `null`.
`FileAssertZipAssert.Run` calls the three-argument overload with the display path of the archive
so that a message can name it.

Execution proceeds in six phases:

1. **File discovery** — `Microsoft.Extensions.FileSystemGlobbing.Matcher` evaluates
   `Pattern` against the entries returned by `container.GetEntries()` and returns the
   list of matched entry paths.

2. **Default minimum** — If none of `Min`, `Max`, and `Count` is set and no file matched,
   an error is written and execution returns immediately. Setting any of the three replaces
   this default.

3. **Minimum count validation** — If `Min` is set and the match count is below it,
   an error is written and execution returns immediately.

4. **Maximum count validation** — If `Max` is set and the match count exceeds it,
   an error is written and execution returns immediately.

5. **Exact count validation** — If `Count` is set and the match count does not equal
   it, an error is written and execution returns immediately. Early return prevents
   misleading per-file errors when the count constraint already signals a failure.

6. **Per-file validation** — Each matched entry is inspected individually:
   a. Validates size constraints (`MinSize`, `MaxSize`) using `container.GetEntrySize(entryPath)`.
      Size violations are recorded via `context.WriteError` but do NOT cause early return;
      the remaining per-file assertions continue to execute.
   b. If `TextAssert` is defined, delegates to `FileAssertTextAssert.Run(context, container, entryPath)`.
   c. If `PdfAssert` is defined, delegates to `FileAssertPdfAssert.Run(context, container, entryPath)`.
   d. If `XmlAssert` is defined, delegates to `FileAssertXmlAssert.Run(context, container, entryPath)`.
   e. If `HtmlAssert` is defined, delegates to `FileAssertHtmlAssert.Run(context, container, entryPath)`.
   f. If `YamlAssert` is defined, delegates to `FileAssertYamlAssert.Run(context, container, entryPath)`.
   g. If `JsonAssert` is defined, delegates to `FileAssertJsonAssert.Run(context, container, entryPath)`.
   h. If `ZipAssert` is defined, delegates to `FileAssertZipAssert.Run(context, container, entryPath)`.

##### Count Constraint Error Messages

```text
Error: pattern '<Pattern>' in test '<TestName>' matched no files
Error: pattern '<Pattern>' in test '<TestName>' matched no files in '<archive>'
Pattern '<Pattern>' matched <n> file(s), but expected at least <Min>
Pattern '<Pattern>' matched <n> file(s), but expected at most <Max>
Pattern '<Pattern>' matched <n> file(s), but expected exactly <Count>
```

The first two messages are written by the default minimum. The ` in test '<TestName>'` part is
omitted when `TestName` is `null`, and the ` in '<archive>'` part is omitted when `archive` is `null`
(a pattern of a test rather than of a zip block).

##### Size Constraint Error Messages

```text
File '<displayPath>' is <n> byte(s), which is less than the minimum <MinSize> bytes
File '<displayPath>' is <n> byte(s), which exceeds the maximum <MaxSize> bytes
```

#### YAML Configuration

```yaml
files:
  - pattern: "**/*.cs"
    min: 1
    max: 100
    count: 5
    min-size: 10
    max-size: 1048576
    text:
      - contains: "Copyright (c) DEMA Consulting"
```

All properties except `pattern` are optional. An entry that sets none of `min`, `max`, and `count`
must match at least one file (an implicit `min: 1`); setting any of them replaces that default, so
`count: 0` or `max: 0` states that no file may match and `min: 0` accepts any number of files.

#### Design Decisions

- **Default minimum of one**: A pattern that matches nothing would run its content checks over zero files and
  pass without checking anything. The default applies only when none of `min`, `max`, and `count` is declared,
  so each declared constraint keeps its meaning; `max: 5` alone still passes with zero files because an explicit
  upper bound has a legitimate zero-file reading. There is no global opt-out: intended emptiness is stated per
  entry with `count: 0` or `max: 0`.
- **Same rule inside a zip block**: Entries of a `zip:` block run through the same class, so the same default
  applies; the message names the archive through the `archive` parameter. `IFileContainer` is not changed.
- **Test name set at creation**: `Create` takes the test name instead of `Run`, which leaves every existing
  `Run(context, container)` call site unchanged.
- **Message through `WriteError`**: The no-match message carries a literal `Error: ` prefix and is written with
  `context.WriteError`, so it follows `--silent` and `--log`, marks only its own test as failed in the results
  file, and lets the other tests run.
- **`IContext` and `IFileContainer` parameters**: Accepting interfaces rather than concrete types
  allows `FileAssertFile` to be called identically for on-disk files (via `DirectoryFileContainer`)
  and for zip archive entries (via `ZipFileContainer`), with no conditional logic in this class.
- **Glob via FileSystemGlobbing**: The `Microsoft.Extensions.FileSystemGlobbing`
  library is already a project dependency and provides cross-platform glob support
  consistent with the rest of the .NET ecosystem.
- **Early return on count failure**: Reporting a count mismatch and stopping avoids
  cascading content-rule errors for files that should not exist at all.
- **Size checked before content**: File size is inspected before reading content to
  avoid unnecessary I/O when a size violation is already present.
- **Lazy content and document loading**: File content is read as text only when at
  least one text rule is defined. File-type parsing (PDF, XML, HTML, YAML, JSON) is
  attempted only when the corresponding assertion block is declared, avoiding
  unnecessary I/O and third-party library invocations.

#### Purpose

`FileAssertFile` is responsible for a single file-pattern assertion within a test. It
discovers files on disk via a glob pattern, enforces count and size constraints, and
delegates per-file content validation to file-type-specific assert units.

#### Data Model

| Property | Type | Description |
| :----------- | :---------------------- | :--------------------------------------------------- |
| `Pattern` | `string` | Glob pattern used to discover files (required). |
| `TestName` | `string?` | Owning test name for messages; `null` if unknown. |
| `Min` | `int?` | Minimum number of matching files; `null` = no bound. |
| `Max` | `int?` | Maximum number of matching files; `null` = no bound. |
| `Count` | `int?` | Exact number of matching files; `null` = no bound. |
| `MinSize` | `long?` | Minimum file size in bytes; `null` = no bound. |
| `MaxSize` | `long?` | Maximum file size in bytes; `null` = no bound. |
| `TextAssert` | `FileAssertTextAssert?` | Text content assert unit; `null` if not declared. |
| `PdfAssert` | `FileAssertPdfAssert?` | PDF assert unit; `null` if not declared. |
| `XmlAssert` | `FileAssertXmlAssert?` | XML assert unit; `null` if not declared. |
| `HtmlAssert` | `FileAssertHtmlAssert?` | HTML assert unit; `null` if not declared. |
| `YamlAssert` | `FileAssertYamlAssert?` | YAML assert unit; `null` if not declared. |
| `JsonAssert` | `FileAssertJsonAssert?` | JSON assert unit; `null` if not declared. |
| `ZipAssert` | `FileAssertZipAssert?` | Zip archive assert unit; `null` if not declared. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(FileAssertFileData data, string? testName = null)` | Factory: validates pattern, builds assert units. |
| `Run(IContext context, IFileContainer container)` | Discovers entries, checks count/size, runs assert units. |
| `Run(IContext context, IFileContainer container, string? archive)` | Same; names the archive in a message. |

#### Error Handling

| Scenario | Handling |
| :------------------------------------- | :-------------------------------------------------------------------- |
| Null or whitespace `Pattern` in data | `InvalidOperationException` thrown by `Create`. |
| No match and none of `Min`/`Max`/`Count` | Error written via `context.WriteError`; `Run` returns immediately. |
| Count below `Min` | Error written via `context.WriteError`; `Run` returns immediately. |
| Count above `Max` | Error written via `context.WriteError`; `Run` returns immediately. |
| Count not equal to `Count` constraint | Error written via `context.WriteError`; `Run` returns immediately. |
| File size outside `MinSize`/`MaxSize` | Error written via `context.WriteError`; per-file assertions continue. |
| Parse errors in assert units | Assert units catch parse exceptions and call `context.WriteError`. |

#### Dependencies

- **Delegates to**:
  - `FileAssertTextAssert.Run` for text content rules.
  - `FileAssertPdfAssert.Run` for PDF document rules.
  - `FileAssertXmlAssert.Run` for XML XPath rules.
  - `FileAssertHtmlAssert.Run` for HTML XPath rules.
  - `FileAssertYamlAssert.Run` for YAML path rules.
  - `FileAssertJsonAssert.Run` for JSON path rules.
  - `FileAssertZipAssert.Run` for zip archive entry rules.
- **OTS dependency**: `Microsoft.Extensions.FileSystemGlobbing.Matcher` for file discovery.

#### Callers

- **Caller**: `FileAssertTest.Run` iterates the `Files` collection and calls `Run` on each instance.
- **Created by**: `FileAssertTest.Create` via `FileAssertFile.Create`.
