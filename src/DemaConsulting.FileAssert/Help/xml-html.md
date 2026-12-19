---
title: XML and HTML assertions
summary: Count XML and HTML elements with XPath queries.
aliases:
  - xml
  - html
  - xpath
  - svg
tags:
  - reference
order: 5
see-also:
  - configuration
  - troubleshooting
examples:
  - name: markup
    kind: source
    language: yaml
    save-as: markup.yaml
    description: Count the rectangles of an SVG file and the links of an HTML page.
    content: |
      tests:
        - name: Markup
          files:
            - pattern: diagram.svg
              xml:
                - query: "//*[local-name()='rect']"
                  count: 3
            - pattern: index.html
              html:
                - query: //head/title
                  count: 1
                - query: '//a[@href]'
                  min: 2
  - name: check
    kind: command
    language: shell
    description: Run the test suite. Exits 0 when every query passes.
    content: '{{tool}} --config markup.yaml'
  - name: no-match
    kind: source
    language: yaml
    save-as: query-no-match.yaml
    description: A query without count, min, or max that selects nothing.
    content: |
      tests:
        - name: Diagram
          files:
            - pattern: diagram.svg
              xml:
                - query: //missing
  - name: no-match-run
    kind: command
    language: shell
    description: Run it. A query that matches nothing is an error. Exits 1.
    content: '{{tool}} --config query-no-match.yaml'
    exit: 1
    expect: "query '//missing' matched nothing"
---
An `xml` or `html` block is a list of queries. Each query is an XPath
expression and the number of elements that it must select (full file:
[[#markup]]):

- query: Required. An XPath expression that selects elements.
- count: Exactly this many elements.
- min, max: At least, or at most, this many elements.

```shell
{{tool}} --config markup.yaml
```

count is checked first; when it fails, min and max are not checked. A query
without count, min, or max means `min: 1`: a query that selects nothing is an
error, `File 'FILE' query 'QUERY' matched nothing`, so a wrong query cannot
pass without checking anything (example: [[#no-match]]). Any of count, min,
and max replaces that default. To say that nothing may match, write
`count: 0` or `max: 0`; `min: 0` accepts any number. A query that is not
valid XPath fails the file with `is not a valid XPath expression`. An `xml`
or `html` block needs at least one query.

## Limits

An XML or HTML file is read up to a fixed limit of 16 MiB, and its elements may nest at most 1,000 levels deep.
No setting changes the limits. A file over a limit fails with `could not be parsed as an XML document` (or
`HTML document`) and a reason that names the limit, such as `is nested deeper than the fixed limit of 1,000 levels`;
the other files and tests are still checked.

## XML

XML files, which include SVG and other XML formats, must be well formed, or
the file fails with `could not be parsed as an XML document`. A query must
select elements: a query that selects attributes or text, or that evaluates to
a number or a string such as `count(//a)`, fails that query with
`must select elements`, and the other queries still run.

An XML document that has a document type declaration (`DOCTYPE`), such as an
XHTML page or a property list, is accepted. The declaration is ignored: the
entities that it defines are never expanded and no external resource is ever
fetched, so a reference to such an entity fails the file as not parseable.

No namespace prefixes are defined, so in a document with a default
namespace, such as SVG, `//rect` selects nothing; write
`//*[local-name()='rect']` instead.

## HTML

HTML is read leniently, like a browser does, so broken markup is not an
error. A query that does not select nodes, such as `count(//p)`, fails that
query with `is not a valid XPath expression that selects nodes`.
