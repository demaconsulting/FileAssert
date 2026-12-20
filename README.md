# ![FileAssert: File content checks from a YAML test suite][hero]

[![GitHub forks][badge-forks]][link-forks]
[![GitHub stars][badge-stars]][link-stars]
[![GitHub contributors][badge-contributors]][link-contributors]
[![License][badge-license]][link-license]
[![Build][badge-build]][link-build]
[![Quality Gate][badge-quality]][link-quality]
[![Security][badge-security]][link-security]
[![NuGet][badge-nuget]][link-nuget]

<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

FileAssert is a .NET CLI tool for asserting file properties using YAML-defined test suites. It validates
files against acceptance criteria such as size constraints, content requirements, and pattern matching,
making it ideal for CI/CD pipelines and compliance workflows.

The workflow below shows how to use it: write a YAML test suite, run `fileassert` locally or in a CI
pipeline, and use the exit code and results files to gate the build and record evidence.

![FileAssert workflow: write a YAML test suite, run fileassert, get an exit code, console report and
TRX or JUnit results, then use them as a CI gate, in test reports and as compliance evidence][workflow]

## Features

FileAssert provides:

- 📝 **YAML Test Suites**: Define named file tests in `.fileassert.yaml`, or another file with `--config`
- 🔍 **Glob File Selection**: Select files with glob patterns (`*`, `**`, `?`, `[a-z]`, case ignored on every
  platform) and check how many match
- 📏 **Size and Text Checks**: Assert file sizes, required or forbidden text, and regular expressions
- 📄 **PDF Assertions**: Check PDF metadata, page counts, body text (in reading order), and document properties such as
  version, tagging, claimed PDF/A conformance, PDF/A and PDF/UA problem checks, and digital signatures,
  including password-protected PDFs
- 🧩 **XML and HTML Queries**: Count the nodes an XPath query selects in XML and HTML documents
- 🗂️ **JSON and YAML Queries**: Count the nodes a dot-notation path selects in JSON and YAML files
- 📦 **Zip Archive Checks**: Apply the content checks to zip entries, including entries of nested zips
- 🏷️ **Tag Filtering**: Run a subset of the tests by name or tag, such as `smoke` or `release`
- 💬 **Test Descriptions**: An optional `description` says why a test exists, and a failed test is introduced by one
  header line (`Test 'NAME' failed - description: ...`) so the output explains itself
- 📊 **TRX and JUnit Results**: Saves test results for CI test reports with `--results`, written in one step so a
  reader never sees a partial file
- 🚦 **CI-Ready Exit Codes**: Exits non-zero when an assertion fails, or when a run checks nothing, so it can gate a
  build
- 🧐 **Strict Configuration**: An unknown or misspelled key, or a section written with nothing in it, is an error
  with its location and a suggestion or a hint, never silently ignored, and so is a text rule with several keys;
  every unknown key and empty section of the file is reported in one run (the first 20, then a count); the file is
  read as YAML 1.2, so `yes` is not a boolean, and a tag, a repeated key, or a second document is an error too
- 🛡️ **Damaged Files Fail One Test**: A corrupt archive, a malformed or hostile file, or a runaway regular expression
  fails only the test that checks it, never the run; fixed limits on file size, nesting, YAML alias expansion, and zip
  expansion stop a zip bomb or an oversize file from exhausting the machine
- 💡 **Built-in Help**: `fileassert help` serves help cards with examples, search, and JSON for AI agents
- ✅ **Self-Validation**: Built-in tests show that the installed tool works
- 🖥️ **Multi-Platform Support**: Runs on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

Requires the .NET 10 SDK or later. Install the tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.FileAssert
```

## Getting Started

Describe the files to check in `.fileassert.yaml`:

```yaml
tests:
  - name: Release_OutputsValid
    description: The release package and the user guide are built
    tags: [release]
    files:
      - pattern: "output/*.nupkg"
        count: 1
      - pattern: "output/guide.pdf"
        pdf:
          pages:
            min: 1
          text:
            - contains: "User Guide"
```

Then run the tests:

```bash
# Run every test in .fileassert.yaml
fileassert

# Run only the tests tagged release, and save the results for a CI test report
fileassert release --results results.trx

