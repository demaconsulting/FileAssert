### FileAssertYamlAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertYamlAssert` class attempts to load a matched file as a YAML document through `YamlLoader` (SharpYaml). If
loading fails, an error is reported and no further assertions are evaluated.
Otherwise it evaluates each dot-notation path against the first YAML document tree and applies min,
max, and exact count constraints to the number of matching nodes. The file is read as YAML 1.2 data: a tag does not
change a count, and `yes`, `no`, `on`, and `off` are ordinary text.

#### Class Structure

##### FileAssertYamlAssert

The main class coordinating dot-notation path assertions for a YAML file.

###### FileAssertYamlAssert Fields

| Field | Type | Description |
| :--------- | :--------------------------------- | :---------------------------------- |
| `_queries` | `IReadOnlyList<YamlQuery>` | Dot-notation path query assertions; never empty. |
| `_limits` | `InputLimits` | The fixed limits that bound every read; never null. |

`_limits` is `InputLimits.Default` unless a test or the fuzz harness passes smaller limits to `Create`.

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
harness pass small ones). `Create` validates the data before any file is read and throws on the first problem:

- `data` is null: `ArgumentNullException`.
- A query string is null, empty, or whitespace: `InvalidOperationException` with the message
  `YAML query assertion must specify a 'query'`.
- A query path starts or ends with a dot, or holds two consecutive dots: `InvalidOperationException` with the message
  `YAML query assertion has malformed path '<query>'`.
- A query has `Min` greater than `Max`: `InvalidOperationException` with the message
  `YAML query '<query>' has min greater than max`.
- The list holds no query: `InvalidOperationException` with the message
  `YAML assertion must specify at least one query`.

A query that declares none of `Count`, `Min`, and `Max` is accepted; it means "at least one match" when it runs (see
*Implicit Minimum*).

###### FileAssertYamlAssert Run

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Execution proceeds in the following steps:

1. Opens the entry and decodes it with `InputLimits.OpenReader` (`MaxDocumentBytes`, 16 MiB by default; a byte order
   mark is honored and an invalid byte becomes U+FFFD, so an invalid byte never fails the file), reads the whole text
   with `ReadToEnd()`, and loads it with `YamlLoader.Load(text, singleDocument: false)`. A file with more bytes fails
   the read with an `InputLimitException`. `YamlLoader` applies the fixed nesting limit (64 levels) and alias expansion
   limit (100,000 nodes), checks the aliases and the syntax of every document, and refuses a key that a mapping repeats
   in any document; each is a `YamlException` that fails the file as one that cannot be parsed. FileAssert adds no depth
   scan of its own, and no `Stream` overload of the library is used.
2. If an `InputLimitException` is thrown, writes `could not be parsed as a YAML document: {limit message}` and
   returns. If a `YamlException` is thrown, writes `could not be parsed as a YAML document: {reason} (line L, column C)`
   (`YamlLoader.Describe`) and returns. If an `IOException` or `UnauthorizedAccessException` is thrown, writes
   `could not be read as a YAML document`, without the text of the exception (which can disclose a path), and if an
   `InvalidDataException` (corrupt archive data) is thrown, writes `could not be parsed as a YAML document` with the
   message of the exception; each returns immediately. Any other exception is a defect and reaches the failure
   containment of `FileAssertFile` (`failed unexpectedly`).
3. If the loader returns no root (an empty or comment-only file), evaluates all queries
   with a count of 0 and applies constraints, then returns.
4. For each query entry: follows the dot-notation path segments from the root of the first document, counts the matched
   nodes, and applies `Count`, `Min`, and `Max` constraints against the match count. A segment is matched against the
   text of the keys of the mapping reached so far by enumerating its pairs (never a keyed lookup, which throws for a
   mapping that repeats a key), so `1` and `'1'` both match the segment `1`. The path follows mappings only: when a
   segment is reached through a sequence or a scalar, the match ends with a count of zero, because there is no
   indexing and no fan-out over the items of a sequence. At the end of the path a sequence counts its items and any
   other node counts one; a path that does not exist counts zero. A key that contains a dot cannot be addressed,
   because the query is split at every dot. A tag on a node is data and does not change the count, and a merge key
   (`<<`) is an ordinary key that is not expanded.

###### FileAssertYamlAssert Parse Error Message

```text
File '<fileName>' could not be read as a YAML document
File '<fileName>' could not be parsed as a YAML document: <reason> (line <L>, column <C>)
File '<fileName>' could not be parsed as a YAML document: <limit or archive message>
```

The first form is for a file that cannot be read (an I/O or access failure); the second is for any YAML failure (a
syntax error, nesting beyond 64 levels, an alias bomb, a repeated key in any document such as `Duplicate key a`, a
control character, a malformed later document), and only this form carries a position; the third is for the size limit
or corrupt archive data.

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
  - pattern: "config/app.yaml"
    yaml:
      - query: "app.name"
        count: 1
      - query: "app.features"
        min: 2
```

For a file `config/app.yaml` of

```yaml
app:
  name: demo
  features:
    - search
    - export
