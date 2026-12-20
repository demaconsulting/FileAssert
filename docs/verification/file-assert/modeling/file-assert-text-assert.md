### FileAssertTextAssert Verification

This document describes the unit-level verification design for the `FileAssertTextAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertTextAssert.cs`.

#### Verification Approach

`FileAssertTextAssert` is verified with unit tests defined in `FileAssertTextAssertTests.cs`. Tests
create temporary files with controlled content and assert on rule evaluation and error reporting.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertTextAssert.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------------ | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |
| `FileAssertRule` | Used directly (not mocked). |

#### Test Scenarios

##### FileAssertTextAssert_Create_ValidData_CreatesTextAssert

**Scenario**: `FileAssertTextAssert.Create` is called with valid data containing at least one rule.

**Expected**: A non-null `FileAssertTextAssert` instance is returned.

##### FileAssertTextAssert_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertTextAssert.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertTextAssert_Run_FileContainsText_NoError

**Scenario**: `FileAssertTextAssert.Run` is called on a file whose content satisfies all rules.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertTextAssert_Run_FileMissingText_WritesError

**Scenario**: `FileAssertTextAssert.Run` is called on a file whose content does not satisfy a
`contains` rule.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertTextAssert_Run_NonExistentFile_WritesError

**Scenario**: `FileAssertTextAssert.Run` is called with a path that does not exist.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Missing file error path.

##### FileAssertTextAssert_Run_MultipleRulesMultipleViolations_WritesMultipleErrors

**Scenario**: `FileAssertTextAssert.Run` is called on a file that violates multiple rules.

**Expected**: A separate error is written for each violation; exit code is non-zero.

##### FileAssertTextAssert_Create_EmptyRuleList_ThrowsInvalidOperationException

**Scenario**: `FileAssertTextAssert.Create` is called with an empty list of rules.

**Expected**: An `InvalidOperationException` with the message `Text assertion must specify at least one rule`.

**Boundary / error path**: A text block with no rule would check nothing.

##### FileAssertTextAssert_Run_RegexRuleTimesOut_OtherRulesStillRun

**Scenario**: A file that defeats the first rule's regular expression (timeout 50 milliseconds) is checked with that
rule followed by a `contains` rule that the file does not satisfy.

**Expected**: Two errors: the timeout of the first rule, then the failure of the second, so the timeout did not stop
the remaining rules.

##### FileAssertTextAssert_Run_CorruptEntryStream_FailsFileWithReason

**Scenario**: The entry stream throws an `InvalidDataException` on its first read.

**Expected**: One error, `File 'data' could not be read as text: A local file header is corrupt.`; nothing is
thrown.

##### FileAssertTextAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped

**Scenario**: The entry stream throws an `InvalidDataException` on its first read whose message is
`bad`, a carriage return, a line feed, and `File 'x' forged`.

**Expected**: One error on one line (no carriage return or line feed), `File 'data' could not be read as text:
bad\r\nFile 'x' forged`, the line break written as the escapes `\r\n`.

##### FileAssertTextAssert_Run_OverContentLimit_FailsFileNamingLimit

**Scenario**: A file of 1,025 bytes of `a` is checked with the small limits (1,024 bytes of content) and a rule that
the file would satisfy if it were truncated.

**Expected**: One error, `File '<file>' could not be read as text: The text content exceeds the fixed limit of 1,024
bytes`; no rule is applied to a truncated text.

**Requirement coverage**: `FileAssert-FileAssertTextAssert-ContentLimit`.

##### FileAssertTextAssert_Run_AtContentLimit_IsChecked

**Scenario**: A file of exactly 1,024 bytes is checked with the small limits.

**Expected**: No error; the rule is applied (the boundary is inclusive).

**Requirement coverage**: `FileAssert-FileAssertTextAssert-ContentLimit`.
