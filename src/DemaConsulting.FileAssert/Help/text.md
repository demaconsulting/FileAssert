---
title: Text assertions
summary: Check that a file contains, lacks, or matches text or a regular expression.
aliases:
  - contains
  - regex
  - matches
tags:
  - reference
order: 4
see-also:
  - configuration
  - pdf
  - zip
examples:
  - name: rules
    kind: source
    language: yaml
    save-as: text.yaml
    description: Text rules of every kind, in two tests.
    content: |
      tests:
        - name: Report
          files:
            - pattern: report.md
              text:
                - contains: 'Status: Passed'
                - does-not-contain: TODO
                - matches: '(?m)^Version: \d+\.\d+\.\d+'
        - name: Draft
          tags:
            - strict
          files:
            - pattern: report.md
              text:
                - does-not-contain-regex: 'Version: \d'
  - name: check
    kind: command
    language: shell
    description: Run the test Report. Exits 0 when every rule passes.
    content: '{{tool}} --config text.yaml Report'
  - name: forbidden
    kind: command
    language: shell
    description: Run the tests tagged strict. The report has a version, so this exits 1.
    content: '{{tool}} --config text.yaml strict'
    exit: 1
    expect: 'matches forbidden pattern'
  - name: two-keys
    kind: source
    language: yaml
    save-as: two-keys.yaml
    description: A rule item with two keys, which is an error.
    content: |
      tests:
        - name: Report
          files:
            - pattern: report.md
              text:
                - contains: 'Status: Passed'
                  matches: 'Version: \d'
  - name: two-keys-run
    kind: command
    language: shell
    description: Run it. A rule with more than one key is an error. Exits 1.
    content: '{{tool}} --config two-keys.yaml'
    exit: 1
    expect: 'Rule must specify only one key'
---
A `text` block is a list of rules. Every matching file is read as UTF-8
text and checked against every rule (full file: [[#rules]]):

- contains: The file contains the text.
- does-not-contain: The file does not contain the text.
- matches: The file has a match for the regular expression.
- does-not-contain-regex: The file has no match for the regular expression.

```shell
{{tool}} --config text.yaml Report
```

Text is compared exactly: the case matters, and nothing is trimmed. The
same rules check the text of PDF pages ([[pdf]]) and of the entries of zip
archives ([[zip]]).

## Regular expressions

Regular expressions use the .NET syntax and can match anywhere in the
file. `^` and `$` are the start and the end of the whole file, unless the
expression starts with `(?m)`, which makes them match at every line. Write
expressions in single quotes in YAML, so that `\d` stays as it is. An
expression that takes longer than 10 seconds on a file, such as one with
nested repeats on text built to defeat it, fails that rule with `could not be
evaluated`; the other rules and files are still checked.

A file is read in full up to a fixed limit of 64 MiB, which no setting changes. A larger file fails with `could not be
read as text: The text content exceeds the fixed limit of 67,108,864 bytes`; no rule is applied to part of a file.

## One key per rule

Give every rule its own list item. An item with more than one of contains,
does-not-contain, matches, and does-not-contain-regex is an error that
names the keys, and the run exits 1 (example: [[#two-keys-run]]). The same
holds for the rules in `pdf` ([[pdf]]) and in zip archives ([[zip]]).

## Nothing to check

A `text` block needs at least one rule: `text:` with no value, or `text: []`,
is an error that names the section and its position, and so is a rule item
with no key. A value must not be an empty string: `contains: ""` and
`matches: ""` are always true and `does-not-contain: ""` is always false, so
each is an error, `Empty value for 'KEY' in PATH (line N, column N)`. A value
of only blanks (`contains: " "`) is a text to look for and is accepted.
