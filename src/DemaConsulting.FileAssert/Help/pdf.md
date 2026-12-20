---
title: PDF assertions
summary: Check PDF metadata, page counts, the text of the pages, and document properties.
aliases:
  - metadata
tags:
  - reference
order: 8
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
                version:
                  min: "1.4"
                encrypted: false
  - name: check
    kind: command
    language: shell
    description: Run the test suite. Exits 0 when every check passes.
    content: '{{tool}} --config pdf.yaml'
  - name: protected
    kind: source
    language: yaml
    save-as: protected.yaml
    description: Open a PDF with a user password taken from an environment variable.
    content: |
      tests:
        - name: Protected report
          files:
            - pattern: report.pdf
              count: 1
              pdf:
                password: '${PDF_PASSWORD}'
                pages:
                  min: 1
---
A `pdf` block checks the metadata, the page count, and the text of each
matching PDF document (full file: [[#manual]]). It has these parts, all optional:

- metadata: A list of rules on the document information.
- pages: min and max, the limits of the number of pages.
- text: A list of text rules, as in a `text` block ([[text]]), checked against the text of all pages in reading
  order, joined with line breaks.
- password: The password that opens a PDF document that needs one (see *Password*).
- version, tagged, encrypted, conformance, pdfa-clean, pdfua-clean, attachments, bookmarks, form-fields,
  well-formed, text-complete, hidden-text, signatures: Checks of the document as a whole (see *Document
  checks*).

```shell
{{tool}} --config pdf.yaml
```

A `pdf` block needs at least one check; a `password` alone, or an empty
`pages`, `metadata`, or `text`, is an error ([[configuration]]).

Every matching file must be a PDF document, or it fails with
`could not be parsed as a PDF document`. A document that needs a password that
is not given fails the same way, and the message says it requires a password.
A document with only an owner password is read normally.

## Password

The `password` option opens a PDF document that needs a user password (full
file: [[#protected]]). It also works inside a `zip` block. The value is the
password or contains references to environment variables, replaced when the
check runs:

- `${NAME}` is replaced by the value of the environment variable NAME.
- `$${` stands for the text `${`.
- An invalid reference is an error when the file is loaded. An undefined
  variable fails the test that uses it, and the message names the variable.

An empty password is the same as no password, and a password is ignored when
the document does not need one. The wrong password fails with a message that
says so. The password is never shown in the output, the --log file, or the
results files. Use a reference to keep a secret out of the configuration file.

## Metadata

Each rule has a `field`, one of Title, Author, Subject, Keywords, Creator,
Producer, or Language (the case matters; Language is the one the document
declares, such as `en-US`), and `contains` (text, compared exactly) or
`matches` (a .NET regular expression), or both; with both, the field must
satisfy both. A field that is not set, or not in that list, fails every
rule.

## Document checks

Each key is optional and unchecked when not written. An invalid value is an
error when the file is loaded. The names use hyphens; a misspelled name is an
error.

- `version`: `min` and `max`, as text such as `"1.4"`, compared as numbers.
- `tagged`, `encrypted`: `true` or `false`. A document counts as tagged when its
  structure tree is marked as tagged.
- `conformance`: the PDF/A part (1 to 4, with an optional level, such as `3b`
  or `3`) and the PDF/UA part (1 or 2) that the document *claims* in its XMP
  metadata. The claim is only read; the document is not validated.
- `pdfa-clean`, `pdfua-clean`: `true` requires that the PDF library's PDF/A-3
  or PDF/UA problem check finds no problem, `false` that it finds one. These
  are checks, not validators: use a validator such as veraPDF to prove
  conformance. A document that claims another PDF/A part than 3 fails
  `pdfa-clean`. The user guide has the details.
- `attachments`, `bookmarks`, `form-fields`: `min` and `max` of the embedded
  files, the bookmarks at every level, and the fields that hold a value. A
  count that the PDF library could only read in part fails.
- `well-formed`: `true`. Fails when the document had to be repaired or has an
  error in its pages.
- `text-complete`: `true`. Fails for a page with too much text to analyze fully
  or with characters that cannot be mapped to text.
- `hidden-text`: `false` fails when the PDF library finds hidden text (for
  example invisible or too small), and names the pages. `true` requires some.
  Text of undetermined visibility (such as under a soft mask) is not counted.
- `signatures`: `count` (`min` and `max`) and `valid`, `trusted`, and
  `covers-whole-file` (each `true`) check the digital signatures. A document
  without a signature fails the three. The check is offline: the operating
  system trust store decides trust and revocation is not checked. The user
  guide has the details.

## Text

The text is extracted in reading order, the order in which a person reads the
page, not the order in which the producer drew it. A tagged PDF is read in the
order and paragraphs of its structure; otherwise the order comes from the
layout of the page, so a page with two columns reads as the whole first column
followed by the whole second column. The headers, footers, and page numbers of
a page are included. The lines of a paragraph that wraps are joined with a
single space, so a phrase that wraps across two lines still matches. A word
hyphenated across a line break is joined again (`under-` and `standing` read
`understanding`), and a compound word keeps its hyphen (`well-known`). The
pages are joined with a line break.

Only text that the PDF stores as text is found: a scanned page has none, unless
the scan has an invisible text layer.

A page with more text than the tool can analyze fully gives a warning that names
the page; the text rules run on the text that was read, so their results may be
partial. The exit code does not change.
