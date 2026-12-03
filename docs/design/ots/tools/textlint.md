## TextLint OTS Design

DemaConsulting.TextLint.Tool is a .NET dotnet tool that spell-checks the files of the repository.

### Purpose

TextLint spell-checks the documentation, configuration, and source files of the repository, so spelling errors do
not reach the release documents or the built-in help.

### Features Used

- Spell checking of the files selected by the `files` globs of `.textlint.yaml`
- The technical-term dictionary listed in `.textlint.yaml`
- Built-in self-validation suite (`--validate --results`)

### Integration Pattern

TextLint is installed as a .NET local tool from `.config/dotnet-tools.json`. `lint.ps1` runs it with the settings
of `.textlint.yaml` and fails the lint gate on any reported issue. The CI quality-checks job runs the
self-validation and stores `artifacts/textlint-self-validation.trx` as OTS evidence. TextLint is a build-time tool
only.
