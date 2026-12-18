### FileAssertPdfDocumentChecks Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertPdfDocumentChecks` class validates and applies the optional document-level checks of
the `pdf:` block to a PDF document that `FileAssertPdfAssert` has already opened: the PDF version,
whether the document is tagged or encrypted, the PDF/A and PDF/UA conformance it claims, the number
of attachments, bookmarks, and form fields, whether the document is well formed, whether its text is
complete, and whether it contains hidden text.

Every key is optional and a check that is not configured is not evaluated and costs nothing. The
expensive analyses run only on demand: the structure tree is read only for the `tagged` check, and the
per-page layout analysis, which yields the text statistics, is evaluated only for `text-complete`,
`hidden-text`, or when a layout already exists (it is shared with the body text rules through a
`Lazy<PdfLayoutDocument>`). Conformance is a *claim* read from the XMP metadata of the document; it is
never validated, and PDF/A and PDF/UA validation and digital signatures are out of scope.

#### YAML Schema

| Key | Value | Meaning |
| :--- | :--- | :--- |
| `version` | `{ min: "1.4", max: "2.0" }` | Effective PDF version, compared as major and minor numbers. |
| `tagged` | `true` or `false` | The document does (true) or does not (false) claim to be a tagged PDF. |
| `encrypted` | `true` or `false` | The document is (true) or is not (false) encrypted. |
| `conformance` | `{ pdfa: "3b", pdfua: 1 }` | PDF/A part with an optional level, and PDF/UA part, claimed in XMP. |
| `attachments` | `{ min: 0, max: 0 }` | Number of embedded files. |
| `bookmarks` | `{ min: 1 }` | Number of outline items at every level. |
| `form-fields` | `{ max: 0 }` | Number of terminal (value-holding) form fields. |
| `well-formed` | `true` | No repair and no error-severity issue. Only `true` is accepted. |
| `text-complete` | `true` | No truncated page and no unmapped characters. Only `true` is accepted. |
| `hidden-text` | `true` or `false` | The document does (true) or does not (false) contain hidden text. |

The key names are kebab-case like the existing keys. Configuration is validated when the unit is
created: a version bound that is not `major.minor`, a minimum greater than the maximum, a negative
count bound, a version or count without any bound, a `pdfa` text that is not a part from 1 to 4 with
an optional level that exists for the part (1: `a`, `b`; 2 and 3: `a`, `b`, `u`; 4: `e`, `f`), a `pdfua`
other than 1 or 2, a `conformance` block without a claim, and `false` for `well-formed` or
`text-complete` are all `InvalidOperationException`s, which reach the user as configuration errors.

#### Data Model

| Field | Type | Description |
| :--- | :--- | :--- |
| `_version` | `VersionConstraint?` | Parsed version bounds; null when not checked. |
| `_tagged` | `bool?` | Expected tagged claim; null when not checked. |
| `_encrypted` | `bool?` | Expected encryption; null when not checked. |
| `_conformance` | `ConformanceClaim?` | Expected PDF/A part and level and PDF/UA part; null when not checked. |
| `_attachments` | `CountConstraint?` | Attachment bounds; null when not checked. |
| `_bookmarks` | `CountConstraint?` | Bookmark bounds; null when not checked. |
| `_formFields` | `CountConstraint?` | Form field bounds; null when not checked. |
| `_wellFormed` | `bool` | Whether well-formedness is checked. |
| `_textComplete` | `bool` | Whether text completeness is checked. |
| `_hiddenText` | `bool?` | Expected presence of hidden text; null when not checked. |

