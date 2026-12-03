## YamlLint OTS Design

DemaConsulting.YamlLint.Tool is a .NET dotnet tool that lints and auto-fixes the YAML files of the repository.

### Purpose

YamlLint keeps the workflows, requirements, review configuration, FileAssert test suite, and tool configuration
well-formed and consistently formatted. It reads the existing `.yamllint.yaml` unchanged and runs on .NET, so the
toolchain needs no Python environment.

### Features Used

- YAML linting against the rules in `.yamllint.yaml` (`dotnet yamllint .`)
- In-place repair of fixable problems with LF line endings (`--fix`)
- Built-in self-validation suite (`--validate --results`)

### Integration Pattern

YamlLint is installed as a .NET local tool from `.config/dotnet-tools.json`. `lint.ps1` runs `dotnet yamllint .`
and fails the lint gate on any reported problem; `fix.ps1` runs `dotnet yamllint --fix` on the changed YAML files,
or on the whole repository. The `ignore` globs of `.yamllint.yaml` exclude vendored and generated YAML in both
cases. The CI quality-checks job runs the self-validation and stores `artifacts/yamllint-self-validation.trx` as
OTS evidence. YamlLint is a build-time tool only.
