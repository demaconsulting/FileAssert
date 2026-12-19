# OTS Integration Design

FileAssert relies on off-the-shelf (OTS) software items of two kinds: runtime OTS libraries that ship with
the tool, and OTS tools that build, test, and document it but never ship. This chapter describes the overall
OTS integration strategy and introduces each item's role in the pipeline or product.

## Runtime OTS Items

Runtime OTS items are NuGet packages referenced by the main `DemaConsulting.FileAssert` project and shipped
with the tool. They are parts of the system in `docs/sysml2/model/ots.sysml`, and each unit that uses one
declares a dependency on it:

| OTS Item | Role |
| :----------------- | :---------------------------------------------------------------------------- |
| YamlDotNet | Parses YAML configuration (`FileAssertConfig`, `FileAssertData`) and documents (`FileAssertYamlAssert`) |
| PdfKit.Core | Opens PDFs for `pdf:` assertions; creates PDF fixtures (`FileAssertPdfAssert`, `Validation`) |
| PdfKit.Layout | Extracts the body text of PDF documents in reading order (`FileAssertPdfAssert`) |
| PdfKit.Signing | Verifies the signatures of PDF documents (`FileAssertPdfSignatureChecks`); signs test fixtures |
| HtmlAgilityPack | Parses HTML documents for `html:` XPath assertions (`FileAssertHtmlAssert`) |
| FileScope | Matches entry names against glob patterns (`FileAssertFile`); writes the output files (`PathHelpers`) |
| HelpCards | Serves and validates the built-in help cards (`HelpCommand`) |
| TestResults | Writes the TRX and JUnit results files (`FileAssertConfig`, `Validation`) |

## OTS Tools

OTS tools are dotnet tools pinned in `.config/dotnet-tools.json` (and the xUnit packages of the test project, and the
libfuzzer-dotnet release that `fuzz/run-fuzz.ps1` downloads, pinned there by release tag and SHA-256).
They are parts of the `Toolchain` in `docs/sysml2/model/tools.sysml`, and their documents are in `ots/tools/`:

![OTS Tools](ToolchainView.svg)

| OTS Tool | Role |
| :--- | :--- |
| BuildMark | Generates build-notes documentation from GitHub Actions metadata |
| CanvasNet | Renders the diagram blocks of the documents (Pandoc filter) and the README hero image |
| LibFuzzer | Generates the inputs of the fuzz campaign and saves every input that crashes, hangs, or exhausts memory |
| LintMark | Lints the Markdown files in CI; `fix.ps1` auto-fixes them locally |
| Pandoc | Converts Markdown source documents to HTML for each document collection |
| ReqStream | Enforces requirements traceability against TRX test-result files |
| ReviewMark | Generates review plan and review report from the review configuration |
| SarifMark | Converts CodeQL SARIF results into a human-readable Markdown report |
| SbomMark | Embeds CycloneDX and SPDX SBOMs in the tool package at pack time; verifies and checks them in CI |
| SharpFuzz | Instruments the assemblies under test for the fuzz campaign and connects the fuzz targets to LibFuzzer |
| SonarMark | Generates a SonarCloud quality and security metrics report |
| SonarScanner | Submits the static analysis and coverage of the build to SonarCloud |
| SysML2Tools | Validates the SysML2 architecture model and renders its views to SVG diagrams |
| TextLint | Spell-checks the documentation, configuration, and source files |
| VersionMark | Captures and publishes tool-version information for each CI job |
| WeasyPrint | Converts HTML documents to PDF for release artifact archiving |
| xUnit | Discovers, executes, and reports unit tests; produces TRX output |
| YamlLint | Lints the YAML files in CI; `fix.ps1` auto-fixes them locally |

> **Note**: FileAssert is not an OTS item for this project and is not pinned in `.config/dotnet-tools.json`.
> CI asserts the SonarScanner analysis and the generated documents with the FileAssert package built by the same
> run, installed from that run's package only after its unit tests and `--validate` self-validation pass.

The dotnet tools the pipeline uses are pinned to specific versions in `.config/dotnet-tools.json` and restored with
`dotnet tool restore` at the beginning of each CI job, except FileAssert itself, which runs its fresh build. This
ensures reproducible builds and provides an audit record of which tool version produced each release artifact.

## Per-Item Design

Detailed design for each OTS item is provided in the following sections of this document, runtime items first,
then the OTS tools in alphabetical order (for example *YamlDotNet OTS Design* and *BuildMark OTS Design*).

## Selection Criteria

OTS items are selected for use in this project against the following criteria:

- **License compatibility**: the item's license must permit use in the build pipeline and, where
  applicable, distribution of the produced artifacts, without imposing reciprocal licensing
  requirements on this project's source code.
