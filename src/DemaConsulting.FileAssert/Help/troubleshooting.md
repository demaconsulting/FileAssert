---
title: Troubleshooting
summary: Error messages, checks that pass silently, and fixes for common mistakes.
aliases:
  - errors
  - problems
  - faq
tags:
  - troubleshooting
order: 11
see-also:
  - configuration
  - command-line
examples:
  - name: missing-config
    kind: command
    language: shell
    description: A file that --config names must exist. Exits 1.
    content: '{{tool}} --config missing.yaml'
    exit: 1
    expect: "Configuration file not found: 'missing.yaml'"
  - name: typo
    kind: source
    language: yaml
    save-as: broken.yaml
    description: A test suite with two misspelled keys, counts and contain.
    content: |
      tests:
        - name: Report
          files:
            - pattern: report.md
              counts: 1
              text:
                - contain: Passed
  - name: typo-run
    kind: command
    language: shell
    description: Run it. The first unknown key is an error, with a suggestion. Exits 1.
    content: '{{tool}} --config broken.yaml'
    exit: 1
    expect: "Unknown key 'counts'"
  - name: namespace
    kind: source
    language: yaml
    save-as: ns.yaml
    description: An XML query that ignores the namespace of an SVG file.
    content: |
      tests:
        - name: Diagram
          files:
            - pattern: diagram.svg
              xml:
                - query: //rect
                  min: 1
  - name: namespace-run
    kind: command
    language: shell
    description: Run it. The query selects no element. Exits 1.
    content: '{{tool}} --config ns.yaml'
    exit: 1
    expect: 'returned 0 result(s)'
  - name: empty-key
    kind: source
    language: yaml
    save-as: empty-key.yaml
    description: A test suite with a key that has no value, min-size.
    content: |
      tests:
        - name: Report
          files:
            - pattern: report.md
              min-size:
  - name: empty-key-run
    kind: command
    language: shell
    description: Run it. A key with no value is an error, with its position. Exits 1.
    content: '{{tool}} --config empty-key.yaml'
    exit: 1
    expect: "Key 'min-size'"
  - name: no-match
    kind: command
    language: shell
    description: A filter that matches no test is an error. Exits 1.
    content: '{{tool}} --config ns.yaml nightly'
    exit: 1
    expect: "no test matches 'nightly'"
---
Find the message you see, then apply the fix below it.

- `No configuration file found` with exit code 1: --config was not given and the current folder has no
  .fileassert.yaml. Check the folder that the build runs in, or name the file with --config.
- `Configuration file not found: 'FILE'`: The file that --config names does not exist (example:
  [[#missing-config]]).
- `Error: pattern 'GLOB' in test 'NAME' matched no files`: The pattern matches no file and its entry has no min,
  max, or count, which means `min: 1`. Fix the pattern, or write `count: 0` or `max: 0` when no file is expected
  ([[configuration]]). In a `zip` block the message ends with `in 'ARCHIVE'`.
- `Error: no test matches 'FILTER'`: No test has that name or tag.
- `Error: Invalid pattern 'GLOB' in test 'NAME': ...`: The pattern is not a valid glob, such as `**.txt`, or is an
  absolute or UNC path.
- `Error: Configuration must specify at least one test under 'tests:'`: The file has no `tests` key, an empty list,
  or no content.
- `Error: Test 'NAME' must specify at least one entry under 'files:'`: The test has no `files` or an empty list.
- `Error: Unsupported argument 'X'`: An unknown or misspelled option.
- `Error: --log requires a filename argument`: An option that needs a value was last or was followed by another option.
- `Error: Unknown key 'KEY' in PATH (line N, column N)`, with `- did you mean 'KEY'?` when a known key is close: The
  file has a key that is not part of the configuration, such as a misspelled `counts` (example: [[#typo]]). Only the
  first unknown key is reported, so fix it and run again.
- `Error: Rule must specify only one key, but specifies 'A' and 'B'`: A text rule has more than one of `contains`,
  `does-not-contain`, `matches`, and `does-not-contain-regex`. Write one rule item per check ([[text]]).
- `File 'FILE' query 'QUERY' matched nothing`: A query has none of count, min, and max, which means `min: 1`, and it
  matches nothing. Fix the query, or write `count: 0` or `max: 0` when no match is expected ([[xml-html]]).
- `Error: Empty section 'KEY' in PATH`, `Error: Key 'KEY' in PATH has no value`, or `Error: Empty item in PATH`, each
  with `(line N, column N)`: A block, key, or list item is written with nothing in it (example: [[#empty-key]]). Add
  the check, give the value, or remove it.
- `Error: PDF assertion must specify at least one check`: A `pdf` block has no check; a `password` is not one ([[pdf]]).
- `Error: Empty value for 'KEY' in PATH (line N, column N)`: A string such as a test `name`, a `pattern`, a `query`,
  or a text rule value is written as `""` or only blanks ([[configuration]]).
- `Error: Test must specify a name`, `Error: File assertion must specify a pattern`, or `Error: Rule must specify`:
  A test without `name`, an entry without `pattern`, or a text rule without a known key.
- `Error:` then a YAML message and `(line N, column N)`: Invalid YAML 1.2: indentation, `yes` for a boolean (use
  `true`), a tag such as `!custom`, a repeated key, two `---` documents, or nesting over 64 levels. Quote values that
  start with `*`.
- `Pattern 'GLOB' matched N file(s), but expected ...`: The number of matching files is wrong. Patterns are relative
  to the folder of the configuration file.
- `returned 0 result(s)` for an XML query: The document has a default namespace, such as SVG; use `local-name()`
  ([[xml-html]]).
- `encrypted and requires a password` for a PDF document: The document needs a user password. Set the `password`
  option of the `pdf` block ([[pdf]]).
- `encrypted and the password is incorrect` for a PDF document: The `password` is not the password of the document.
- `environment variable 'NAME' is not defined` for a PDF password: The password refers to a variable that the run does
  not have. Set it, for example from a CI secret.
- `malformed environment variable reference` after `Error:`: The `password` has a `${` that is not a valid reference.
  Write `$${` for the literal text `${`.

The messages above that start with `Error:` are printed even with --silent
and are not written to the --log file, except `Error: pattern`, `Error: no
test matches`, and `Error: No configuration file found`: they follow
--silent and --log like a failed assertion. Every message above comes with
exit code 1.

## No results file on a configuration error

When the configuration cannot be loaded, FileAssert writes no --results file:
it prints the error, exits 1, and adds no pseudo test result.
The exit code and the console error are the failure signal; a pipeline that
continues after a failure must handle the missing file.

## Other mistakes

Regular expressions need single quotes in YAML: in double quotes a
backslash starts an escape, and an unknown escape such as `"\d"` is a YAML
error.

help as the first argument is the help command, so it runs no tests; put
another argument first to select a test named help.
