## Modeling Subsystem Design

![Modeling Structure](ModelingView.svg)

### Overview

The Modeling subsystem contains the domain objects that represent a FileAssert test suite at
runtime. It transforms the data transfer objects produced by the Configuration subsystem into
executable domain objects and drives the assertion logic.

### Subsystem Contents

| Unit | File | Responsibility |
| :---------------------- | :-------------------------- | :----------------------------------------------------- |
| `FileAssertTest` | `FileAssertTest.cs` | Named test with file assertions and filter matching. |
| `FileAssertFile` | `FileAssertFile.cs` | Glob pattern matcher; count constraints and rules. |
| `FileAssertRule` | `FileAssertRule.cs` | Abstract content validation rule hierarchy. |
| `FileAssertTextAssert` | `FileAssertTextAssert.cs` | Applies text content rules to matched file text. |
| `FileAssertPdfAssert` | `FileAssertPdfAssert.cs` | Parses PDF; applies metadata, page, text, and document checks. |
| `FileAssertPdfDocumentChecks` | `FileAssertPdfDocumentChecks.cs` | Applies the document-level PDF checks. |
| `FileAssertPdfSignatureChecks` | `FileAssertPdfSignatureChecks.cs` | Verifies PDF signatures. |
| `FileAssertXmlAssert` | `FileAssertXmlAssert.cs` | Parses XML; applies XPath node count assertions. |
| `FileAssertHtmlAssert` | `FileAssertHtmlAssert.cs` | Parses HTML; applies XPath node count assertions. |
| `FileAssertYamlAssert` | `FileAssertYamlAssert.cs` | Parses YAML; applies dot-notation path assertions. |
| `FileAssertJsonAssert` | `FileAssertJsonAssert.cs` | Parses JSON; applies dot-notation path assertions. |
| `FileAssertZipAssert` | `FileAssertZipAssert.cs` | Opens zip; applies full assertion suite to entries. |

### Subsystem Responsibilities

- Construct domain objects from Configuration DTOs via static factory methods.
- Validate required fields (test name, test files, file pattern, rule type) during construction.
- Execute file glob matching by compiling each pattern with FileScope and matching entry names in memory.
- Enforce minimum and maximum file count constraints.
- Report a pattern that matches no file, and declares none of `min`, `max`, and `count`, as an error that
  names the pattern, the test, and (inside a zip archive) the archive.
- Report a structured-document query that matches nothing, and declares none of `count`, `min`, and `max`, as
  an error that names the file and the query.
- Reject a block that would check nothing: a `pdf` block with no check (a password is not a check), a `pdf.pages`
  block with no bound, an empty list of rules or queries, and a rule whose value is an empty string.
- Apply positive (contains/matches) and negative (does-not-contain/does-not-match) content rules to matched file text.
- Parse matched files as PDF, XML, HTML, YAML, or JSON documents when the corresponding assertion block is declared.
- Apply the optional document-level PDF checks (version, tagging, encryption, claimed conformance, PDF/A and
  PDF/UA problem checks, attachments,
  bookmarks, form fields, well-formedness, text completeness, hidden text) and contain a failure while one PDF is
  checked to that file, so the run continues.
- Report an immediate error when a file cannot be parsed as the declared format.
- Apply structured-document query assertions (XPath or dot-notation) to parsed document nodes.
- Open zip archives, wrap them in `ZipFileContainer`, and apply the full assertion suite to their entries.
- Report assertion failures via the `IContext` interface from the Cli subsystem, with breadcrumb error messages
  for zip assertions that name the archive (by its display path) and the entry.

### Object Hierarchy

```text
FileAssertTest
└── FileAssertFile (one or more)
    ├── FileAssertTextAssert? (zero or one)
    │   └── FileAssertRule (zero or more)
    │       ├── FileAssertContainsRule
    │       ├── FileAssertDoesNotContainRule
    │       ├── FileAssertMatchesRule
    │       └── FileAssertDoesNotMatchRule
    ├── FileAssertPdfAssert? (zero or one)
    │   ├── FileAssertPdfDocumentChecks (one)
    │   └── FileAssertPdfSignatureChecks? (zero or one)
    ├── FileAssertXmlAssert? (zero or one)
    ├── FileAssertHtmlAssert? (zero or one)
    ├── FileAssertYamlAssert? (zero or one)
    ├── FileAssertJsonAssert? (zero or one)
    └── FileAssertZipAssert? (zero or one)
```

