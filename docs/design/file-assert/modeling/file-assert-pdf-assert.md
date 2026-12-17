### FileAssertPdfAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertPdfAssert` class attempts to parse a matched file as a PDF document using
PdfKit. If parsing fails, an error is reported and no further assertions are evaluated.
Otherwise it applies metadata field assertions, page count constraints, and body text rules.
The body text is extracted in reading order: a multi-column page reads column by column, and
headers, footers, and page numbers are included.

#### Class Structure

##### PdfMetadataRule

An inner modeling class that applies a single PDF metadata field assertion.

###### PdfMetadataRule Properties

| Property | Type | Description |
| :--------- | :-------- | :------------------------------------------------- |
| `Field` | `string` | Metadata field name (e.g. Title, Author, Subject). |
| `Contains` | `string?` | Metadata value must contain this substring. |
| `Matches` | `string?` | Metadata value must match this regular expression. |

###### PdfMetadataRule Factory

```csharp
internal static PdfMetadataRule FromData(FileAssertPdfMetadataRuleData data)
```

###### PdfMetadataRule Apply

```csharp
internal void Apply(IContext context, string fileName, string? value)
```

Checks `Contains` substring presence (ordinal) and `Matches` regex against `fieldValue`.

###### PdfMetadataRule Error Messages

```text
File '<fileName>' PDF metadata '<Field>' does not contain '<Contains>'
File '<fileName>' PDF metadata '<Field>' does not match '<Matches>'
```

##### PdfPages

An inner modeling class that enforces page count constraints.

###### PdfPages Properties

| Property | Type | Description |
| :--- | :--- | :--- |
| `Min` | `int?` | Minimum number of pages. |
| `Max` | `int?` | Maximum number of pages. |

###### PdfPages Factory

```csharp
internal static PdfPages FromData(FileAssertPdfPagesData data)
```

###### PdfPages Apply

```csharp
internal void Apply(IContext context, string fileName, int n)
```

Reports an error if `n < Min` or `n > Max`.

###### PdfPages Error Messages

```text
File '<fileName>' PDF has <n> page(s) which is below the minimum of <Min>
File '<fileName>' PDF has <n> page(s) which exceeds the maximum of <Max>
```

##### FileAssertPdfAssert

The main class coordinating metadata, page count, and body text assertions for a PDF file.

###### FileAssertPdfAssert Properties

| Field | Type | Description |
| :---------- | :-------------------------------- | :--------------------------------------------- |
| `_metadata` | `IReadOnlyList<PdfMetadataRule>` | Metadata field assertions. |
| `_pages` | `PdfPages?` | Page count constraints (null if not declared). |
| `_text` | `IReadOnlyList<FileAssertRule>` | Body text rules. |

###### FileAssertPdfAssert Factory

```csharp
internal static FileAssertPdfAssert Create(FileAssertPdfData data)
```

Creates metadata rules, page constraints, and text rules from the DTO.

###### FileAssertPdfAssert Run

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Execution proceeds in the following steps:

1. Opens the entry stream and reads it with `PdfDocument.Open(Stream)`. PdfKit copies the stream
   into memory itself and does not need it to be seekable, so entries of any container (including
   archive entries) are read directly.
2. If an exception is thrown during open/read, the appropriate error is written and `Run`
   returns immediately. Four layered catch clauses are used:
   - `catch (IOException ex)` — writes `"File '<displayPath>' could not be read: {ex.Message}"`.
   - `catch (UnauthorizedAccessException ex)` — writes the same `"could not be read"` message.
   - `catch (PdfPasswordException)` — the document is encrypted and needs a password the tool
     does not accept. Writes
     `"File '<displayPath>' could not be parsed as a PDF document because it is encrypted and requires a password"`.
   - `catch (Exception)` — fallback for `PdfFormatException`, `PdfUnsupportedFeatureException`,
     and any unforeseen parse failure. Writes
     `"File '<displayPath>' could not be parsed as a PDF document"`.
3. Applies each metadata rule for each declared field.
4. If `Pages` is defined, applies page count assertions using `PdfDocument.PageCount`, which
   does not read any page content.
5. If `Text` rules are defined, analyzes all pages in one `PdfLayoutAnalyzer.Analyze` call (see
   Text Extraction below), reports an error and skips the text rules when a page was truncated,
   and otherwise applies each rule to the resulting string.

