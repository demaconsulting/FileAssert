## LintMark OTS Design

DemaConsulting.LintMark is a .NET dotnet tool that lints and auto-fixes the Markdown files of the repository.

### Purpose

LintMark keeps the Markdown documentation compiled into the release documents, and the built-in help cards, in a
consistent structure and format.

### Features Used

- Linting of Markdown files against the rules in `.lintmark.yaml`
- In-place rewriting of fixable problems to the canonical form
- Built-in self-validation suite (`--validate --results`)

### Integration Pattern

LintMark is installed as a .NET local tool from `.config/dotnet-tools.json`. `lint.ps1` runs it and fails the lint
gate on any finding; `fix.ps1` runs it in fix mode on the changed Markdown files, or on the whole repository. The
CI quality-checks job runs the self-validation and stores `artifacts/lintmark-self-validation.trx` as OTS evidence.
LintMark is a build-time tool only.
