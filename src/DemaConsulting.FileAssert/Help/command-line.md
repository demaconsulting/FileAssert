---
title: Command-line options
summary: Every option and argument, and the order in which a run handles them.
aliases:
  - options
  - flags
  - usage
  - arguments
tags:
  - reference
order: 2
see-also:
  - configuration
  - self-validation
examples:
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text. It ends with a pointer to this help.
    content: '{{tool}} --help'
    expect: "Run '{{tool}} help' for topics and examples."
  - name: suite
    kind: source
    language: yaml
    save-as: suite.yaml
    description: A test suite with two tests and their tags.
    content: |
      tests:
        - name: Report
          tags:
            - docs
            - smoke
          files:
            - pattern: report.md
              count: 1
              text:
                - contains: 'Version: '
        - name: Data
          tags:
            - data
          files:
            - pattern: '*.json'
              min: 1
            - pattern: '**/*.tmp'
              max: 0
  - name: filter
    kind: command
    language: shell
    description: Run only the tests whose name or one of whose tags is smoke.
    content: '{{tool}} --config suite.yaml smoke'
  - name: results
    kind: command
    language: shell
    description: Also write the outcome of every test as a TRX file.
    content: '{{tool}} --config suite.yaml --results results.trx'
  - name: silent-log
    kind: command
    language: shell
    description: Hide the console output and keep it in a log file.
    content: '{{tool}} --silent --log output.log --config suite.yaml'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown option is an error, printed even with --silent. Exits 1.
    content: '{{tool}} --silent --unknown'
    exit: 1
    expect: "Error: Unsupported argument '--unknown'"
---
Options start with `-` and may come in any order. Every other argument is a
filter: the name or a tag of the tests to run. Common runs:

```shell
{{tool}} --config suite.yaml
{{tool}} --config suite.yaml smoke
{{tool}} --config suite.yaml --results results.trx
```

## Options

- -v, --version: Print only the version.
- -?, -h, --help: Print the short usage text.
- --config FILE: The test suite to run; default .fileassert.yaml.
- --results FILE, --result FILE: Write the test outcomes as .trx or .xml.
- --silent: Hide console output. Failures still set exit code 1.
- --log FILE: Also write the output to a file. A log from an earlier run is replaced, and a missing folder is
  created.
- --validate: Run the self-tests ([[self-validation]]).
- --depth N: First heading level of the --validate report, 1 to 6; default 1.

## Order

The tool checks all arguments first, so an unknown option or a missing
value is an error even with --version. With valid arguments, --version
prints only the version and skips everything else. Otherwise the tool
prints a banner, then handles the first of --help, --validate, or the test
suite. A passing suite prints nothing more; every failed assertion prints
one line, and the tool exits 1.

## Filters

`{{tool}} --config suite.yaml smoke` runs only the tests named or tagged
`smoke`; the case does not matter (full file: [[#suite]]). With several
filters a test runs when it matches any of them. A filter that matches no
test name or tag is an error: `Error: no test matches 'FILTER'`, reported
for each such filter, and the run exits 1. The tests that the other
filters select still run.

## Configuration file

When .fileassert.yaml is missing and --config is not given, the tool
reports `Error: No configuration file found at '.fileassert.yaml'`, with a
hint to create one or to use --config, and exits 1. A file that --config
names must exist as well, or the run fails with exit code 1. A suite with
no test is an error too ([[configuration]]).

## Results

--results writes one result per test that ran, passed or failed: .trx
writes a TRX file and .xml a JUnit file. A failed test carries the messages
of its failed assertions, also with --silent. Any other extension is an error
after the tests ran. A missing folder of the file is created, and the file is
written in one step, so a reader never sees a partly written file.

## Errors

An unknown option, an option without its value (another option in its
place counts as missing), a --depth outside 1 to 6, or a log file that
cannot be opened prints `Error: ...` and exits 1 (example:
[[#unknown-option]]). These errors are found before --silent and --log
take effect, so they are always printed and never logged; so is a test
suite that is not valid YAML or that has no test, and a test without
files. A test suite with an unknown key or with a text rule that has more
than one key is rejected the same way, as soon as the file is read
([[configuration]]). Errors found later, such as a failed assertion, a pattern that
matches no file, a filter that selects no test, a missing default
configuration file, or a results file that cannot be written, follow
--silent and --log, and also exit 1.

## Help

help is a command, not an option, and must be the first argument. --silent
and --log do not apply to it, and an unknown topic exits 2. To select a
test or tag named help, put another argument first, as in
`{{tool}} --config suite.yaml help`.
