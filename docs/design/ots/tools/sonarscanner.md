## SonarScanner OTS Design

SonarScanner for .NET (`dotnet-sonarscanner`) is a dotnet tool that submits the static analysis and code coverage
of the build to SonarCloud.

### Purpose

SonarScanner uploads the analysis whose quality gate, issues, and hot-spots SonarMark reports in the Code Quality
document.

### Features Used

- **Begin step**: configures the build to collect analyzer results and the OpenCover coverage files.
- **End step**: collects the analysis data and uploads it to SonarCloud, writing a `report-task.txt` file that
  identifies the submitted analysis task.

### Integration Pattern

SonarScanner is installed as a .NET local tool from `.config/dotnet-tools.json`. The CI build job runs
`dotnet dotnet-sonarscanner begin` before the build and `end` after the tests, authenticated by the `SONAR_TOKEN`
secret. The tool has no self-validation, so the build job then packs FileAssert, installs the package it has just built
and tested, runs its `--validate` self-validation, and runs `fileassert sonarscanner` with it, which asserts that
`report-task.txt` exists under `.sonarqube/` and names the analysis task, and stores the results as OTS evidence.
SonarScanner is a build-time tool only.