The private nested classes `VersionConstraint`, `ConformanceClaim`, and `CountConstraint` hold the
parsed and validated bounds of their keys. `RequiresLayout` is true when `text-complete` or
`hidden-text` is configured.

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(FileAssertPdfData)` | Validates the data and builds the checks. |
| `RequiresLayout` | Whether a configured check needs the page layout analysis. |
| `Apply(IContext, string, PdfDocument, Lazy<...>)` | Evaluates the configured checks in a fixed order. |
| `ApplyCount(IContext, string, string, int, bool, int?, int?)` | Compares a count with its bounds (see *Counts*). |
| `DescribeWellFormedProblems(bool, IReadOnlyList<string>)` | Builds the well-formed message. |
| `FormatPageList(IEnumerable<int>)` | Names at most 20 one-based pages, then `and others`. |

#### Evaluation

`Apply` evaluates the configured checks in this order: version, tagged, encrypted, conformance,
attachments, bookmarks, form fields, text completeness, hidden text, and well-formedness. Each violated
check reports one failure through `IContext.WriteError`. Well-formedness is last because reading the
document can itself repair it, and the repair flag is complete only after everything was read.

- **version**: `PdfDocument.Version`, the effective version (the catalog version when later than the header),
  compared as a (major, minor) pair. No list of legal versions is kept, so a future version needs no change.
- **tagged**: `PdfLayoutDocument.IsTagged` when the layout exists or will be built anyway, otherwise
  `PdfStructureTree.Read(document).IsTagged`. The claim is a structure tree root and `/MarkInfo /Marked true`,
  so a tree without the marked flag reads as not tagged.
- **encrypted**: `PdfDocument.IsEncrypted`, which is true also for a document opened with its password and
  for one with only an owner password.
- **conformance**: `PdfDocument.GetXmpInfo()` with `PdfA` (part, conformance) and `PdfUaPart`. The part must
  equal the claimed part; a PDF/A level, when configured, must equal the claimed level ignoring case.
- **attachments**: `PdfDocument.EmbeddedFiles.Count`, which includes name-tree attachments, file attachment
  annotations, and associated files.
- **bookmarks**: `PdfDocument.Outline.TotalCount`. Every level counts, independent of nesting and of open
  branches.
- **form fields**: `PdfDocument.Form.TerminalFields.Count`. A group node that holds no value is not a field a
  user fills in.
- **text completeness**: `PdfLayoutPage.IsTruncated` and `PdfLayoutPage.Statistics.UnmappedGlyphCount`. Fails
  when any page is truncated or has unmapped glyphs, and names the pages in each category.
- **hidden text**: `PdfLayoutPage.Statistics.HiddenGlyphCount` and `HiddenGlyphReasonCounts`, using
  PdfKit's definition of hidden text (see below).
- **well-formed**: `PdfDocument.ValidatePages()` filtered to `PdfIssueSeverity.Error`, and
  `PdfDocument.IsRepaired`. Fails when the document was repaired or has an error-severity issue; warnings are
  not failures.

##### Conformance claim messages

The message distinguishes four situations, because each needs a different fix. The text says
*claim*, never *validated* or *compliant*:

```text
File '<path>' PDF does not claim PDF/A conformance (expected PDF/A-3B) because it has no XMP metadata
File '<path>' PDF conformance claim (expected PDF/A-3B) could not be determined because its XMP metadata is not well formed
File '<path>' PDF does not claim PDF/A conformance (expected PDF/A-3B)
File '<path>' PDF claims PDF/A-1B, not the expected PDF/A-3B
```

The same four forms exist for PDF/UA (`PDF/UA-1`).

##### Counts

The three count checks share one comparison. PdfKit reads at most a fixed number of entries and nesting
levels; when it stops, the collection reports `IsTruncated`. A partial count could satisfy or violate a
bound wrongly, so it is never compared: the check reports one failure instead.

```text
File '<path>' PDF has <n> attachment(s) which is below the minimum of <min>
File '<path>' PDF has <n> attachment(s) which exceeds the maximum of <max>
File '<path>' PDF number of attachment(s) could not be fully determined because PdfKit could not read the complete list of attachment(s)
```

The nouns are `attachment(s)`, `bookmark(s)`, and `form field(s)`.

##### Hidden text

The check relies on PdfKit's own definition of hidden text, taken per page whether or not the text is
kept in the extracted text. FileAssert pins `MinimumContrast` to 1, so the low-contrast heuristic is
off; the other heuristics (invisible render mode, same color as the background, occluded, soft masked,
clipped, outside the crop box, hidden by optional content, zero size, below the minimum size) are active
and can in principle flag legitimate text. When hidden text is found and forbidden, the message names the
pages and the reasons summed over them:

```text
File '<path>' PDF contains hidden text on page(s) 1, 3 (invisible render mode: 6)
File '<path>' PDF contains no hidden text but is required to
File '<path>' PDF hidden text could not be fully determined because some pages contain too much text to analyze fully
```

A truncated page counts only the letters that were analyzed, so when no hidden text was found but a page
was truncated, neither answer is established and the check reports that it could not be determined.

##### Text completeness and well-formedness messages

```text
File '<path>' PDF text is not complete: page(s) 2 contain too much text to analyze fully; page(s) 4 contain characters that cannot be mapped to text
File '<path>' PDF is not well formed: the file structure had to be repaired to read it; 7 error(s): <message>; ...; and 2 more
```

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| `data` is null | `ArgumentNullException`. |
| A check has an invalid value | `InvalidOperationException` from `Create`, naming the key (a configuration error). |
| A check is violated | One failure per check through `IContext.WriteError`; the other checks still run. |
| A count is truncated | One "could not be fully determined" failure; the bounds are not evaluated. |
| PdfKit throws while a check reads the document | Not handled here; `FileAssertPdfAssert` reports it. |

#### Design Decisions

- **Its own unit**: Ten checks need configuration validation and evaluators of their own. Inside
  `FileAssertPdfAssert` they would bury the open, password, metadata, and text flow, so this unit holds
  them and `FileAssertPdfAssert` delegates.
- **Claim, not validation**: The unit reads what the document states. PDF/A and PDF/UA validation is a
  separate, much larger problem and is out of scope.
- **Optional and lazy**: A key that is absent costs nothing, and the structure tree and the layout
  analysis are created only when a check needs them; the tagged check reuses the layout when it exists.
- **Truncated counts fail**: A partial count is never compared with a bound.
- **Strict at load**: Invalid values are configuration errors, so a mistake is found before any file is
  opened. Only `true` is accepted for `well-formed` and `text-complete`, because `false` would assert
  nothing useful and would be a likely mistake.
- **Warnings are not failures**: PdfKit warnings describe tolerable oddities, and failing them would
  reject good documents, so `well-formed` considers repair and error-severity issues only.
- **Fixed order**: Checks run in a fixed order, which keeps the output stable; well-formedness runs
  last because reading the document can repair it.

#### Dependencies

- **Modeling dependency**: `RegexTimeout` (the shared constant of the Modeling subsystem) for the
  evaluation timeout of the regular expression of the PDF/A claim parser.
- **OTS dependency**: PdfKit.Core (`PdfDocument`, `PdfStructureTree`, `PdfXmpInfo`, `PdfIssue`) for the
  document properties, and PdfKit.Layout (`PdfLayoutDocument`, `PdfLayoutPage`, `PdfTextStatistics`) for
  the tagged claim and the text statistics.
- **Configuration dependency**: `FileAssertPdfData`, `FileAssertPdfVersionData`,
  `FileAssertPdfConformanceData`, and `FileAssertPdfCountData` DTOs from the Configuration subsystem.
- **Cli dependency**: `IContext` to report failures.

#### Callers

- **Caller**: `FileAssertPdfAssert.Create` calls `FileAssertPdfDocumentChecks.Create`, and
  `FileAssertPdfAssert.RunDocumentAssertions` calls `Apply` after the metadata, page, and text
  assertions.
