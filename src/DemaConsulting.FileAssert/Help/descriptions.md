---
title: Test descriptions
summary: Describe a test, and read the header that introduces each failed test.
aliases:
  - description
  - header
tags:
  - reference
order: 4
see-also:
  - configuration
  - troubleshooting
examples:
  - name: description
    kind: source
    language: yaml
    save-as: description.yaml
    description: A test with a description and a pattern that matches no file.
    content: |
      tests:
        - name: Release_Notes
          description: The release notes are generated before every release
          files:
            - pattern: release-notes.md
  - name: description-run
    kind: command
    language: shell
    description: Run it. The failed test is introduced by its name and description. Exits 1.
    content: '{{tool}} --config description.yaml'
    exit: 1
    expect: "Test 'Release_Notes' failed - description: The release notes are generated before every release"
---
A test can have a `description`, a string that says what the test shows or
why it exists (example: [[#description]]). Only a test has one; on a file
entry it is an unknown key. The description can span several lines, in any
YAML string form, including the `|` and `>` block scalars. A blank
description (`description: ""`) is an error with its position, like any blank
value, and `description:` with no value is an error too.

## The failure header

Every failed test, with or without a description, is introduced once, before
its first error line, by one header line. A passing test prints none. A test
with a description:

```text
Test 'Release_Notes' failed - description: The release notes are generated before every release
Error: pattern 'release-notes.md' in test 'Release_Notes' matched no files
```

A test without one is introduced by the name alone, with nothing after it:

```text
Test 'Release_Notes' failed
```

Every run of whitespace in a description, including its line breaks, is
collapsed to a single space, so the header is always one line (example:
[[#description-run]]). Any other control character or bidirectional control in
a name or description (an ANSI escape sequence, say) is written as an escape such
as `\u001B`, so the header is safe to print and to log. The name and the
one-line description are each cut at 200 characters and end with `...`; only
what is shown is cut, and a filter still matches the full name.

## What the header does not change

The header is not an error: it does not change the exit code or the error
count, and the error lines after it are the same as without it. It follows
--silent and --log like the failed assertion it introduces. In a --results
file (TRX or JUnit) it is the first line of the failure message of the test;
the format of the file does not change. The description does not select
tests: use `tags` for that ([[configuration]]).
