# Introduction

This document provides the detailed design for FileAssert — a .NET command-line application for
asserting file properties using YAML-defined test suites. It covers local software items (systems,
subsystems, and units) and the OTS software items they consume.

## Purpose

The purpose of this document is to define the design for each software item in FileAssert — full
architectural and detailed design for local items (systems, subsystems, and units), and integration
and usage design for OTS software items. A reviewer should be able to
understand how each item satisfies its requirements without reading source code. The document does
not restate requirements; it explains how they are realized.

## Scope

This document covers the following software items:

Local items:

- **FileAssert**: system, subsystem, and unit design for all local components.

Runtime OTS items:

- **FileScope**: integration and usage design.
- **HelpCards**: integration and usage design.
- **HtmlAgilityPack**: integration and usage design.
- **PdfKit.Core**: integration and usage design.
- **PdfKit.Layout**: integration and usage design.
- **PdfKit.Signing**: integration and usage design.
- **SharpYaml**: integration and usage design.
- **TestResults**: integration and usage design.

OTS tools:

- **BuildMark**: integration and usage design.
- **CanvasNet**: integration and usage design.
- **LintMark**: integration and usage design.
- **LibFuzzer**: integration and usage design.
- **Pandoc**: integration and usage design.
- **ReqStream**: integration and usage design.
- **ReviewMark**: integration and usage design.
- **SarifMark**: integration and usage design.
- **SbomMark**: integration and usage design.
- **SharpFuzz**: integration and usage design.
- **SonarMark**: integration and usage design.
- **SonarScanner**: integration and usage design.
- **SysML2Tools**: integration and usage design.
- **TextLint**: integration and usage design.
- **VersionMark**: integration and usage design.
- **WeasyPrint**: integration and usage design.
- **xUnit**: integration and usage design.
- **YamlLint**: integration and usage design.

The following topics are out of scope:

- External library internals
- Build pipeline configuration
- Deployment and packaging
- Test projects

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the
diagram below by SysML2Tools as part of the build pipeline. AI agents should query the
SysML2 model directly (see the `sysml2tools-query` skill) rather than parsing this
diagram or the prose below. The system captures the shipped runtime composition only: its subsystems,
units, and runtime OTS libraries (`docs/sysml2/model/ots.sysml`). The OTS tools never ship; they are parts of
the `Toolchain` in `docs/sysml2/model/tools.sysml`, drawn in *OTS Integration Design*.

![Software Structure](SoftwareStructureView.svg)

The diagram below complements the structure view by showing how data flows at run time: the
`fileassert` command passes its arguments to the Cli subsystem, Configuration reads the YAML test
suite, Modeling runs each test against the files matched through the Utilities file containers, and
the results are reported as pass or fail; `--validate` runs the SelfTest subsystem instead.

![FileAssert architecture: a YAML test suite and the files to check flow through the Cli, Configuration,
Utilities, and Modeling subsystems into pass or fail results; --validate runs the SelfTest
subsystem instead](architecture.svg)

## Folder Layout

- **src/** - source files and projects
  - **DemaConsulting.FileAssert/** - FileAssert system source
    - **Cli/** - Cli subsystem, including `HelpCommand.cs` for the built-in help
    - **Help/** - built-in help cards (Markdown with front matter), embedded in the assembly
    - **Configuration/** - Configuration subsystem
    - **Modeling/** - Modeling subsystem
    - **Utilities/** - Utilities subsystem
    - **SelfTest/** - SelfTest subsystem
- **test/** - test projects
  - **DemaConsulting.FileAssert.Tests/** - unit, subsystem, and integration tests; `Fuzz/` replays the fuzz corpora
- **fuzz/** - fuzz testing of the input parsers, outside the solution and the normal build
  - **DemaConsulting.FileAssert.Fuzz/** - the fuzz harness: `Targets/` holds the ten fuzz targets (compiled into the
    test project as well, for the corpus replay tests), `Seeds/` the seed generator
  - **corpus/{target}/** - committed seed inputs, one folder per target (`*.seed`)
  - **dict/** - libFuzzer dictionaries
  - **run-fuzz.ps1** - builds, instruments, and runs the harness; `README.md` describes the approach

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Text tables are used in preference to diagrams, which may not render in all PDF viewers.

## Companion Artifact Structure

Each in-house software item has corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system-name}.yaml`, `docs/reqstream/{system-name}/.../{item}.yaml`
- Design docs: `docs/design/{system-name}.md`, `docs/design/{system-name}/.../{item}.md`
- Verification: `docs/verification/{system-name}.md`, `docs/verification/{system-name}/.../{item}.md`
- Source code: `src/{SystemName}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/{SystemName}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

OTS items have integration/usage design docs at `docs/design/ots/{ots-name}.md` describing how
FileAssert integrates the third-party library; their artifacts sit parallel to system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`
- Tests: FileAssert's own tests, plus pin tests in `test/{SystemName}.Tests/Ots/{OtsName}Tests.cs` for behavior
  the pipeline tests cannot show (for example `FileScopeTests.cs` and `SharpYamlTests.cs`)
- OTS tools use the same paths under an `ots/tools/` subfolder

**Decision (deviation from the software-items standard)**: the standard places the pin tests of a runtime OTS item
in a project of their own, `test/OtsSoftwareTests/`. FileAssert keeps them in the `Ots/` folder of its own test
project instead. The pin tests then build and run with every other test (one test project and one set of TRX
results for the trace matrix) and need no second project to build and maintain. The cost is that the OTS tests are
not separable by project; they are separated by folder.

The fuzz harness is not a software item of its own. Its targets and corpora (`fuzz/`) are the test evidence of
the SharpFuzz and LibFuzzer OTS tools and of the robustness of the parsers; its source files are reviewed in the
`FileAssert-FuzzHarness` review-set, and the committed seeds are replayed by `test/{SystemName}.Tests/Fuzz/`.

Review-sets: defined in `.reviewmark.yaml`

## References

- FileAssert User Guide — the `docs/user_guide/introduction.md` document of the FileAssert repository (the
  `README.md` at the root is the overview that links to it).
- FileAssert Repository — the `demaconsulting/FileAssert` source repository hosted on GitHub.
