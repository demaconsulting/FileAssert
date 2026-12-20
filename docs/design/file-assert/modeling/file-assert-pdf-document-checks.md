### FileAssertPdfDocumentChecks Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertPdfDocumentChecks` class validates and applies the optional document-level checks of
the `pdf:` block to a PDF document that `FileAssertPdfAssert` has already opened: the PDF version,
whether the document is tagged or encrypted, the PDF/A and PDF/UA conformance it claims, whether PdfKit's
PDF/A-3 and PDF/UA problem checkers find any problem, the number of attachments, bookmarks, and form
fields, whether the document is well formed, whether its text is complete, and whether it contains
hidden text.

Every key is optional and a check that is not configured is not evaluated and costs nothing. The
expensive analyses run only on demand: the structure tree is read only for the `tagged` check, and the
per-page layout analysis, which yields the text statistics, is evaluated only for `text-complete`,
`hidden-text`, or when a layout already exists (it is shared with the body text rules through a
`Lazy<PdfLayoutDocument>`). The `conformance` key reads a *claim* from the XMP metadata of the document
and does not validate it. The `pdfa-clean` and `pdfua-clean` keys run the PdfKit problem checkers, which
look for known problems and are checkers, not validators: finding no problem does not prove conformance.
Digital signatures are checked by the separate `FileAssertPdfSignatureChecks` unit.

#### YAML Schema

| Key | Value | Meaning |
| :--- | :--- | :--- |
| `version` | `{ min: "1.4", max: "2.0" }` | Effective PDF version, compared as major and minor numbers. |
| `tagged` | `true` or `false` | The document does (true) or does not (false) claim to be a tagged PDF. |
| `encrypted` | `true` or `false` | The document is (true) or is not (false) encrypted. |
| `conformance` | `{ pdfa: "3b", pdfua: 1 }` | PDF/A part with an optional level, and PDF/UA part, claimed in XMP. |
| `pdfa-clean` | `true` or `false` | The PDF/A-3 problem check finds no problem (true) or at least one (false). |
| `pdfua-clean` | `true` or `false` | The PDF/UA problem check finds no error (true) or at least one (false). |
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
| `_pdfaClean` | `bool?` | Expected result of the PDF/A problem check; null when not checked. |
| `_pdfuaClean` | `bool?` | Expected result of the PDF/UA problem check; null when not checked. |
| `_attachments` | `CountConstraint?` | Attachment bounds; null when not checked. |
| `_bookmarks` | `CountConstraint?` | Bookmark bounds; null when not checked. |
| `_formFields` | `CountConstraint?` | Form field bounds; null when not checked. |
| `_wellFormed` | `bool` | Whether well-formedness is checked. |
| `_textComplete` | `bool` | Whether text completeness is checked. |
| `_hiddenText` | `bool?` | Expected presence of hidden text; null when not checked. |

