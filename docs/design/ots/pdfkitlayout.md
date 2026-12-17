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
- The layout options, stated explicitly in `FileAssertPdfAssert`: images are not analyzed, hidden
  text is included (so the invisible OCR layer of a scanned document stays searchable), annotation
  appearances are excluded, and artifacts are honored so that page furniture is reported apart from
  the body. The reading-order mode stays automatic.
- Per page: the body blocks in reading order (`PdfLayoutPage.Blocks`), the page decorations such as
  headers, footers, and page numbers (`PdfLayoutPage.Decorations`), and the truncation flag
  (`PdfLayoutPage.IsTruncated`).
- The paragraph text of a block with its wrapped lines joined by a single space
  (`PdfLayoutBlock.GetText` with `PdfBlockTextOptions.LineBreaks` off).

### Integration Pattern

PdfKit.Layout is referenced as a NuGet package by the main `DemaConsulting.FileAssert` project and is
used only by the `FileAssertPdfAssert` unit. When `text` rules are configured, the asserter analyzes
all pages in a single call, so that headers and footers repeated across pages can be recognized. It
assembles the text of each page from the header decorations, the body blocks in reading order, and
the remaining decorations, and joins the pages with line breaks. When any page is reported as
truncated at the analysis letter limit, the asserter reports an error and skips the text rules,
because rules applied to a partial text would give false results. The limit itself is not changed.

PdfKit is pre-1.0 and its API can change in any pre-release. The package reference is pinned to the
same exact version as PdfKit.Core, with a comment in the project file, so the two are bumped
together.

### Licensing

The library is MIT licensed and its package carries no third-party data.
