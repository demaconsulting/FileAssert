### FileAssertHtmlAssert Verification

This document describes the unit-level verification design for the `FileAssertHtmlAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertHtmlAssert.cs`.

#### Verification Approach

`FileAssertHtmlAssert` is verified with unit tests defined in `FileAssertHtmlAssertTests.cs`. Tests
create temporary HTML files with controlled content and assert on XPath query results, count
constraints, and text matching. Because the underlying HTML parser is lenient, parsing never
fails on syntactically imperfect markup; only IO failures (missing or inaccessible files) are
verified to produce errors.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertHtmlAssert.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| -------------------------- | ------------------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |
| `CapturingContext` | Test double captures `WriteError` calls for assertion of error wording. |
| `ThrowingFileContainer` | Test double simulates IO failures from `OpenEntry`. |
| `DirectoryFileContainer` | Real implementation; backs file-system fixtures used by the tests. |

#### Test Scenarios

##### FileAssertHtmlAssert_Create_ValidData_CreatesHtmlAssert

**Scenario**: `FileAssertHtmlAssert.Create` is called with valid data.

**Expected**: A non-null `FileAssertHtmlAssert` instance is returned.

##### FileAssertHtmlAssert_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertHtmlAssert.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertHtmlAssert_Run_ExactCount_Matches_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with an exact count assertion and the XPath
query returns exactly the expected number of elements.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertHtmlAssert_Run_ExactCount_Mismatch_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with an exact count assertion and the XPath
query returns a different number of elements.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertHtmlAssert_Run_MinMaxCount_WithinBounds_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with min/max count constraints and the XPath
query result count is within bounds.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertHtmlAssert_Run_MinCount_BelowMinimum_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a `min` count constraint and the XPath
query returns fewer elements than the minimum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertHtmlAssert_Run_MaxCount_ExceedsMaximum_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a `max` count constraint and the XPath
query returns more elements than the maximum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertHtmlAssert_Run_NonExistentFile_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a path that does not exist.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Missing file error path.

##### FileAssertHtmlAssert_Run_UnauthorizedAccess_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a container whose `OpenEntry` raises an
`UnauthorizedAccessException`.

**Expected**: Exactly one error is written reporting the IO failure; assertions are skipped.

**Boundary / error path**: IO (access-denied) error path.

##### FileAssertHtmlAssert_Run_InvalidXPathQuery_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a malformed XPath query string.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Invalid XPath query error path.

##### FileAssertHtmlAssert_Run_XPathExactTextMatch_Matches_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with an exact-text assertion and the XPath
result matches exactly.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertHtmlAssert_Run_XPathExactTextMatch_NoMatch_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with an exact-text assertion but the XPath
result does not match.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertHtmlAssert_Run_XPathContainsText_Matches_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a `contains` text assertion and the XPath
result contains the expected value.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertHtmlAssert_Run_XPathContainsText_NoMatch_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a `contains` text assertion but the XPath
result does not contain the expected value.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertHtmlAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a query for a missing element that declares none of `Count`,
`Min`, and `Max`, against a document that has no such element.

**Expected**: Exactly one error is written: `query '<query>' matched nothing` followed by `a query that declares
none of count, min, or max must match at least once`. This is the implicit minimum of one match.

##### FileAssertHtmlAssert_Run_QueryWithoutConstraint_Matches_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a query for an element that exists that declares no constraint.

**Expected**: No error is written to the context.

##### FileAssertHtmlAssert_Run_CountZero_MatchesNothing_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a query that matches nothing and declares `Count = 0`.

**Expected**: No error is written; a declared constraint replaces the implicit minimum.

##### FileAssertHtmlAssert_Run_MinZero_MatchesNothing_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a query that matches nothing and declares `Min = 0`.

**Expected**: No error is written; `min: 0` is the documented opt-out of the implicit minimum.

