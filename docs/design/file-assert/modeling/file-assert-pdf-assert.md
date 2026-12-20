### FileAssertPdfAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertPdfAssert` class attempts to parse a matched file as a PDF document using
PdfKit. If parsing fails, an error is reported and no further assertions are evaluated.
Otherwise it applies metadata field assertions, page count constraints, body text rules, and the
document-level checks (version, tagging, encryption, claimed conformance, the PDF/A and PDF/UA problem
checks, attachments, bookmarks,
form fields, well-formedness, text completeness, and hidden text), which it delegates to
`FileAssertPdfDocumentChecks`. When the block has a `signatures` key it also verifies the digital
signatures of the file, which it delegates to `FileAssertPdfSignatureChecks` (see *Signature Checks*
below). The page layout analysis is created lazily and shared by the text
rules and the checks that need it, so it runs once and only when something uses it. An error
that occurs while the assertions read an opened document fails only that file (see *Failure
Isolation* below). The body text is extracted in reading order: a tagged page reads in the order and paragraphs of
its structure, a multi-column page without usable tags reads column by column, a word hyphenated
across a line break is joined, and headers, footers, and page numbers are included. A page with
more text than the analysis limit does not fail the file: its text rules run on the text that
was read and a warning says that the results may be partial. A document that needs a user password
is opened with the password of the `pdf:` block, which may be given through environment variable
references that are resolved only when the assertions run (see *Passwords* below).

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
internal static PdfMetadataRule FromData(FileAssertPdfMetadataRuleData data, TimeSpan regexTimeout)
```

The `Matches` regular expression is compiled with `regexTimeout`, which `FileAssertPdfAssert.Create`
takes from its own `regexTimeout` parameter (the shared default of 10 seconds when null). The factory rejects
a rule with no `Field`, a rule with neither `Contains` nor `Matches`, and a rule whose `Contains` or `Matches`
is an empty string (`PDF metadata rule for field '<Field>' must not have an empty 'contains' or
'matches'`): an empty substring is always contained and an empty pattern matches everything. A `Matches` text that is
not a valid regular expression makes the `Regex` constructor throw an `ArgumentException`
(`RegexParseException`); it is not wrapped, because `Program` already treats an `ArgumentException` from loading the
configuration as an expected configuration error.

###### PdfMetadataRule Apply

```csharp
internal void Apply(IContext context, string fileName, string? value)
```

Checks `Contains` substring presence (ordinal) and `Matches` regex against `fieldValue`. A
`RegexMatchTimeoutException` from the `Matches` regex is caught and reported as an assertion failure
of that rule; the other rules still run.

###### PdfMetadataRule Error Messages

```text
File '<fileName>' PDF metadata '<Field>' does not contain '<Contains>'
File '<fileName>' PDF metadata '<Field>' does not match '<Matches>'
File '<fileName>' PDF metadata '<Field>' could not be evaluated: the regular expression '<Matches>' timed out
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

Throws `InvalidOperationException` (`PDF 'pages' must specify at least one of 'min' or 'max'`) when neither
bound is given, because a `pages` block with no bound would check nothing. This is the same shape as the
`CountConstraint` of the document checks.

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

The main class coordinating metadata, page count, body text, and document-level assertions for a PDF
file.

###### FileAssertPdfAssert Properties

| Field | Type | Description |
| :---------- | :-------------------------------- | :--------------------------------------------- |
| `_metadata` | `IReadOnlyList<PdfMetadataRule>` | Metadata field assertions. |
| `_pages` | `PdfPages?` | Page count constraints (null if not declared). |
| `_text` | `IReadOnlyList<FileAssertRule>` | Body text rules. |
| `_password` | `EnvironmentTemplate?` | Parsed password text (null if not declared); a secret. |
| `_environmentLookup` | `Func<string, string?>` | Reads an environment variable; null result = not defined. |
| `_documentChecks` | `FileAssertPdfDocumentChecks` | The document-level checks; validated at creation. |
| `_signatureChecks` | `FileAssertPdfSignatureChecks?` | Signature checks; null if not declared. |
| `_limits` | `InputLimits` | The fixed limits; `MaxPdfBytes` bounds every read of the file. |

