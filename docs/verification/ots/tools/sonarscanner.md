## SonarScanner Verification

This document provides the verification evidence for the `SonarScanner` OTS software item.

### Required Functionality

SonarScanner for .NET submits the static analysis and code coverage of the build to SonarCloud, whose quality gate
SonarMark reports in the Code Quality document.

### Verification Approach

SonarScanner has no self-validation, so it is verified by the evidence of its CI run. After the
`dotnet dotnet-sonarscanner end` step, the CI build job installs the FileAssert package it has just built and tested,
runs its `--validate` self-validation, and then runs
`fileassert --results artifacts/fileassert-sonarscanner-{os}.trx sonarscanner`, which asserts that the scanner wrote its
`report-task.txt` file with the identifier of the analysis task it submitted to SonarCloud.

### Test Scenarios

#### SonarScanner_AnalysisSubmitted

**Scenario**: After the `end` step, FileAssert checks `.sonarqube/**/report-task.txt`.

**Expected**: Exactly one file exists and it contains `ceTaskId=`.

**Requirement coverage**: `FileAssert-OTS-SonarScanner-Analysis`.

### Acceptance Criteria

- The SonarScanner `begin` and `end` steps exit with code 0 on Windows, Ubuntu, and macOS, with network access to
  SonarCloud and a valid `SONAR_TOKEN`.
- `SonarScanner_AnalysisSubmitted` passes, and the requirement `FileAssert-OTS-SonarScanner-Analysis` is linked to
  it in the ReqStream trace matrix.
