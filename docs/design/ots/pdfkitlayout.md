## PdfKit.Layout OTS Design

PdfKit.Layout (`DemaConsulting.PdfKit.Layout`) is the PDF layout analysis library used by FileAssert
to read the body text of a PDF document in reading order.

### Purpose

A PDF stores positioned glyphs in the order the producer drew them, which for a multi-column page is
usually not the order a person reads them. PdfKit.Layout groups the glyphs into words, lines, and
blocks and orders the blocks as a reader would read them, so `text` rules of the `pdf:` assertion
see the text the way a reader does. It is a managed, MIT-licensed library from the same
organization as FileAssert and depends only on PdfKit.Core.

### Features Used

- Layout analysis of all pages of an opened document in one call (`PdfLayoutAnalyzer.Analyze`).
- The layout options, stated explicitly in `FileAssertPdfAssert`: the layout mode is pinned to
  automatic (a page is laid out from its tagged structure when that is usable, and by page
  geometry otherwise, page by page), the region detection is pinned to tagged (it only selects how
  tables and lists are reported, not whether tags are used), images are not analyzed, hidden
  text is included (so the invisible OCR layer of a scanned document stays searchable) and is not
  dropped from the block text, annotation appearances are excluded, heading levels are not
  inferred, the low-contrast hidden-text check is switched off, and artifacts are honored so that
  page furniture is reported apart from the body.
- Per page: the body blocks in reading order (`PdfLayoutPage.Blocks`), the page decorations
  (`PdfLayoutPage.Decorations`), and the truncation flag (`PdfLayoutPage.IsTruncated`). A decoration has a
  kind: a running header, a footer, a page number, or a margin text that repeats at the same place on the
  pages of the document (recognized from three pages; a page number from two), and content that the page marks
  as an artifact. Artifacts are kept apart from the body and are never dropped. FileAssert puts the header
  decorations before the body and every other decoration after it, wherever it lies on the page, so the order
  of the page text does not depend on the position of a decoration or on when the producer drew it.
- The truncation flag is set when the analysis of a page stopped at the letter limit. FileAssert uses it three
  ways: the text rules warn that their results may be partial, the `text-complete` check fails the page and
  names it, and the `hidden-text` check reports that an absence of hidden text cannot be established for it.
- Hidden text kept in the extracted text: text drawn invisibly (the render mode of an OCR layer) is part of the
  block text, because `ExcludeHiddenText` is off and hidden text is included, so a `contains` rule finds it.
- Per page, the text statistics (`PdfLayoutPage.Statistics`): the number of glyphs that cannot be mapped
  to text, the number of hidden glyphs, and the count per hidden reason, taken whether or not the hidden
  text is kept in the extracted text. They feed the `text-complete` and `hidden-text` checks.
- The tagged claim of the document (`PdfLayoutDocument.IsTagged`: a structure tree that is marked as
  such, whether or not its structure was used), reused by the `tagged` check. A tagged document whose structure
  covers too little of a page to be used (below the 90 percent coverage that PdfKit requires) is read by
  geometry and still claims to be tagged.
- The paragraph text of a block with its wrapped lines joined by a single space and a word
  hyphenated across a line break joined again (`PdfLayoutBlock.GetText` with
  `PdfBlockTextOptions.LineBreaks` off and `Dehyphenate` on). PdfKit's dehyphenation keeps the
  hyphen of a compound word that breaks at its own hyphen (`well-known`) and joins a break between
  digits or alphanumerics without a space (`10-20`, `ISO-9001`); FileAssert adds no hyphenation
  rule of its own. All block text options are pinned (the unmapped character is U+FFFD) except the
  dehyphenation compound-prefix list, which deliberately follows PdfKit's default so library
  improvements apply; a PdfKit update may therefore change which compounds keep their hyphen.

### Integration Pattern

PdfKit.Layout is referenced as a NuGet package by the main `DemaConsulting.FileAssert` project and is used by the
`FileAssertPdfAssert` unit and, through the shared layout, by the `FileAssertPdfDocumentChecks` unit. The layout is
created lazily, once, only when `text` rules or a check needs it (`text-complete` or `hidden-text`; the `tagged` check
reuses it when it exists); the asserter analyzes all pages in a single call, so that headers and footers repeated across
pages can be recognized. It assembles the text of each page from the header decorations, the body blocks in reading
order, and the remaining decorations, and joins the pages with line breaks. When any page is reported as truncated at
the analysis letter limit, the asserter writes a warning that names the pages and still applies the text rules to the
text that was read, because failing or skipping would make documents with a very large page untestable; the
`text-complete` and `hidden-text` checks read the same flag and never treat a truncated page as complete or as free of
hidden text. The limit itself is not changed.

PdfKit is pre-1.0 and its API can change in any pre-release. The package reference names one fixed version with no
floating range, the same version as PdfKit.Core, with a comment in the project file; the version is a NuGet minimum
version that resolves to exactly that version unless another package raises it. The packages are bumped together.

### Pin Tests

Most of the evidence comes from FileAssert's own tests, which use PdfKit.Layout through the PDF assertions. The
behaviors that those tests cannot show on their own are pinned in
`test/DemaConsulting.FileAssert.Tests/Ots/PdfKitLayoutTests.cs`, through `FileAssertPdfAssert` so that they use the
layout options that FileAssert states: invisible text stays in the searched text, a repeating header and margin text
and a marked artifact are reported apart from the body, and a tagged document whose structure is not used still claims
to be tagged.

### Licensing

The library is MIT licensed and its package carries no third-party data.
