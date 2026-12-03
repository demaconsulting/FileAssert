## LintMark Verification

This document provides the verification evidence for the `LintMark` OTS software item.

### Required Functionality

DemaConsulting.LintMark reports Markdown files that violate the rules configured in `.lintmark.yaml`, and rewrites
fixable problems to the canonical form when a developer runs `fix.ps1` locally. CI never repairs files: `lint.ps1`
lints them in the CI quality-checks job and fails on any finding.

### Verification Approach

The quality-checks job runs `dotnet lintmark --validate --results artifacts/lintmark-self-validation.trx`,
exercising the tool's built-in self-validation suite and recording the results for ReqStream. The same job then
runs `lint.ps1 -All`, which lints every Markdown file of the repository and fails the build on any finding.

### Test Scenarios

#### LintMark_CleanFileNoFindings

**Scenario**: Self-validation lints a clean file.

**Expected**: No finding is reported.

**Requirement coverage**: `FileAssert-OTS-LintMark-Lint`.

#### LintMark_ViolationsReported

**Scenario**: Self-validation lints a file with rule violations.

**Expected**: The violations are reported.

**Requirement coverage**: `FileAssert-OTS-LintMark-Lint`.

#### LintMark_ConfigurationHonored

**Scenario**: Self-validation lints with a configuration file.

**Expected**: The settings of the configuration file apply.

**Requirement coverage**: `FileAssert-OTS-LintMark-Lint`.

#### LintMark_FixRewritesToCanonicalForm

**Scenario**: Self-validation runs fix mode on a file with fixable problems.

**Expected**: The file is rewritten to the canonical form.

**Requirement coverage**: `FileAssert-OTS-LintMark-Fix`.

### Acceptance Criteria

- The self-validation step exits with code 0 and every named test passes.
- The requirements `FileAssert-OTS-LintMark-Lint` and `FileAssert-OTS-LintMark-Fix` are linked to their named
  tests in the ReqStream trace matrix.
