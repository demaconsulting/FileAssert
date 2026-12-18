### FileAssertXmlAssert Verification

This document describes the unit-level verification design for the `FileAssertXmlAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertXmlAssert.cs`.

#### Verification Approach

`FileAssertXmlAssert` is verified with unit tests defined in `FileAssertXmlAssertTests.cs`. Tests
create temporary XML files with controlled content and assert on XPath query results, count
constraints, and text matching.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertXmlAssert.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------ | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |

#### Test Scenarios

##### FileAssertXmlAssert_Create_ValidData_CreatesXmlAssert

**Scenario**: `FileAssertXmlAssert.Create` is called with valid data.

**Expected**: A non-null `FileAssertXmlAssert` instance is returned.

##### FileAssertXmlAssert_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertXmlAssert.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertXmlAssert_Create_BlankQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertXmlAssert.Create` is called with a query that is blank or
whitespace-only.

**Expected**: An `InvalidOperationException` is thrown at construction time, before any file
system or XML parsing is attempted.

**Boundary / error path**: Blank-query validation guard.

##### FileAssertXmlAssert_Run_InvalidFile_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with a path that is not valid XML.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Invalid XML file error path.

##### FileAssertXmlAssert_Run_ExactCount_Matches_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with an exact count assertion and the XPath
query returns exactly the expected number of nodes.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertXmlAssert_Run_ExactCount_Mismatch_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with an exact count assertion and the XPath
query returns a different number of nodes.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertXmlAssert_Run_MinMaxCount_WithinBounds_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with min/max count constraints and the XPath
query result count is within bounds.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertXmlAssert_Run_MinCount_NotMet_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with a `min` count constraint and the XPath
query returns fewer nodes than the minimum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertXmlAssert_Run_MaxCount_Exceeded_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with a `max` count constraint and the XPath
query returns more nodes than the maximum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertXmlAssert_Run_InvalidXPathQuery_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with a malformed XPath query string.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Invalid XPath query error path.

##### FileAssertXmlAssert_Run_XPathExactTextMatch_Matches_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with an exact-text assertion and the first
XPath result node matches exactly.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertXmlAssert_Run_XPathExactTextMatch_NoMatch_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with an exact-text assertion but the XPath
result does not match.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertXmlAssert_Run_XPathContainsText_Matches_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with a `contains` text assertion and the XPath
result contains the expected value.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertXmlAssert_Run_XPathContainsText_NoMatch_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with a `contains` text assertion but the XPath
result does not contain the expected value.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertXmlAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError

**Scenario**: `FileAssertXmlAssert.Run` is called with a query for a missing element that declares none of `Count`,
`Min`, and `Max`, against a document that has no such element.

**Expected**: Exactly one error is written: `query '<query>' matched nothing` followed by `a query that declares
none of count, min, or max must match at least once`. This is the implicit minimum of one match.

##### FileAssertXmlAssert_Run_QueryWithoutConstraint_Matches_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with a query for an element that exists that declares no constraint.

**Expected**: No error is written to the context.

##### FileAssertXmlAssert_Run_CountZero_MatchesNothing_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with a query that matches nothing and declares `Count = 0`.

**Expected**: No error is written; a declared constraint replaces the implicit minimum.

##### FileAssertXmlAssert_Run_MinZero_MatchesNothing_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with a query that matches nothing and declares `Min = 0`.

**Expected**: No error is written; `min: 0` is the documented opt-out of the implicit minimum.

##### FileAssertXmlAssert_Run_MaxOnly_MatchesNothing_NoError

**Scenario**: `FileAssertXmlAssert.Run` is called with a query that matches nothing and declares only `Max = 5`.

**Expected**: No error is written; any declared constraint, including a lone maximum, replaces the default.

##### FileAssertXmlAssert_Create_EmptyQueryList_ThrowsInvalidOperationException

**Scenario**: `FileAssertXmlAssert.Create` is called with an empty list of queries.

**Expected**: An `InvalidOperationException` with the message `XML assertion must specify at least one query`.

**Boundary / error path**: A block with no query would check nothing.