###### FileAssertPdfAssert Factory

```csharp
internal static FileAssertPdfAssert Create(
    FileAssertPdfData data,
    Func<string, string?>? environmentLookup = null,
    TimeSpan? regexTimeout = null,
    Func<X509ChainPolicy>? chainPolicyFactory = null,
    InputLimits? limits = null)
```

Creates metadata rules, page constraints, text rules, the document-level checks, and, when a
`signatures` block is declared, the signature checks from the DTO; an
invalid document or signature check is rejected here with an `InvalidOperationException`. A null `data` throws
`ArgumentNullException`, and a metadata or text `matches` pattern that is not a valid regular expression throws an
`ArgumentException` (`RegexParseException`) that is not wrapped (see *PdfMetadataRule Factory*). The `regexTimeout`
parameter is the evaluation timeout of the metadata `matches` regular expressions and of the body text rules (null
selects `RegexTimeout.Default`); it exists so tests can provoke a timeout quickly. The `chainPolicyFactory`
parameter is passed to the signature checks, so tests can trust a certificate without installing it
(null selects the offline operating system policy). The `limits` parameter supplies the fixed limits
(null selects `InputLimits.Default`); production code never passes it, and it exists so tests and the fuzz harness
can use the small profiles. When a password is declared
it is parsed with `EnvironmentTemplate.Parse`, so a malformed reference is rejected here, when the
configuration is loaded; a `FormatException` is rethrown as an `InvalidOperationException` whose
message is `PDF 'password' contains a malformed environment variable reference: <reason>`, where
the reason names only the kind of mistake, never the password. The `environmentLookup` parameter
selects the environment the password is resolved against; null selects the process environment.
Tests pass a lookup over a dictionary; the production path (through `FileAssertFile`) uses the
default.

A block that checks nothing is rejected, after everything else is validated, so that a specific error
comes first. A `metadata` or `text` list that is present but empty throws `PDF 'metadata' must specify at
least one rule` or `PDF 'text' must specify at least one rule`. When no metadata rule, no `pages`, no text
rule, no document-level check (`FileAssertPdfDocumentChecks.HasChecks`), and no `signatures` block is
declared, `Create` throws `PDF assertion must specify at least one check, such as 'pages', 'metadata',
'text', or 'well-formed'`. A `password` is the means of opening the document, not a check, so a block with
only a password is rejected too; the message never contains it.

###### FileAssertPdfAssert Run

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Execution proceeds in the following steps:

1. Resolves the password, when one is declared (see *Passwords*). If a referenced variable is not
   defined, writes
   `"File '<displayPath>' PDF password could not be resolved because environment variable '<NAME>' is not defined"`
   and returns. An empty resolved password is treated as no password (`null`).
2. Reads the entry into memory through `InputLimits.ReadAllBytes` bounded by `MaxPdfBytes` (256 MiB by default, the
   private `ReadBounded` helper), counting the bytes actually read and never a size that the file or the archive
   entry reports, and opens the bytes with `PdfDocument.Open(Stream, password)` over a read-only `MemoryStream`. A
   file beyond the limit throws `InputLimitException` before PdfKit allocates anything for it.
3. If an exception is thrown during open/read, the appropriate error is written and `Run`
   returns immediately. Four layered catch clauses are used:
   - `catch (IOException ex)` — writes `"File '<displayPath>' could not be read: {ex.Message}"`, with the exception
     text passed through `MessageText.Sanitize` so that control characters are escaped and the length is bounded.
     An `InputLimitException` (an `IOException`) is reported here, so an oversize file gives
     `"File '<displayPath>' could not be read: The PDF file exceeds the fixed limit of 268,435,456 bytes"`, the
     signature checks are not attempted, and the run continues with the next file.
   - `catch (UnauthorizedAccessException ex)` — writes the same `"could not be read"` message.
   - `catch (PdfPasswordException ex)` — the document needs a user password that was not given or
     is wrong. The failure code (`PdfException.Code`), never the exception text, selects the
     message: `PdfErrorCodes.EncryptionPasswordIncorrect` writes
     `"File '<displayPath>' could not be parsed as a PDF document because it is encrypted and the password is incorrect"`;
     any other code (the password is required) writes
     `"File '<displayPath>' could not be parsed as a PDF document because it is encrypted and requires a password; set the 'password' option of the 'pdf:' block"`.
     A document with only an owner password does not throw: it opens without a password.
   - `catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))` — fallback for `PdfFormatException`,
     `PdfUnsupportedFeatureException`, and any unforeseen parse failure. Writes
     `"File '<displayPath>' could not be parsed as a PDF document"`. Resource exhaustion (out of memory,
     insufficient stack) is excluded by the filter and reaches the safety net of `FileAssertFile`, which still
     contains it to the one file but reports it as an unexpected failure.
