### FileAssertFile Verification

This document describes the unit-level verification design for the `FileAssertFile` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertFile.cs`.

#### Verification Approach

`FileAssertFile` is verified with unit tests defined in `FileAssertFileTests.cs`. Tests create
temporary directories with controlled file sets and assert on constraint evaluation and error
reporting behavior.

Glob matching semantics are additionally pinned by the characterization tests in
`FileAssertFileGlobTests.cs` (see [Glob Characterization Tests](#glob-characterization-tests)).

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertFile.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| -------------- | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |
| `ScratchDirectory` (FileScope) | Test-only fixture: temporary folders and links for the glob tests. |

#### Test Scenarios

##### FileAssertFile_Create_ValidData_CreatesFile

**Scenario**: `FileAssertFile.Create` is called with valid data containing a pattern.

**Expected**: A non-null `FileAssertFile` instance is returned.

##### FileAssertFile_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertFile.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertFile_Create_NullPattern_ThrowsInvalidOperationException

**Scenario**: `FileAssertFile.Create` is called with data whose `Pattern` is `null`.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Null pattern validation.

##### FileAssertFile_Create_BlankPattern_ThrowsInvalidOperationException

**Scenario**: `FileAssertFile.Create` is called with data whose `Pattern` is blank.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Blank pattern validation.

##### FileAssertFile_Run_NoMatchingFiles_NoConstraints_WritesError

**Scenario**: `FileAssertFile.Run` is called with a pattern that matches no files and none of `min`,
`max`, and `count` is specified.

**Expected**: The error `Error: pattern '<pattern>' matched no files` is written to the context; exit
code is 1.

**Boundary / error path**: The default minimum of one file.

##### FileAssertFile_Run_NoMatchingFiles_WithTestName_NamesTest

**Scenario**: The file is created with a test name, and `Run` is called with a pattern that matches no
files.

**Expected**: The message is `Error: pattern '<pattern>' in test '<name>' matched no files`.

##### FileAssertFile_Run_NoMatchingFiles_WithoutTestName_OmitsTest

**Scenario**: The file is created without a test name, and `Run` is called with a pattern that matches
no files.

**Expected**: The message does not contain `in test`.

##### FileAssertFile_Run_NoMatchingFiles_ExplicitMinZero_NoError

**Scenario**: `Run` is called with `min: 0` and a pattern that matches no files.

**Expected**: No errors are written; exit code is 0.

**Boundary / error path**: An explicit `min` replaces the default minimum.

##### FileAssertFile_Run_NoMatchingFiles_CountZero_NoError

**Scenario**: `Run` is called with `count: 0` and a pattern that matches no files.

**Expected**: No errors are written; exit code is 0.

##### FileAssertFile_Run_NoMatchingFiles_MaxZero_NoError

**Scenario**: `Run` is called with `max: 0` and a pattern that matches no files.

**Expected**: No errors are written; exit code is 0.

##### FileAssertFile_Run_NoMatchingFiles_MaxOnly_NoError

**Scenario**: `Run` is called with `max: 5` only and a pattern that matches no files.

**Expected**: No errors are written; exit code is 0, because an explicit upper bound replaces the
default minimum.

##### FileAssertFile_Run_NoMatchingFiles_ExplicitMin_KeepsCountMessage

**Scenario**: `Run` is called with `min: 2` and a pattern that matches no files.

**Expected**: The message is `Pattern '<pattern>' matched 0 file(s), but expected at least 2`, not the
no-match message; exit code is 1.

##### FileAssertFile_Run_NoMatchingFiles_WithArchive_NamesArchive

**Scenario**: `Run` is called with the archive overload and the display path `outer.zip` for a
pattern that matches no files.

**Expected**: The message ends with ` matched no files in 'outer.zip'`; exit code is 1.

##### FileAssertFile_Run_WithMatchingFiles_NoConstraints_NoError

**Scenario**: `FileAssertFile.Run` is called with a pattern that matches one or more files and no
constraints are specified.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertFile_Run_TooFewFiles_WritesError

**Scenario**: `FileAssertFile.Run` is called with a `min` constraint but fewer than the required
files match the pattern.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertFile_Run_TooManyFiles_WritesError

**Scenario**: `FileAssertFile.Run` is called with a `max` constraint but more files than allowed
match the pattern.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertFile_Run_WithContentRule_ContentContainsValue_NoError

**Scenario**: `FileAssertFile.Run` is called with a `contains` text rule; the matching file
contains the expected text.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertFile_Run_WithContentRule_ContentMissingValue_WritesError

**Scenario**: `FileAssertFile.Run` is called with a `contains` text rule; the matching file does
not contain the expected text.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertFile_Run_WrongCount_WritesError

**Scenario**: `FileAssertFile.Run` is called with an exact `count` constraint but the actual file
count differs.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertFile_Run_TooSmall_WritesError

**Scenario**: `FileAssertFile.Run` is called with a minimum file size constraint; the matching
file is smaller than the minimum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertFile_Run_TooLarge_WritesError

**Scenario**: `FileAssertFile.Run` is called with a maximum file size constraint; the matching
file is larger than the maximum.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertFile_Run_MultipleFiles_MultipleViolateSizeConstraints_WritesErrorForEachViolation

**Scenario**: Multiple files match the pattern; more than one violates the size constraints.

**Expected**: A separate error is written for each violation; exit code is non-zero.

##### FileAssertFile_Run_MultipleFiles_MultipleFailContentRule_WritesErrorForEachViolation

**Scenario**: Multiple files match the pattern; more than one fails a content rule.

**Expected**: A separate error is written for each violation; exit code is non-zero.

#### Glob Characterization Tests

`FileAssertFileGlobTests.cs` records the glob matching semantics of the Microsoft.Extensions.FileSystemGlobbing
engine as they were before the switch to FileScope. These tests are regression guards: they are not linked
to a requirement and are not evidence for one. They exist so that a later change of matching engine
shows up as an explicit, reviewable edit of an expectation, and the scenarios that differ under FileScope
are marked as such below and in the test remarks.

The matched set is observed by running `FileAssertFile.Run` with a size limit of zero and recording
which entries the container is asked to size. Pattern-only scenarios use an in-test entry list so that
names with `?`, `[`, or `{` (illegal on Windows) behave the same on every operating system. Directory
scenarios use a scratch folder from the FileScope test fixture. The link scenarios create their links with
the fixture, call `RequireLink` first, and skip with the reported reason where the machine cannot create
the link (a symbolic link on Windows needs Developer Mode); the fixture's require-links environment
variable turns a skip into a failure. No scenario needs administrator rights, and no scenario builds a
link cycle, which the engine cannot traverse.

##### FileAssertFile_Run_GlobWildcards_MatchesExpectedEntries

**Scenario**: `*`, `**`, `*.txt`, `**/*.txt`, `sub/**/z.txt`, `*/*.txt`, and similar patterns run against a
fixed entry list.

**Expected**: `*` stays inside one path segment; `**` spans zero or more segments; the matched set equals
the recorded one. A pattern that matches nothing yields an empty set.

##### FileAssertFile_Run_GlobDotEntries_MatchesExpectedEntries

**Scenario**: Patterns such as `.*`, `**/.*`, and `**/.git/**` run against names that start with a dot.

**Expected**: Dot-prefixed names and the contents of dot folders are matched by `*` and `**`.

##### FileAssertFile_Run_GlobCase_IgnoresCaseOnEveryOs

**Scenario**: Patterns written in a different case than the entry names, such as `*.TXT` and `SUB/*.TXT`.

**Expected**: The entries match on every operating system.

##### FileAssertFile_Run_GlobNames_SpacesAndUnicode_MatchesExpectedEntries

**Scenario**: Names with a space or a non-ASCII letter, a pattern in a different case, and patterns with a
leading or trailing space.

**Expected**: Spaces and non-ASCII letters match literally and ignore case; a leading or trailing space in a
pattern is significant and matches nothing here.

##### FileAssertFile_Run_GlobMetaCharacters_AreLiteral

**Scenario**: `?`, `[ab]`, `[a-z]`, `{a,b}`, and a leading `!` in patterns, run against names that contain
those characters.

**Expected**: Every character is literal. Differs under FileScope, where `?` and `[...]` are wildcards.

##### FileAssertFile_Run_GlobDoubleStarInsideSegment_IsAccepted

**Scenario**: `**.txt` and `s**/z.txt`.

**Expected**: Both are accepted: `**.txt` spans folders and `s**/z.txt` acts like `s*/z.txt`. Differs under
FileScope, where the pattern is rejected.

##### FileAssertFile_Run_GlobTrailingSlash_MatchesExpectedEntries

**Scenario**: `sub/`, `sub/**/`, `*/`, `**/`, `./`, `a.txt/`.

**Expected**: A trailing slash after a folder name, `*`, or `**` selects everything beneath it; after a file
name it matches nothing. Differs under FileScope, where the pattern matches nothing.

##### FileAssertFile_Run_GlobLeadingAndEmptySegments_MatchesExpectedEntries

**Scenario**: `./a.txt`, `/a.txt`, `//a.txt`, `\a.txt`, `sub/./z.txt`, `sub//z.txt`, `.`.

**Expected**: Leading separators and `.` segments are dropped; an empty segment inside a pattern acts as a
folder wildcard (`sub//z.txt` matches `sub/deep/z.txt`). Differs under FileScope for a leading `/` and `//`.

##### FileAssertFile_Run_GlobOutsideOrAbsolutePattern_MatchesNothing

**Scenario**: `../a.txt`, `C:/a.txt`, `/tmp/a.txt`.

**Expected**: No entry matches.

##### FileAssertFile_Run_GlobDotDotAfterStart_ThrowsArgumentException

**Scenario**: `sub/../a.txt`, `**/../a.txt`, `x/*/../y`, and similar, run once.

**Expected**: `FileAssertFile.Create` succeeds and `Run` throws an `ArgumentException`. Differs under
FileScope.

##### FileAssertFile_Run_GlobBackslashes_ReplacedByForwardSlashes

**Scenario**: Patterns with backslash separators such as `sub\*.txt` and `**\*.txt`.

**Expected**: Backslashes are replaced by forward slashes everywhere, so the entries match as with `/`.

##### FileAssertFile_Run_GlobNoMatch_ImplicitMinimum_ReportsError and FileAssertFile_Run_GlobNoMatch_CountZero_NoError

**Scenario**: A pattern that matches nothing, once without a count constraint and once with `count: 0`.

**Expected**: The default-minimum error text is unchanged; `count: 0` produces no error.

##### FileAssertFile_Run_GlobDirectory_MatchesExpectedEntries

**Scenario**: A representative selection of the patterns above run against a real directory.

**Expected**: The matched set equals the one for the entry list; matching ignores case on every operating
system because it works on entry names, not on the file system.

##### FileAssertFile_Run_GlobDirectory_CaseSensitiveFileSystem_BothCasesMatch

**Scenario**: `A.txt` and `a.txt` coexist on a case-sensitive file system.

**Expected**: Both match a pattern in either case. Skipped where the file system folds case.

##### FileAssertFile_Run_GlobDirectory_WindowsHiddenAttribute_StillMatches

**Scenario**: A file and a folder carry the Windows hidden attribute.

**Expected**: They are matched like any other entry. Skipped off Windows.

##### FileAssertFile_Run_GlobDirectory_FoldersAreNotMatches

**Scenario**: A folder named like a file, and an empty folder.

**Expected**: Only files are matched; an empty folder is invisible; a folder name as a pattern matches
nothing.

##### FileAssertFile_Run_GlobDirectory_ZeroLengthSpaceAndUnicodeNames_Match

**Scenario**: A zero-length file and names with a space or a non-ASCII letter.

**Expected**: All are matched.

##### FileAssertFile_Run_GlobDirectory_MissingBaseFolder_MatchesNothing

**Scenario**: The container base folder does not exist.

**Expected**: No match and no exception.

##### FileAssertFile_Run_GlobDirectory_AbsoluteAndParentPatterns_MatchNothing

**Scenario**: The exact absolute path (native and forward-slash forms) and a `../` path of an existing file.

**Expected**: No match.

##### FileAssertFile_Run_GlobDirectory_FolderLink_IsFollowedAndCountedTwice

**Scenario**: A junction (Windows) or folder symbolic link points to a folder that holds a file.

**Expected**: The link is followed, so the file is matched under both the real and the link path. Skipped
where the link cannot be created.

##### FileAssertFile_Run_GlobDirectory_FileSymbolicLink_CountsByLinkName

**Scenario**: A symbolic link to a file.

**Expected**: Both the link name and the file name are matched. Skipped where the link cannot be created.

##### FileAssertFile_Run_GlobDirectory_HardLink_CountsAsTwoFiles

**Scenario**: A hard link to a file.

**Expected**: Both names are matched.

##### FileAssertFile_Run_GlobZipEntryNames_MatchesExpectedEntries

**Scenario**: A zip archive whose entry names contain folders, a backslash, a directory marker, and the forms
`./c.txt`, `a//b.txt`, `/rooted.txt`, and `x/../y.txt`.

**Expected**: Folders and case behave as for a directory; the directory marker is never matched; odd forms
are reported under their normalized names (`c.txt`, `a/b.txt`, `y.txt`); a rooted name never matches.

##### FileAssertFile_Run_GlobZip_DotDotPattern_ThrowsArgumentException

**Scenario**: A pattern with `..` after the start runs against a zip container.

**Expected**: An `ArgumentException` is thrown, as for a directory.

##### FileAssertFile_Run_GlobZipEntryWithDotDot_NormalizedNameNotFound_ThrowsIOException

**Scenario**: The zip entry `x/../y.txt` matches the pattern `y.txt` and a size limit is declared.

**Expected**: An `IOException` is thrown, because the normalized name is not an entry of the archive.

##### FileAssertFile_Run_GlobNestedZip_PatternsMatchAtEveryLevel

**Scenario**: A zip archive nested in a zip archive, with patterns in a different case at every level.

**Expected**: Every level matches and no error is written.
