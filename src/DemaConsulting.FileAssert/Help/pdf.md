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
matching PDF document (full file: [[#manual]]). It has up to four parts:

- metadata: A list of rules on the document information.
- pages: min and max, the limits of the number of pages.
- text: A list of text rules, as in a `text` block ([[text]]), checked against the text of all pages in reading
  order, joined with line breaks.
- password: The password that opens a PDF document that needs one (see *Password*).

```shell
{{tool}} --config pdf.yaml
```

Every matching file must be a PDF document, or it fails with
`could not be parsed as a PDF document`. A PDF document that needs a password
to open fails the same way when no password is given, and the message says that
it is encrypted and needs a password. A PDF document that has only an owner
password (it restricts printing or copying but opens without a password) is read
normally.

## Password

The `password` option opens a PDF document that needs a user password (full
file: [[#protected]]). It also works for a PDF document inside a `zip` block.
The value is the password itself or contains references to environment
variables, which are replaced when the check runs:

- `${NAME}` is replaced by the value of the environment variable NAME. A name
  has letters, digits, and underscores, and does not start with a digit.
- `$${` stands for the text `${`, when the password itself has that text.
- A reference that is not valid, such as `${` without a closing brace, is an
  error when the file is loaded.
- A variable that is not defined fails the test that uses it, and the message
  names the variable. Other tests are not affected.

An empty password is the same as no password. The password is ignored when the
document does not need one. The wrong password fails with a message that the
password is incorrect. The password is never shown in the output, the --log
file, or the results files.

A password written in the configuration file is plain text. To keep a secret
out of the file, use a reference, and set the variable from the secrets of the
build system.

## Metadata

Each rule has a `field`, one of Title, Author, Subject, Keywords, Creator,
or Producer (the case matters), and `contains` (text, compared exactly) or
`matches` (a .NET regular expression), or both. A field that is not set, or
not in that list, fails every rule.

## Text

The text is extracted in reading order, the order in which a person reads the
page, not the order in which the producer drew it. A tagged PDF is read in the
order and paragraphs of its structure, and a page without a usable structure is
read in the order found from the layout of the page. A page with two columns
reads as the whole first column followed by the whole second column. The
headers, footers, and page numbers of a page are included. The lines of a
paragraph that wraps are joined with a single space, so a phrase that wraps
across two lines still matches as one phrase, and a rule cannot match a line
break inside a paragraph. A word that is hyphenated across a line break is
joined again by the PDF library, so `under-` followed by `standing` reads
`understanding`. A compound word that happens to break at its own hyphen keeps
the hyphen (`well-` followed by `known` reads `well-known`), and a break between
letters and digits or between digits is joined without a space (`ISO-` followed
by `9001` reads `ISO-9001`, and `10-` followed by `20` reads `10-20`). The text
of each page is on its own lines, and the pages are joined with a line break.

Only text that the PDF stores as text is found: a scanned page has none, unless
the scan has an invisible text layer.

A page with more text than the tool can analyze fully gives a warning that names
the page. The text rules still run, on the text that was read, so their results
may be partial. The warning does not change the exit code.