4. Calls `RunDocumentAssertions` (see *Failure Isolation*), which:
   1. Creates a `Lazy<PdfLayoutDocument>` over one `PdfLayoutAnalyzer.Analyze` call for all pages. It
      is evaluated only when the text rules or a document check needs it.
   2. Applies each metadata rule for each declared field.
   3. If `Pages` is defined, applies page count assertions using `PdfDocument.PageCount`, which
      does not read any page content.
   4. If `Text` rules are defined, evaluates the layout (see Text Extraction below), writes a
      warning (and still continues) when a page was truncated, and applies each rule to the
      resulting string.
   5. Calls `FileAssertPdfDocumentChecks.Apply` with the document and the lazy layout.
5. After the document assertions, calls `RunSignatureChecks` (see *Signature Checks*), which does
   nothing unless a `signatures` block is declared.

###### FileAssertPdfAssert Signature Checks

```csharp
internal void RunSignatureChecks(IContext context, string displayPath, Func<Stream> openEntry, string? password)
```

The signature verification needs the raw bytes of the file, which PdfKit.Core does not keep once the
document is open, so `Run` hands the checks a function that opens the entry again, and only when a
`signatures` block is declared. The re-read goes through the same bounded `ReadBounded` helper as the first read
(`MaxPdfBytes`, counted on the bytes actually read), and the verifier is given a read-only `MemoryStream` over the
bytes, so the second read can neither exceed the limit nor allocate more than it before failing. A second open keeps
the input limit of the verification, leaves a
configuration without the block unchanged, and does not hold the file bytes while the layout is
analyzed. A file that is not a PDF, or that needs a password that was not given, returns earlier, so
the signatures are never attempted for it. The resolved password is handed to the verification as an
option value and is never stored or written.

`RunSignatureChecks` isolates failures like `RunDocumentAssertions`: an `InputLimitException` (the file exceeds
`MaxPdfBytes` on the re-read) writes
`File '<displayPath>' PDF signatures could not be checked: The PDF file exceeds the fixed limit of 268,435,456 bytes`,
and a
`catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))`
writes `File '<displayPath>' PDF signatures could not be checked: <ExceptionTypeName>: <message>`, so
the test of this file fails and the run continues. A `PdfPasswordException` is described by its failure
code only, never by its text, as in the open path. Resource exhaustion is not caught here and reaches the
safety net of `FileAssertFile`.

###### FileAssertPdfAssert Failure Isolation

```csharp
internal void RunDocumentAssertions(IContext context, string displayPath, PdfDocument document)
internal static string DescribeFailure(Exception exception)
```

PdfKit is tolerant of damaged documents after they are opened, but a parse or runtime error can still
surface while the assertions read the document. `RunDocumentAssertions` wraps the assertions in a
`catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))` (justified, like the fallback of the open path: any
failure type except resource exhaustion must fail only this file; resource exhaustion reaches the safety net of
`FileAssertFile`) and writes

```text
File '<displayPath>' PDF could not be fully checked: <ExceptionTypeName>: <message>
```

through `context.WriteError`, so the test fails and the run continues with the next file.
`DescribeFailure` builds the type-and-message text, with the message passed through `MessageText.Sanitize`: PdfKit
exception text can embed names taken from the document (font names), so control characters are written as visible
escape sequences and the length is bounded, and a crafted document cannot start a forged line in the log. The text
comes from PdfKit and the runtime, which describe the document and never carry the configured password; the
password is only ever a local variable passed to `PdfDocument.Open`. `RunDocumentAssertions` is `internal` so the unit
tests can drive it with a document that fails when read (a disposed document), because PdfKit raises no error
for any damaged document a test can build with its writer.