###### FileAssertPdfAssert Parse Error Message

```text
File '<fileName>' could not be parsed as a PDF document
File '<fileName>' could not be parsed as a PDF document because it is encrypted and requires a password
```

###### FileAssertPdfAssert Text Extraction

The text rules see the body text in reading order, not the order in which the producer drew the
text. PdfKit's layout analysis groups the glyphs of each page into blocks and orders the blocks
as a reader would read them: from the tagged structure of the document when it is usable, and
from the page geometry otherwise.

The layout options are a static field stated in full, so a PdfKit update cannot change the
content contract silently:

| Option | Value | Reason |
| :--- | :--- | :--- |
| Pages | all (one call) | Lets header and footer detection compare pages. |
| Mode | automatic | Tagged structure when usable, geometry otherwise. |
| `IncludeImages` | `false` | FileAssert asserts text only; images are not text. |
| `Text.HiddenText` | include | Keeps the invisible OCR text layer of a scan searchable. |
| `Text.AnnotationAppearances` | none | Annotation text is not body text. |
| Artifacts | honored (default) | Artifact and repeating text becomes decorations (see below). |

The text of one page is assembled from these pieces, each non-empty piece on its own line:

1. The header decorations.
2. The body blocks, in reading order.
3. All other decorations (footers, page numbers, margin text, artifacts).

Decorations are included because they are text a reader sees. The text of a block is its
paragraph text: the wrapped lines of a block are joined with a single space (`LineBreaks =
false`, no de-hyphenation, no ligature expansion, no Unicode normalization), so a phrase that
wraps across lines still matches as one phrase. A `contains` rule for an exact line break inside
a paragraph does not match; this is the intended reading-order contract. The page texts are then
joined with `"\n"`, which keeps the page boundary contract.

When PdfKit flags any page as truncated (a page with more letters than the analysis limit), the
text it holds is only a part of what the page shows. A `contains` rule would fail wrongly and a
`does-not-contain` rule would pass wrongly, so `Run` writes one error and skips the text rules for
the file (the metadata and page-count rules still run). The pages are named, at most 20, then
`, and others`:

```text
File '<fileName>' PDF text could not be fully extracted: page(s) <n[, n...]> exceed the text analysis limit
```

###### FileAssertPdfAssert GetMetadataField

```csharp
private static string? GetMetadataField(PdfDocument document, string field)
```

Maps a field name string to the corresponding `PdfDocumentInfo` property of `PdfDocument.Info`.
Returns `null` for unrecognized field names or when the property value is not set.

Recognized field names:

| Field Name | Document Information Property |
| :--- | :--- |
| `Title` | `document.Info.Title` |
| `Author` | `document.Info.Author` |
| `Subject` | `document.Info.Subject` |
| `Keywords` | `document.Info.Keywords` |
| `Creator` | `document.Info.Creator` |
| `Producer` | `document.Info.Producer` |

Any other field name returns `null`.

#### YAML Configuration

```yaml
files:
  - pattern: "**/*.pdf"
    pdf:
      metadata:
        - field: Title
          contains: "Annual Report"
        - field: Author
          matches: "DEMA Consulting.*"
      pages:
        min: 5
        max: 100
      text:
        - contains: "Executive Summary"
        - does-not-contain: "DRAFT"
```

#### Design Decisions

- **Immediate failure on parse error**: Attempting to apply metadata, page, or text
  assertions against a file that is not a valid PDF would produce meaningless partial
  results. Reporting the parse failure immediately and stopping gives users a clear,
  actionable error message.
- **PdfKit chosen**: PdfKit is a first-party (same organization), managed .NET library that
  reads metadata and page counts and analyzes page layout, without native dependencies, making
  it suitable for cross-platform CI/CD environments. Its layout analysis provides reading order,
  which the previous content-order extraction could not.
- **Reading order instead of content order**: A PDF stores positioned glyphs in the order the
  producer drew them, which for a multi-column page interleaves the columns. Rules are written
  in the order a person reads the page, so the text is extracted in reading order.
- **Decorations are included**: Headers, footers, and page numbers are reported by the layout
  analysis apart from the body blocks. They are text a reader sees, so they are appended per page
  rather than silently dropped.