##### FileAssertHtmlAssert_Run_MaxOnly_MatchesNothing_NoError

**Scenario**: `FileAssertHtmlAssert.Run` is called with a query that matches nothing and declares only `Max = 5`.

**Expected**: No error is written; any declared constraint, including a lone maximum, replaces the default.

##### FileAssertHtmlAssert_Create_EmptyQueryList_ThrowsInvalidOperationException

**Scenario**: `FileAssertHtmlAssert.Create` is called with an empty list of queries.

**Expected**: An `InvalidOperationException` with the message `HTML assertion must specify at least one query`.

**Boundary / error path**: A block with no query would check nothing.

##### FileAssertHtmlAssert_Run_ParserThrowsUnexpectedException_FailsFileWithReason

**Scenario**: The entry stream throws a `NotSupportedException` on its first read, standing for a parser failure of a
type outside the I/O family.

**Expected**: One error, `File 'page.html' could not be parsed as an HTML document: parser gave up`.

##### FileAssertHtmlAssert_Run_CorruptEntryStream_FailsFileWithReason

**Scenario**: The entry stream throws an `InvalidDataException` on its first read.

**Expected**: One error that names the file, says it could not be parsed as an HTML document, and carries the reason.

##### FileAssertHtmlAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped

**Scenario**: The entry stream throws an `InvalidDataException` on its first read whose message is
`bad`, a carriage return, a line feed, and `File 'x' forged`.

**Expected**: One error on one line (no carriage return or line feed) that ends with `bad\r\nFile 'x' forged`, the
line break written as the escapes `\r\n`.

##### FileAssertHtmlAssert_Run_OutOfMemoryWhileParsing_PropagatesInsteadOfParseError

**Scenario**: The entry stream throws an `OutOfMemoryException` on its first read, and in a second run a plain
`Exception`.

**Expected**: The out-of-memory exception propagates to the caller (the safety net of the file) and nothing is reported
as a parse error; the plain exception is reported as `could not be parsed as an HTML document: parser failure`.

##### FileAssertHtmlAssert_Run_NonNodeQuery_FailsWithClearMessage

**Scenario**: The query `count(//p)`, which evaluates to a number, is run against an HTML page.

**Expected**: One error that names the query and says it `is not a valid XPath expression that selects nodes`.

##### FileAssertHtmlAssert_Run_OverDocumentLimit_FailsFileNamingLimit

**Scenario**: An HTML document of more than 1,024 bytes is checked with the small limits (1 KiB of content).

**Expected**: One error, `File '<file>' could not be parsed as an HTML document: The HTML document exceeds the fixed
limit of 1,024 bytes`.

**Requirement coverage**: `FileAssert-FileAssertHtmlAssert-DocumentLimits`.

##### FileAssertHtmlAssert_Run_NestingOverLimit_FailsFile

**Scenario**: A document of ten unclosed nested elements is checked with the small limits (five levels).

**Expected**: One error, `... could not be parsed as an HTML document: ` followed by the parser's message, which names
the nesting limit of five; the parser's plain exception is not thrown to the caller.

**Requirement coverage**: `FileAssert-FileAssertHtmlAssert-DocumentLimits`.

##### FileAssertHtmlAssert_Run_NestingWithinLimit_IsChecked

**Scenario**: A document of three nested elements is checked with the small limits.

**Expected**: No error; the query is evaluated.

**Requirement coverage**: `FileAssert-FileAssertHtmlAssert-DocumentLimits`.

##### FileAssertHtmlAssert_Run_VeryDeepDocument_FailsWithDefaultNestingLimit

**Scenario**: A document of 100,000 unclosed nested elements (the regression for a document that takes the parser
minutes without the option) is checked with the default limits.

**Expected**: One error whose parser message names the limit of 1,000 nested tags; the parser stops at the limit, so
the test is fast.

**Requirement coverage**: `FileAssert-FileAssertHtmlAssert-DocumentLimits`.
