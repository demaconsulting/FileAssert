### FileAssertJsonAssert Verification

This document describes the unit-level verification design for the `FileAssertJsonAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertJsonAssert.cs`.

#### Verification Approach

`FileAssertJsonAssert` is verified with unit tests defined in `FileAssertJsonAssertTests.cs`. Tests
create temporary JSON files with controlled content and assert on path query results and count
constraints.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Each scenario asserts on
specific `IContext.ExitCode` and `WriteError` outcomes that uniquely determine pass/fail.

#### Dependencies

| Dependency | Usage in Tests |
| ------------ | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |

#### Test Scenarios

##### FileAssertJsonAssert_Create_ValidData_CreatesJsonAssert

**Scenario**: `FileAssertJsonAssert.Create` is called with valid data.

**Expected**: A non-null `FileAssertJsonAssert` instance is returned.

##### FileAssertJsonAssert_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertJsonAssert.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertJsonAssert_Create_EmptyQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertJsonAssert.Create` is called with data whose query is empty.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Empty query validation.

##### FileAssertJsonAssert_Create_TrailingDotQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertJsonAssert.Create` is called with a query that ends with a dot.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Malformed query validation.

##### FileAssertJsonAssert_Create_LeadingDotQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertJsonAssert.Create` is called with a query that starts with a dot.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Malformed query validation.

##### FileAssertJsonAssert_Create_ConsecutiveDotsQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertJsonAssert.Create` is called with a query containing consecutive dots.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Malformed query validation.

##### FileAssertJsonAssert_Run_InvalidFile_WritesError

**Scenario**: `FileAssertJsonAssert.Run` is called with a path that is not valid JSON.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Invalid JSON file error path.

##### FileAssertJsonAssert_Run_InvalidJson_WritesParseError

**Scenario**: `FileAssertJsonAssert.Run` is called on a file whose content is not valid JSON.

**Expected**: Exactly one error is written, and its message identifies a parse failure
(`could not be parsed as a JSON document`), distinct from an IO failure.

**Boundary / error path**: JSON parse-error reporting.

##### FileAssertJsonAssert_Run_IOError_WritesReadError

**Scenario**: `FileAssertJsonAssert.Run` is called with a container whose `OpenEntry` raises an
`UnauthorizedAccessException`.

**Expected**: Exactly one error is written, and its message identifies an IO failure
(`could not be read`), distinct from a parse failure.

**Boundary / error path**: IO-error reporting.

##### FileAssertJsonAssert_Run_ArrayCount_Matches_NoError

**Scenario**: `FileAssertJsonAssert.Run` is called with an exact count assertion and the path
query returns a JSON array with exactly the expected number of elements.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertJsonAssert_Run_ArrayCount_Mismatch_WritesError

**Scenario**: `FileAssertJsonAssert.Run` is called with an exact count assertion and the path
query returns a different number of elements.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertJsonAssert_Run_MinMaxCount_WithinBounds_NoError

**Scenario**: `FileAssertJsonAssert.Run` is called with min/max count constraints and the result
count is within bounds.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertJsonAssert_Run_ScalarValue_CountsAsOne_NoError

**Scenario**: `FileAssertJsonAssert.Run` is called on a path that resolves to a scalar JSON value;
a count of 1 is asserted.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertJsonAssert_Run_MinCount_BelowMinimum_WritesError

**Scenario**: `FileAssertJsonAssert.Run` is called with a minimum count constraint that is not
satisfied.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertJsonAssert_Run_MaxCount_ExceedsMaximum_WritesError

**Scenario**: `FileAssertJsonAssert.Run` is called with a maximum count constraint that is
exceeded.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertJsonAssert_Run_MultipleQueries_InvalidJson_ShortCircuitsAfterParseError

**Scenario**: `FileAssertJsonAssert.Run` is configured with two or more path queries and is
invoked against a file whose content is not valid JSON.

**Expected**: Exactly one parse error is written for the file; subsequent queries are
short-circuited (the parse failure is reported once, not once per query).

