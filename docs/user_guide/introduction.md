# Introduction

This guide describes how to install, configure, and use FileAssert.

## Purpose

FileAssert is a .NET CLI tool for asserting file properties using YAML-defined test suites. It validates
files against acceptance criteria such as size constraints, content requirements, and pattern matching,
enabling automated file validation in CI/CD pipelines and regulated environments.

The workflow below shows how FileAssert is used: write a YAML test suite, run the `fileassert` command
locally or in a CI pipeline, and use the exit code and results files to gate the build and record evidence.

![FileAssert workflow: write a YAML test suite, run fileassert, get an exit code, console report and
TRX or JUnit results, then use them as a CI gate, in test reports and as compliance evidence](workflow.svg)

## Scope

This user guide covers:

- Installation instructions
- Running file assertion tests
- The built-in `fileassert help` command
- YAML test file format and acceptance criteria
- Breaking changes since the earlier release 0.6.1
- Command-line options reference
- Practical examples for various scenarios

## References

- [DemaConsulting.FileAssert releases](https://github.com/demaconsulting/FileAssert/releases)
- [Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance)

# Continuous Compliance

This tool follows the
[Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) methodology, which ensures
compliance evidence is generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix is
  auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and YamlLint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build

# Installation

FileAssert requires the .NET 10 SDK or later. Install the tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.FileAssert
```

# Usage

## Display Version

Display the tool version:

```bash
fileassert --version
```

## Display Help

Display usage information:

```bash
fileassert --help
```

The usage information ends with a pointer to the built-in help.

## Built-in Help

The `help` command prints help topics that explain each task with worked examples, for people and
for AI agents that have only the installed tool. List the topics, then print one with its examples:

```bash
fileassert help
fileassert help getting-started
```

Add `--search <words>` to find a topic, `--example <name>` to print one example of a topic, and
`--json` to get any help answer as JSON. `help` is a command, not an option: it must be the first
argument, and `--silent` and `--log` do not apply to it. It exits with code 0 on success, and with
code 2 after printing a hint for an unknown topic or a wrong help argument. To run a test or tag
named `help`, put another argument first, for example `fileassert --config tests.yaml help`.

## Running Tests

Run file assertion tests from the default `.fileassert.yaml` file:

```bash
fileassert
```

Run tests from a specific file:

```bash
fileassert --config tests.yaml
```

Run only tests matching specific names or tags:

```bash
fileassert smoke release
```

A name or tag that matches no test is an error (`Error: no test matches 'smoke'`) with exit code 1, so a
misspelled filter cannot pass without running anything. The tests that the other filters select still run. When
`.fileassert.yaml` does not exist and `--config` is not given, the tool reports
`No configuration file found at '.fileassert.yaml'` and exits with code 1.

Write results to a TRX file:

```bash
fileassert --results results.trx
```

Write results to a JUnit XML file:

```bash
fileassert --results results.xml
```

A failed test carries the reason it failed in the results file: the message of the failed assertion
appears in the `<Output>` of the TRX result and in the `message` of the JUnit `<failure>`, so a CI test
report shows the cause without the log. The message begins with the failure header of the test (see
*Test Descriptions*), which carries the description of the test when it has one. The messages are recorded even
with `--silent`, and the exit code is the same as without a results file.

FileAssert writes no results file when the configuration cannot be loaded (a missing file, invalid YAML, an unknown
key, or an empty section, for example): it prints the error to the console and exits with code 1, and it does not
add a pseudo test result in its place. The exit code and the console error are the failure signal, so a pipeline
that continues after a failed step, to publish the results for example, has to handle a missing results file.

## Self-Validation

Self-validation produces a report demonstrating that FileAssert is functioning correctly. This is useful in
regulated industries where tool validation evidence is required.

### Running Validation

To perform self-validation:

```bash
fileassert --validate
```

To save validation results to a file:

```bash
fileassert --validate --results results.trx
```

The results file format is determined by the file extension: `.trx` for TRX (MSTest) format,
or `.xml` for JUnit format. The folder of the results file is created when it does not exist.
On validation failure the tool exits with a non-zero exit code.

### Validation Report

The validation report contains the tool version, machine name, operating system version,
.NET runtime version, timestamp, and test results.

Example validation report:

```text
# DEMA Consulting FileAssert

| Information    | Value                                              |
| :------------- | :------------------------------------------------- |
| Tool Version   | <version>                                          |
| Machine Name   | <machine-name>                                     |
| OS Version     | <os-version>                                       |
| DotNet Runtime | <dotnet-runtime-version>                           |
| Time Stamp     | <timestamp> UTC                                    |

✓ FileAssert_VersionDisplay - Passed
✓ FileAssert_HelpDisplay - Passed
✓ FileAssert_Results - Passed
✓ FileAssert_File - Passed
✓ FileAssert_Text - Passed
✓ FileAssert_Html - Passed
✓ FileAssert_Xml - Passed
✓ FileAssert_Yaml - Passed
✓ FileAssert_Json - Passed
✓ FileAssert_Pdf - Passed
✓ FileAssert_Zip - Passed
✓ FileAssert_NoMatchingFiles - Passed
✓ FileAssert_NoMatchingQuery - Passed
✓ FileAssert_EmptySuite - Passed
✓ FileAssert_NoMatchingTest - Passed
✓ FileAssert_MissingConfig - Passed
✓ FileAssert_UnknownKey - Passed
✓ FileAssert_MultiKeyRule - Passed
✓ FileAssert_EmptySection - Passed
✓ FileAssert_TestDescription - Passed

Total Tests: 20
Passed: 20
Failed: 0
```

### Validation Tests

Each test proves specific functionality works correctly:

- **`FileAssert_VersionDisplay`** - `--version` outputs a valid version string.
- **`FileAssert_HelpDisplay`** - `--help` outputs usage and options information.
- **`FileAssert_Results`** - `--results` generates test results with pass and fail outcomes.
- **`FileAssert_File`** - `--config` verifies file-existence via glob pattern.
- **`FileAssert_Text`** - `--config` verifies file content with contains assertions.
- **`FileAssert_Html`** - `--config` verifies HTML XPath assertions.
- **`FileAssert_Xml`** - `--config` verifies XML XPath assertions.
- **`FileAssert_Yaml`** - `--config` verifies YAML key-path assertions.
- **`FileAssert_Json`** - `--config` verifies JSON key-path assertions.
- **`FileAssert_Pdf`** - `--config` verifies PDF metadata and text assertions.
- **`FileAssert_Zip`** - `--config` verifies zip archive entry assertions.
- **`FileAssert_NoMatchingFiles`** - a pattern that matches no file, at the top level or inside a zip archive, is
  reported as an error, and `count: 0` still passes.
- **`FileAssert_NoMatchingQuery`** - an XML query that declares none of `count`, `min`, and `max` and matches nothing
  is reported as an error that names the query, and `count: 0` still passes.
- **`FileAssert_EmptySuite`** - an empty `tests` list, a test without `files`, and a file without a `tests` key are
  reported as errors.
- **`FileAssert_NoMatchingTest`** - a filter that selects no test is reported as an error.
- **`FileAssert_MissingConfig`** - a missing default `.fileassert.yaml` is reported as an error.
- **`FileAssert_UnknownKey`** - unknown keys, in a file entry or at the top level, are reported as errors, every one
  of them, each with its path, its line and column, and a suggestion or the advice to remove the key or turn it
  into a comment.
- **`FileAssert_MultiKeyRule`** - a text rule with more than one key is reported as an error that names the keys.
- **`FileAssert_EmptySection`** - a section written with no value, such as `text:`, or as `{}`, such as `pdf: {}`,
  is reported as an error with its path, its line and column.
- **`FileAssert_TestDescription`** - a failed test is introduced by one header line,
  `Test '<name>' failed - description: <description>` when it has a description and `Test '<name>' failed` when it has
  none, and a passing test has no header.

## Silent Mode

Suppress console output:

```bash
fileassert --silent
```

## Logging

Write output to a log file:

```bash
fileassert --log output.log
```

The folder of the log file is created when it does not exist, for example with
`--log artifacts/logs/fileassert.log`. A log from an earlier run is replaced when the file is opened (it is never
appended to), and each message is written to the file as soon as it is printed, so the log is complete even when
the run ends abnormally. A link or hard link at the log path is replaced by the new file and never written
through, so the file it pointed to keeps its content. On Windows, a log that is open cannot be read by a program
that does not share the file until the run ends.

The `--results` file is treated the same way for the folder and for links, and it is written in one step: the
text is written to a temporary file beside it and renamed over it, so a CI step that collects the results sees
either the previous file or the complete new one, and a crash never leaves a partly written file. The content is
flushed to disk before the replacement, and on Linux and macOS the folder that holds the file is flushed after it, so
the replacement itself also survives a power loss or an operating-system crash there. The name of the `--log` file
is flushed the same way when it is created; the log's content is handed to the file message by message, as above.

## Error Handling

Argument errors, such as an unknown option or an option without its value, print `Error: ...`
to standard error and exit with code 1. Another option of the tool given in place of a value
counts as a missing value, so `fileassert --log --silent` reports
`Error: --log requires a filename argument` instead of creating a log file named `--silent`.

Argument errors, and a log file that cannot be opened, are found before `--silent` and `--log` take effect, so they are
always printed and never logged. The same applies to a configuration file that is not valid YAML, that misses a required
key, that has an unknown key, that has a text rule with more than one key, that has a section, key, or list item with
nothing in it, that defines no test, or that has a test without `files`: the tool prints `Error: ...` and exits with
code 1. A configuration with several schema problems (unknown keys, sections with nothing in them) prints one `Error:`
line for each problem, in the order of the file, at most 20 of them, then `Error: ... and N more`; only a YAML syntax
error is printed alone, because the parser cannot go on past it, and so is a text rule with more than one key, which is
found after those checks and reported without a position (see *Unknown Keys, Empty Sections, and Rules with Several
Keys*). Text of the file or the command line that an error
echoes (a key, a pattern, a test name, a filter) is shown with line breaks, tabs, other control characters, and
invisible format characters (bidirectional controls, zero-width characters, the byte order mark) written as escapes
such as `\n` and `\u001B`, and a text longer than 200 characters is cut and ended with `...`, so each problem is
exactly one short `Error:` line. The bound is 512 characters for a file path and 80 for a name that a YAML or PDF
message echoes (a repeated key, an alias, an environment variable in a PDF `password`, a signature field, a PDF/A
level, a results file extension). A malformed environment variable reference in
a PDF `password` (see *PDF Passwords*) is reported the same way. Errors found later, such as a failed assertion, a
pattern that matches no file (`Error: pattern '<pattern>' in test '<name>' matched no files`), a filter that selects no
test (`Error: no test matches '<filter>'`), a missing default configuration file
(`No configuration file found at '.fileassert.yaml'. ...`), or a results file that cannot be written, follow
`--silent` and `--log`: they are hidden from the console by `--silent`, written to the log file by `--log`, and still
give exit code 1. The failure header of a failed test (see *Test Descriptions*) follows `--silent` and `--log` in the
same way, and it is not an error: it does not change the exit code.

When the configuration cannot be loaded, no `--results` file is written (see *Running Tests*): the error on the
console and exit code 1 are the signal.

A warning, such as a PDF page with too much text to analyze fully, is printed to standard error
with a `Warning:` prefix. It follows `--silent` and `--log` too, and it never changes the exit code.

### Damaged and Hostile Files

A problem with one file fails only the test that checks it. The run goes on with the next file and the next
test, the results file (`--results`) is still written, and the exit code is 1 at the end. A damaged or hostile
file can therefore never stop the tool from checking everything else, and never makes it crash.

| Condition | Outcome |
| -------------------------------------------------- | --------------------------------------------------------------- |
| A file cannot be read (I/O error, access denied, damaged entry) | The test fails; the message names file and reason |
| A file is not valid XML, HTML, JSON, YAML, PDF, or zip | The test fails with `could not be parsed as ...` |
| A YAML file is nested over 64 levels or expands too many aliases | The test fails for that file, with the reason |
| A YAML file repeats a key or holds a control character | The test fails for that file, with the reason |
| A file or archive is over a fixed limit (size, nesting, zip bomb) | The test fails; the message names the limit |
| A query does not select elements or nodes, such as `count(//a)` | The test fails for that query; others run |
| A regular expression rule takes longer than 10 seconds | The test fails for that rule; the other rules run |
| An unexpected internal error while a file is checked | The test fails with `failed unexpectedly`; report it |
| A configuration problem (bad YAML, unknown key, bad pattern) | `Error: ...`, exit code 1, nothing runs |
| Anything else that reaches the top of the program | `Error: Unexpected error: ...`, exit code 1 |

The messages are `must select elements` (XML), `is not a valid XPath expression that selects nodes` (HTML),
`could not be evaluated: the regular expression timed out` (a rule), and `failed unexpectedly` (an internal error).

XML files are read with their document type declaration (`DOCTYPE`) ignored. A document that has one, such as an
XHTML page, a property list, or an SVG file, is accepted and queried as usual. Entities that the declaration
defines are never expanded, and no external DTD or resource is ever fetched. A document that refers to an entity
that only its declaration defines therefore fails as `could not be parsed as an XML document`.

### Fixed Limits

A file can be far larger, deeper, or more expanded than any real file, and a parser turns a small input into a very
large structure. A zip archive of a few kilobytes can hold gigabytes (a *zip bomb*), and an XML document nested
100,000 levels deep takes a parser minutes. FileAssert therefore reads every file within the fixed limits below.
The limits are **not configurable**: no key and no option changes them, so a configuration cannot switch the
protection off, and they are counted on the bytes actually read, never on a size that a file or an archive claims.

| Limit | Value | Applies to |
| ------------------------------- | ---------------------- | ------------------------------------------------------- |
| Text and JSON content | 64 MiB (67,108,864 bytes) | The bytes read for a `text:` or `json:` check |
| XML, HTML, and YAML content | 16 MiB (16,777,216 bytes) | The bytes read for an `xml:`, `html:`, or `yaml:` check |
| PDF file | 256 MiB (268,435,456 bytes) | The bytes read for a `pdf:` check, on disk or as a zip entry |
| XML and HTML nesting | 1,000 levels | Elements nested inside one another |
| Entries of a zip archive | 500,000 | The count the archive announces, checked before its directory is read |
| Central directory of a zip archive | 128 MiB (134,217,728 bytes) | The directory size the archive announces |
| Expanded size of a zip archive | 8 GiB (8,589,934,592 bytes) | All the bytes read from the entries of one archive |
| Nested zip archive | 256 MiB (268,435,456 bytes) | A zip inside a zip, which is held in memory |
| JSON nesting | 64 levels | The limit of the JSON parser |
| YAML nesting | 64 levels | Mappings and sequences nested inside one another; a deeper document fails the file |
| YAML alias expansion | 100,000 nodes | The nodes that aliases expand to; a document beyond it fails the file |
| Regular expression rule | 10 seconds | The time one rule may take on one file |

A file or archive over a limit fails only its own test, the run goes on, and the message names the limit and its
value, for example `could not be read as text: The text content exceeds the fixed limit of 67,108,864 bytes`,
`could not be read: The PDF file exceeds the fixed limit of 268,435,456 bytes`,
`could not be parsed as an XML document: The XML document is nested deeper than the fixed limit of 1,000 levels`, or
`could not be read as a zip archive: The zip archive holds 500,001 entries, more than the fixed limit of 500,000
entries`. A file is never cut short: no rule or query is evaluated on part of a file. For an archive, the 8 GiB
budget counts the bytes that the checks read, so a check of an archive stops with `exceeds the fixed limit` once the
archive has expanded that far.

The two YAML limits apply to the configuration as well as to the files that a `yaml:` block checks, and a document
beyond either fails with the reason and the position, for example `Error: The maximum nesting depth of 64 has been
exceeded. (line 1, column 65)` for the configuration. In a configuration, a file entry costs 5 levels and each nested
`zip` block 3 more (its mapping, its `files` list, and the entry), so a configuration can nest 19 `zip` blocks, and
a 20th is refused. The aliases of a YAML file expand only within the bound: an *alias bomb*, a few kilobytes of aliases
that refer to aliases and expand to billions of nodes, fails its file in milliseconds instead of using all the memory.

The limits are far above any configuration, log, report, or package that is asserted in practice. The memory that a
parser needs for a document near its limit (a tree is many times larger than the file) is not separately capped, and the
PDF library applies its own limits to a PDF file within the 256 MiB limit. Before an archive is opened, the entry count
and central directory size that it announces are checked against the limits above (ZIP64 archives included), so an
archive that announces more is refused without its list of entries being read; a nested archive is bounded by the 256
MiB limit.

# FileAssert YAML Format

The tests file (`.fileassert.yaml` by default) defines one or more named tests. Each test specifies a
set of files using a glob pattern, an optional description, optional tags for filtering, and one or more acceptance
criteria. The file is read as YAML 1.2 (see *YAML Version*).

```yaml
# .fileassert.yaml
tests:
  - name: TestProject_BinariesExist
    description: "Application binaries exist"
    tags: [smoke, release]
    files:
      - pattern: "bin/**/*.exe"
        count: 1
      - pattern: "bin/**/*.dll"
        min: 1

  - name: TestProject_ConfigValid
    description: "Config file size is reasonable"
    tags: [config]
    files:
      - pattern: "config/settings.json"
        min-size: 10
        max-size: 1048576
        text:
          - contains: '"ConnectionStrings"'
          - does-not-contain: "password123"

  - name: TestProject_LogsValid
    description: "Log files match expected pattern"
    tags: [logs]
    files:
      - pattern: "logs/*.log"
        text:
          - matches: "\\d{4}-\\d{2}-\\d{2}"
          - does-not-contain-regex: "FATAL|CRITICAL"

  - name: TestProject_ReportValid
    description: "PDF report meets requirements"
    tags: [report]
    files:
      - pattern: "output/report.pdf"
        pdf:
          metadata:
            - field: "Title"
              contains: "Annual Report"
          pages:
            min: 1
            max: 100
          text:
            - contains: "Executive Summary"

  - name: TestProject_XmlConfigValid
    description: "XML configuration has required elements"
    tags: [config]
    files:
      - pattern: "config/settings.xml"
        xml:
          - query: "//configuration/setting"
            min: 1

  - name: TestProject_HtmlValid
    description: "HTML document has required structure"
    tags: [web]
    files:
      - pattern: "docs/index.html"
        html:
          - query: "//head/title"
            count: 1

  - name: TestProject_AppYamlConfigValid
    description: "Application YAML config has required keys"
    tags: [config]
    files:
      - pattern: "config/appsettings.yaml"
        yaml:
          - query: "server.host"
            count: 1

  - name: TestProject_AppJsonConfigValid
    description: "Application JSON config has required keys"
    tags: [config]
    files:
      - pattern: "config/appsettings.json"
        json:
          - query: "ConnectionStrings"
            count: 1

  - name: TestProject_PackageValid
    description: "Distribution zip contains required entries with full assertion suite"
    tags: [package]
    files:
      - pattern: "output/package.zip"
        zip:
          files:
            - pattern: 'lib/net8.0/MyLib.dll'
              min: 1
              max: 1
            - pattern: 'lib/**/*.dll'
              min: 1
            - pattern: 'LICENSE'
              min: 1
              text:
                - contains: "MIT License"
```

## Test Descriptions

A test can have an optional `description`: a string that says what the test shows or why it exists. Only a test has
one; on a file entry or any other block it is an unknown key (see *Unknown Keys, Empty Sections, and Rules with
Several Keys*). The description can be written in any YAML string form, plain, quoted, or as a `|` or `>` block
scalar, and can span several lines. A blank description (`description: ""` or only blanks) is an error with its
position, like any blank value, and `description:` with no value is an error too:

```text
Error: Empty value for 'description' in tests[0] (line 3, column 5) - give it a value or remove it
Error: Key 'description' in tests[0] has no value (line 3, column 5) - give it a value or remove it
```

Every test that fails is introduced by one header line, written once for the test and before its first error line.
The header names the test and, when the test has a description, the description. The error lines themselves are
reported as usual. A test with a description:

```text
Test 'PrintMark_BuildNotesPdf' failed - description: Build Notes PDF was generated by PrintMark
File 'docs/generated/FileAssert Build Notes.pdf' does not contain expected text 'Dependency Report'
File 'docs/generated/FileAssert Build Notes.pdf' does not contain expected text 'Shipped Components'
```

A failed test without a description is introduced by its name alone: no separator, no placeholder, and no empty line:

```text
Test 'PrintMark_BuildNotesPdf' failed
File 'docs/generated/FileAssert Build Notes.pdf' does not contain expected text 'Dependency Report'
```

A passing test prints no header. Every run of whitespace in a description, including its line breaks, is collapsed
to a single space, so the header is always one line, however the description is written. Any other control character
or bidirectional control in a name or description (such as an ANSI escape sequence) is written as an escape like
`\u001B`, so the header is safe to print and to log. The name and the one-line description are each cut after 200
characters and end with `...`, so a very long one cannot flood the log; only what is shown is cut, and a filter still
matches the full name. The name of a test is not
collapsed; it must already be one line, so a name with a line break or another control character (a `|` block scalar,
or `"a\nb"`) is an error with its position, and the name is not echoed:

```text
Error: Test name in tests[0] (line 2, column 5) must be a single line without control characters
```

Write the name on one line (`|-` and `>-` write a block scalar without its final line break).

The header is not an error: it is not counted as one and never changes the exit code. It follows `--silent` and
`--log` like the failed assertions it introduces (hidden from the console by `--silent`, written to the log file by
`--log`). It is the first line of the failure message of the test in the `--results` file; the format of the TRX
and JUnit files does not change. The description does not select tests: use `tags` for that.

## YAML Version

FileAssert reads the configuration file, and the files that a `yaml:` block checks, as **YAML 1.2** (the Core
schema). Earlier versions of FileAssert read YAML 1.1, so a configuration that relied on a YAML 1.1 reading can now
be an error. This is a **breaking change**; each difference below is either an error with a line and a column or a
count that is the same as before, never a silent change of meaning.

| Written | Earlier versions (YAML 1.1) | Now (YAML 1.2) |
| ------- | --------------------------- | -------------- |
| `tagged: yes` (or `no`, `on`, `off`, `y`, `n`) | A boolean | An error; write `true` or `false` |
| `min: 010` | Octal 8 | The decimal number 10 |
| `min: abc` or `min: 1.5` | A type error | An error that names the value |
| `min: 0x1F`, `0o17`, or `1_000` | A number | An error: a number is plain decimal digits |
| `tagged: 'true'` or `min: "3"` (quoted) | A boolean or a number | An error: write it plain |
| `tagged: !!str true` or `min: !!str 3` | A boolean or a number | An error: a tag never converts a value |
| `tagged: TRUE`, `min: +3`, `min: !!int 3` | A boolean or a number | Accepted: plain, with no tag or the matching one |
| A tag such as `!custom` or `!!timestamp` | An error | An error that names the tag |
| A tag that does not fit: `!!int abc`, `!!null x` | The tag was ignored | An error at the tagged node |
| `<<: *a` (a merge key) | Expanded | An unknown key, never expanded |
| `*a: value` as a key | The alias `a`, then a colon | The alias named `a:`; write `*a : value` |
| A second document after `---` in the configuration | An error | An error at the second document |
| A NUL or other control character in a YAML file | Accepted | The file fails to parse |
| Nesting over 64 levels, or over 100,000 alias nodes | The limit of the parser | An error (see *Fixed Limits*) |

The errors name the problem and its position, for example:

```text
Error: Value of 'tagged' in tests[0].files[0].pdf (line 6, column 19) must be plain true or false - YAML 1.2 reads no quoted, tagged, or other spelling (such as yes, 0x10, or 1_000)
Error: Value of 'min' in tests[0].files[0] (line 5, column 14) must be a plain decimal integer, such as 3 - YAML 1.2 reads no quoted, tagged, or other spelling (such as yes, 0x10, or 1_000)
Error: Unknown tag '!custom' in tests[0].name (line 2, column 11) - remove the tag
Error: The tag 'tag:yaml.org,2002:int' in tests[0].files[0].pattern (line 4, column 18) does not match the value - a tag never converts a value; remove the tag or write a value of that type
Error: The configuration holds more than one YAML document (line 5, column 1)
```

What stays the same:

- The tags of the YAML 1.2 Core schema (`!!str`, `!!int`, `!!float`, `!!bool`, `!!null`, `!!seq`, `!!map`) are accepted
  in the configuration when they match the value they are written on (`!!int 5`, `!!str 5`, `!!seq` on a list), and
  `!!null` still makes an empty value. A number or flag key (`min`, `max`, `count`, `min-size`, `max-size`, `pdfua`,
  `tagged`, `valid`, and the other `true` or `false` keys) is read only as plain decimal digits or one of `true`,
  `True`, `TRUE`, `false`, `False`, `FALSE`, with no tag or the matching `!!int` or `!!bool` tag. In a file that a
  `yaml:` block checks a tag is data: a tagged node counts like an untagged one, and `yes` and `no` are ordinary text.
- A key that a mapping repeats is an error with its position: `Error: Duplicate key name (line 3, column 5)` in the
  configuration, and in a YAML file under test `could not be parsed as a YAML document: Duplicate key a (line 3,
  column 1)`. A repeated key in any document of a file with several documents fails the file, not only one in the
  first.
- A `yaml:` query counts exactly as before: the first document of the file is queried, a later document must still
  be valid YAML, and a sequence counts its items. The `yaml:` failure message now carries the reason and the position
  of every kind of parse failure, not only of a document that is nested too deeply.
- YAML merge keys (`<<`) are not supported; they are an ordinary key, and in the configuration an unknown key.

To move a configuration to this version, write booleans as `true` and `false`, remove tags, keep one document in the
file, and put a space before the colon after an alias key. The error message tells where each problem is.

## Glob Patterns

The `pattern` of a file entry selects files with a glob. The pattern is relative to the folder of the
configuration file, not to the current folder, and it cannot lexically leave that folder (see below). The same
rules apply to the `pattern` of an entry in a `zip:` block, which is relative to the archive. A pattern is
compared with the names of the files, so it needs no file to exist to be valid.

| Syntax | Meaning | Example |
| ------ | ------- | ------- |
| `*` | Any characters within one folder level | `*.txt` matches `a.txt`, not `sub/a.txt` |
| `**` | A whole segment: any number of folders, none included | `**/*.dll` matches `a.dll`, `bin/a.dll` |
| `?` | Exactly one character | `?.txt` matches `a.txt`, not `ab.txt` |
| `[abc]`, `[a-c]`, `[!abc]` | One of a set or range, or not of a set | `[ab].txt` matches `a.txt`, `b.txt` |
| `[?]`, `[[]` | A literal `?` or `[` | `[?].txt` matches the file `?.txt` |
| `sub/`, `sub/**` | The files under `sub` | `docs/` matches `docs/a.md`, `docs/x/b.md` |
| `\` | Read as `/`, so a Windows-style pattern works | `bin\**\*.dll` |

- **Case is ignored on every operating system**, so one configuration selects the same files on Windows,
  Linux, and macOS: `README.MD` matches `readme.md`.
- **Names that start with a dot are matched** by `*`, `**`, and `?`, so `**/*` includes `.git/config`. The
  Windows hidden attribute is not read.
- **Braces and `!` are ordinary characters**: `{a,b}.txt` selects only a file literally named `{a,b}.txt`,
  and there is no exclusion syntax.
- **Only files match.** A folder is never a match, and an empty folder is invisible.
- `.` and `..` inside a pattern are collapsed (`sub/../a.txt` is `a.txt`), and repeated slashes are one slash.
  A pattern that starts with `..` matches nothing, because only the files that are listed below the
  configuration folder are candidates, so a pattern cannot name a file elsewhere by its path.
- **A single leading `/` (or `\`) anchors the pattern at the base folder.** It is a compatibility form, not an
  absolute path: `/a.txt` is `a.txt` and `/sub/a.txt` is `sub/a.txt`, both relative to the configuration folder
  (or to the archive). So `/tmp/a.txt` selects `tmp/a.txt` below the configuration folder and nothing outside it.
- **Absolute and UNC patterns are errors.** Two or more leading separators (`//server/share/x`,
  `\\server\share\x`, `///x`) and a drive prefix, which is a letter followed by a colon (`C:\x`, `C:/x`, and the
  drive-relative `C:x`), are rejected on every operating system with
  `Error: Invalid pattern 'P' in test 'T': absolute and UNC paths are not supported; patterns are relative to the configuration folder`
  and exit code 1.
- The matched files are checked in ordinal order of their paths, so the order of messages is the same on every
  run.
- A **malformed pattern** is an error when the file is read: `**` inside a name (`**.txt`), a `[` that is not
  closed (`[a.txt`), or a `..` after a wildcard (`**/../a.txt`). The message names the pattern and the test,
  such as
  `Error: Invalid pattern '**.txt' in test 'Docs': Pattern '**.txt' is not a valid glob pattern; write '**' only as a whole segment.`
  It is reported for every test, even one that a name or tag filter would not run, and the tool exits with
  code 1 before any test runs.
- A pattern that holds a **lone surrogate or a Unicode noncharacter** (U+FFFE, U+FFFF, U+FDD0 to U+FDEF, and the
  last two code points of every plane) is an error of the same kind, on every operating system:
  `Error: Invalid pattern 'P' in test 'T': a pattern must not contain a lone surrogate or a noncharacter (U+FFFE at position 2)`.
  A file or archive entry whose *name* holds such a character is still matched by a wildcard: for the comparison it
  is read with U+FFFD in place of that character.

Matching is done in memory on the list of files below the configuration folder, which is listed with the
operating system as before. **Links are followed like any other entry**: a symbolic link or a junction inside
the folder lists the files it points to, even when they are outside the folder, so a link can make a file
outside the configuration folder visible to a pattern and to the checks. This is by design: the configuration
is written by you and FileAssert is a trusted tool, so it does not restrict what a link inside your folder
reaches. Only the pattern text is confined, because it cannot name a path outside the folder. A link that
points back into its own folder (a cycle) below the configuration folder is not detected.

An archive can store one name more than once, or store two names that differ only in the separator
(`a/b.txt` and `a\b.txt`). FileAssert keeps every such entry: each one is counted and checked on its own,
a warning names the archive and the name, and messages show `a/b.txt (occurrence 2 of 2)` to tell them apart.

### Differences from Earlier Versions

Earlier versions used a different glob library. These patterns now mean something else, or are now errors; the
`pattern` of a file entry that uses none of them selects the same files as before. Check any configuration
that does.

| Pattern | Earlier versions | Now |
| ------- | ---------------- | --- |
| `?.txt`, `*.t?t` | `?` was an ordinary character | `?` matches one character |
| `[ab].txt`, `[a-z]*` | `[` and `]` were ordinary | A character class; `[[]` is a literal `[` |
| `**.txt`, `s**/z.txt` | Accepted, `**` acting like `*` | An error: write `**/*.txt`, `s*/z.txt` |
| `sub//z.txt` | Empty segment matched any folder | One slash: `sub/z.txt` |
| `sub/../a.txt` | An error from the first run | Collapsed to `a.txt` |
| `**/../a.txt`, `x/*/../y` | An error from the first run | An error when the file is read |
| `C:a.txt`, `C:\a.txt`, `//h/s/a.txt` | Matched nothing, or an error on Windows | An error on every OS |
| `/a.txt` | Read as `a.txt` | Unchanged: anchored at the base folder |
| Invalid pattern in a skipped test | Not noticed | An error when the file is read |
| Zip entry `x/../y.txt` or `a\b.txt` | Listed cleaned, then failed to open | Reported and opened as stored |
| Zip names `a/b.txt` and `a\b.txt` | The second was dropped | Both entries, with a warning |

The order in which the files of one pattern are checked is now ordinal; before, it was the order the file
system listed them, which was not specified.

## What Counts as Checked

A run that checks nothing is an error, not a pass. The tool reports these cases and exits with code 1:

| Situation | Message |
| ------------------------------------------------- | ------------------------------------------------------------ |
| Pattern matches no file, no `count`/`min`/`max` | `Error: pattern '<pattern>' in test '<name>' matched no files` |
| The same inside a `zip:` block | the same message, ending with ` in '<archive>'` |
| No `tests` key, empty `tests`, or empty file | `Error: Configuration must specify at least one test under 'tests:'` |
| A test without `files`, or empty `files` | `Error: Test '<name>' must specify at least one entry under 'files:'` |
| A name or tag filter that selects no test | `Error: no test matches '<filter>'` |
| A query that matches nothing, no `count`/`min`/`max` | `File '<file>' query '<query>' matched nothing (...)` |
| A section, key, or item with nothing in it | `Error: Empty section '<key>' in <path> (line <n>, column <n>) ...` |
| A `pdf` block with no check | `Error: PDF assertion must specify at least one check, such as 'pages' ...` |
| A text rule with an empty string as value | `Error: Empty value for '<key>' in <path> (line <n>, column <n>) ...` |
| No `--config` and no `.fileassert.yaml` | `No configuration file found at '.fileassert.yaml'. ...` |

A file entry that declares none of `count`, `min`, and `max` means `min: 1`. Declaring any of the three
replaces that default, so an expected absence is written as `count: 0` or `max: 0`, and `min: 0` accepts any
number of files, including none. `pattern: "logs/*.log"` above therefore needs at least one log file; write
`count: 0` to require that there is none. Entries inside a `zip:` block follow the same rule.

A query in an `xml`, `html`, `json`, or `yaml` block follows the same rule: a query that declares none of `count`,
`min`, and `max` means `min: 1`, so a query that matches nothing is an error that names the file and the query,
such as `File 'data.xml' query '//missing' matched nothing (a query that declares none of count, min, or max must
match at least once)`. Declaring any of the three replaces that default, so `count: 0` or `max: 0` states that
no match is expected and `min: 0` accepts any number of matches, including none. An empty JSON array counts 0
matches, and so does an empty YAML file, so a bare query fails on them too. The message is a failure of the
test, so it reaches the `--results` file like any other failed assertion.

Each filter is checked on its own: when `fileassert smoke typo` is run and only `smoke` selects tests, the
tool reports `Error: no test matches 'typo'`, still runs the `smoke` tests, and exits with code 1. A pattern
that matches no file marks its test as failed in the `--results` file, and the other tests still run.
There is no option to turn these checks off.

## Unknown Keys, Empty Sections, and Rules with Several Keys

Configuration that the tool would otherwise ignore is an error too, so a misspelled key cannot silently skip a
check. The tool prints `Error: ...` and exits with code 1 for each of these:

- **An unknown key, at any depth of the file, including the top level.** The message gives the unknown key, its path
  from the top of the file, its position, and the closest known key when there is one. A key that matches no known
  key is told to be removed or turned into a comment:

  ```text
  Error: Unknown key 'szie' in tests[0].files[0] (line 7, column 9) - did you mean 'min-size'?
  Error: Unknown key 'teests' at the top level (line 1, column 1) - did you mean 'tests'?
  Error: Unknown key 'mincount' in tests[0].files[0] (line 5, column 9) - remove it or turn it into a comment
  ```

  The check covers every block of the format: tests, file entries, `text` rules, `pdf` and its sub-blocks, `xml`,
  `html`, `json`, `yaml`, and `zip` blocks at any nesting depth. Every problem of the file is reported, in the order
  of the file and one `Error:` line each, so one run shows everything to fix. At most 20 problems are listed; when
  there are more, a last line `Error: ... and N more` counts the others, and fixing the listed ones shows the rest.
  Names are case-sensitive; the suggestion ignores case and reads `_` as `-`.
  A key that is written for another tool is an unknown key: remove it or turn it into a comment. A test accepts
  a `description` (see *Test Descriptions*), but a file entry or any other block does not. YAML merge keys (`<<`)
  are never expanded: `<<` is reported as an unknown key.
- **An unknown tag, a tag that does not match its value, a number or flag that is not written plain, or a key that
  is written twice.** A YAML tag that is not one of the seven tags of YAML 1.2 (`!!str`, `!!int`, `!!float`, `!!bool`,
  `!!null`, `!!seq`, `!!map`) would be ignored and the value read as plain text; a Core tag on a value that is not of
  that type (`!!int abc`, `!!bool yes`, `!!null x`, `!!seq` on a mapping) would convert or hide the value; a number
  or flag key written with another spelling (`0x1F`, `1_000`, `yes`), quoted, or with another tag (`!!str true`) is
  not YAML 1.2; and the first of two equal keys in a mapping would be lost. All are errors with their position (see
  *YAML Version*):

  ```text
  Error: Unknown tag '!custom' in tests[0].name (line 2, column 11) - remove the tag
  Error: The tag 'tag:yaml.org,2002:int' in tests[0].files[0].pattern (line 4, column 18) does not match the value - a tag never converts a value; remove the tag or write a value of that type
  Error: Value of 'min' in tests[0].files[0] (line 5, column 14) must be a plain decimal integer, such as 3 - YAML 1.2 reads no quoted, tagged, or other spelling (such as yes, 0x10, or 1_000)
  Error: Duplicate key name (line 3, column 5)
  ```

  An unknown key does not hide a tag in its value: both are reported.
- **A text rule with more than one key.** An item of a `text` list (including `pdf.text` and the `text` list of a
  zip entry) must have exactly one of `contains`, `does-not-contain`, `matches`, and `does-not-contain-regex`. The
  message names the keys, for example `Error: Rule must specify only one key, but specifies 'contains' and
  'matches'`; write one list item per check. This rule is checked after the unknown key and empty section checks, so
  its message has no path, line, or column, only the first such rule is reported, and it is shown alone: the
  problems above come first, and this one appears once they are fixed. The `pdf.metadata[]` rules are not affected: a
  rule with `field`, `contains`, and `matches` checks both.
- **A section, key, or list item written with nothing in it.** A block or list such as `text`, `xml`, `pdf`,
  `pages`, or `zip` written with no value (`text:`), as `[]`, or as `{}` would check nothing, and the tool cannot
  tell it from a key that was left out. It is reported with its path and its position, and so is a scalar key with
  no value (`min-size:`, or `~` or `null`) and a list item that is empty:

  ```text
  Error: Empty section 'text' in tests[0].files[0] (line 6, column 9) - it would check nothing; add a check or remove it
  Error: Key 'min-size' in tests[0].files[0] has no value (line 6, column 9) - give it a value or remove it
  Error: Empty item in tests[0].files[0].text[1] (line 8, column 12) - add a check or remove it
  ```

  The `tests` and `files` lists keep their own messages (see *What Counts as Checked*), and a `tags` list may be
  absent or empty, because tags are not checks. A null tag is an error, because no filter can select it:
  `Error: Empty item in tests[0].tags[0] (line 3, column 12) - give it a value or remove it`, and so is a blank tag
  (`''` or `' '`).
- **A quoted empty or blank string where a value is required.** A quoted empty string (`""`) is a value to YAML,
  but one that could never be meaningful: `contains: ""` and `matches: ""` are always true and
  `does-not-contain: ""` is always false. It is reported with the key, its path, and its position, like the other
  problems:

  ```text
  Error: Empty value for 'contains' in tests[0].files[0].text[0] (line 7, column 13) - give it a value or remove it
  ```

  The same message covers the `name` of a test, the `pattern` of a file entry or zip entry, the `query` of an
  `xml`, `html`, `json`, or `yaml` entry, the `field` of a `pdf.metadata[]` rule, and the `min` and `max` of
  `pdf.version` and the `pdfa` of `pdf.conformance`; for those a value of only blanks is rejected too. A text rule
  value (`contains`, `does-not-contain`, `matches`, `does-not-contain-regex`) and the `contains` and `matches` of
  a `pdf.metadata[]` rule are rejected only when empty, because a value of only blanks (`contains: " "`) is a text
  to look for. The `pdf.password` accepts any value, including an empty one, which is the empty user password.
  A test `name` must also be a single line without control characters (see *Test Descriptions*).
- **A `pdf` block that checks nothing.** A `pdf` block needs at least one check: `metadata`, `pages`, `text`,
  `signatures`, or one of the document checks. A block with only a `password` opens the file but checks nothing, so
  it is an error, `Error: PDF assertion must specify at least one check, such as 'pages', 'metadata', 'text', or
  'well-formed'`. A `pages` block needs `min` or `max`, and a `metadata` or `text` list needs at least one rule.

The unknown key check and the empty section check run in one pass, so every problem of the two kinds in the file is
reported, in the order of the file. They run before the checks for a run that checks nothing, so a file whose only key
is the misspelled `teests` is reported as an unknown key, not as a missing `tests` list. A YAML syntax error stops the
parser, so it is the only error shown for such a file. There is no option to ignore unknown keys or empty sections.

## Acceptance Criteria Reference

| Criterion | Description |
| ----------------------------------- | ------------------------------------------------------------- |
| `count` | Exact number of files matching the pattern |
| `min` | Minimum number of files matching the pattern (at least 1 when none of `count`, `min`, `max` is given) |
| `max` | Maximum number of files matching the pattern |
| `min-size` | Minimum file size in bytes |
| `max-size` | Maximum file size in bytes |
| `text:` | Text content assertions block |
| `text[].contains` | File must contain the specified text |
| `text[].does-not-contain` | File must not contain the specified text |
| `text[].matches` | File must match the specified regular expression |
| `text[].does-not-contain-regex` | File must not match the specified regular expression |
| `pdf:` | PDF document assertions (fails if file is not a valid PDF, or needs a password that is not given) |
| `pdf.password` | Password that opens a PDF document that needs one; may contain `${NAME}` references |
| `pdf.metadata[].field` | PDF metadata field name (Title, Author, Subject, Keywords, Creator, Producer, Language) |
| `pdf.metadata[].contains` | PDF metadata field must contain the specified text |
| `pdf.metadata[].matches` | PDF metadata field must match the regular expression |
| `pdf.pages.min` | Minimum number of pages in the PDF document |
| `pdf.pages.max` | Maximum number of pages in the PDF document |
| `pdf.text[].contains` | PDF body text (in reading order) must contain the specified text |
| `pdf.text[].does-not-contain` | PDF body text must not contain the specified text |
| `pdf.text[].matches` | PDF body text must match the specified regular expression |
| `pdf.text[].does-not-contain-regex` | PDF body text must not match the specified regular expression |
| `pdf.version.min` | Lowest PDF version, written as text such as `"1.4"` |
| `pdf.version.max` | Highest PDF version, written as text such as `"2.0"` |
| `pdf.tagged` | `true`: the document is a tagged PDF; `false`: it is not |
| `pdf.encrypted` | `true`: the document is encrypted; `false`: it is not |
| `pdf.conformance.pdfa` | PDF/A part (1 to 4) with an optional level, such as `3b`, that the document claims |
| `pdf.conformance.pdfua` | PDF/UA part (1 or 2) that the document claims |
| `pdf.pdfa-clean` | `true`: the PDF/A-3 problem check finds no problem; `false`: it finds at least one |
| `pdf.pdfua-clean` | `true`: the PDF/UA problem check finds no error; `false`: it finds at least one |
| `pdf.attachments.min` | Minimum number of attachments (embedded files) |
| `pdf.attachments.max` | Maximum number of attachments |
| `pdf.bookmarks.min` | Minimum number of bookmarks, at every level |
| `pdf.bookmarks.max` | Maximum number of bookmarks, at every level |
| `pdf.form-fields.min` | Minimum number of form fields that hold a value |
| `pdf.form-fields.max` | Maximum number of form fields that hold a value |
| `pdf.well-formed` | `true`: the document needed no repair and has no error in its pages |
| `pdf.text-complete` | `true`: no page has too much text to analyze or characters that cannot be mapped |
| `pdf.hidden-text` | `false`: the document has no hidden text; `true`: it has some |
| `pdf.signatures.count.min` | Minimum number of signatures (document timestamps included) |
| `pdf.signatures.count.max` | Maximum number of signatures (document timestamps included) |
| `pdf.signatures.valid` | `true`: there is a signature and every signature is intact |
| `pdf.signatures.trusted` | `true`: there is a signature and every signature is intact and trusted |
| `pdf.signatures.covers-whole-file` | `true`: a signature covers the whole file |
| `xml:` | XML document assertions (fails if file is not valid XML) |
| `xml[].query` | XPath expression selecting nodes |
| `xml[].count` | Exact number of matched XML nodes (0 states that no match is expected) |
| `xml[].min` | Minimum number of matched XML nodes (at least 1 when none of `count`, `min`, `max` is given) |
| `xml[].max` | Maximum number of matched XML nodes |
| `html:` | HTML document assertions (fails if file is not valid HTML) |
| `html[].query` | XPath expression selecting nodes |
| `html[].count` | Exact number of matched HTML nodes (0 states that no match is expected) |
| `html[].min` | Minimum number of matched HTML nodes (at least 1 when none of `count`, `min`, `max` is given) |
| `html[].max` | Maximum number of matched HTML nodes |
| `yaml:` | YAML document assertions (fails if file is not valid YAML) |
| `yaml[].query` | Dot-notation path selecting YAML nodes (e.g. `server.host`) |
| `yaml[].count` | Exact number of matched YAML nodes (0 states that no match is expected) |
| `yaml[].min` | Minimum number of matched YAML nodes (at least 1 when none of `count`, `min`, `max` is given) |
| `yaml[].max` | Maximum number of matched YAML nodes |
| `json:` | JSON document assertions (fails if file is not valid JSON) |
| `json[].query` | Dot-notation path selecting JSON nodes (e.g. `app.version`) |
| `json[].count` | Exact number of matched JSON nodes (0 states that no match is expected) |
| `json[].min` | Minimum number of matched JSON nodes (at least 1 when none of `count`, `min`, `max` is given) |
| `json[].max` | Maximum number of matched JSON nodes |
| `zip:` | Zip archive assertions (fails if file is not a valid zip) |
| `zip.files[].pattern` | Glob pattern selecting zip archive entry names (see *Glob Patterns*) |
| `zip.files[].count` | Exact number of matching zip entries |
| `zip.files[].min` | Minimum number of matching zip entries (at least 1 when none of `count`, `min`, `max` is given) |
| `zip.files[].max` | Maximum number of matching zip entries |
| `zip.files[].min-size` | Minimum size in bytes of each matching zip entry |
| `zip.files[].max-size` | Maximum size in bytes of each matching zip entry |
| `zip.files[].text` | Text content assertions applied to each matching zip entry |
| `zip.files[].pdf` | PDF assertions applied to each matching zip entry |
| `zip.files[].xml` | XML assertions applied to each matching zip entry |
| `zip.files[].html` | HTML assertions applied to each matching zip entry |
| `zip.files[].yaml` | YAML assertions applied to each matching zip entry |
| `zip.files[].json` | JSON assertions applied to each matching zip entry |
| `zip.files[].zip` | Nested zip assertions (zip-in-zip) |

## PDF Body Text

The `pdf.text` rules are checked against the body text of the PDF document in reading order: the
order in which a person reads the page, not the order in which the producer drew the text. A tagged
PDF is read in the order and paragraphs of its structure, and a page without a usable structure is
read in the order found from the layout of the page. A page with two columns reads as the whole
first column followed by the whole second column, and the header, footer, and page number text of a
page is included. The lines of a paragraph that wraps are joined with a single space, so a phrase
that wraps across two lines still matches as one phrase. A word that is hyphenated across a line
break is joined again by the PDF library, so `under-` followed by `standing` reads `understanding`.
A compound word that happens to break at its own hyphen keeps the hyphen (`well-` followed by
`known` reads `well-known`), and a break between letters and digits or between digits is joined
without a space (`ISO-` followed by `9001` reads `ISO-9001`, and `10-` followed by `20` reads
`10-20`). The pages are joined with line breaks. Only text that the PDF stores as text is found.

A page with more text than the tool can analyze fully gives a warning that names the page, for
example `Warning: File 'report.pdf' PDF page(s) 3 contain too much text to analyze fully, so text
rule results may be partial`. The text rules still run, on the text that was read, so a rule such
as `does-not-contain` may pass because the text it names was beyond the limit. A warning does not
change the exit code; `--silent` hides it from the console and `--log` records it.

A PDF document that has only an owner password (it restricts printing or copying but opens without
a password) is read normally. A PDF document that needs a user password to open is covered in the
next section.

## PDF Document Checks

Besides the metadata, the page count, and the body text, a `pdf:` block can check properties of the
document as a whole. Every key is optional: a key that is not written is not checked, but a `pdf:` block needs
at least one check of some kind, and a value that
is not valid is a configuration error that is reported when the file is loaded (`Error: ...`, exit
code 1). The key names are written with hyphens, as in `form-fields`; a misspelled key is an error
(see *Unknown Keys, Empty Sections, and Rules with Several Keys*).

```yaml
tests:
  - name: Archive copy
    files:
      - pattern: "output/report.pdf"
        count: 1
        pdf:
          version: { min: "1.7", max: "2.0" }
          tagged: true
          encrypted: false
          conformance: { pdfa: "3b", pdfua: 1 }
          attachments: { max: 0 }
          bookmarks: { min: 1 }
          form-fields: { max: 0 }
          well-formed: true
          text-complete: true
          hidden-text: false
          metadata:
            - field: Language
              matches: "^en"
```

- **`version`**: `min` and `max` (at least one), written as `major.minor` text. Write the version as
  text, such as `"1.4"`; versions are compared as numbers, so `1.10` is above `1.9`. A bound that is not
  of that form, or a `min` above the `max`, is a configuration error.
- **`tagged`**: `true` requires a tagged PDF and `false` requires one that is not. A document counts as
  tagged when it has a structure tree that is marked as tagged.
- **`encrypted`**: `true` or `false`. A document that was opened with its password, and one that has only
  an owner password, are encrypted.
- **`conformance`**: the PDF/A and PDF/UA conformance that the document *claims* in its XMP metadata. The claim is only
  read; the document is not validated, so a claim does not mean the document conforms (see the next section for the
  problem checks). `pdfa` is a part from 1 to 4 optionally followed by a level (`a`, `b`, or `u`; `e` or `f` for part
  4), such as `3b`; a part alone, such as `3`, accepts any level of that part, and the case does not matter. `pdfua` is
  1 or 2. The failure message tells apart a document without XMP metadata, XMP metadata that is not well formed, a
  document that makes no such claim, and a different claim.
- **`attachments`, `bookmarks`, `form-fields`**: `min` and `max` (at least one; they must not be
  negative). Attachments are embedded files, file attachment annotations, and associated files.
  Bookmarks are counted at every level, whether or not branches are open. Form fields are the fields
  that hold a value; a group of fields is not counted. When the PDF library stops reading entries at
  its limit the count is not known, so the check fails with a message that the number could not be
  fully determined, and the bounds are not compared.
- **`well-formed`**: only `true`. The check fails when the PDF library had to repair the document or
  found an error in its pages, and the message quotes at most five of them. Warnings do not fail.
- **`text-complete`**: only `true`. The check fails for a page that has too much text to analyze fully
  or characters that cannot be mapped to text, and the message names the pages.
- **`hidden-text`**: `false` fails when the document has hidden text, and the message names the pages and the reasons;
  `true` fails when it has none. Hidden text is text that the PDF library finds invisible, for example text drawn in the
  invisible render mode (as in the text layer of a scan), in the color of the background, covered by other content, or
  too small to read (also when squeezed narrow). Text with low contrast is not counted, and neither is text whose
  visibility the PDF library cannot decide from the content alone (for example text under a soft mask). A page with too
  much text to analyze fully cannot show that there is no hidden text, so the check fails for it.

A failure while one file is checked, such as an unexpected error in the PDF library, or a metadata
`matches` expression that takes too long, fails only the test of that file: the message says that the
file could not be fully checked or that the expression could not be evaluated, and the other files are
still checked.

## PDF Conformance Problems and Digital Signatures

### PDF/A and PDF/UA problem checks

The `pdfa-clean` and `pdfua-clean` keys of a `pdf:` block run the problem checkers of the PDF
library. They look for known problems; they are *checkers, not validators*. Finding no problem does
not prove that a document conforms, because the checkers do not test everything a standard requires
(for example color spaces, glyph widths, annotation appearances, and the structure of the XMP packet).
To prove conformance, use a validator such as veraPDF.

```yaml
tests:
  - name: Archive copy
    files:
      - pattern: "output/archive.pdf"
        count: 1
        pdf:
          pdfa-clean: true
          pdfua-clean: true
```

- **`pdfa-clean`**: `true` fails when the PDF/A check finds at least one problem, and the message lists
  at most five of them and the number of further ones. `false` fails when it finds none, which is useful
  to test that a pipeline detects a bad document. The check tests PDF/A-3 (levels A, B, and U) only. A
  document whose XMP metadata claims another PDF/A part, such as `PDF/A-1B`, fails whichever value is
  written, with a message that the document cannot be validated, because neither answer would say
  anything about it. A document with no XMP metadata, or with XMP metadata that cannot be read, is not
  unsupported: the missing identification is a problem that the check reports.
- **`pdfua-clean`**: `true` fails when the PDF/UA check finds at least one error, and `false` fails when
  it finds none. A message about a page names the page by its number, starting at 1. Issues of warning
  severity may be false alarms, so they are written as warnings and never change the result. The check
  applies the rules of PDF/UA-1; for a document that claims PDF/UA-2, a warning says so.

The text of the issues comes from the document, so control characters in it are replaced by spaces.
The checks run only when a key is written, in the order `conformance`, `pdfa-clean`, `pdfua-clean`, and
an error while checking one file fails only that file.

### Digital signatures

The `signatures` block of a `pdf:` block verifies the digital signatures of the document. It needs at
least one of its keys, and it is verified only when the block is written; the file is then read a second
time for the verification. It also works for a PDF document inside a `zip:` block.

```yaml
tests:
  - name: Signed contract
    files:
      - pattern: "output/contract.pdf"
        count: 1
        pdf:
          signatures:
            count: { min: 1 }
            valid: true
            trusted: true
            covers-whole-file: true
```

- **`count`**: `min` and `max` (at least one; they must not be negative) of the signatures. Document
  timestamps are counted with the signatures. A maximum of zero asserts that a document is unsigned.
- **`valid`**: only `true`. Every signature must be intact: its byte range, digest, and signature are
  correct, and only permitted changes follow it (a change that the certification level or the field locks
  of the signature disallow makes it not intact). The message names each signature by its field name and
  quotes the reason. `valid` says nothing about who signed.
- **`trusted`**: only `true`. Every signature must be intact and its signer certificate must build a chain
  to a root that the operating system trusts. A signature that is not intact is reported as not intact; an
  intact one whose certificate is not trusted is reported with the status of its chain. A timestamp that is
  embedded in a signature and whose authority is not trusted only adds a warning; it does not change the
  verdict, which is about the signer certificate. A document timestamp is trusted only when the chain of its
  authority validates, judged at the time that the timestamp certifies.
- **`covers-whole-file`**: only `true`. A signature must cover the final bytes of the file, so nothing
  follows the last signature. The message says whether later revisions or other bytes follow it. A file
  with several signatures passes when any of them covers the whole file, because the signatures are in field
  order and not in the order of the revisions. The check does not look at the validity, so combine it with
  `valid`.

A document without a signature fails `valid`, `trusted`, and `covers-whole-file`, so these keys also
require a signature, and a pass never comes from nothing having been checked. If the PDF library could not read all
signature fields, or could not analyze all the changes that follow a signature, the result is not compared:
the failure says that it could not be fully determined.

The trust check is offline and does not depend on the network: it uses the trust store of the operating
system (the Windows certificate store, the OpenSSL trust directories on Linux, or the keychains on macOS),
does not check revocation, and does not download certificates. These consequences are by design:

- A certificate that was revoked is not detected.
- An intermediate certificate must be embedded in the signature or be in the operating system store.
- The validity period of the certificates is evaluated when the check runs, so an archived document whose
  signer certificate has expired is not trusted.
- The result can differ between machines that have different trust stores. FileAssert never installs a
  certificate into any store.

The password of the `pdf:` block also opens an encrypted document for the verification. At most five
signatures are named in a message, and the names and the messages that come from the document are shown
without control characters and with long names shortened. An error while the signatures of one file are
checked fails only that file.

## PDF Passwords

The `password` key of a `pdf:` block gives the password that opens a PDF document that needs a user
password. It also works for a PDF document inside a `zip:` block. The value is the password itself,
or text that contains references to environment variables, which are replaced when the test runs:

```yaml
tests:
  - name: "Protected report"
    files:
      - pattern: "output/report.pdf"
        count: 1
        pdf:
          password: '${PDF_PASSWORD}'
          pages:
            min: 1
          text:
            - contains: "Executive Summary"
```

The rules for the value are:

- `${NAME}` is replaced by the value of the environment variable `NAME`. A name has letters, digits,
  and underscores, and does not start with a digit. Text around a reference is kept, so
  `'prefix-${PDF_PASSWORD}'` is allowed. A `$` that is not followed by `{` is an ordinary character.
- `$${` stands for the literal text `${`, for a password that really contains those characters. The
  text is read from left to right, and a value that is substituted is not read again, so a reference
  inside the value of a variable is not replaced.
- Only the `password` key is substituted. No other value of the file refers to the environment.
- A reference that is not valid (a `${` without a closing brace, an empty name, or a character in the
  name that is not a letter, digit, or underscore) is an error when the file is loaded: the tool
  prints `Error: PDF 'password' contains a malformed environment variable reference: ...` and exits
  with code 1. The message does not repeat the password.
- A variable that is not defined fails the test that uses it, with a message such as
  `File 'report.pdf' PDF password could not be resolved because environment variable 'PDF_PASSWORD' is not defined`.
  Other tests are not affected, and a test that is allowed to match no file (`min: 0` or `count: 0`) does not need the
  variable. A variable that is defined as an empty string is substituted as an empty string.
- An empty password is the same as no password.

A PDF document that needs a password is reported in these cases:

| Situation | Message ends with |
| --------------------------------- | ------------------------------------------------------------ |
| No password given | `encrypted and requires a password; set the 'password' option of the 'pdf:' block` |
| Wrong password | `encrypted and the password is incorrect` |

The user password or the owner password of the document opens it. A password given for a document
that does not need one is ignored.

The password is a secret and is never printed. It does not appear in the console output, in the
`--log` file, or in the TRX and JUnit results files, and the help and validation output do not use it.
A password that is written in the file is plain text, readable by everyone who can read the file, so
prefer a reference and set the variable from the secret store of the build system. For example, in a
GitHub Actions workflow:

```yaml
- name: Check the PDF documents
  env:
    PDF_PASSWORD: ${{ secrets.PDF_PASSWORD }}
  run: fileassert --config .fileassert.yaml
```

Single quotes around the value are recommended, because they keep `$`, `{`, and `}` as they are in
YAML.

# Breaking Changes since 0.6.1

A configuration that passed with release 0.6.1 can fail now, and a report can change, without any change to the
files that are checked. Every change below makes the tool stricter or more exact; none is switched off by an option.
The table lists each one with what to do; the sections named in it have the detail. Run `fileassert` with the
configuration once after the upgrade: every configuration error is printed as an `Error:` line with a path and a
position, so the table is a checklist and the messages are the guide.

| Change | In 0.6.1 | Now | What to do |
| ------ | -------- | --- | ---------- |
| Pattern matches no file | Passed | Fails | `count: 0` or `min: 0` if none is expected |
| Query matches nothing | Passed | Fails | `count: 0` or `min: 0` if none is expected |
| Filter selects no test | Passed, ran nothing | Error, exit 1 | Fix the name or tag |
| Missing default `.fileassert.yaml` | Note, exit 0 | Error, exit 1 | Create it, or use `--config` |
| No tests, or a test without `files` | Passed | Error, exit 1 | Add the test or its `files` |
| Unknown or misspelled key | Ignored | Error | Fix, remove, or comment out the key |
| `description` on a test | Ignored (unknown key) | A description | Nothing; use it |
| Empty section, item, or blank value | Accepted | Error | Add a check or remove it |
| Text rule with several keys | Accepted | Error | One key per list item |
| `pdf` block with only `password` | Accepted | Error | Add a `pdf` check |
| Repeated key in a mapping | Accepted | Error | Remove the repeat |
| Test name with a line break | Accepted | Error | Write the name on one line |
| YAML 1.2 scalars | YAML 1.1 | `yes` is text | Write `true`, `false`, plain decimal digits |
| Glob `?`, `[`, errors, case, order | Different | Changed | See *Glob Patterns* |
| PDF body text | PdfPig text | Reading order | Check `pdf.text` rules |
| Input limits | None fixed | Fixed | Stay within *Fixed Limits* |

## Checks That Fail a Run That Checks Nothing

- **Zero matches.** In 0.6.1 a pattern, or an `xml`, `html`, `json`, or `yaml` query, that declared none of `count`,
  `min`, and `max` and matched nothing passed. It now fails, also inside a `zip:` block, because it means `min: 1`.
  Write `count: 0` (or `max: 0`) to require that nothing matches, or `min: 0` to accept any number. `min-size` and
  `max-size` are not a count, so a pattern with only those still means `min: 1`. See *What Counts as Checked*.
- **A filter that selects no test**, a **missing default `.fileassert.yaml`**, a **configuration without tests**, and a
  **test without `files`**. All are errors with exit code 1. In 0.6.1 the missing default file printed a note and
  exited with code 0, and a misspelled filter ran nothing and passed.
- **Unknown keys, empty sections, empty or blank values, rules with several keys, and a `pdf` block with only a
  `password`.** In 0.6.1 an unknown key was ignored, so a misspelled `min-size` checked nothing, and the others were
  accepted. Each is now an error; the unknown keys, empty sections, and empty values of one file are reported
  together, in file order, the first 20 and then a count. A rule with several keys is reported alone and has no
  position. See *Unknown Keys, Empty Sections, and Rules with Several Keys*.
- **A repeated key in a mapping** of the configuration. In 0.6.1 it was accepted without a message. A repeated key in
  a YAML file that a `yaml:` block checks fails that file, in any document of it.
- **A test name** must be a single line without control characters, because a name is echoed in every message. In
  0.6.1 a name with a line break (a `|` block scalar, `"a\nb"`) was accepted. See *Test Descriptions*.

An unknown YAML tag and a second YAML document in the configuration were already errors in 0.6.1, with another
message; they are errors now with a path and a position, so a configuration that had them did not run before either.

## Reading of YAML and Glob Patterns

- **YAML 1.2.** The configuration and the files of a `yaml:` block are read as YAML 1.2 (the Core schema). `yes`, `no`,
  `on`, and `off` are text and not booleans, a number with a leading zero such as `010` is decimal 10 and not octal 8,
  a number or flag key accepts only the plain Core spelling (not `0x1F`, `0o17`, `1_000`, or a quoted or tagged
  value), a tag must match its value, and a value of the wrong type names the value. See *YAML Version*.
- **Glob patterns.** `?` and `[...]` are wildcards and classes, so a name that contained one needs `[?]` or `[[]`.
  `**` is allowed only as a whole segment, a malformed pattern, a drive prefix, and a UNC form are errors on every
  operating system, case is ignored everywhere, and the matched files are checked in ordinal order. An invalid
  pattern is an error even in a test that a filter would not run. See *Differences from Earlier Versions* under
  *Glob Patterns*.

## PDF Text and Limits

- **PDF body text.** The `pdf.text` rules are checked against the text in reading order, from the PdfKit library
  instead of PdfPig. The lines of a paragraph are joined with one space and a word hyphenated across a line break is
  joined again, so a `contains` or `matches` that depended on the old layout (a line break inside a phrase, or a
  hyphen and a break inside a word) can change its result. The two-column order is the order a person reads. Run the
  rules against the documents once and adjust the ones that now fail. See *PDF Body Text*.
- **Fixed limits.** Every file is read within fixed limits that no option changes: 64 MiB for text and JSON, 16 MiB
  for XML, HTML, and YAML, 256 MiB (268,435,456 bytes) for a PDF file and for a nested zip archive, 8 GiB expanded
  and 500,000 entries for a zip archive, and the nesting, alias, and time limits of *Fixed Limits*. A file over a limit
  fails its own test, with a message that names the limit, so a PDF file over 256 MiB now fails.
- **Messages.** Control characters and invisible format characters in text that a message echoes are written as
  escapes (`\n`, `\u200B`), and echoed text is cut at 200 characters, so a message that quoted such text differs in
  the log and in the results file. The missing default configuration message reads
  `No configuration file found at '.fileassert.yaml'. ...` without a second `Error:` prefix.

## Additions That Do Not Break a Configuration

Test `description` and the failure header (see *Test Descriptions*), the PDF document, conformance, and signature
checks, PDF passwords, and the failure message of a failed test in the TRX and JUnit results file are additions, and a
configuration that does not use them is not changed by them. The `--results` file is now written in one step, so a CI
step never reads a partly written file. The self-validation grew from 11 to 20 tests (see *Self-Validation*): the
added 9 prove the checks of this section on the installed tool.

The prerequisite is unchanged: the .NET 10 SDK or later (see *Installation*).

# Command-Line Options

The following command-line options are supported:

| Option | Description |
| -------------------- | ------------------------------------------------------------ |
| `-v`, `--version` | Display version information |
| `-?`, `-h`, `--help` | Display help message |
| `--silent` | Suppress console output |
| `--validate` | Run self-validation |
| `--results <file>`, `--result <file>` | Write test results to file (TRX or JUnit format), in one step |
| `--log <file>` | Write output to log file, replacing the log of an earlier run |
| `--config <file>` | Path to the tests file (default: `.fileassert.yaml`) |
| `--depth <#>` | Heading depth for self-validation output (1-6, default: 1) |
| `<name-or-tag>` | Test name or tag to run (any argument not starting with `-`) |

# Examples

## Example 1: Run Default Tests

```bash
fileassert
```

## Example 2: Run Smoke Tests with Results

```bash
fileassert --results smoke-results.trx smoke
```

## Example 3: Self-Validation with Results

```bash
fileassert --validate --results validation-results.trx
```

## Example 4: Silent Mode with Logging

```bash
fileassert --silent --log tool-output.log
```