# List the built-in help topics, then read one
fileassert help
fileassert help getting-started
```

The exit code is `0` when every assertion passes and non-zero otherwise, so the tool works as a CI step. A run
that checks nothing is an error too: a pattern that matches no file, a query that matches nothing, a configuration
without tests, a filter that selects no test, and a missing `.fileassert.yaml` all exit with code `1`. So does
configuration that would otherwise be ignored: an unknown key such as `szie` (`Unknown key 'szie' in
tests[0].files[0] (line 6, column 9) - did you mean 'min-size'?`), a section such as `text:` that is written with
nothing in it (`Empty section 'text' in tests[0].files[0] (line 6, column 9)`), or a text rule that has more than one
key (`Rule must specify only one key, but specifies 'contains' and 'matches'`, which carries no position). A run
reports every unknown key, empty section, and empty value of the file at once, in file order, up to 20, followed by a
count of the rest (`... and N more`); a text rule with several keys is reported alone, after those are fixed.

If you upgrade from release 0.6.1, read the [breaking changes since 0.6.1][link-guide-breaking]: a configuration that
passed before can now fail, for example because a pattern matches no file, a key is unknown, `yes` is read as text, or
`?` and `[` in a glob are wildcards. Each change has the edit that fixes it.

## Learn More

The [User Guide][link-guide] covers everything else:

- [Running tests][link-guide-running] and [command-line options][link-guide-options]
- [YAML format][link-guide-format] and the [acceptance criteria reference][link-guide-criteria]
- [Built-in help][link-guide-help]
- [Self-validation and the validation report][link-guide-validation]
- [Silent mode][link-guide-silent] and [logging][link-guide-logging]
- [Error handling and exit codes][link-guide-errors]
- [Breaking changes since 0.6.1][link-guide-breaking]
- [Examples][link-guide-examples]

## Self-Validation

Run the built-in validation tests, and optionally save the results as TRX (`.trx`) or JUnit (`.xml`). The tests
check `--version`, `--help`, `--results`, the file, text, PDF, XML, HTML, JSON, YAML, and zip assertions, the checks
that fail a run that checks nothing or has an invalid configuration, and the failure header of a failed test (20 tests
in all), so a passing run is evidence that the installed tool works:

```bash
fileassert --validate
fileassert --validate --results results.trx
```

## Documentation

Generated documentation includes:

- **Build Notes**: Release information and changes
- **User Guide**: Comprehensive usage documentation
- **Code Quality Report**: CodeQL and SonarCloud analysis results
- **Requirements**: Functional and non-functional requirements
- **Requirements Justifications**: Detailed requirement rationale
- **Trace Matrix**: Requirements to test traceability

## Contributing

See [CONTRIBUTING.md][link-contributing] for guidelines on reporting bugs, suggesting features, and submitting pull
requests. The input parsers are also fuzz tested; see the [fuzz testing guide][link-fuzzing] for how to run the
fuzzer and how to keep a finding as a regression test.

## Support

- [Report a bug or request a feature][link-issues]
- [Ask a question or start a discussion][link-discussions]

## License

Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

<!-- Image References -->
[hero]: https://raw.githubusercontent.com/demaconsulting/FileAssert/main/docs/images/hero.png
[workflow]: https://raw.githubusercontent.com/demaconsulting/FileAssert/main/docs/images/workflow.png

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/FileAssert?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/FileAssert?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/FileAssert?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/FileAssert?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/FileAssert/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_FileAssert&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_FileAssert&metric=security_rating
[badge-nuget]: https://img.shields.io/nuget/v/DemaConsulting.FileAssert?style=plastic

<!-- Link References -->
[link-forks]: https://github.com/demaconsulting/FileAssert/network/members
[link-stars]: https://github.com/demaconsulting/FileAssert/stargazers
[link-contributors]: https://github.com/demaconsulting/FileAssert/graphs/contributors
[link-license]: https://github.com/demaconsulting/FileAssert/blob/main/LICENSE
[link-build]: https://github.com/demaconsulting/FileAssert/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_FileAssert
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_FileAssert
[link-nuget]: https://www.nuget.org/packages/DemaConsulting.FileAssert
[link-contributing]: https://github.com/demaconsulting/FileAssert/blob/main/CONTRIBUTING.md
[link-fuzzing]: https://github.com/demaconsulting/FileAssert/blob/main/fuzz/README.md
[link-issues]: https://github.com/demaconsulting/FileAssert/issues
[link-discussions]: https://github.com/demaconsulting/FileAssert/discussions
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-guide]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md
[link-guide-running]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#running-tests
[link-guide-options]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#command-line-options
[link-guide-format]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#fileassert-yaml-format
[link-guide-criteria]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#acceptance-criteria-reference
[link-guide-help]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-validation]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#self-validation
[link-guide-silent]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#silent-mode
[link-guide-logging]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#logging
[link-guide-errors]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#error-handling
[link-guide-breaking]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#breaking-changes-since-061
[link-guide-examples]: https://github.com/demaconsulting/FileAssert/blob/main/docs/user_guide/introduction.md#examples
