## DemaConsulting.TestResults OTS Design

DemaConsulting.TestResults is a NuGet library produced by DEMA Consulting. It provides the in-memory test-result
model and the TRX and JUnit serializers that FileAssert uses to write its results files.

### Purpose

FileAssert writes the outcome of each assertion test (`--results <file>`) and of each self-validation test
(`--validate --results <file>`) as a machine-readable results file that CI systems and ReqStream consume.

### Classification

DemaConsulting.TestResults is produced by another repository with its own requirements and release lifecycle,
and FileAssert does not change it. It is linked into the tool and ships in its package, so it is classified as a
runtime OTS software item.

### Features Used

| Feature | Usage in FileAssert |
| :--- | :--- |
| `TestResults`, `TestResult`, `TestOutcome` | Collect the name and outcome of each assertion or self-validation test |
| `TrxSerializer.Serialize` | Writes the results as a TRX file for a `.trx` results path |
| `JUnitSerializer.Serialize` | Writes the results as JUnit XML for a `.xml` results path |

### Integration Pattern

`FileAssertConfig` (assertion results) and `Validation` (self-validation results) are the only units that use
the library. Each builds a `TestResults` collection while its tests run, serializes it in the format selected
by the extension of the results path, and writes the text to that path. No TestResults type appears in any
public signature. The package version is pinned in the project file; upgrading it requires re-running the
tests and a review of this design.
