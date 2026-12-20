### FileAssertJsonAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertJsonAssert` class attempts to parse a matched file as a JSON document using
`System.Text.Json.JsonDocument.Parse`. If parsing fails, an error is reported and no further
assertions are evaluated. Otherwise it evaluates each dot-notation path against the JSON
element tree and applies min, max, and exact count constraints to the number of matching
elements.

#### Class Structure

##### FileAssertJsonAssert

The main class coordinating dot-notation path assertions for a JSON file.

###### FileAssertJsonAssert Properties

| Field | Type | Description |
| :----------- | :--------------------------- | :------------------------------------ |
| `_queries` | `IReadOnlyList<JsonQuery>` | Dot-notation path query assertions. |

Each `JsonQuery` entry holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | Dot-notation path to evaluate. |
| `Count` | `int?` | Exact number of matched nodes. |
| `Min` | `int?` | Minimum number of matched nodes. |
| `Max` | `int?` | Maximum number of matched nodes. |

###### FileAssertJsonAssert Factory

```csharp
internal static FileAssertJsonAssert Create(IEnumerable<FileAssertQueryData> data, InputLimits? limits = null)
```

`limits` are the fixed limits that bound the content read (null means `InputLimits.Default`; tests and the fuzz
harness pass small ones).

###### FileAssertJsonAssert Run

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Execution proceeds in the following steps:

1. Opens the matched entry via `container.OpenEntry(entryPath)`, reads its content as UTF-8 through
   `InputLimits.OpenReader` with `MaxContentBytes` (64 MiB by default), and calls `JsonDocument.Parse`. A file with
   more bytes fails the read with an `InputLimitException`; nothing is parsed from a truncated text. The nesting of
   the document is bounded by the parser's own default (64 levels), which fails the file as one that cannot be parsed.
2. If a `JsonException` is thrown, writes the parse-error message below and returns immediately.
   If an `InputLimitException` is thrown, writes `could not be read as JSON: {limit message}` and returns.
   If an `IOException` or `UnauthorizedAccessException` is thrown while opening or reading the
   entry, writes the IO-error message below and returns immediately.
3. For each query entry: traverses the JSON element tree following the dot-notation path
   segments, counts the matched properties or array elements, and applies `Count`, `Min`,
   and `Max` constraints against the match count.

###### FileAssertJsonAssert Parse Error Message

```text
File '<fileName>' could not be parsed as a JSON document
```

###### FileAssertJsonAssert IO Error Message

```text
File '<fileName>' could not be read
```

###### FileAssertJsonAssert Implicit Minimum

A query that declares none of `Count`, `Min`, and `Max` is treated as `Min = 1`: when it matches nothing the
constraint step writes the `matched nothing` message below and applies no other constraint. Any declared
constraint replaces that default, so `Count = 0`, `Max`, and an explicit `Min = 0` accept a query that matches
nothing. The check lives in the private `ApplyConstraints` method that applies all constraints, so every query
follows it, including the zero count of an empty document or an empty array.

###### FileAssertJsonAssert Query Error Messages

```text
File '<fileName>' query '<query>' returned <n> result(s) which is below the minimum of <Min>
File '<fileName>' query '<query>' returned <n> result(s) which exceeds the maximum of <Max>
File '<fileName>' query '<query>' returned <n> result(s) but expected exactly <Count>
File '<fileName>' query '<query>' matched nothing (a query that declares none of count, min, or max must match at least once)
```

#### YAML Configuration

```yaml
files:
  - pattern: "appsettings.json"
    json:
      - query: "ConnectionStrings"
        min: 1
      - query: "Logging.LogLevel"
        count: 1
      - query: "AllowedHosts"
        count: 1
```

#### Design Decisions

- **No additional dependencies**: `System.Text.Json` is part of the .NET BCL, so JSON
  assertions require no additional NuGet packages.
- **Immediate failure on parse error**: Attempting to traverse a JSON document tree against
  a file that is not valid JSON would produce meaningless or misleading results. Reporting
  the parse failure immediately gives users a clear, actionable error message.
- **Dot-notation path traversal**: Segment-by-segment descent through JSON object properties.
  Array elements are counted at the terminal segment, allowing users to assert the presence
  and cardinality of array-valued keys.
- **A query that matches nothing is an error**: A query without `Count`, `Min`, or `Max` means `Min = 1`, as an
  entry without `min`, `max`, or `count` does for a file pattern, so a wrong path or a missing element
  cannot pass without checking anything. A declared constraint replaces the default, so intended emptiness is
  written `Count = 0` or `Max = 0`. The default is applied in this unit, in each of the four structured-document
  units, because the units share no code by design (see *Independent query model*).
- **Independent query model**: `JsonQuery` is private to this unit so that JSON
  assertion behavior can evolve independently of the other structured-document assert units.

#### Purpose

`FileAssertJsonAssert` is responsible for validating one JSON file against a list of
dot-notation path queries. It parses the file with `System.Text.Json.JsonDocument` and
enforces min, max, and exact element-count constraints per path.

#### Data Model

| Field / Property | Type | Description |
| :----------------- | :--------------------------- | :---------------------------------------------- |
| `_queries` | `IReadOnlyList<JsonQuery>` | Ordered list of dot-notation path assertions. |

Each `JsonQuery` (private nested record) holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | Dot-notation path to traverse. |
| `Count` | `int?` | Expected exact element count; `null` = N/A. |
| `Min` | `int?` | Minimum element count; `null` = no bound. |
| `Max` | `int?` | Maximum element count; `null` = no bound. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, limits)` | Factory: converts query DTOs to `JsonQuery` instances. |
| `Run(IContext, IFileContainer, string)` | Parses the JSON file and evaluates each dot-notation path query. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| `JsonException` during `JsonDocument.Parse` | Parse error written via `context.WriteError`; `Run` returns. |
| `IOException` opening or reading the entry | I/O error written via `context.WriteError`; `Run` returns. |
| `UnauthorizedAccessException` accessing the entry | I/O error written via `context.WriteError`; `Run` returns. |
| `InvalidDataException` (corrupt archive data) | `could not be read as JSON: {reason}` error; `Run` returns. |
| More than `MaxContentBytes` bytes | `could not be read as JSON: {limit message}` error; `Run` returns. |
| `InvalidOperationException` evaluating a query | `could not be evaluated: {reason}` error; the next query runs. |
| Query result below `Min` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result above `Max` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result not equal to `Count` | Error written via `context.WriteError`; subsequent queries continue. |
| No `Count`, `Min`, `Max`; no match | Error via `context.WriteError` (implicit `Min = 1`); queries continue. |
| Empty query list passed to `Create` | `InvalidOperationException` thrown before any file access. |

#### Dependencies

- **OTS dependency**: `System.Text.Json.JsonDocument` (BCL) for parsing and element traversal.
- **Configuration dependency**: `FileAssertQueryData` DTOs from the Configuration subsystem.
- **Utilities dependency**: `InputLimits` for the bounded read (see *InputLimits Design*).
- **Utilities dependency**: `MessageText.Sanitize` for every parser or archive reason echoed in an error, so a
  line feed in the reason cannot forge a further message line (see *MessageText Design*).

#### Callers

- **Caller**: `FileAssertFile.Run` calls `JsonAssert.Run(context, container, entryPath)` when the `json:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertJsonAssert.Create`.
