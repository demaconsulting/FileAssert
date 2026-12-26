# OTS Verification

This section documents the verification evidence for off-the-shelf (OTS) software items used by
the FileAssert build pipeline. OTS items are third-party tools and frameworks that are not developed
in-house; each is verified by demonstrating that it performs its required functionality within the
FileAssert CI pipeline.

## Verification Strategy

OTS software items used by FileAssert are verified by one of two complementary approaches,
depending on the nature of the item:

- **Authored integration tests**: Items whose correct behavior cannot be inferred purely from
  pipeline success (xUnit, SharpYaml, PdfKit.Core, PdfKit.Layout, PdfKit.Signing, HtmlAgilityPack,
  FileScope, HelpCards, TestResults) are verified
  by named test scenarios that exercise the specific features required by this project. Each
  scenario identifies a test method, the expected outcome, and the requirement it covers.

- **CI pipeline evidence**: OTS tools (BuildMark, CanvasNet, LintMark, PrintMark, ReqStream,
  ReviewMark, SarifMark, SbomMark, SonarMark, SonarScanner, SysML2Tools, TextLint, VersionMark,
  YamlLint) are verified by their self-validation results where the tool has one (`--validate
  --results`, produced in the CI job that runs the tool), and by a chain of transitive evidence: the item
  executes in CI, produces its expected output, and a subsequent step (typically a FileAssert
  assertion or a ReqStream enforce check) fails the build if the output is absent or malformed. A
  passing pipeline run therefore constitutes evidence that each item performed its required
  function.

- **Corpus replay evidence**: The fuzz tools (SharpFuzz and LibFuzzer) have no self-validation and run in a scheduled
  campaign, not in the build, so the evidence that the build records is the replay of the committed seed corpora
  through the fuzz targets by the xUnit tests in `Fuzz/FuzzCorpusReplayTests.cs`. A seed is the same kind of file
  that LibFuzzer saves for a crashing input, and the targets are the code that SharpFuzz instruments, so the replay
  shows on every build that the harness, the targets, and the inputs they share are intact. The campaign itself
  (the logs and crash artifacts of the scheduled fuzz workflow) is supplementary evidence outside the trace matrix.

Per-item verification details, test scenarios, and requirements mappings are documented in the
individual files under `docs/verification/ots/`.

## Qualification Evidence

The following evidence is collected and retained for each OTS item:

- **xUnit, SharpYaml, PdfKit.Core, PdfKit.Layout, PdfKit.Signing, HtmlAgilityPack, FileScope,
  HelpCards,
  TestResults**: TRX result files generated
  by `dotnet test` during CI. Each TRX file is consumed by `reqstream --enforce` to confirm that
  all named test scenarios have a recorded passing result.

- **OTS tools**: The self-validation TRX files of each tool that has one (for SonarScanner, the
  FileAssert result of its `report-task.txt` check), and a passing CI pipeline run, including PrintMark
  PDF compilation, FileAssert assertions on every generated document, and
  `reqstream --enforce` with no unmet requirements. The combined CI log and artifacts constitute the
  qualification record. For SharpFuzz and LibFuzzer, the TRX results of the corpus replay tests.

All CI artifacts are retained as GitHub Actions run artifacts and are accessible from the
FileAssert releases page.

## Regression Approach

When an OTS item is updated to a new version, the following steps apply:

1. Update the version reference in the tool manifest or project file.
2. Run the full CI pipeline. All authored integration tests and FileAssert assertions must pass.
3. Confirm that `reqstream --enforce` reports no unmet requirements.
4. If any step fails, investigate whether the version change introduced a breaking change affecting
   the features used by this project, and resolve before merging the update.

No additional re-qualification steps are required beyond a clean CI pipeline run, because all
verification scenarios exercise the tool at the integration boundary used in production.

## OTS Items

The following OTS software items are used by FileAssert and are verified in this section:

- **BuildMark** — generates a markdown build-notes document from GitHub Actions workflow metadata,
  verified by CI pipeline success and downstream document validation.

- **PrintMark** — compiles the Markdown source of each documentation collection directly to a PDF document as
  part of the documentation build; verified by FileAssert assertions on each generated PDF document.

- **LibFuzzer** — drives the instrumented fuzz targets with generated inputs and saves every input that crashes,
  hangs, or exhausts memory; verified by the corpus replay tests, which replay seeds of the same form.

- **SharpFuzz** — instruments the FileAssert and parser assemblies so that the fuzzer sees their coverage, and
  connects the fuzz targets to LibFuzzer; verified by the corpus replay tests, which run the same target code.