###### FileAssertPdfAssert Parse Error Message

```text
File '<fileName>' could not be parsed as a PDF document
File '<fileName>' could not be parsed as a PDF document because it is encrypted and requires a password; ...
File '<fileName>' could not be parsed as a PDF document because it is encrypted and the password is incorrect
```

###### FileAssertPdfAssert Text Extraction

The text rules see the body text in reading order, not the order in which the producer drew the
text. PdfKit's layout analysis groups the glyphs of each page into blocks and orders the blocks
as a reader would read them: from the tagged structure of the document when it is usable, and
from the page geometry otherwise.

The layout options are a static field (`LayoutOptions`, `internal` so that the guard tests can read it) that states
every option affecting the extracted text explicitly, so a PdfKit update cannot change the content contract silently.
Each value equals PdfKit's own default except the deliberate non-defaults marked in the table; the single deliberate
exception to the rule that every option is stated, the dehyphenation compound prefixes, is described below the table.

| Option | Value | Reason |
| :--- | :--- | :--- |
| `PageIndexes` | all pages (one call) | Lets header and footer detection compare pages. |
| `Mode` | `Automatic` | Tagged structure when usable, geometry otherwise; this is the choice. |
| `RegionDetection` | `Tagged` | Only selects how tables and lists are reported as regions. |
| `StructuredRegions`, `GeometricRegions` | PdfKit's values, every property stated | Not used by FileAssert. |
| `IncludeImages` | `false` (deliberate non-default) | FileAssert asserts text only; images are not text. |
| `HonorArtifacts` | `true` | Artifacts become decorations; FileAssert appends them itself. |
| `InferHeadings` | `false` (deliberate non-default) | Heading levels are not text; no font statistics are used. |
| `MaxLettersPerPage` | 250,000 | The truncation boundary that the truncation warning relies on. |
| `Reading` | 90 percent coverage, 16,000,000 characters | Decides when a tagged structure is usable. |
| `Words`, `Lines`, `Blocks`, `ReadingOrder` | PdfKit's values, all stated | Decide the blocks. |
| `HeadersFooters`, `Figures` | PdfKit's values, all stated | Decide the header and footer decorations. |
| `Text.IncludeInvisibleText`, `ApplyActualText` | `true` | Keep the OCR layer; honor replacement text. |
| `Text.HiddenText` | include | Keeps the invisible OCR text layer of a scan searchable. |
| `Text.AnnotationAppearances` | none | Annotation text is not body text. |
| `Text.MinimumContrast` | `1` (deliberate non-default) | No low-contrast hidden-text flagging. |
| Other `Text` options | PdfKit's values, all stated | Limits, ligatures, normalization, unmapped glyph. |

The `Reading` options decide when a tagged structure is usable: the structure must cover at least 90 percent of the
non-artifact text of a page (the default coverage of PdfKit). Two guard tests keep the claim true. One compares every
pinned value with an explicit expected value. The other lists every public property of the option records
(`PdfLayoutOptions`, `PdfTextExtractionOptions`, `PdfLogicalReadingOptions`, and the structure-read, word, line,
block, reading-order, header and footer, figure, geometric-region, and block-text option records) and fails when
PdfKit gains a property that this unit has not decided on; the compound prefixes are the only allowed exception.

The paragraph text options are a second static field (`ParagraphTextOptions`, also `internal`), `Dehyphenate = true`
with `LineBreaks = false`; `ExcludeHiddenText` is `false`, `ExpandLigatures` is `false`, `UnicodeNormalization` is
none, and `UnmappedCharacter` is U+FFFD (the Unicode replacement character, built from its code point in a named
constant), all stated explicitly.

Every option is stated except one: `CompoundPrefixes`, the list of prefixes whose hyphen survives
dehyphenation, deliberately follows PdfKit's default. Special-case dehyphenation knowledge belongs to
PdfKit, and FileAssert inherits its improvements; a PdfKit update may therefore change which
compound words keep their hyphen, which is the intended behavior.

###### FileAssertPdfAssert Tagged Documents