- **Truncation fails loudly**: A page above the analysis limit would give false results for
  `contains` and `does-not-contain` rules, so the text rules are skipped with an error instead of
  being applied to a partial text. The limit is not changed; it protects the host from
  pathological pages.
- **Paragraph text (`LineBreaks = false`)**: A wrapped paragraph reads as continuous text, as a
  reader sees it.
- **Encrypted documents**: The tool has no password option, so an encrypted document is reported
  with a message that names the encryption instead of a generic parse failure.
- **Shared text rule hierarchy**: Body text assertions delegate to the same `FileAssertRule`
  hierarchy used by `FileAssertTextAssert`, ensuring consistent rule behavior across all
  assertion types.

#### Purpose

`FileAssertPdfAssert` is responsible for validating one PDF file. It coordinates three
assertion categories — metadata field rules, page count constraints, and body text rules —
using PdfKit as the PDF library.

#### Data Model

| Field | Type | Description |
| :---------- | :------------------------------- | :---------------------------------------------- |
| `_metadata` | `IReadOnlyList<PdfMetadataRule>` | Ordered list of metadata field assertions. |
| `_pages` | `PdfPages?` | Page count constraints; `null` if not declared. |
| `_text` | `IReadOnlyList<FileAssertRule>` | Body text rules applied to extracted page text. |

Inner class `PdfMetadataRule` holds:

| Property | Type | Description |
| :--------- | :-------- | :------------------------------------------------ |
| `Field` | `string` | Metadata field name (Title, Author, Subject, etc.) |
| `Contains` | `string?` | Substring the field value must contain. |
| `Matches` | `string?` | Regex the field value must match. |

Inner class `PdfPages` holds:

| Property | Type | Description |
| :--- | :--- | :--- |
| `Min` | `int?` | Minimum number of pages. |
| `Max` | `int?` | Maximum number of pages. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(FileAssertPdfData data)` | Builds metadata/page/text rules from DTO. |
| `Run(IContext, IFileContainer, string)` | Opens PDF; applies metadata/page/text rules. |
| `BuildPageText(PdfLayoutDocument)` *(private)* | Assembles the reading-order text of all pages. |
| `GetMetadataField(PdfDocument doc, string field)` *(private)* | Maps field to `Info` property. |
| `PdfMetadataRule.FromData(FileAssertPdfMetadataRuleData)` *(inner)* | Creates a `PdfMetadataRule` from DTO. |
| `PdfMetadataRule.Apply(IContext, string, string?)` *(inner)* | Applies `Contains`/`Matches` to field value. |
| `PdfPages.FromData(FileAssertPdfPagesData)` *(inner)* | Creates `PdfPages` from DTO. |
| `PdfPages.Apply(IContext, string, int)` *(inner)* | Checks `Min`/`Max` against actual page count. |

#### Error Handling

| Scenario | Handling |
| :------------------------------------------ | :------------------------------------------------------------------- |
| PdfKit throws on `PdfDocument.Open` | Error written via `context.WriteError`; `Run` returns immediately. |
| Document is encrypted (`PdfPasswordException`) | Error names the encryption; `Run` returns immediately. |
| A page exceeds the text analysis limit | One error naming the pages; text rules skipped, other rules run. |
| Metadata field value fails `Contains` check | Error written via `context.WriteError`; other rules continue. |
| Metadata field value fails `Matches` check | Error written via `context.WriteError`; other rules continue. |
| Page count below `Min` or above `Max` | Error written via `context.WriteError`; text rules continue. |
| Body text rule failure | Delegated to `FileAssertRule.Apply`; errors reported individually. |
| Unrecognized metadata field name | Result is `null`; `Contains`/`Matches` run against null. |

#### Dependencies

- **Delegates to**: `FileAssertRule.Apply` for body text validation.
- **OTS dependency**: PdfKit.Core (`PdfDocument`) for opening PDFs and reading the page count and
  metadata, and PdfKit.Layout (`PdfLayoutAnalyzer`) for reading-order text extraction.
- **Configuration dependency**: `FileAssertPdfData`, `FileAssertPdfMetadataRuleData`,
  `FileAssertPdfPagesData`, and `FileAssertRuleData` DTOs from the Configuration subsystem.

#### Callers

- **Caller**: `FileAssertFile.Run` calls `PdfAssert.Run(context, container, entryPath)` when the `pdf:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertPdfAssert.Create`.