```

`app.name` counts one node (a scalar) and `app.features` counts two (the items of the sequence). A path through a
sequence, such as `app.features.name`, counts zero, because the path follows mapping keys only and has no indexing.

#### Design Decisions

- **SharpYaml through one loader**: The file is loaded only through `YamlLoader`, the unit that bounds every YAML
  load (see *YamlLoader Design*), so a hostile file fails its own test and cannot end the run.
- **Files under test are data**: The assertion counts nodes of files that the tool does not control. A tag, a YAML 1.1
  boolean spelling, or a merge key therefore does not change which nodes a path selects, so a count means the same for
  every file regardless of how its author wrote these. A file that cannot be read unambiguously (a repeated key in any
  document, a malformed later document) fails its own test. Only the first document is queried.
- **Alias positions**: A node that comes from an alias keeps the position of its anchor; counts do not use positions.
- **Immediate failure on parse error**: Attempting to traverse a YAML document tree against
  a file that is not valid YAML would produce meaningless or misleading results. Reporting
  the parse failure immediately gives users a clear, actionable error message.
- **A read failure is not a parse failure**: An I/O or access failure says `could not be read as a YAML document` and
  gives neither a reason nor a position, as the other structured-document units do, because the text of such an
  exception can disclose an absolute path and there is no YAML text to point into.
- **Dot-notation path traversal**: Segment-by-segment descent through YAML mapping nodes only. A sequence counts its
  items at the terminal segment, allowing users to assert the presence and cardinality of sequence keys; a sequence or a
  scalar reached before the end of the path ends the match with a count of zero (no indexing, no fan-out over items).
  The path is split at every dot, so a key that contains a dot cannot be addressed; this is an inherent limit of dot
  notation.
- **A query that matches nothing is an error**: A query without `Count`, `Min`, or `Max` means `Min = 1`, as an
  entry without `min`, `max`, or `count` does for a file pattern, so a wrong path or a missing element
  cannot pass without checking anything. A declared constraint replaces the default, so intended emptiness is
  written `Count = 0` or `Max = 0`. The default is applied in this unit, in each of the four structured-document
  units, because the units share no code by design (see *Independent query model*).
- **Independent query model**: `YamlQuery` is a private nested record within this unit so that YAML
  assertion behavior can evolve independently of the other structured-document assert units.

#### Purpose

`FileAssertYamlAssert` is responsible for validating one YAML file against a list of
dot-notation path queries. It loads the file through `YamlLoader` (SharpYaml) and enforces
min, max, and exact node-count constraints per path.

#### Data Model

The data model is the fields and the `YamlQuery` record described under *Class Structure*; there is no other state.

| Field / Property | Type | Description |
| :--------------- | :--------------------------------- | :-------------------------------------------- |
| `_queries` | `IReadOnlyList<YamlQuery>` | Ordered list of dot-notation path assertions. |
| `_limits` | `InputLimits` | The fixed limits that bound every read. |
| `YamlQuery.Query` | `string` | Dot-notation path to traverse. |
| `YamlQuery.Count` | `int?` | Expected exact node count; `null` = N/A. |
| `YamlQuery.Min` | `int?` | Minimum node count; `null` = no bound. |
| `YamlQuery.Max` | `int?` | Maximum node count; `null` = no bound. |

Invariants, all established by `Create`: `_queries` is never empty; `_limits` is never null; a `Query` is not empty,
does not start or end with a dot, and has no consecutive dots; and `Min` is not greater than `Max` when both are set.
The instance is immutable after `Create`, and `Run` keeps no shared state.

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, limits)` | Validates the query DTOs (see *Factory*) and builds the `YamlQuery` list. |
| `Run(IContext, IFileContainer, string)` | Parses the YAML file and evaluates each dot-notation path query. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| Null `data` passed to `Create` | `ArgumentNullException`. |
| Invalid query, `Min` above `Max`, or no query in `Create` | `InvalidOperationException` (messages: *Factory*). |
| `YamlException` | `could not be parsed ...: {reason} (line L, column C)`; `Run` returns immediately. |
| Nesting or alias limit, repeated key, malformed later document | A `YamlException` from `YamlLoader`, as above. |
| `IOException` | `could not be read as a YAML document`; `Run` returns immediately. |
| `UnauthorizedAccessException` | `could not be read as a YAML document`; `Run` returns immediately. |
| `InvalidDataException` | `could not be parsed ...: {message}`. |
| More than `MaxDocumentBytes` bytes | `could not be parsed ...: {limit message}` error; `Run` returns. |
| Query result below `Min` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result above `Max` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result not equal to `Count` | Error written via `context.WriteError`; subsequent queries continue. |
| No `Count`, `Min`, `Max`; no match | Error via `context.WriteError` (implicit `Min = 1`); queries continue. |

#### Dependencies

- **OTS dependency**: SharpYaml (`YamlElement`, `YamlValue`, `YamlMapping`, `YamlSequence`, `YamlException`) for the
  node tree and traversal.
- **Utilities dependency**: `YamlLoader` for the bounded load, and `InputLimits` for the bounded read (see *YamlLoader
  Design* and *InputLimits Design*).
- **Configuration dependency**: `FileAssertQueryData` DTOs from the Configuration subsystem.

#### Callers

- **Caller**: `FileAssertFile.Run` calls `YamlAssert.Run(context, container, entryPath)` when the `yaml:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertYamlAssert.Create`.