### Interfaces

#### Exposed

| Member / Class | Description |
| :------------------------- | :-------------------------------------------------------------------------------------- |
| `FileAssertTest.Create` | Factory method: builds a domain test object from a `FileAssertTestData` DTO. |
| `FileAssertTest.MatchesFilter` | Returns whether the test name or tags match the provided filter list. |
| `FileAssertTest.Run` | Executes all file assertions within the test and reports results via `Context`. |
| `FileAssertFile.Create` | Factory method: builds a domain file-pattern object from a `FileAssertFileData` DTO. |
| `FileAssertRule.Create` | Factory method: selects and returns the correct concrete rule subclass. |

#### Consumed

| Dependency | Usage |
| :------------------------- | :----------------------------------------------------------------------------- |
| `IContext` (Cli subsystem) | Receives assertion failure messages and error exit code. |
| `IFileContainer` (Utilities subsystem) | Uniform file-access abstraction for assertions over directories and zips. |
| `EnvironmentTemplate` (Utilities subsystem) | Resolves the environment variable references of a PDF password. |
| `FileAssertData` DTOs | Input types for all `Create` factory methods. |
| FileScope | In-memory glob pattern compilation and matching of entry names. |
| SharpYaml, PdfKit, HtmlAgilityPack | Format-specific parsing libraries (YAML, PDF, HTML). |
| System.Xml.Linq, System.Text.Json, System.IO.Compression | Format-specific parsing libraries (XML, JSON, zip). |

### Design

Domain objects are constructed and executed in the following layers:

1. `FileAssertTest.Create` iterates the `FileAssertTestData.Files` list, calling
   `FileAssertFile.Create` for each entry. `FileAssertFile.Create` in turn creates any
   declared assert units (`FileAssertTextAssert`, `FileAssertPdfAssert`, etc.).
2. `FileAssertTextAssert.Create` iterates rule data, calling `FileAssertRule.Create` for
   each entry to produce the correct concrete rule subclass. A rule with more than one key is
   rejected there, for `text`, for `pdf.text`, and for the entries of a `zip:` block alike.
3. During execution, `FileAssertConfig.Run` calls `FileAssertTest.Run` → `FileAssertFile.Run`
   → assert unit `Run` methods, threading `IContext` through every layer so all failures are
   reported via a single path. `FileAssertTest.Run` wraps the base path in a
   `DirectoryFileContainer` before passing it down, and reports through a context that writes the failure header of
   the test before its first error. `FileAssertZipAssert.Run` derives a
   breadcrumb-prefixed display path via `ZipFileContainer.GetDisplayPath` so every nested error
   message identifies the archive and entry that produced it.

### Dependencies

| Dependency | Usage |
| :------------ | :------------------------------------------------------------- |
| OTS: PdfKit | PDF units read PDF documents; `FileAssertPdfSignatureChecks` verifies their signatures. |
| Cli | Receives `IContext` to report assertion failures. |
| Utilities | Accesses files via `IFileContainer` and `ZipFileContainer`; resolves the PDF password with |
| | `EnvironmentTemplate`. |
| Configuration | Accepts DTO types for test, file, and rule construction. |

### Callers

- `FileAssertConfig` — instantiates `FileAssertTest` items and drives the modeling subsystem
  through `FileAssertTest.Run`.

### Design Decisions

- **`IContext` over `Context`**: All asserters and `FileAssertFile` accept `IContext` rather than
  the concrete `Context` class, so they depend only on the error-reporting contract. A breadcrumb comes from
  `ZipFileContainer.GetDisplayPath` and the `archive` argument that `FileAssertZipAssert` passes to the asserters,
  not from a wrapping context.
- **Factory methods over constructors**: Each domain class provides an `internal static Create`
  method that validates the DTO and constructs the domain object, keeping constructors private.
- **Error accumulation**: Failures are reported via `context.WriteError` rather than exceptions,
  so all assertions run to completion and all failures are visible in a single pass.
- **In-memory glob via FileScope**: Compiles each pattern once and matches entry names in memory, so a
  directory and a zip archive share one engine and one set of semantics on every platform; a malformed pattern
  is reported when the configuration is loaded.
- **Compiled regex with timeout**: The `FileAssertMatchesRule` compiles its regex at construction
  time and applies a ten-second evaluation timeout to guard against catastrophic backtracking.
