### FileAssertHtmlAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertHtmlAssert` class attempts to parse a matched file as an HTML document using
`HtmlAgilityPack`. If loading the file fails due to I/O or permission errors, an error is
reported and no further assertions are evaluated. Otherwise it evaluates each XPath query
against the document and applies min, max, and exact count constraints to the number of
matching nodes.

#### Class Structure

##### FileAssertHtmlAssert

The main class coordinating XPath-based node count assertions for an HTML file.

###### FileAssertHtmlAssert Fields

| Field | Type | Description |
| :--- | :--- | :--- |
| `_queries` | `IReadOnlyList<HtmlQuery>` | XPath query assertions. |

Each `HtmlQuery` private nested record holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | XPath query to evaluate. |
| `Count` | `int?` | Exact number of matched nodes. |
| `Min` | `int?` | Minimum number of matched nodes. |
| `Max` | `int?` | Maximum number of matched nodes. |

###### FileAssertHtmlAssert Factory

```csharp
internal static FileAssertHtmlAssert Create(IEnumerable<FileAssertQueryData> data)
```

###### FileAssertHtmlAssert Run

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Execution proceeds in the following steps:

1. Loads the file using `HtmlDocument.Load`.
2. If `Load` throws an `IOException` or `UnauthorizedAccessException`, writes the
   error below and returns immediately.
3. For each query entry: selects nodes via
   `HtmlDocument.DocumentNode.SelectNodes(xpathQuery)`, counts the result, and applies
   `Count`, `Min`, and `Max` constraints against the match count.

###### FileAssertHtmlAssert Parse Error Message

```text
File '<fileName>' could not be parsed as an HTML document
```

###### FileAssertHtmlAssert Implicit Minimum

A query that declares none of `Count`, `Min`, and `Max` is treated as `Min = 1`: when it matches nothing the
constraint step writes the `matched nothing` message below and applies no other constraint. Any declared
constraint replaces that default, so `Count = 0`, `Max`, and an explicit `Min = 0` accept a query that matches
nothing. The check lives in the private `ApplyConstraints` method that applies all constraints, so every query
follows it, including the zero count of an empty document or an empty array.

###### FileAssertHtmlAssert Query Error Messages

```text
File '<fileName>' query '<query>' returned <n> result(s) which is below the minimum of <Min>
File '<fileName>' query '<query>' returned <n> result(s) which exceeds the maximum of <Max>
File '<fileName>' query '<query>' returned <n> result(s) but expected exactly <Count>
File '<fileName>' query '<query>' matched nothing (a query that declares none of count, min, or max must match at least once)
```

#### YAML Configuration

```yaml
files:
  - pattern: "docs/**/*.html"
    html:
      - query: "//title"
        count: 1
      - query: "//h1"
        min: 1
      - query: "//a[@href]"
        min: 1
```

#### Design Decisions

- **HtmlAgilityPack chosen**: HtmlAgilityPack is the de-facto standard for lenient HTML
  parsing in .NET. It handles malformed HTML gracefully, making it appropriate for
  asserting generated documentation and static site outputs that may not be strict XHTML.
- **Immediate failure on I/O errors**: HtmlAgilityPack is lenient and parses malformed
  HTML without throwing exceptions. The primary error condition handled is a missing or
  inaccessible file; `IOException` and `UnauthorizedAccessException` from `Load` are
  caught and reported immediately so users receive a clear, actionable error message
  rather than silent XPath results against an empty document.
- **A query that matches nothing is an error**: A query without `Count`, `Min`, or `Max` means `Min = 1`, as an
  entry without `min`, `max`, or `count` does for a file pattern, so a wrong path or a missing element
  cannot pass without checking anything. A declared constraint replaces the default, so intended emptiness is
  written `Count = 0` or `Max = 0`. The default is applied in this unit, in each of the four structured-document
  units, because the units share no code by design (see *Independent query model*).
- **Independent query model**: `HtmlQuery` is a private nested record in this unit so that HTML
  assertion behavior can evolve independently of the other structured-document assert units.

#### Purpose

`FileAssertHtmlAssert` is responsible for validating one HTML file against a list of XPath
queries. It parses the file with HtmlAgilityPack and enforces min, max, and exact node-count
constraints per query.

#### Data Model

| Field / Property | Type | Description |
| :--------------- | :------------------------- | :-------------------------------------- |
| `_queries` | `IReadOnlyList<HtmlQuery>` | Ordered list of XPath query assertions. |

Each `HtmlQuery` (private nested record) holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | XPath query to evaluate. |
| `Count` | `int?` | Expected exact node count; `null` = N/A. |
| `Min` | `int?` | Minimum node count; `null` = no bound. |
| `Max` | `int?` | Maximum node count; `null` = no bound. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(IEnumerable<FileAssertQueryData> data)` | Converts query DTOs to `HtmlQuery` instances. |
| `Run(IContext, IFileContainer, string)` | Parses the HTML file and evaluates each XPath query. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| `IOException` while loading the file | Error written via `context.WriteError`; `Run` returns immediately. |
| `UnauthorizedAccessException` loading the file | Error written via `context.WriteError`; `Run` returns immediately. |
| Parser or stream throws any other exception | Error with the reason written via `context.WriteError`; `Run` returns. |
| Invalid XPath query (`XPathException`) | `... selects nodes` error via `context.WriteError`; queries continue. |
| Query result below `Min` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result above `Max` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result not equal to `Count` | Error written via `context.WriteError`; subsequent queries continue. |
| No `Count`, `Min`, `Max`; no match | Error via `context.WriteError` (implicit `Min = 1`); queries continue. |
| Empty query list passed to `Create` | `InvalidOperationException` thrown before any file access. |

#### Dependencies

- **OTS dependency**: `HtmlAgilityPack.HtmlDocument` for lenient HTML parsing and
  `HtmlDocument.DocumentNode.SelectNodes` for XPath evaluation.
- **Configuration dependency**: `FileAssertQueryData` DTOs from the Configuration subsystem.

#### Callers

- **Caller**: `FileAssertFile.Run` calls `HtmlAssert.Run(context, container, entryPath)` when the `html:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertHtmlAssert.Create`.