`Mode = Automatic` lays a page out from the logical structure of a tagged PDF whenever that
structure is usable (it covers at least 90 percent of the non-artifact text of the page), and by
page geometry otherwise. The choice is made page by page, so a document can mix both. The reason
is that the structure is the producer's own statement of the paragraphs and the reading order, so
the text is exact where geometry can only infer it (for example, two lines of a paragraph that are
far apart stay one paragraph, and paragraphs follow the structure rather than the page position).
`RegionDetection` does not choose between tags and geometry; it only decides which tables and lists
are listed as regions, which FileAssert does not use. The cells of a table, headings, and the
labels and bodies of list items are all in the page blocks, so their text is included either way.
`HonorArtifacts` is deliberately pinned to `true` (unlike DocDown): FileAssert appends the
decorations itself, so footers and repeated page text can still be asserted.

###### FileAssertPdfAssert Text Extraction (Blocks)

The text of one page is assembled from these pieces, each non-empty piece on its own line:

1. The header decorations.
2. The body blocks, in reading order.
3. All other decorations (footers, page numbers, margin text, artifacts).

Decorations are included because they are text a reader sees. The text of a block is its
paragraph text: the wrapped lines of a block are joined with a single space (`LineBreaks =
false`, no ligature expansion, no Unicode normalization), so a phrase that wraps across lines
still matches as one phrase. A `contains` rule for an exact line break inside a paragraph does not
match; this is the intended reading-order contract. A word hyphenated across a line break is
joined by PdfKit's own `Dehyphenate = true` (`under-` and `standing` read `understanding`);
FileAssert has no hyphenation heuristics of its own. PdfKit keeps the hyphen of a compound word
that breaks at its own hyphen (`well-` and `known` read `well-known`) and joins a break between
digits or alphanumerics without a space (`10-` and `20` read `10-20`, `ISO-` and `9001` read
`ISO-9001`). The page texts are then joined with `"\n"`, which keeps the page boundary contract.

When PdfKit flags any page as truncated (a page with more letters than the analysis limit), the
text it holds is only a part of what the page shows. A `contains` rule may fail wrongly and a
`does-not-contain` rule may pass wrongly, so before the rules run `Run` writes one warning with
`IContext.WriteWarning` and then applies all the text rules to the text that was read; the file is
not failed and no rule is skipped, so the exit code is unaffected. The pages are named, at most 20,
then `, and others`:

```text
File '<fileName>' PDF page(s) <n[, n...]> contain too much text to analyze fully, so text rule results may be partial
```

###### FileAssertPdfAssert Encrypted Documents

A document protected only by an owner password (an empty user password) restricts permissions such
as printing and copying but opens without a password, including its encrypted metadata, so it is
supported and every assertion applies. A document that needs a user password opens when the
configured password is its user password or its owner password, for each encryption scheme PdfKit
supports. A password that matches neither is reported as incorrect, also for a document with only
an owner password. A password given for a document that is not encrypted is ignored.

###### FileAssertPdfAssert Passwords

The `password` option holds the password itself or text with `${NAME}` environment variable
references; `EnvironmentTemplate` (see its design) defines the syntax: `${NAME}` is replaced by the
value of the variable, `$${` is the literal text `${`, and every other `$` is literal.

- **Parse at load, resolve at run.** A malformed reference is a static mistake in the configuration,
  so it is rejected by `Create` and reaches the user as `Error: ...` with exit code 1, like any
  other configuration error. Whether a variable is defined depends on the environment, not on the
  file, so it is checked only when the password is needed. An undefined variable fails the test
  that matches the file (a recorded failure in the results files), names the variable, and leaves
  other tests unaffected; a test that matches no file never needs its secret.
- **Empty means none.** The value passed to PdfKit is `null` when the resolved text is empty (also
  when `password:` is empty or absent). PdfKit treats `null` as the empty user password, so the
  behavior is the same as with no password and a document that needs one reports the missing
  password.
- **Zip entries.** A `pdf:` block inside a `zip:` block is created through the same `Create`, so
  the option works for entries too and the default lookup reads the process environment.