- **Lazy file-type parsing**: A file is only parsed as a structured document if the corresponding
  assertion block is declared, avoiding unnecessary I/O and library invocations.
- **Immediate failure on parse error**: If a file-type assertion block is declared and the file
  cannot be parsed, an error is written immediately and no further assertions for that file are
  evaluated.
- **One key per text rule**: A text rule that specifies more than one key is an error, because keeping
  the first would silently drop the others. Items that combine keys but apply all of them (a PDF
  metadata rule, a query with `count`, `min`, and `max`) are left unchanged
  (see *FileAssertRule Design*).
- **A pattern that matches nothing is an error**: An entry that declares none of `min`, `max`, and `count`
  means `min: 1`, so a wrong pattern cannot pass without checking anything; `count: 0` or `max: 0` states
  intended emptiness. The test name is passed to `FileAssertFile.Create` and the archive name to
  `FileAssertFile.Run`, so the message names the test and the archive without changing `IFileContainer`.
  Entries of a `zip:` block use the same code path and so follow the same rule.
- **A query that matches nothing is an error**: A query that declares none of `count`, `min`, and `max` means
  `min: 1`, in each of `FileAssertXmlAssert`, `FileAssertHtmlAssert`, `FileAssertJsonAssert`, and
  `FileAssertYamlAssert`, so a wrong query cannot pass without checking anything; `count: 0`, `max`, or an
  explicit `min: 0` states that no match is acceptable. The message reaches the results files like any other
  failure, because it is written through `context.WriteError` while the test runs.
- **A block that checks nothing is a configuration error**: The `Create` factories reject what is visible in the
  data objects and would otherwise open or read a file and pass: an empty list of rules or queries, a `pdf` block
  with no check, a `pages` block with no bound, and an empty rule value. What is explicit and syntactic in the
  YAML (`text:` with no value) is rejected earlier, with its position, by the Configuration subsystem.
- **Full assertion suite in zip archives**: `FileAssertZipAssert` wraps the zip entry stream in
  a `ZipFileContainer`, then runs `FileAssertFile` against it. This means every asserter (text,
  xml, html, yaml, json, pdf, and recursive zip) is available for zip entry validation without
  any per-asserter changes.
- **Failure isolation for PDF files**: A parse or runtime error while one PDF is checked, and a metadata regular
  expression that times out, are reported as an assertion failure of that file, so the remaining files are
  still checked and recorded (see *FileAssertPdfAssert Design*).
- **Three-tier failure containment for every file**: The file-type assert units catch the exceptions that their
  parsers are documented to raise; `FileAssertFile` guards the listing, the size check, and every assert unit per
  file and writes anything unexpected with `FileAssertFile.UnexpectedFailureMarker` (`failed unexpectedly`);
  `FileAssertTest` guards each file entry. A failure while one file is checked therefore fails only the test that
  checks it, and the run, the results file, and the exit code are unaffected otherwise (see the system design,
  *Failure Containment*).
- **Hostile content**: A regular expression rule that times out is a failure of that rule; XML is parsed with the
  document type declaration ignored and no resolver, so entities are never expanded and nothing external is
  fetched; a query that does not select elements fails that query with a message that says so; JSON and YAML
  depth is bounded by the parsers' own limits and exceeded limits fail the file.
- **Fixed resource limits**: Every file-type assert that reads content reads through `InputLimits`, which counts the
  bytes actually read (64 MiB of text or JSON, 16 MiB of XML, HTML, or YAML, 256 MiB of a PDF file, which is read into
  memory under the limit before PdfKit sees it, for the signature checks' second read as well), the XML assert scans the
  element nesting before it builds a tree (1,000 levels), the HTML assert sets the parser's nesting option to the same
  limit, and `FileAssertZipAssert` passes the limits to every archive it opens and to every nested entry. A file beyond
  a limit fails only that file with a message that names the limit and its value; nothing is truncated (see *InputLimits
  Design*). The limits are passed down from `FileAssertConfig.Parse` through `FileAssertTest.Create` and
  `FileAssertFile.Create` as an optional parameter that only tests and the fuzz harness use.
- **Secrets never reach a message**: The password of a `pdf:` block is a secret. It is resolved at
  run time from the environment, and no failure message, exception, or warning of the subsystem
  contains it (see *FileAssertPdfAssert Design*).
