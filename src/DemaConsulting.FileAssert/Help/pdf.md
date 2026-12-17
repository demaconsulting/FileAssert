---
title: PDF assertions
summary: Check PDF metadata, page counts, and the text of the pages.
aliases:
  - metadata
tags:
  - reference
order: 7
see-also:
  - text
  - configuration
examples:
  - name: manual
    kind: source
    language: yaml
    save-as: pdf.yaml
    description: Check the title, the page count, and the text of a manual.
    content: |
      tests:
        - name: Manual
          files:
            - pattern: manual.pdf
              count: 1
              pdf:
                metadata:
                  - field: Title
                    contains: User Manual
                pages:
                  min: 2
                text:
                  - contains: Installation
                  - contains: Troubleshooting
  - name: check
    kind: command
    language: shell
    description: Run the test suite. Exits 0 when every check passes.
    content: '{{tool}} --config pdf.yaml'
---
A `pdf` block checks the metadata, the page count, and the text of each
matching PDF document (full file: [[#manual]]). It has up to three parts:

- metadata: A list of rules on the document information.
- pages: min and max, the limits of the number of pages.
- text: A list of text rules, as in a `text` block ([[text]]), checked against the text of all pages in reading
  order, joined with line breaks.

```shell
{{tool}} --config pdf.yaml
```

Every matching file must be a PDF document, or it fails with
`could not be parsed as a PDF document`. An encrypted (password-protected) PDF
document fails the same way, and the message says that it is encrypted.

## Metadata

Each rule has a `field`, one of Title, Author, Subject, Keywords, Creator,
or Producer (the case matters), and `contains` (text, compared exactly) or
`matches` (a .NET regular expression), or both. A field that is not set, or
not in that list, fails every rule.

## Text

The text is extracted in reading order, the order in which a person reads the
page, not the order in which the producer drew it. A page with two columns reads
as the whole first column followed by the whole second column. The headers,
footers, and page numbers of a page are included. The lines of a paragraph that
wraps are joined with a single space, so a phrase that wraps across two lines
still matches as one phrase, and a rule cannot match a line break inside a
paragraph. The text of each page is on its own lines, and the pages are joined
with a line break.

Only text that the PDF stores as text is found: a scanned page has none, unless
the scan has an invisible text layer.

A page with more text than the tool can analyze fails the file with a message
that names the page, because the rules cannot be checked against part of a
page. The metadata and page rules of that file are still checked.
