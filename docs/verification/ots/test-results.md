## DemaConsulting.TestResults Verification

This document provides the verification evidence for the `DemaConsulting.TestResults` OTS software item.

### Required Functionality

DemaConsulting.TestResults serializes the assertion and self-validation results of FileAssert to TRX and JUnit
XML files.

### Verification Approach

The library has no self-validation mode, so it is verified by FileAssert's own `FileAssertConfig` and
`Validation` tests, which run the real assertion and self-validation paths with the real library and check the
files it writes. The library is not mocked. The tests run on every operating system and .NET version in the CI
matrix, and their TRX results are consumed by ReqStream.

### Test Scenarios

#### FileAssertConfig_Run_WithResultsFile_WritesTrxWithPassedOutcome

**Scenario**: An assertion run with a `.trx` results path.

**Expected**: A TRX test run is written with the passed outcome of the test.

**Requirement coverage**: `FileAssert-OTS-TestResults-Trx`.

#### Validation_Run_WithTrxResultsFile_WritesTrxFile

**Scenario**: A self-validation run with a `.trx` results path.

**Expected**: A TRX test run is written that names the self-validation tests.

**Requirement coverage**: `FileAssert-OTS-TestResults-Trx`.

#### FileAssertConfig_Run_WithResultsFile_WritesJUnitWithFailedOutcome

**Scenario**: An assertion run with a failing test and a `.xml` results path.

**Expected**: A JUnit document is written with the failed outcome of the test.

**Requirement coverage**: `FileAssert-OTS-TestResults-JUnit`.

#### Validation_Run_WithXmlResultsFile_WritesXmlFile

**Scenario**: A self-validation run with a `.xml` results path.

**Expected**: A JUnit document is written that names the self-validation tests.

**Requirement coverage**: `FileAssert-OTS-TestResults-JUnit`.

### Acceptance Criteria

- The named tests pass on every operating system and .NET version in the CI matrix.
- The requirements `FileAssert-OTS-TestResults-Trx` and `FileAssert-OTS-TestResults-JUnit` are linked to their
  named tests in the ReqStream trace matrix.