- **Secrecy.** The password is a secret. The resolved value exists only as a local variable that is
  handed to `PdfDocument.Open`. No message, exception, warning, or `ToString` contains the password,
  the unresolved text, or the offending text of a malformed reference: messages name only the file
  and, for an undefined variable, the variable. The message text of `PdfPasswordException` and of
  the fallback exception is never written, and the outcome is selected by the failure code. The DTO
  is a plain class and `EnvironmentTemplate.ToString` returns a fixed placeholder, so neither prints
  the value if it is ever formatted. A password written literally in the YAML file is plain text in
  that file; the user guide recommends an environment variable supplied from a secret store.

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
| `Language` | `document.Language` (the catalog `/Lang` entry, not the information dictionary) |

Any other field name returns `null`.

#### YAML Configuration

```yaml
files:
  - pattern: "**/*.pdf"
    pdf:
      password: '${PDF_PASSWORD}'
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
      version: { min: "1.4", max: "2.0" }
      tagged: true
      encrypted: false
      conformance: { pdfa: "3b", pdfua: 1 }
      pdfa-clean: true
      pdfua-clean: true
      attachments: { max: 0 }
      bookmarks: { min: 1 }
      form-fields: { max: 0 }
      well-formed: true
      text-complete: true
      hidden-text: false
      signatures:
        count: { min: 1 }
        valid: true
        covers-whole-file: true
```

The `metadata` field names are `Title`, `Author`, `Subject`, `Keywords`, `Creator`, `Producer`, and
`Language`. The other keys are described in the designs of `FileAssertPdfDocumentChecks` and
`FileAssertPdfSignatureChecks`.

#### Design Decisions

- **Immediate failure on parse error**: Attempting to apply metadata, page, or text
  assertions against a file that is not a valid PDF would produce meaningless partial
  results. Reporting the parse failure immediately and stopping gives users a clear,
  actionable error message.
- **PdfKit chosen**: PdfKit is a first-party (same organization), managed .NET library that
  reads metadata and page counts and analyzes page layout, without native dependencies, making
  it suitable for cross-platform CI/CD environments. Its layout analysis provides the reading order
  that the text rules need.
- **Reading order instead of content order**: A PDF stores positioned glyphs in the order the
  producer drew them, which for a multi-column page interleaves the columns. Rules are written
  in the order a person reads the page, so the text is extracted in reading order.
- **A fixed byte limit for a PDF**: A PDF file is read into memory under the fixed `MaxPdfBytes` limit (256 MiB),
  counted on the bytes actually read through `InputLimits.ReadAllBytes`, before PdfKit sees it, for the first read and
  for the signature checks' re-read alike, on disk and as an archive entry. A file beyond it fails only that file
  with a message that names the limit and its value. PdfKit's own open limits (parsed values, object streams, and
  cross-reference entries) still apply to a file within the limit.
- **Decorations are included**: Headers, footers, and page numbers are reported by the layout
  analysis apart from the body blocks. They are text a reader sees, so they are appended per page
  rather than silently dropped.
- **Truncation warns, rules still run**: A page above the analysis limit gives only part of its
  text. Failing the file or skipping its text rules would make every document with a very large
  page untestable, so the rules run on the text that was read and a warning names the pages and
  says the results may be partial. The warning never changes the exit code. The limit is not
  changed; it protects the host from pathological pages.
- **Dehyphenation is PdfKit's**: A word hyphenated across a line break reads as one word, using
  PdfKit's `Dehyphenate` option rather than any heuristics in FileAssert; PdfKit also keeps the
  hyphen of compound words and joins digit and alphanumeric breaks without a space.
- **Tagged structure first**: `Mode = Automatic` reads a page from its tagged structure when it is
  usable, and falls back to geometry page by page; the settings are pinned so a PdfKit update
  cannot change them silently. (Only the dehyphenation compound prefixes follow PdfKit.)
- **Paragraph text (`LineBreaks = false`)**: A wrapped paragraph reads as continuous text, as a
  reader sees it.
- **Encrypted documents**: A document that needs a user password is opened with the configured
  password. Without one, or with a wrong one, the message names the encryption and says which of
  the two it is (selected by the failure code, so no exception text is read), instead of a generic
  parse failure.