The nested classes `VersionConstraint` and `ConformanceClaim` are private; they hold the parsed and validated
bounds of their keys. `CountConstraint` is `internal`, because `FileAssertPdfSignatureChecks` uses it for the bounds
of its signature count, together with the `internal` helper `RequireTrue`, which returns whether a check that accepts
only `true` is configured and rejects `false`. `RequiresLayout` is true when `text-complete` or
`hidden-text` is configured. `HasChecks` is true when at least one document-level check is configured
(version, tagged, encrypted, conformance, PDF/A or PDF/UA problem check, attachments, bookmarks,
form fields, well-formed, text-complete, or hidden-text); `FileAssertPdfAssert.Create` uses it to
reject a `pdf` block that checks nothing. The signature checks are held by the owner and are not
part of that answer.

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(FileAssertPdfData)` | Validates the data and builds the checks. |
| `RequiresLayout` | Whether a configured check needs the page layout analysis. |
| `HasChecks` | Whether at least one document-level check is configured. |
| `Apply(IContext, string, PdfDocument, Lazy<...>)` | Evaluates the configured checks in a fixed order. |
| `ApplyCount(IContext, string, string, int, bool, int?, int?)` | Compares a count with its bounds (see *Counts*). |
| `RequireTrue(bool?, string)` *(internal)* | True when configured; `InvalidOperationException` for `false`. |
| `DescribeWellFormedProblems(bool, IReadOnlyList<string>)` | Builds the well-formed message. |
| `DescribeIssueList(IReadOnlyList<string>)` | Builds the bounded, escaped issue list of the problem checks. |
| `FormatPageList(IEnumerable<int>)` | Names at most 20 one-based pages, then `and others`. |

Text taken from the document is never written as it is. `DescribeWellFormedProblems` and `DescribeIssueList` delegate to
`MessageText.DescribeList`, which quotes at most five messages, escapes and bounds each one, and appends the number of
further issues. The claimed conformance level, which comes from the XMP metadata and has no length limit, goes
through `MessageText.Sanitize` with the bound of a name (`MessageText.MaxNameLength`) wherever it is written, in the
claim message and in the message about a claim of another PDF/A part. Everything else a message contains is a number
(versions, counts, page numbers) or text of the configuration, so no other document text is quoted.

#### Evaluation

`Apply` evaluates the configured checks in this order: version, tagged, encrypted, conformance claim,
PDF/A problems, PDF/UA problems, attachments, bookmarks, form fields, text completeness, hidden text, and
well-formedness. Each violated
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
- **PDF/A problems**: `PdfAChecker.Check(document)`, which checks a fixed PDF/A-3 profile (levels A, B, and
  U) and reports every issue as an error. When the XMP metadata is well formed and claims a PDF/A part
  other than 3, the document cannot be validated and the check fails whichever value is configured. A
  missing or unreadable claim is left to the checker, which reports the missing identification as a
  problem.
- **PDF/UA problems**: `PdfUaChecker.Check(document)`, which applies the rules of PDF/UA-1. Only
  error-severity issues are problems. Warning-severity issues are written with `IContext.WriteWarning`
  and never change the result, and a claim of PDF/UA part 2 also writes a warning that the rules of
  part 1 are applied.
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

##### Problem check messages

The two problem checks list at most five issue messages and the number of further issues. An issue of a
PDF/UA page names the one-based page. The issue text comes from the document, so `MessageText` escapes every
control character and line separator (a line feed is written as `\n`, other controls as `\uXXXX`) and cuts each
message at its bound with `...`, which keeps one message on one line.

```text
File '<path>' PDF/A check found 2 issue(s): <message>; <message>
File '<path>' PDF/A check found no issues but issues are required
File '<path>' PDF claims PDF/A-1B; the PDF/A check supports only PDF/A-3 (levels A, B, and U), so the document cannot be validated
File '<path>' PDF/UA check found 7 issue(s): page 1: <message>; <message>; ...; and 2 more
File '<path>' PDF/UA check found no errors but errors are required
File '<path>' PDF claims PDF/UA-2; the PDF/UA check applies the rules of PDF/UA-1
```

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
off; the other definite heuristics (invisible render mode, same color as the background, occluded,
clipped, outside the crop box, hidden by optional content, zero size, below the minimum size, which
also measures text squeezed by a small horizontal scaling) are active and can in principle flag
legitimate text. Text whose visibility PdfKit can only call undetermined (a soft mask, a blend mode it
cannot evaluate, white or black text over a backdrop it cannot see) is not counted: only
`HiddenGlyphCount` is read, never `UndeterminedGlyphCount`, so the check does not fail for it. When
hidden text is found and forbidden, the message names the pages and the reasons summed over them:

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
| Document text is quoted in a message | Escaped and bounded by `MessageText`; the message stays on one line. |
| PdfKit throws while a check reads the document | Not handled here; `FileAssertPdfAssert` reports it. |

#### Design Decisions

- **Its own unit**: The document checks need configuration validation and evaluators of their own. Inside
  `FileAssertPdfAssert` they would bury the open, password, metadata, and text flow, so this unit holds
  them and `FileAssertPdfAssert` delegates.
- **Claim, not validation**: The `conformance` key reads what the document states. The `pdfa-clean` and
  `pdfua-clean` keys are named "clean" and not "compliant" because PdfKit's checkers report what they can
  see; an empty list means that none of the listed problems was found, not that the document conforms. A
  validator such as veraPDF remains the authority.
- **Unsupported PDF/A part fails**: The PDF/A checker tests only PDF/A-3, so a document that claims
  another part is refused instead of being given an answer that says nothing about it.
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
- **Utilities dependency**: `MessageText` to escape and bound the document text that a message quotes.
- **OTS dependency**: PdfKit.Core (`PdfDocument`, `PdfStructureTree`, `PdfXmpInfo`, `PdfIssue`,
  `PdfAChecker`, `PdfUaChecker`) for the document properties and the problem checks, and PdfKit.Layout
  (`PdfLayoutDocument`, `PdfLayoutPage`, `PdfTextStatistics`) for the tagged claim and the text statistics.
- **Configuration dependency**: `FileAssertPdfData`, `FileAssertPdfVersionData`,
  `FileAssertPdfConformanceData`, and `FileAssertPdfCountData` DTOs from the Configuration subsystem.
- **Cli dependency**: `IContext` to report failures.

#### Callers

- **Caller**: `FileAssertPdfAssert.Create` calls `FileAssertPdfDocumentChecks.Create`, and
  `FileAssertPdfAssert.RunDocumentAssertions` calls `Apply` after the metadata, page, and text
  assertions.
