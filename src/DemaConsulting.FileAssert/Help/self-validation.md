---
title: Self-validation
summary: Prove that the installed tool works, and save the evidence as test results.
aliases:
  - validate
  - validation
tags:
  - reference
order: 10
see-also:
  - command-line
examples:
  - name: run
    kind: command
    language: shell
    description: Run the self-tests. Prints one line per test and exits 0 when all pass.
    content: '{{tool}} --validate'
    expect: 'Failed: 0'
  - name: trx
    kind: command
    language: shell
    description: Also write the results as a TRX file.
    content: '{{tool}} --validate --results validation.trx'
    expect: 'Results written to validation.trx'
  - name: junit
    kind: command
    language: shell
    description: Write the results as JUnit XML instead.
    content: '{{tool}} --validate --results validation.xml'
  - name: depth
    kind: command
    language: shell
    description: Start the report at heading level 2 to embed it in a larger document.
    content: '{{tool}} --validate --depth 2'
    expect: '## DEMA Consulting FileAssert'
  - name: bad-extension
    kind: command
    language: shell
    description: Any other extension is an error. Exits 1.
    content: '{{tool}} --validate --results validation.txt'
    exit: 1
    expect: 'Unsupported results file format'
---
--validate runs a short set of tests of the tool itself in temporary
folders, so a regulated project can show that the installed version works
on its build machine. It reads no configuration file. Add --results to
record the outcome:

```shell
{{tool}} --validate
{{tool}} --validate --results validation.trx
```

Each test prints one line, marked `Passed`, or `Failed` with a reason, and
the report ends with `Total Tests`, `Passed`, and `Failed` lines. The exit
code is 0 only when every test passes.

## Report

After the banner, the report is Markdown. It starts with a heading and a
table of the tool version, machine name, operating system, .NET runtime,
and time stamp.
--depth N sets the level of the first heading, 1 to 6 (example:
[[#depth]]).

## Results file

The extension of --results FILE chooses the format: .trx writes a Visual
Studio TRX file and .xml writes JUnit XML, both readable by CI test-report
tasks. Any other extension is an error after the tests ran (example:
[[#bad-extension]]). A missing folder of the file is created, and the file is
written in one step, so a reader never sees a partly written file.

## Evidence

The tests have stable names, such as `FileAssert_VersionDisplay` and
`FileAssert_Pdf`, so a requirements file can list them as the tests that
prove the tool works in its environment. There is one test for each kind
of check: file, text, XML, HTML, YAML, JSON, PDF, and zip. Five more tests
prove that the tool fails when nothing was checked: a pattern that matches
no file, a query that matches nothing, an empty test suite, a filter that
selects no test, and a missing configuration file. Three further tests prove
that the tool rejects configuration that it would otherwise ignore: an
unknown key, a text rule with more than one key, and a section written with
nothing in it.
