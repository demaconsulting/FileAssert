## YamlLint Verification

This document provides the verification evidence for the `YamlLint` OTS software item.

### Required Functionality

DemaConsulting.YamlLint.Tool reports YAML files that violate the rules configured in `.yamllint.yaml`, and repairs
fixable formatting problems in place when a developer runs `fix.ps1` locally. CI never repairs files: `lint.ps1`
lints them in the CI quality-checks job and fails on any finding, so a successful pipeline run is evidence that every
YAML file of the repository passed YamlLint.

### Verification Approach

The quality-checks job runs `dotnet yamllint --validate --results artifacts/yamllint-self-validation.trx`,
exercising the tool's built-in self-validation suite and recording the results for ReqStream. The same job then
runs `lint.ps1 -All`, which runs `dotnet yamllint .` against the real repository and fails the build on any
reported problem.

### Test Scenarios

#### YamlLintTool_LintDetectsProblems

**Scenario**: Self-validation lints a file with known problems.

**Expected**: The problems are reported and the tool exits with an error code.

**Requirement coverage**: `FileAssert-OTS-YamlLint-Lint`.

#### YamlLintTool_LintAcceptsCleanFile

**Scenario**: Self-validation lints a clean file.

**Expected**: No output and exit code 0.

**Requirement coverage**: `FileAssert-OTS-YamlLint-Lint`.

#### YamlLintTool_LintHonorsConfiguration

**Scenario**: Self-validation lints with a configuration that changes the level of one rule and disables another.

**Expected**: The configured levels apply.

**Requirement coverage**: `FileAssert-OTS-YamlLint-Lint`.

#### YamlLintTool_FixRepairsProblems

**Scenario**: Self-validation runs `--fix` on a copy of a file with fixable problems.

**Expected**: The problems are repaired and the file then lints clean.

**Requirement coverage**: `FileAssert-OTS-YamlLint-Fix`.

### Acceptance Criteria

- The self-validation step exits with code 0 and every named test passes.
- The requirements `FileAssert-OTS-YamlLint-Lint` and `FileAssert-OTS-YamlLint-Fix` are linked to their named
  tests in the ReqStream trace matrix.