- **Environment references for the password**: A secret should not be written in a file that is
  stored and reviewed, so the password may refer to environment variables. The syntax is checked
  when the configuration is loaded and the variables are read when the password is needed, so a
  mistake in the file is found at once while a missing secret fails only the test that needs it.
  A literal password is allowed because some documents are test fixtures; it is plain text.
- **Injectable environment lookup**: `Create` takes an optional lookup, so unit tests supply
  variables without changing the process environment, and no other class needs to know about it.
- **Owner-only protection is supported**: A document with only an owner password opens without a
  password, because the protection restricts permissions and not reading, so it is asserted like
  any other document.
- **Failure isolation**: A run often checks many files. A parse or runtime error while one document
  is read is reported as an assertion failure of that file (exception type and message) instead of
  propagating to `Program`, so the other files are still checked and recorded. The same holds for a
  metadata `matches` regular expression that times out, which fails that rule only.
- **Lazy shared layout**: The page layout analysis is the expensive step. A `Lazy<PdfLayoutDocument>`
  lets the text rules, the `tagged` check, and the text-statistics checks share one analysis, and a
  configuration that needs none of them does no layout work at all.
- **Document checks in their own unit**: The optional checks need validation and evaluation code of
  their own, so they live in `FileAssertPdfDocumentChecks` and this class keeps the open, password,
  metadata, page, text, and isolation flow.
- **Signature checks read the entry again**: The verification needs the raw file and a different OTS
  library, so it is its own unit and the entry is opened a second time, only when it is configured, under the same
  size limit.
  Buffering the bytes of every file for the sake of an option that most configurations do not use would
  cost memory for nothing.
- **Shared text rule hierarchy**: Body text assertions delegate to the same `FileAssertRule`
  hierarchy used by `FileAssertTextAssert`, ensuring consistent rule behavior across all
  assertion types.

#### Purpose

`FileAssertPdfAssert` is responsible for validating one PDF file. It coordinates four
assertion categories — metadata field rules, page count constraints, body text rules, and
document-level checks — using PdfKit as the PDF library, and contains any failure to the file.

#### Data Model

| Field | Type | Description |
| :---------- | :------------------------------- | :---------------------------------------------- |
| `_metadata` | `IReadOnlyList<PdfMetadataRule>` | Ordered list of metadata field assertions. |
| `_pages` | `PdfPages?` | Page count constraints; `null` if not declared. |
| `_text` | `IReadOnlyList<FileAssertRule>` | Body text rules applied to extracted page text. |
| `_password` | `EnvironmentTemplate?` | Parsed password text; `null` if not declared. A secret. |
| `_environmentLookup` | `Func<string, string?>` | Environment variable lookup used to resolve the password. |
| `_documentChecks` | `FileAssertPdfDocumentChecks` | Document-level checks. |
| `_signatureChecks` | `FileAssertPdfSignatureChecks?` | Signature checks; `null` if not declared. |
| `_limits` | `InputLimits` | Fixed limits; `MaxPdfBytes` bounds each read of the file. |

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
| `Create(data, lookup, regexTimeout, chainPolicyFactory, limits)` | Builds the rules, checks, and password template. |
| `Run(IContext, IFileContainer, string)` | Reads the PDF under the size limit, opens it; runs all checks. |
| `RunDocumentAssertions(IContext, string, PdfDocument)` | Applies all assertions; reports an exception as a failure. |
| `RunSignatureChecks(IContext, string, Func<Stream>, string?)` | Verifies the signatures when configured. |
| `ReadBounded(Func<Stream>)` *(private)* | Reads the file into memory, failing beyond `MaxPdfBytes`. |
| `DescribeFailure(Exception)` | Builds the exception type and message text. |
| `ApplyAssertions(...)` *(private)* | Metadata, pages, text rules, then the document checks. |
| `ApplyTextRules(...)` *(private)* | Truncation warning, then each text rule on the page text. |
| `TryResolvePassword(...)` *(private)* | Resolves the password; reports an undefined variable by name. |
| `BuildPageText(PdfLayoutDocument)` *(private)* | Assembles the reading-order text of all pages. |
| `GetMetadataField(PdfDocument doc, string field)` *(private)* | Maps field to `Info` property. |

