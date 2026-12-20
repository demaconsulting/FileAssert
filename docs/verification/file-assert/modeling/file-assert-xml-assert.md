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

##### FileAssertXmlAssert_Run_NonElementQuery_FailsWithClearMessage

**Scenario**: A theory over `count(//item)`, `string(//item)`, `not(//item)`, `//item/@id`, and `//item/text()`,
none of which selects elements.

**Expected**: One error that says the query `must select elements`; nothing is thrown.

##### FileAssertXmlAssert_Run_MalformedXPath_ReportsInvalidExpression

**Scenario**: The query `//item[` is evaluated.

**Expected**: One error, `is not a valid XPath expression`.

##### FileAssertXmlAssert_Run_DtdEntityBomb_IsInertAndFailsFile

**Scenario**: A document whose DTD defines nine levels of entities, each ten references to the one before (a billion
characters if expanded), and whose root refers to the last.

**Expected**: One error, `could not be parsed as an XML document`, returned at once: the DTD is ignored, so nothing
expands.

##### FileAssertXmlAssert_Run_DoctypeDeclaration_IsAcceptedAndIgnored

**Scenario**: A document with a `DOCTYPE` and an internal subset that no content refers to, queried with `//item`.

**Expected**: No error; the declaration is accepted and skipped.

##### FileAssertXmlAssert_Run_ExternalDtdReference_IsNotFollowed

**Scenario**: A document whose `DOCTYPE` names an external DTD at an address that cannot be reached.

**Expected**: No error and no delay; the reference is never followed because no resolver is set.

##### FileAssertXmlAssert_Run_UndeclaredEntityReference_FailsFile

**Scenario**: A document that refers to `&custom;` without any DTD.

**Expected**: One error, `could not be parsed as an XML document`.

##### FileAssertXmlAssert_Run_UndecodableBytesInDeclaration_FailsFileCleanly

**Scenario**: An XML declaration whose version value holds a `0xFF` byte, reduced from an input found by fuzzing that
made the XML reader throw an `ArgumentOutOfRangeException`.

**Expected**: One error, `could not be parsed as an XML document`; nothing is thrown.

##### FileAssertXmlAssert_Run_CorruptEntryStream_FailsFileWithReason

**Scenario**: The entry stream throws an `InvalidDataException` on its first read.

**Expected**: One error, `File 'data' could not be parsed as an XML document: A local file header is corrupt.`

##### FileAssertXmlAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped

**Scenario**: The entry stream throws an `InvalidDataException` on its first read whose message is
`bad`, a carriage return, a line feed, and `File 'x' forged`.

**Expected**: One error on one line (no carriage return or line feed), `File 'data' could not be parsed as an XML
document: bad\r\nFile 'x' forged`, the line break written as the escapes `\r\n`.

##### FileAssertXmlAssert_Run_OverDocumentLimit_FailsFileNamingLimit

**Scenario**: A well-formed XML document of more than 1,024 bytes is checked with the small limits (1 KiB of content).

**Expected**: One error, `File '<file>' could not be parsed as an XML document: The XML document exceeds the fixed
limit of 1,024 bytes`.

**Requirement coverage**: `FileAssert-FileAssertXmlAssert-DocumentLimits`.

##### FileAssertXmlAssert_Run_NestingOverLimit_FailsFile

**Scenario**: A well-formed document of six nested elements is checked with the small limits (five levels).

**Expected**: One error, `... could not be parsed as an XML document: The XML document is nested deeper than the fixed
limit of 5 levels`.

**Requirement coverage**: `FileAssert-FileAssertXmlAssert-DocumentLimits`.

##### FileAssertXmlAssert_Run_NestingAtLimit_IsChecked

**Scenario**: A document of five nested elements is checked with the small limits.

**Expected**: No error; the boundary is inclusive and the query is evaluated.

**Requirement coverage**: `FileAssert-FileAssertXmlAssert-DocumentLimits`.

##### FileAssertXmlAssert_Run_VeryDeepDocument_FailsWithDefaultNestingLimit

**Scenario**: A document of 100,000 unclosed nested elements (the regression for a document that takes half a minute to
parse without the guard) is checked with the default limits.

**Expected**: One error naming the limit of 1,000 levels; the scan stops at the limit, so the test is fast.

**Requirement coverage**: `FileAssert-FileAssertXmlAssert-DocumentLimits`.

##### FileAssertXmlAssert_Run_DepthAtDefaultLimit_IsChecked

**Scenario**: A well-formed document of exactly 1,000 nested elements is checked with the default limits.

**Expected**: No error: the default limit accepts its own boundary.

**Requirement coverage**: `FileAssert-FileAssertXmlAssert-DocumentLimits`.