- **Active maintenance**: the item must have recent release activity and an active public issue
  tracker, indicating ongoing support and timely security responses.
- **Community adoption**: preference is given to items with broad .NET or general-purpose community
  adoption, which reduces abandonment risk and simplifies onboarding for contributors.
- **Security track record**: critical vulnerabilities must be publicly disclosed and patched in a
  timely manner by the vendor or maintainer.
- **Functional fit**: the item must address the required capability with a documented API and without
  requiring significant wrapper code to adapt its interface.

## Version Management Policy

The dotnet tools the pipeline uses are pinned to specific versions in `.config/dotnet-tools.json` and restored
with `dotnet tool restore` at the start of each CI job, except FileAssert itself, which runs its fresh build. This
ensures reproducible builds and provides an audit record of which tool version produced each release artifact.
The libfuzzer-dotnet release is pinned by tag and SHA-256 in `fuzz/run-fuzz.ps1` and is bumped together with its
design and verification documents.

OTS items that are NuGet package dependencies are managed via the project file (`*.csproj`). Version
changes are reviewed in pull requests and must be accompanied by a passing build and full test suite
before merging.

Version numbers are not recorded in design documentation — they are managed in SBOMs and the tool
manifest outside of the design artifact set.

## General Integration Approach

OTS items in this project fall into three integration categories:

- **dotnet tools** (BuildMark, CanvasNet, LintMark, Pandoc, ReqStream, ReviewMark, SarifMark, SbomMark, SharpFuzz,
  SonarMark, SonarScanner, SysML2Tools, TextLint, VersionMark, WeasyPrint, YamlLint) — installed in the CI environment
  via `dotnet tool restore` from `.config/dotnet-tools.json` and invoked as command-line executables within GitHub
  Actions workflow steps. No wrapper code is written; tools are invoked directly with documented command-line flags. A
  non-zero exit code from any tool step causes the CI job to fail immediately, consistent with the GitHub Actions
  default `fail-fast` behavior.
- **downloaded executable** (LibFuzzer) — the libfuzzer-dotnet release binary, downloaded by `fuzz/run-fuzz.ps1`
  into `fuzz/.tools`, verified against a SHA-256 hash pinned in the script, and run only by the scheduled fuzz
  campaign; it is not a dotnet tool, so it is not in `.config/dotnet-tools.json`.
- **NuGet package** (xUnit, and SharpFuzz in the fuzz harness) — referenced in a project file and consumed through
  standard .NET package restore. No explicit initialization or configuration code is required beyond the
  test-project target framework declaration (the SharpFuzz reference of the harness is a single call that starts
  the LibFuzzer loop).
- **NuGet package libraries** (YamlDotNet, PdfKit.Core, PdfKit.Layout, PdfKit.Signing, HtmlAgilityPack,
  FileScope, HelpCards, TestResults) — referenced directly by the main `DemaConsulting.FileAssert` project and invoked
  through their public API from production code to implement assertion functionality and the
  built-in help. Each library is wrapped by a thin FileAssert-owned adapter (the corresponding
  `FileAssert*Assert`/`IFileContainer` unit, `HelpCommand` for HelpCards, or `FileAssertConfig` and
  `Validation` for TestResults) rather than being
  exposed directly to configuration authors.

Error handling across all tool invocations relies on exit-code contracts documented in each tool's
own user guide. No custom error-recovery logic is applied.

## Qualification Strategy

OTS items are qualified for use in this project through a combination of the following approaches:

- **Self-validation evidence**: each OTS tool with a `--validate` mode runs it in the CI job that uses the
  tool and writes TRX results that `reqstream --enforce` consumes. SonarScanner has no self-validation; a
  FileAssert check of its `report-task.txt` is its evidence. SharpFuzz and LibFuzzer have none and run only in a
  scheduled campaign; the replay of the committed fuzz corpora by the unit tests is their evidence in the build.
  Vendor release notes are reviewed before a major
  version upgrade is accepted into this project.
- **Pipeline integration tests**: for OTS tools whose outputs are consumed by downstream steps
  (e.g., Pandoc HTML output validated by FileAssert assertions, ReqStream traceability checked
  against TRX results), the CI pipeline acts as an integration harness — a tool that produces
  incorrect output will cause a downstream step to fail.
- **Local unit tests** (xUnit): the xUnit framework is implicitly qualified by the passing of all
  unit and integration tests in each CI run. A test framework that cannot discover, execute, or
  report tests correctly would cause the CI pipeline to fail before any artifacts are published.
- **Release-note review**: before accepting any OTS version upgrade, the team reviews the vendor
  release notes for breaking changes, deprecations, and security advisories.
