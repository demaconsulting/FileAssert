### FileAssertTest Verification

This document describes the unit-level verification design for the `FileAssertTest` unit. It
defines the test scenarios and dependency usage for `Modeling/FileAssertTest.cs`.

#### Verification Approach

`FileAssertTest` is verified with unit tests defined in `FileAssertTestTests.cs`. Tests supply
controlled `FileAssertTestData` instances and assert on filter matching behavior, creation
validation, and execution delegation. The failure header and the failure containment are verified through the
`IContext` interface that the unit reports to: a recording context (see *Dependencies*) captures the order and kind of
every write, which a real `Context` cannot show without parsing its output.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertTest.cs`
meets the project minimum threshold. Every failure header is one line of at most the bounded length, and is written at
most once per test.

#### Dependencies

| Dependency | Usage in Tests |
| ------------------- | ---------------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags where its real recording is the subject. |
| `FileAssertFile` | Used directly (not mocked) — called through `FileAssertTest.Run`. |
| `MessageText` | Used directly (not mocked); the tests also use it to compute the expected bounded text. |
| `RecordingContext` | `IContext` stub: records each error, unexpected error, and note in order; can throw once. |
| `FailingOnceContext` | `IContext` stub whose first error write throws; later writes are recorded. |

`RecordingContext` is needed because the failure header is an error note, which a real `Context` records only as text,
and because an unexpected failure must be provoked inside a file entry. `FailingOnceContext` provokes the failure that
the outermost guard contains and shows that the next entry still runs.

The stubs are private test types; they implement only the members that the unit calls, and the production code is not
changed to accommodate them.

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

##### FileAssertTest_MatchesFilter_NullFilters_ThrowsArgumentNullException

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
context (`FailingOnceContext`) throws on its first error write, so the first entry fails with an exception no inner
handler expects.

**Expected**: `Run` does not throw. The first entry is reported as `Test 'Docs' pattern 'a-*.none' failed unexpectedly:
InvalidOperationException: context broke`, and the second entry still runs and reports its own error.

**Boundary / error path**: The outermost guard of the failure containment.

##### FileAssertTest_Create_Description_IsKeptTrimmed

**Scenario**: `FileAssertTest.Create` is called with a description that has blanks at both ends.

**Expected**: `Description` holds the text without the blanks.

##### FileAssertTest_Create_NoDescription_IsNull

**Scenario**: `FileAssertTest.Create` is called with no description.

**Expected**: `Description` is `null`.

##### FileAssertTest_Create_BlankDescription_ThrowsInvalidOperationException

**Scenario**: `FileAssertTest.Create` is called with a description that is empty, only blanks, or only a tab and a line
break.

**Expected**: An `InvalidOperationException` with `Test 'Alpha' has an empty description - give it a value or remove
it`.

**Boundary / error path**: The backstop for a blank description in data not read from a configuration file.

##### FileAssertTest_Create_NameWithLineBreakOrControl_ThrowsInvalidOperationException

**Scenario**: `FileAssertTest.Create` is called with a name that holds a line feed, a carriage return, a tab, a null
character, an escape character, the next-line character, or a line or paragraph separator.

**Expected**: An `InvalidOperationException` with `Test name must be a single line without control characters`, which
does not echo the name.

**Boundary / error path**: The backstop for a name in data not read from a configuration file.

##### FileAssertTest_Create_SingleLineName_IsKept

**Scenario**: `FileAssertTest.Create` is called with a one-line name that holds spaces, punctuation, and non-ASCII
letters.

**Expected**: `Name` is the name as written.

##### FileAssertTest_Run_DescribedTestFails_WritesHeaderOnceBeforeFirstError

**Scenario**: A test with a description holds two entries that match nothing; it is run against a context that records
each call in order.

**Expected**: Three calls: one error note, `Test 'Docs' failed - description: The docs are generated`, then the two
errors, each with its own `matched no files` text.

##### FileAssertTest_Run_TestWithoutDescriptionFails_WritesNameOnlyHeader

**Scenario**: A test without a description holds one entry that matches nothing.

**Expected**: Two calls: the error note `Test 'Docs' failed` exactly, then the error. No call mentions a description or
is empty.

##### FileAssertTest_Run_PassingTest_WritesNoHeader

**Scenario**: A test with a description, and a test without one, each hold an entry that passes when nothing matches.

**Expected**: The context receives no call at all.

##### FileAssertTest_Run_SeveralFailures_WriteOneHeader

**Scenario**: A test without a description holds four entries: three that fail (one matches nothing and declares no
constraint, one more of the same kind, and one that declares a minimum of one) and one that passes (a count of zero over
an empty folder). The test is run against the recording context.

**Expected**: The first recorded call is the error note `Test 'Docs' failed`, there is exactly one error note, and three
errors follow.

**Boundary / error path**: The header is written once for the test, not once for each failing entry.

##### FileAssertTest_Run_MultiLineDescription_HeaderIsOneLine

**Scenario**: A failing test has a description with line breaks, indentation, and repeated blanks.

**Expected**: The header is `Test 'Docs' failed - description: First line second line third line`, on one line.

##### FileAssertTest_Run_FailingTest_HeaderIsNotAnError

**Scenario**: A described test with two failing entries is run on a real silent `Context`.

**Expected**: `ErrorCount` is 2, three messages are recorded with the header first, `OutputLines` is empty, and the
exit code is 1.

##### FileAssertTest_Run_DescriptionWithControlCharacters_HeaderEscapesThem

**Scenario**: A theory over a failing test whose description holds an ANSI escape sequence (`\u001B[31m`), a
right-to-left override, a mix of an escape character with a line feed, a carriage return and line feed, a tab, and a
next line character, and a null character.

**Expected**: The header is `Test 'Docs' failed - description: ` followed by the description with the whitespace folded
to single spaces and every other control or bidirectional character written as `\uXXXX`; the header holds no control
character.

**Boundary / error path**: Whitespace folds, other controls are escaped.

##### FileAssertTest_Run_NameWithBidirectionalControl_HeaderEscapesIt

**Scenario**: A failing test is named `Do\u202Ecs` (a right-to-left override, which the name check allows).

**Expected**: The header is `Test 'Do\u202Ecs' failed` and the error line that names the test shows the name the same
way; the error line holds no raw override.

##### FileAssertTest_Run_OversizedDescription_HeaderIsBoundedOnFoldedText

**Scenario**: A failing test whose description is 100 nine-letter words on separate lines (999 characters when folded).

**Expected**: The header is `Test 'Docs' failed - description: ` followed by the first 200 characters of the folded text
and `...`; `Description` still holds the full text.

**Boundary / error path**: The bound is applied to the folded one-line text.

##### FileAssertTest_Run_LongMultiLineDescription_HeaderIsBoundedFoldedLine

**Scenario**: A theory of 15 descriptions: 400 words separated by mixed whitespace runs; texts of 199, 200, and 201
characters; a letter or an emoji that follows the bound, with and without a space before it; an emoji that straddles,
ends at, or follows the bound; bidirectional controls and control characters just before the bound; the line and
paragraph separators, a no-break space, and an ideographic space between words; 50,000 blanks and 50,000 line breaks
between words; and a single word. Each description is used by a failing test run against the recording context.

**Expected**: The one error note equals `Test 'Docs' failed - description: ` followed by the text that folding the whole
description and then sanitizing it gives, holds no line feed, and is at most the prefix plus 200 characters plus the
ellipsis long.

**Boundary / error path**: The fold reads only a bounded prefix of the description; this proves that the shortcut
changes nothing that can be seen, at and around the bound and for characters that are cut or escaped there.

##### FileAssertTest_Run_OversizedName_MessagesAreBoundedAndFilterUsesFullName

**Scenario**: A failing test with a 300-character name.

**Expected**: The header is `Test '<first 200 characters>...' failed`, the error line names the test the same way, and
`MatchesFilter` is true for the full name and false for the shown (bounded) text.

**Boundary / error path**: A name longer than the display bound; matching uses the full value.

##### FileAssertTest_Create_OversizedName_MessageIsBounded

**Scenario**: `FileAssertTest.Create` is called with a 300-character name and a blank description.

**Expected**: The message names the first 200 characters of the name followed by `...`.

##### FileAssertTest_Create_NameWithBidirectionalControl_MessageEscapesIt

**Scenario**: `FileAssertTest.Create` is called with that name and a blank description.

**Expected**: The message is `Test 'Do\u202Ecs' has an empty description - give it a value or remove it`.

**Boundary / error path**: The name is escaped in a rejection message.

##### FileAssertTest_Run_UnexpectedFailure_HeaderThenUnexpectedError

**Scenario**: A context whose first ordinary error write throws is used with a failing test.

**Expected**: The header is written first, then the failure arrives through the unexpected-error member with the
`failed unexpectedly` text.

##### FileAssertTest_Run_UnexpectedFailureWithUnsafeAndOversizedNameAndPattern_MessageIsEscapedAndBounded

**Scenario**: A test whose name is a right-to-left override followed by 300 letters (the name check allows it) and whose
only entry has a pattern of 300 letters is run against the recording context that throws on its first ordinary error
write, so the outermost guard reports the failure.

**Expected**: Exactly one unexpected error is recorded; it contains `failed unexpectedly`, starts with the name with the
override written as `\u202E` and the escaped name cut at 200 characters (so fewer than 200 letters follow the escape),
shows the pattern as its first 200 characters followed by `...'`, and holds no raw override.

**Boundary / error path**: Configuration text that is both unsafe and oversized, in the message of the last tier of the
failure containment.
