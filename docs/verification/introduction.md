# Introduction

This document provides the verification design for FileAssert, a .NET command-line tool that
validates document content in build pipelines.

## Purpose

The purpose of this document is to describe how each requirement for FileAssert is verified. For
every software item — system, subsystem, and unit — this document names the verification approach,
identifies the test scenarios (including boundary conditions and error paths), describes what is
mocked or stubbed, and maps each requirement to at least one named test scenario. The document does
not restate design; it explains how the design is proven correct.

## Scope

This document covers the verification design for the same software items described in the
*FileAssert Software Design Document*:

- **FileAssert** — the system as a whole
- **Program** — entry point and execution orchestrator
- **Cli** — command-line interface subsystem
  - **Context** — argument parser and I/O owner
  - **IContext** — output and error-reporting contract for assertion context
  - **HelpCommand** — built-in help command
- **Configuration** — configuration loading subsystem
  - **FileAssertConfig** — configuration file reader
  - **FileAssertConfigSchema** — unknown-key and empty-section check of the configuration file
  - **FileAssertData** — deserialization data transfer objects
- **Modeling** — assertion execution subsystem
  - **FileAssertTest** — test definition and filter evaluation
  - **FileAssertFile** — file-pattern resolution and constraint checking
  - **FileAssertRule** — text rule evaluation
  - **FileAssertTextAssert** — plain-text content assertions
  - **FileAssertPdfAssert** — PDF structure and content assertions
  - **FileAssertPdfDocumentChecks** — document-level PDF checks
  - **FileAssertXmlAssert** — XML XPath query assertions
  - **FileAssertHtmlAssert** — HTML XPath query assertions
  - **FileAssertYamlAssert** — YAML path query assertions
  - **FileAssertJsonAssert** — JSON path query assertions
  - **FileAssertZipAssert** — Zip archive entry assertions
- **Utilities** — shared utility subsystem
  - **PathHelpers** — safe path combination utilities
  - **TemporaryDirectory** — temporary workspace lifecycle utility
  - **EnvironmentTemplate** — environment variable references in text values
  - **IFileContainer** — uniform file-access abstraction over directories and zip archives
  - **DirectoryFileContainer** — filesystem-backed file container
  - **ZipFileContainer** — zip-archive-backed file container
- **SelfTest** — self-validation subsystem
  - **Validation** — self-validation test runner

The following topics are out of scope:

- Test infrastructure (xUnit framework, test helpers, Runner utility)
- Build pipeline and CI/CD configuration

The following runtime OTS items are also covered:

- **SharpYaml** — YAML parsing and deserialization library
- **PdfKit.Core** — PDF reading and writing library
- **PdfKit.Layout** — PDF layout analysis library
- **PdfKit.Signing** — PDF digital signature library
- **HtmlAgilityPack** — HTML parsing library
- **FileScope** — glob matching and atomic output library
- **HelpCards** — built-in help library
- **TestResults** — TRX and JUnit results serialization library

The following OTS tools are also covered:

- **BuildMark** — build-notes documentation tool
- **CanvasNet** — diagram and image rendering tool
- **LintMark** — Markdown lint and auto-fix tool
- **LibFuzzer** — coverage-guided fuzzing driver
- **Pandoc** — Markdown-to-HTML conversion tool
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review enforcement tool
- **SarifMark** — SARIF report conversion tool
- **SbomMark** — package SBOM generation and checking tool
- **SharpFuzz** — .NET assembly instrumentation for fuzzing tool
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud analysis submission tool
- **SysML2Tools** — architecture model validation and diagram rendering tool
- **TextLint** — spell-checking tool
- **VersionMark** — tool-version documentation tool
- **WeasyPrint** — HTML-to-PDF conversion tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

CI asserts the generated documents with the FileAssert package built by the same run, after that package passes its
unit tests and its `--validate` self-validation; it is verified as the FileAssert system, not as a separate item.

## Fuzz Testing

The parsers of untrusted input (the YAML configuration, text, XML, HTML, JSON, YAML, PDF, and zip content, glob
patterns, and environment variable templates) are also verified by coverage-guided fuzz testing. The fuzz harness
(`fuzz/DemaConsulting.FileAssert.Fuzz`) has one target for each of these ten code paths. A target feeds one generated
input to the real FileAssert code and treats any exception that FileAssert does not document, and any message of
the safety net for an unexpected failure, as a defect. SharpFuzz instruments the code under test and LibFuzzer
generates the inputs in a scheduled campaign (`fuzz/run-fuzz.ps1`, described in `fuzz/README.md`).

Fuzz testing is not a test tier of the trace matrix: a campaign has no pass or fail result that a requirement can
name, and it is not part of the pull request build. What the build records is the replay of the committed seed
corpora, including a regression seed for every defect that a campaign found, through the same target code, by the
tests in `Fuzz/FuzzCorpusReplayTests.cs`. These replay tests are the named evidence of the SharpFuzz and LibFuzzer
OTS requirements and of the robustness requirements, and the campaign logs are supplementary evidence.

## Companion Artifact Structure

In-house items have corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system-name}.yaml`, `docs/reqstream/{system-name}/.../{item}.yaml`
- Design docs: `docs/design/{system-name}.md`, `docs/design/{system-name}/.../{item}.md`
- Verification design: `docs/verification/{system-name}.md`, `docs/verification/{system-name}/.../{item}.md`
- Source code: `src/{SystemName}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{SystemName}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS items have parallel artifacts in:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`
- Tests: FileAssert's own tests, plus pin tests in `test/{SystemName}.Tests/Ots/{OtsName}Tests.cs` for behavior
  the pipeline tests cannot show (for example `FileScopeTests.cs` and `SharpYamlTests.cs`)
- OTS tools use the same paths under an `ots/tools/` subfolder

The fuzz harness (`fuzz/`) is not a software item. Its targets are the test code of the SharpFuzz and LibFuzzer OTS
tools, and its committed seed corpora (`fuzz/corpus/{target}/*.seed`) are replayed by
`test/{SystemName}.Tests/Fuzz/FuzzCorpusReplayTests.cs`.

Review-sets: defined in `.reviewmark.yaml`

## References

- [FileAssert releases](https://github.com/demaconsulting/FileAssert/releases) — compiled release
  artifacts for FileAssert, including the Verification Design Document PDF
