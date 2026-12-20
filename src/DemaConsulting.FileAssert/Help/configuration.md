---
title: Configuration file
summary: 'The YAML test suite: tests, tags, file patterns, counts, and sizes.'
aliases:
  - config
  - format
  - suite
  - tests
tags:
  - reference
order: 3
see-also:
  - getting-started
  - troubleshooting
examples:
  - name: sample
    kind: source
    language: yaml
    save-as: fileassert.yaml
    description: A test suite with two tests, counts, sizes, and content checks.
    content: |
      tests:
        - name: Documentation
          tags:
            - docs
          files:
            - pattern: report.md
              count: 1
              min-size: 10
              text:
                - contains: 'Status: Passed'
            - pattern: '**/*.tmp'
              max: 0
        - name: Package
          tags:
            - release
          files:
            - pattern: app.json
              count: 1
              json:
                - query: version
                  count: 1
  - name: run
    kind: command
    language: shell
    description: Run the test suite. Exits 0 when every assertion passes.
    content: '{{tool}} --config fileassert.yaml'
  - name: size-limit
    kind: source
    language: yaml
    save-as: strict.yaml
    description: A test suite with a size limit that the report exceeds.
    content: |
      tests:
        - name: Small
          files:
            - pattern: report.md
              max-size: 10
  - name: too-large
    kind: command
    language: shell
    description: Run it. The failure names the file and its size. Exits 1.
    content: '{{tool}} --config strict.yaml'
    exit: 1
    expect: 'exceeds the maximum 10 bytes'
  - name: no-match
    kind: source
    language: yaml
    save-as: no-match.yaml
    description: A test suite whose pattern, without min, max, or count, matches no file.
    content: |
      tests:
        - name: Logs
          files:
            - pattern: 'logs/*.log'
  - name: no-match-run
    kind: command
    language: shell
    description: Run it. A pattern that matches nothing is an error. Exits 1.
    content: '{{tool}} --config no-match.yaml'
    exit: 1
    expect: 'matched no files'
  - name: unknown-key
    kind: source
    language: yaml
    save-as: unknown-key.yaml
    description: A test suite with a misspelled key, szie for min-size.
    content: |
      tests:
        - name: Report
          files:
            - pattern: report.md
              count: 1
              szie: 10
  - name: unknown-key-run
    kind: command
    language: shell
    description: Run it. An unknown key is an error, with a suggestion. Exits 1.
    content: '{{tool}} --config unknown-key.yaml'
    exit: 1
    expect: "Unknown key 'szie'"
  - name: empty-section
    kind: source
    language: yaml
    save-as: empty-section.yaml
    description: A test suite with a text section that has no rules.
    content: |
      tests:
        - name: Report
          files:
            - pattern: report.md
              count: 1
              text:
  - name: empty-section-run
    kind: command
    language: shell
    description: Run it. A section with nothing in it is an error, with its position. Exits 1.
    content: '{{tool}} --config empty-section.yaml'
    exit: 1
    expect: "Empty section 'text'"
---
A test suite is a YAML file with one key, `tests`, which holds a list of
tests. Each test has a `name` and a list of `files` entries; each entry has
a `pattern` and the checks that the matching files must pass (full file:
[[#sample]]). Run it with --config:

```shell
{{tool}} --config fileassert.yaml
```

## Keys

- name: Required. The name of the test, which a filter can select. One line, with no control characters.
- description: Optional. Why the test exists; shown when it fails ([[descriptions]]). Tests only.
- tags: A list of tags, which a filter can also select.
- files: The list of file entries of the test.
- pattern: Required in a file entry. A glob, such as `docs/**/*.md`.
- min, max, count: At least, at most, or exactly this many files match. Default: at least one.
- min-size, max-size: The size limits of every matching file, in bytes.

## Content checks

A file entry can also check the content of each matching file:

- text: Text and regular expressions ([[text]]).
- xml, html: XPath queries ([[xml-html]]).
- json, yaml: Dot-separated paths ([[json-yaml]]).
- pdf: Metadata, pages, and text ([[pdf]]).
- zip: The entries of an archive ([[zip]]).

A test fails when any of its checks fails, and --results writes one result
per test.

## Patterns

A pattern is relative to the folder of the configuration file; one leading
`/` means that folder (`/a.txt` is `a.txt`). `..` beyond it selects nothing.
An absolute, UNC, or drive path (`//h/x`, `C:x`) is an error. Links in the
folder are followed. `*`
matches in one folder, `**` any number of folders, `?` one character, and
`[a-c]` a set. The case does not matter, and a `\` is read as `/`. An
invalid pattern is an error.

## Counts

min, max, and count are checked in that order. The first that fails
reports the number of matches and skips the other checks of the entry.

An entry that has none of min, max, and count means `min: 1`: a pattern
that matches no file is an error, `Error: pattern 'GLOB' in test 'NAME'
matched no files` (example: [[#no-match]]). Any of the three replaces that default. To say
that no file may match, write `count: 0` or `max: 0`; `min: 0` accepts any
number of files. A pattern inside a `zip` block follows the same rule, and
its message ends with `in 'ARCHIVE'` ([[zip]]).

## Nothing checked

A run that checks nothing is an error and exits 1:

- A file without a `tests` key, an empty `tests` list, or an empty file.
- A test without `files`, or with an empty `files` list.
- A filter that selects no test: each name or tag filter that matches no
  test is reported as `Error: no test matches 'FILTER'`, and the tests that
  other filters select still run.
- A missing .fileassert.yaml when --config is not given ([[command-line]]).
- A query that matches nothing and has none of count, min, and max
  ([[xml-html]], [[json-yaml]]).
- A section, key, or list item with nothing in it (see *Empty sections*).
- A `pdf` block with no check ([[pdf]]).

## Unknown keys

An unknown key is an error at any depth of the file, including the top
level, so a misspelled key such as `szie` cannot silently skip a check.
Every problem in the file is reported, in file order, up to 20, then
`Error: ... and N more` counts the rest (example: [[#unknown-key-run]]).
The run exits 1. A line gives the key, its path, its position, and the
closest known key, or says what to do when none is close:

```text
Error: Unknown key 'szie' in tests[0].files[0] (line 6, column 9) - did you mean 'min-size'?
Error: Unknown key 'note' in tests[0] (line 4, column 5) - remove it or turn it into a comment
```

A control character in a key is shown escaped (`\n`).

The check runs before the checks for nothing to run (above), so a misspelled
`tests` is an unknown key. Invalid YAML shows only its own error. A text rule
with more than one key is an error as well ([[text]]).

## Empty sections

A block or list written with nothing in it (`text:`, `pdf: {}`, `xml: []`), a
key with no value (`min-size:`), and an empty list item check nothing, and
the tool cannot tell them from a key that was left out. Each is an error that
exits 1 and names its path and position, ahead of the checks for nothing to
run (example: [[#empty-section-run]]):

```text
Error: Empty section 'text' in tests[0].files[0] (line 6, column 9) - it would check nothing; add a check or remove it
```

The other forms are `Key 'min-size' in PATH has no value (line N, column N)`,
`Empty item in PATH[N] (line N, column N)` (also for a null or blank tag), and
`Empty value for 'KEY' in PATH (line N, column N)` for a `""` value. An empty
`tests` or `files` list keeps its own message, above.