- **ReqStream** — processes requirements and TRX test results to enforce requirement traceability;
  verified by `--enforce` mode passing with complete test coverage.

- **ReviewMark** — generates review plan and review report documents from the `.reviewmark.yaml`
  configuration; verified by PrintMark compilation and FileAssert PDF assertions.

- **SarifMark** — reads CodeQL SARIF output and renders a human-readable markdown code-quality
  report; verified by PrintMark compilation and FileAssert PDF assertions.

- **SbomMark** — embeds a CycloneDX and an SPDX SBOM in the tool package at pack time, verifies and checks them, and
  extracts them as standalone files; verified by its self-validation, by its `verify`, `check`, and `extract` steps
  in CI, and by FileAssert checks that the package contains both SBOMs, that the extraction wrote one standalone SBOM
  of each format, and that the dependency report lists the build-time components.

- **SonarMark** — retrieves quality-gate and metrics data from SonarCloud and renders a markdown
  quality report; verified by PrintMark compilation and FileAssert PDF assertions.

- **SysML2Tools** — validates the SysML2 architecture model and renders its declared views to SVG
  diagrams consumed by the design documentation; verified by its self-validation and by a FileAssert
  check that every declared view was rendered.

- **VersionMark** — captures tool-version metadata from CI jobs and publishes a versions markdown
  document; verified by its inclusion in the Build Notes compilation.

- **YamlLint**, **TextLint**, **LintMark** — lint the YAML, spelling, and Markdown of the repository in CI,
  which fails on any finding (fixable formatting problems are repaired only by the local `fix.ps1`);
  verified by their self-validation in the CI quality-checks job.

- **CanvasNet** — renders the README hero image and compares images; verified by its self-validation in the CI
  build-docs job before the first document is compiled, and by the check that the committed hero image is current.

- **SonarScanner** — submits the static analysis and coverage of the build to SonarCloud; verified by a
  FileAssert check that its `report-task.txt` names the submitted analysis task.

- **xUnit** — discovers and executes unit tests and writes TRX result files; verified by
  self-validation test scenarios that confirm test discovery, execution, and reporting.

- **SharpYaml** — parses and deserializes YAML configuration and documents under test for
  `yaml:` dot-notation assertions, always through `YamlLoader`; verified by pin tests of the behavior FileAssert relies
  on (the node tree and its positions, the nesting and alias limits, the typed YAML 1.2 scalars, the first document,
  the tag and duplicate-key behavior) and by the pipeline tests that cover scalar, sequence, and malformed-document
  handling.

- **PdfKit.Core** — opens PDF documents under test for `pdf:` assertions and creates PDF fixtures;
  verified by authored test scenarios covering opening, page count, metadata, invalid documents,
  documents that need a user password (with the password, in each encryption scheme, and without it or
  with a wrong one), documents with only an owner password, and creation
  (including tagged and encrypted fixtures).

- **PdfKit.Layout** — extracts the body text of PDF documents in reading order; verified by authored
  test scenarios covering reading order, tagged structure, wrapped and hyphenated paragraphs,
  truncated pages, and page furniture.

- **PdfKit.Signing** — verifies the digital signatures of PDF documents under test for `pdf:` assertions and
  signs the documents of the test fixtures; verified by authored test scenarios covering signing,
  verification, changed documents and later changes, trust under a caller policy, incomplete verification,
  and encrypted documents.

- **HtmlAgilityPack** — parses HTML documents under test for `html:` XPath assertions; verified
  by authored test scenarios covering well-formed and lenient HTML parsing.

- **FileScope** — matches the entry names of a directory and of a zip archive against glob patterns in
  memory, and writes the results file and the log file atomically; verified by authored test scenarios
  covering the pattern syntax and its refusals, the cleaning of odd entry names, and the atomic-write and
  replace-at-open guarantees, including a hard link at the destination.

- **HelpCards** — serves the built-in help of the `help` command from the cards embedded in the
  tool assembly, and validates the cards and their examples in the tests; verified by authored
  test scenarios covering the help command, card validation, and the example runner.

- **TestResults** — serializes the assertion and self-validation results to TRX and JUnit XML files;
  verified by the `FileAssertConfig` and `Validation` tests that write both formats with the real library.

## Acceptance Criteria

OTS item verification passes when all self-validation runs and integration test scenarios
that exercise OTS functionality complete without failure across the supported runtime and
platform combinations.
