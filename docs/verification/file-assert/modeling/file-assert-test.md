### FileAssertTest Verification

This document describes the unit-level verification design for the `FileAssertTest` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertTest.cs`.

#### Verification Approach

`FileAssertTest` is verified with unit tests defined in `FileAssertTestTests.cs`. Tests supply
controlled `FileAssertTestData` instances and assert on filter matching behavior, creation
validation, and execution delegation.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertTest.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------------- | ---------------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |
| `FileAssertFile` | Used directly (not mocked) — called through `FileAssertTest.Run`. |

#### Test Scenarios

##### FileAssertTest_Create_ValidData_CreatesTest

**Scenario**: `FileAssertTest.Create` is called with valid data containing a name and files list.

**Expected**: A non-null `FileAssertTest` instance is returned with correct properties.

##### FileAssertTest_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertTest.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null guard on data.

##### FileAssertTest_Create_NullName_ThrowsInvalidOperationException

**Scenario**: `FileAssertTest.Create` is called with data whose `Name` property is `null`.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Null name validation.

##### FileAssertTest_Create_WhitespaceName_ThrowsInvalidOperationException

**Scenario**: `FileAssertTest.Create` is called with data whose `Name` property is whitespace.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Whitespace name validation.

##### FileAssertTest_Create_NoFiles_ThrowsInvalidOperationException

**Scenario**: `FileAssertTest.Create` is called with data that has a name and no `Files` list.

**Expected**: An `InvalidOperationException` with `Test '<name>' must specify at least one entry under
'files:'` is thrown.

**Boundary / error path**: A test that would pass without checking anything.

##### FileAssertTest_Create_EmptyFiles_ThrowsInvalidOperationException

**Scenario**: `FileAssertTest.Create` is called with data that has a name and an empty `Files` list.

**Expected**: The same `InvalidOperationException` is thrown.

##### FileAssertTest_Create_NullOrBlankTag_ThrowsInvalidOperationException

**Scenario**: A theory calls `FileAssertTest.Create` with the tags `smoke` followed by a null, an empty, or a
whitespace-only tag.

**Expected**: An `InvalidOperationException` with `Test 'Alpha' has an empty tag at index 1 of 'tags:' - give it a
value or remove it` is thrown.

**Boundary / error path**: A tag that no filter can select and that a filtered run would dereference.

##### FileAssertTest_Create_NullFileEntry_ThrowsInvalidOperationException

**Scenario**: `FileAssertTest.Create` is called with a `Files` list whose only entry is null.

**Expected**: An `InvalidOperationException` with `Test 'Alpha' has an empty entry under 'files:' - add a pattern
or remove it` is thrown, not a `NullReferenceException`.

##### FileAssertTest_Create_ValidData_PassesTestNameToFiles

**Scenario**: `FileAssertTest.Create` is called with valid data.

**Expected**: Each created `FileAssertFile` has the test name as its `TestName`.

##### FileAssertTest_MatchesFilter_EmptyFilters_ReturnsTrue

**Scenario**: `FileAssertTest.MatchesFilter` is called with an empty filter list.

**Expected**: Returns `true` (no filter means run all tests).

##### FileAssertTest_MatchesFilter_MatchingName_ReturnsTrue

**Scenario**: `FileAssertTest.MatchesFilter` is called with a filter list containing the test name.

**Expected**: Returns `true`.

##### FileAssertTest_MatchesFilter_MatchingTag_ReturnsTrue

**Scenario**: `FileAssertTest.MatchesFilter` is called with a filter list containing one of the
test's tags.

**Expected**: Returns `true`.

##### FileAssertTest_MatchesFilter_NonMatchingFilter_ReturnsFalse

**Scenario**: `FileAssertTest.MatchesFilter` is called with a filter list containing neither the
test name nor any of its tags.

**Expected**: Returns `false`.

##### FileAssertTest_MatchesFilter_CaseInsensitiveName_ReturnsTrue

**Scenario**: `FileAssertTest.MatchesFilter` is called with a filter that differs only in case
from the test name.

**Expected**: Returns `true`.

##### FileAssertTest_MatchesFilter_CaseInsensitiveTag_ReturnsTrue

**Scenario**: `FileAssertTest.MatchesFilter` is called with a filter that differs only in case
from a test tag.

**Expected**: Returns `true`.

##### FileAssertTest_MatchesFilter_NullFilterEntry_ReturnsFalse

**Scenario**: `FileAssertTest.MatchesFilter` is called with a filter list whose only entry is null.

**Expected**: Returns `false` and does not throw: the comparison is null-tolerant.

##### FileAssertTest_Create_NullFilters_ThrowsArgumentNullException

**Scenario**: `FileAssertTest.MatchesFilter` is called with a `null` filters argument.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null filters guard.

##### FileAssertTest_Run_RunsAllFiles

**Scenario**: `FileAssertTest.Run` is called on a test with multiple file entries.

**Expected**: All file entries are evaluated.

##### FileAssertTest_Run_NullContext_ThrowsArgumentNullException

**Scenario**: `FileAssertTest.Run` is called with a `null` context.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null context guard.

##### FileAssertTest_Run_NullBasePath_ThrowsArgumentNullException

**Scenario**: `FileAssertTest.Run` is called with a `null` base path.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null base path guard.

##### FileAssertTest_Run_FileEntryThrows_FailsAndRunsNextEntry

**Scenario**: A test holds two file entries that each match nothing and so each write a `matched no files` error. The
context throws on its first error write, so the first entry fails with an exception no inner handler expects.

**Expected**: `Run` does not throw. The first entry is reported as `Test 'Docs' pattern 'a-*.none' failed unexpectedly:
InvalidOperationException: context broke`, and the second entry still runs and reports its own error.

**Boundary / error path**: The outermost guard of the failure containment.