The inner classes have these factory and apply methods:

| Method | Purpose |
| :--- | :--- |
| `PdfMetadataRule.FromData(FileAssertPdfMetadataRuleData data, TimeSpan regexTimeout)` | Creates the rule. |
| `PdfMetadataRule.Apply(IContext, string, string?)` | Applies `Contains`/`Matches`. |
| `PdfPages.FromData(FileAssertPdfPagesData data)` | Creates the page constraint. |
| `PdfPages.Apply(IContext, string, int)` | Checks `Min`/`Max` against the page count. |

#### Error Handling

| Scenario | Handling |
| :------------------------------------------ | :------------------------------------------------------------------- |
| PdfKit throws on `PdfDocument.Open` | Error written via `context.WriteError`; `Run` returns immediately. |
| The file holds more than `MaxPdfBytes` | "could not be read: The PDF file exceeds the fixed limit"; `Run` returns. |
| Document is encrypted (`PdfPasswordException`) | Error says the password is missing or incorrect; `Run` returns. |
| Password has a malformed reference | `Create` throws `InvalidOperationException` without the password text. |
| Password refers to an undefined variable | Error names the variable only; `Run` returns immediately. |
| Document has only an owner password | Opens without a password; all assertions apply. |
| A page exceeds the text analysis limit | One warning naming the pages via `WriteWarning`; all rules run. |
| Metadata field value fails `Contains` check | Error written via `context.WriteError`; other rules continue. |
| Metadata field value fails `Matches` check | Error written via `context.WriteError`; other rules continue. |
| Page count below `Min` or above `Max` | Error written via `context.WriteError`; text rules continue. |
| Body text rule failure | Delegated to `FileAssertRule.Apply`; errors reported individually. |
| Metadata `matches` regex times out | Error "could not be evaluated"; other rules continue. |
| Unrecognized metadata field name | Result is `null`; `Contains`/`Matches` run against null. |
| Document check has an invalid value | `Create` throws `InvalidOperationException` (a configuration error). |
| Block has no check, or only a password | `Create` throws `InvalidOperationException`. |
| `metadata` or `text` list is empty | `Create` throws `InvalidOperationException`. |
| `pages` has neither `min` nor `max` | `PdfPages.FromData` throws `InvalidOperationException`. |
| Metadata `contains` or `matches` is empty | `PdfMetadataRule.FromData` throws `InvalidOperationException`. |
| Metadata or text `matches` is an invalid regex | `Create` throws `ArgumentException`, unwrapped. |
| Any exception while the assertions run | Error "could not be fully checked"; the run continues. |
| Any exception while the signatures are verified | Error "signatures could not be checked"; the run continues. |
| Resource exhaustion in any of the above | Not caught here; the safety net of `FileAssertFile`. |
| Exception text quoted in a message | Escaped and bounded with `MessageText.Sanitize`. |

#### Dependencies

- **Delegates to**: `FileAssertRule.Apply` for body text validation, `FileAssertPdfDocumentChecks` for the
  document-level checks, and `FileAssertPdfSignatureChecks` for the digital signature checks.
- **Utilities dependency**: `EnvironmentTemplate` to parse and resolve the password, `IFileContainer`
  to open the entry again for the signatures, `InputLimits` (`ReadAllBytes`, `MaxPdfBytes`, `IsResourceFatal`) to
  bound the reads and for the catch filters, and
  `MessageText` to escape and bound exception text before it is quoted.
- **OTS dependency**: PdfKit.Core (`PdfDocument`) for opening PDFs (with the password) and reading the
  page count, metadata, and language, and PdfKit.Layout (`PdfLayoutAnalyzer`) for reading-order text
  extraction. PdfKit.Signing is not a direct dependency: the signature checks unit owns it.
- **Configuration dependency**: `FileAssertPdfData`, `FileAssertPdfMetadataRuleData`,
  `FileAssertPdfPagesData`, the document-check DTOs, and `FileAssertRuleData` DTOs from the Configuration subsystem.

#### Callers

- **Caller**: `FileAssertFile.Run` calls `PdfAssert.Run(context, container, entryPath)` when the `pdf:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertPdfAssert.Create`.
