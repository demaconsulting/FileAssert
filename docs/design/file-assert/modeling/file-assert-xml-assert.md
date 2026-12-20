### FileAssertXmlAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertXmlAssert` class attempts to parse a matched file as an XML document using
`System.Xml.Linq`. The entry is opened through `IFileContainer.OpenEntry` and the resulting
stream is passed to `XDocument.Load(stream)`. If parsing fails, an error is reported and no
further assertions are evaluated. Otherwise it evaluates each XPath query against the document
and applies min, max, and exact count constraints to the number of matching nodes.

#### Class Structure

##### FileAssertXmlAssert

The main class coordinating XPath-based node count assertions for an XML file.

###### FileAssertXmlAssert Fields

| Field | Type | Description |
| :--- | :--- | :--- |
| `_queries` | `IReadOnlyList<XmlQuery>` | XPath query assertions. |

Each `XmlQuery` entry holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | XPath expression to evaluate. |
| `Count` | `int?` | Exact number of matched nodes. |
| `Min` | `int?` | Minimum number of matched nodes. |
| `Max` | `int?` | Maximum number of matched nodes. |

###### FileAssertXmlAssert Factory

```csharp
internal static FileAssertXmlAssert Create(IEnumerable<FileAssertQueryData> data, InputLimits? limits = null)
```

`limits` are the fixed limits that bound the content read and the element nesting (null means
`InputLimits.Default`; tests and the fuzz harness pass small ones).

###### FileAssertXmlAssert Run

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Execution proceeds in the following steps:

1. Opens the matched entry via `container.OpenEntry(entryPath)`, reads it into memory through
   `InputLimits.ReadAllBytes` with `MaxDocumentBytes` (16 MiB by default), scans the element nesting (see
   *FileAssertXmlAssert Nesting Limit*), and loads the bytes through `XmlReader.Create` with safe settings (see
   *FileAssertXmlAssert Safe Parsing*) and `XDocument.Load(XmlReader)`.
2. If an `InputLimitException` is thrown (too large, or nested too deeply), writes the parse error below followed by
   `: {limit message}` and returns. If an `XmlException`, `IOException`, or `UnauthorizedAccessException` is thrown,
   writes the parse error below and
   returns immediately. An `InvalidDataException` (corrupt archive data) or the `ArgumentOutOfRangeException` that the
   XML reader raises for some malformed byte sequences writes the same message followed by `: {reason}` and returns.
3. For each query entry: evaluates the XPath expression against the document using
   `System.Xml.XPath` extension methods. If the XPath expression is malformed and throws
   an `XPathException`, writes the error below and continues to the next query. If the expression does not select
   elements (it evaluates to a number, a string, a Boolean, an attribute, a text node, or the document, which the
   evaluator reports as an `InvalidOperationException`), writes the `must select elements` error below and
   continues to the next query. Otherwise, counts the matching nodes and applies `Count`, `Min`, and `Max`
   constraints against the match count.

###### FileAssertXmlAssert Parse Error Message

```text
File '<fileName>' could not be parsed as an XML document
File '<fileName>' could not be parsed as an XML document: <reason>
```

###### FileAssertXmlAssert Safe Parsing

The document is read with `DtdProcessing.Ignore` and a null `XmlResolver`. A document that carries a document type
declaration (XHTML, a property list, many SVG files) still loads, but the declaration is skipped: an entity defined
there is never expanded, so an entity-expansion document is inert, and a reference to such an entity fails the file as
not parseable (`Reference to undeclared entity`). No external DTD or entity is fetched, because no resolver exists.
`DtdProcessing.Prohibit` was rejected because it would refuse every legitimate document that merely declares a type.

###### FileAssertXmlAssert Nesting Limit

Building and querying an XLinq tree grows quadratically with the element nesting: a document of 100,000 nested
elements takes about half a minute without a guard. After the bytes are read (so the document is in memory once, within
`MaxDocumentBytes`), a first pass reads the document node by node with the same reader settings and stops, with an
`InputLimitException` (`The XML document is nested deeper than the fixed limit of 1,000 levels`), at the first element
nested deeper than `MaxNestingDepth` (1,000 levels, the root being level one). The pass stops at the limit, so its
cost is bounded by the limit and not by the document; the tree is built by a second pass only for a document within
the limit. A document that is not well-formed fails in the first pass with the same `XmlException` as before.

###### FileAssertXmlAssert Implicit Minimum

A query that declares none of `Count`, `Min`, and `Max` is treated as `Min = 1`: when it matches nothing the
constraint step writes the `matched nothing` message below and applies no other constraint. Any declared
constraint replaces that default, so `Count = 0`, `Max`, and an explicit `Min = 0` accept a query that matches
nothing. The check lives in the private `ApplyConstraints` method that applies all constraints, so every query
follows it, including the zero count of an empty document or an empty array.

