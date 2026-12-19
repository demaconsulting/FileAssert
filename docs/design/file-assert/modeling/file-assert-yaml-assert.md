### FileAssertYamlAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertYamlAssert` class attempts to parse a matched file as a YAML document using
`YamlDotNet`. If parsing fails, an error is reported and no further assertions are evaluated.
Otherwise it evaluates each dot-notation path against the YAML document tree and applies min,
max, and exact count constraints to the number of matching nodes.

#### Class Structure

##### FileAssertYamlAssert

The main class coordinating dot-notation path assertions for a YAML file.

###### FileAssertYamlAssert Fields

| Field | Type | Description |
| :--------- | :--------------------------------- | :---------------------------------- |
| `_queries` | `IReadOnlyList<YamlQuery>` | Dot-notation path query assertions. |

Each `YamlQuery` private nested record holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | Dot-notation path to evaluate. |
| `Count` | `int?` | Exact number of matched nodes. |
| `Min` | `int?` | Minimum number of matched nodes. |
| `Max` | `int?` | Maximum number of matched nodes. |

###### FileAssertYamlAssert Factory

```csharp
internal static FileAssertYamlAssert Create(IEnumerable<FileAssertQueryData> data, InputLimits? limits = null)
```

`limits` are the fixed limits that bound the content read (null means `InputLimits.Default`; tests and the fuzz
harness pass small ones).

###### FileAssertYamlAssert Run

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Execution proceeds in the following steps:

1. Parses the file using YamlDotNet's `YamlStream.Load`, through `SafeYamlLoader` (which refuses an alias inside a
   mapping key that does not refer to an earlier scalar, because YamlDotNet overflows the stack on it), over a reader
   from `InputLimits.OpenReader` with `MaxDocumentBytes` (16 MiB by default). A file with more bytes fails the read
   with an `InputLimitException`.
   The nesting depth is bounded by YamlDotNet's own limit, which fails the file as one that cannot be parsed (a test
   pins this against a library upgrade); FileAssert adds no depth scan of its own.
2. If an `InputLimitException` is thrown, writes `could not be parsed as a YAML document: {limit message}` and
   returns. If a `YamlException`, `IOException`, or `UnauthorizedAccessException` is thrown,
   writes the error below and returns immediately.
3. If the parsed stream contains no documents (empty file), evaluates all queries
   with a count of 0 and applies constraints, then returns.
4. For each query entry: traverses the YAML document tree following the dot-notation
   path segments, counts the matched nodes, and applies `Count`, `Min`, and `Max`
   constraints against the match count.

###### FileAssertYamlAssert Parse Error Message

```text
File '<fileName>' could not be parsed as a YAML document
```

###### FileAssertYamlAssert Implicit Minimum

A query that declares none of `Count`, `Min`, and `Max` is treated as `Min = 1`: when it matches nothing the
constraint step writes the `matched nothing` message below and applies no other constraint. Any declared
constraint replaces that default, so `Count = 0`, `Max`, and an explicit `Min = 0` accept a query that matches
nothing. The check lives in the private `ApplyConstraints` method that applies all constraints, so every query
follows it, including the zero count of an empty document or an empty array.

###### FileAssertYamlAssert Query Error Messages

```text
File '<fileName>' query '<query>' returned <n> result(s) which is below the minimum of <Min>
File '<fileName>' query '<query>' returned <n> result(s) which exceeds the maximum of <Max>
File '<fileName>' query '<query>' returned <n> result(s) but expected exactly <Count>
File '<fileName>' query '<query>' matched nothing (a query that declares none of count, min, or max must match at least once)
```

#### YAML Configuration

```yaml
files:
  - pattern: ".fileassert.yaml"
    yaml:
      - query: "tests"
        min: 1
      - query: "tests.files"
        min: 1
      - query: "tests.tags"
        count: 3
```

#### Design Decisions

- **YamlDotNet reuse**: YamlDotNet is already a project dependency for configuration
  deserialization. Reusing it for YAML assertions avoids adding a new library.
- **Immediate failure on parse error**: Attempting to traverse a YAML document tree against
  a file that is not valid YAML would produce meaningless or misleading results. Reporting
  the parse failure immediately gives users a clear, actionable error message.
- **Dot-notation path traversal**: Segment-by-segment descent through YAML mapping nodes.
  Sequences count as zero or more items at the terminal segment, allowing users to assert
  the presence and cardinality of sequence keys.
- **A query that matches nothing is an error**: A query without `Count`, `Min`, or `Max` means `Min = 1`, as an
  entry without `min`, `max`, or `count` does for a file pattern, so a wrong path or a missing element
  cannot pass without checking anything. A declared constraint replaces the default, so intended emptiness is
  written `Count = 0` or `Max = 0`. The default is applied in this unit, in each of the four structured-document
  units, because the units share no code by design (see *Independent query model*).
- **Independent query model**: `YamlQuery` is a private nested record within this unit so that YAML
  assertion behavior can evolve independently of the other structured-document assert units.

#### Purpose

`FileAssertYamlAssert` is responsible for validating one YAML file against a list of
dot-notation path queries. It parses the file with YamlDotNet's `YamlStream` and enforces
min, max, and exact node-count constraints per path.

#### Data Model

| Field / Property | Type | Description |
| :--------------- | :--------------------------------- | :-------------------------------------------- |
| `_queries` | `IReadOnlyList<YamlQuery>` | Ordered list of dot-notation path assertions. |

Each `YamlQuery` (private nested record) holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | Dot-notation path to traverse. |
| `Count` | `int?` | Expected exact node count; `null` = N/A. |
| `Min` | `int?` | Minimum node count; `null` = no bound. |
| `Max` | `int?` | Maximum node count; `null` = no bound. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, limits)` | Converts query DTOs to `YamlQuery` instances. |
| `Run(IContext, IFileContainer, string)` | Parses the YAML file and evaluates each dot-notation path query. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| `YamlException` or `IOException` | Error written via `context.WriteError`; `Run` returns immediately. |
| Risky alias key (`SafeYamlLoader`) | A `YamlException`: as for any YAML syntax error. |
| `UnauthorizedAccessException` | Error written via `context.WriteError`; `Run` returns immediately. |
| `InvalidOperationException`, `InvalidDataException`, `ArgumentException` | `could not be parsed ...: {message}`. |
| More than `MaxDocumentBytes` bytes | `could not be parsed ...: {limit message}` error; `Run` returns. |
| Query result below `Min` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result above `Max` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result not equal to `Count` | Error written via `context.WriteError`; subsequent queries continue. |
| No `Count`, `Min`, `Max`; no match | Error via `context.WriteError` (implicit `Min = 1`); queries continue. |

#### Dependencies

- **OTS dependency**: `YamlDotNet.RepresentationModel.YamlStream` for parsing and traversal.
- **Configuration dependency**: `FileAssertQueryData` DTOs from the Configuration subsystem.
- **Utilities dependency**: `InputLimits` for the bounded read (see *InputLimits Design*).

#### Callers

- **Caller**: `FileAssertFile.Run` calls `YamlAssert.Run(context, container, entryPath)` when the `yaml:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertYamlAssert.Create`.