**Boundary / error path**: Multi-query parse-error short-circuit.

##### FileAssertJsonAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError

**Scenario**: `FileAssertJsonAssert.Run` is called with a query for a missing property that declares none of `Count`,
`Min`, and `Max`, against a document that has no such property.

**Expected**: Exactly one error is written: `query '<query>' matched nothing` followed by `a query that declares
none of count, min, or max must match at least once`. This is the implicit minimum of one match.

##### FileAssertJsonAssert_Run_QueryWithoutConstraint_Matches_NoError

**Scenario**: `FileAssertJsonAssert.Run` is called with a query for a property that exists that declares no constraint.

**Expected**: No error is written to the context.

##### FileAssertJsonAssert_Run_CountZero_MatchesNothing_NoError

**Scenario**: `FileAssertJsonAssert.Run` is called with a query that matches nothing and declares `Count = 0`.

**Expected**: No error is written; a declared constraint replaces the implicit minimum.

##### FileAssertJsonAssert_Run_MinZero_MatchesNothing_NoError

**Scenario**: `FileAssertJsonAssert.Run` is called with a query that matches nothing and declares `Min = 0`.

**Expected**: No error is written; `min: 0` is the documented opt-out of the implicit minimum.

##### FileAssertJsonAssert_Run_MaxOnly_MatchesNothing_NoError

**Scenario**: `FileAssertJsonAssert.Run` is called with a query that matches nothing and declares only `Max = 5`.

**Expected**: No error is written; any declared constraint, including a lone maximum, replaces the default.

##### FileAssertJsonAssert_Run_QueryWithoutConstraint_EmptyArray_WritesError

**Scenario**: `FileAssertJsonAssert.Run` is called with a query that declares no constraint and names a property
that holds an empty array.

**Expected**: The `matched nothing` error is written, because an empty array counts 0 matches.

**Boundary / error path**: Zero-length array against the implicit minimum.

##### FileAssertJsonAssert_Create_EmptyQueryList_ThrowsInvalidOperationException

**Scenario**: `FileAssertJsonAssert.Create` is called with an empty list of queries.

**Expected**: An `InvalidOperationException` with the message `JSON assertion must specify at least one query`.

**Boundary / error path**: A block with no query would check nothing.

##### FileAssertJsonAssert_Run_CorruptEntryStream_FailsFileWithReason

**Scenario**: The entry stream throws an `InvalidDataException` on its first read.

**Expected**: One error, `File 'data' could not be read as JSON: A local file header is corrupt.`; nothing is thrown.

##### FileAssertJsonAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped

**Scenario**: The entry stream throws an `InvalidDataException` on its first read whose message is
`bad`, a carriage return, a line feed, and `File 'x' forged`.

**Expected**: One error on one line (no carriage return or line feed), `File 'data' could not be read as JSON:
bad\r\nFile 'x' forged`, the line break written as the escapes `\r\n`.

##### FileAssertJsonAssert_Run_EscapedLoneSurrogateInPropertyName_FailsQueryCleanly

**Scenario**: The document `{"\ud83d":1}` (a property name with an escaped high surrogate and no low surrogate,
reduced from an input found by fuzzing) is queried with `name`.

**Expected**: One error that names the query, says it could not be evaluated, and carries the reader's reason; the
`InvalidOperationException` of System.Text.Json is not thrown to the caller.

##### FileAssertJsonAssert_Run_OverContentLimit_FailsFileNamingLimit

**Scenario**: A valid JSON document of more than 1,024 bytes is checked with the small limits (1 KiB of content).

**Expected**: One error, `File '<file>' could not be read as JSON: The JSON content exceeds the fixed limit of 1,024
bytes`; no query is evaluated.

**Requirement coverage**: `FileAssert-FileAssertJsonAssert-ContentLimit`.

##### FileAssertJsonAssert_Run_WithinContentLimit_IsChecked

**Scenario**: A small valid JSON document is checked with the small limits.

**Expected**: No error; the query is evaluated.

**Requirement coverage**: `FileAssert-FileAssertJsonAssert-ContentLimit`.