###### FileAssertXmlAssert Query Error Messages

```text
File '<fileName>' query '<query>' is not a valid XPath expression
File '<fileName>' query '<query>' must select elements; it evaluated to something else (a number, string, Boolean, attribute, text, or the document)
File '<fileName>' query '<query>' returned <n> result(s) which is below the minimum of <Min>
File '<fileName>' query '<query>' returned <n> result(s) which exceeds the maximum of <Max>
File '<fileName>' query '<query>' returned <n> result(s) but expected exactly <Count>
File '<fileName>' query '<query>' matched nothing (a query that declares none of count, min, or max must match at least once)
```

#### YAML Configuration

```yaml
files:
  - pattern: "**/*.xml"
    xml:
      - query: "//dependency"
        min: 1
      - query: "//plugin[artifactId='maven-compiler-plugin']"
        count: 1
```

#### Design Decisions

- **No additional dependencies**: `System.Xml.Linq` and `System.Xml.XPath` are part of the
  .NET BCL, so XML assertions require no additional NuGet packages.
- **Immediate failure on parse error**: Attempting to evaluate XPath queries against a file
  that is not valid XML would produce meaningless or misleading results. Reporting the parse
  failure immediately gives users a clear, actionable error message.
- **A query that matches nothing is an error**: A query without `Count`, `Min`, or `Max` means `Min = 1`, as an
  entry without `min`, `max`, or `count` does for a file pattern, so a wrong path or a missing element
  cannot pass without checking anything. A declared constraint replaces the default, so intended emptiness is
  written `Count = 0` or `Max = 0`. The default is applied in this unit, in each of the four structured-document
  units, because the units share no code by design (see *Independent query model*).
- **Independent query model**: `XmlQuery` is private to this unit so that XML
  assertion behavior can evolve independently of the other structured-document assert units.

#### Purpose

`FileAssertXmlAssert` is responsible for validating one XML file against a list of XPath
queries. It parses the file with `System.Xml.Linq.XDocument` and enforces min, max, and
exact node-count constraints per query.

#### Data Model

| Field | Type | Description |
| :----------- | :-------------------------- | :---------------------------------------- |
| `_queries` | `IReadOnlyList<XmlQuery>` | Ordered list of XPath query assertions. |

Each `XmlQuery` (private nested record) holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Query` | `string` | XPath expression to evaluate. |
| `Count` | `int?` | Expected exact node count; `null` = N/A. |
| `Min` | `int?` | Minimum node count; `null` = no bound. |
| `Max` | `int?` | Maximum node count; `null` = no bound. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, limits)` | Converts query DTOs to `XmlQuery` instances. |
| `Run(IContext, IFileContainer, string)` | Loads the XML file (within the limits) and evaluates each query. |

#### Error Handling

| Scenario | Handling |
| :---------------------------------------- | :----------------------------------------------------------------------- |
| Blank/whitespace query passed to `Create` | `InvalidOperationException` thrown before any file access. |
| `XDocument.Load` throws on parse failure | Error written via `context.WriteError`; `Run` returns immediately. |
| `InvalidDataException` or `ArgumentOutOfRangeException` from the reader | Parse error with the reason. |
| Over `MaxDocumentBytes` or `MaxNestingDepth` | Parse error with the limit message; `Run` returns. |
| Document type declaration | Ignored (`DtdProcessing.Ignore`); no entity expanded, nothing fetched. |
| Malformed XPath (`XPathException`) | Error written via `context.WriteError`; the next query is evaluated. |
| Query does not select elements | `must select elements` error; the next query is evaluated. |
| Query result below `Min` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result above `Max` | Error written via `context.WriteError`; subsequent queries continue. |
| Query result not equal to `Count` | Error written via `context.WriteError`; subsequent queries continue. |
| No `Count`, `Min`, `Max`; no match | Error via `context.WriteError` (implicit `Min = 1`); queries continue. |
| Empty query list passed to `Create` | `InvalidOperationException` thrown before any file access. |

#### Dependencies

- **OTS dependency**: `System.Xml.Linq.XDocument` and `System.Xml.XPath` extension methods (BCL).
- **Configuration dependency**: `FileAssertQueryData` DTOs from the Configuration subsystem.
- **Utilities dependency**: `InputLimits` for the bounded read and the nesting exception (see *InputLimits Design*).
- **Utilities dependency**: `MessageText.Sanitize` for every parser or archive reason echoed in an error, so a
  line feed in the reason cannot forge a further message line (see *MessageText Design*).

#### Callers

- **Caller**: `FileAssertFile.Run` calls `XmlAssert.Run(context, container, entryPath)` when the `xml:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertXmlAssert.Create`.
