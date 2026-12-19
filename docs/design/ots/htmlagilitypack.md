## HtmlAgilityPack OTS Design

HtmlAgilityPack is the HTML parsing library used by FileAssert.

### Purpose

HtmlAgilityPack is chosen to read HTML documents under test for `html:` XPath assertions. It parses
real-world, syntactically imperfect HTML leniently and exposes an XPath-navigable document object
model, which plain XML parsers cannot do reliably.

### Features Used

- Lenient parsing of HTML documents (including malformed markup) into a navigable document.
- XPath query evaluation to select node sets for count and text assertions.
- Access to node inner text for `contains`/exact-text rules.

### Integration Pattern

HtmlAgilityPack is referenced as a NuGet package by the main `DemaConsulting.FileAssert` project.
The HTML asserter loads the document under test through HtmlAgilityPack, evaluates the configured
XPath queries, and applies count and text rules to the matched nodes. Because parsing is lenient,
only IO failures (not parse failures) are reported as errors; IO exceptions are caught at the
asserter boundary and reported through the context.

The cost of building the tree grows quadratically with the nesting and the library applies no limit by default, so
the HTML asserter sets `HtmlDocument.OptionMaxNestedChildNodes` to the fixed nesting limit (1,000 levels) **before**
loading, and reads the stream through `InputLimits.OpenBounded` (at most 16 MiB). The parser reports a document
beyond the nesting limit by throwing a plain `System.Exception`; the asserter's justified generic catch around `Load`
turns it into a failure of that file with the parser's message, which names the limit.
