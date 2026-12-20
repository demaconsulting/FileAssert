### FileAssertFile Verification

This document describes the unit-level verification design for the `FileAssertFile` unit. It
defines the test scenarios and dependency usage for
`Modeling/FileAssertFile.cs`.

#### Verification Approach

`FileAssertFile` is verified with unit tests defined in `FileAssertFileTests.cs`. Tests create
temporary directories with controlled file sets and assert on constraint evaluation and error
reporting behavior.

Glob matching semantics are additionally pinned by the regression tests in
`FileAssertFileGlobTests.cs` (see *Glob Regression Tests* below).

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
| FileScope (OTS) | Used for real by the code under test; the tests never mock it. |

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

##### FileAssertFile_Run_PatternAndTestNameWithControlCharacters_MessageEscapesThem

**Scenario**: The file is created with the pattern `a\u001B-*.txt` (an escape character) and the test name `Do\u202Ecs`
(a right-to-left override), and `Run` is called on an empty directory.

**Expected**: The message is `Error: pattern 'a\u001B-*.txt' in test 'Do\u202Ecs' matched no files`, written with the
escapes as text; the log holds neither raw character.

##### FileAssertFile_Run_OversizedPatternAndTestName_MessagesAreBounded

**Scenario**: An entry with a 301-character pattern that matches nothing, owned by a test with a 300-character name, is
run against an empty directory; `Create` is called with a rejected (drive-qualified) pattern of 303 characters and the
same name.

**Expected**: The error is
`Error: pattern '<first 200 characters>...' in test '<first 200 characters>...' matched no files`; the rejection message
starts with `Invalid pattern '<first 200 characters>...' in test '<first 200 characters>...': `.

**Boundary / error path**: A pattern and a name longer than the display bound.

##### FileAssertFile_Run_OversizedPattern_StillMatchesByFullValue

**Scenario**: A file with a 250-character name is checked by an entry whose pattern is 250 characters long (every
character but the extension a `?` wildcard) with `count: 1`.

**Expected**: No error: the pattern matches by its full value, because only the displayed text is bounded.

##### FileAssertFile_Create_RejectedPatternWithControlCharacter_MessageEscapesIt

**Scenario**: `Create` is called with the drive-qualified pattern `C:/x\u001B` and the test name `Do\u202Ecs`.

**Expected**: The `InvalidOperationException` message starts with `Invalid pattern 'C:/x\u001B' in test 'Do\u202Ecs': `
and holds no control character.

**Boundary / error path**: A pattern that is refused is echoed escaped.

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

##### FileAssertFile_Run_CountConstraintInArchive_NamesArchive

**Scenario**: `Run` is called with the archive overload and the display path `outer.zip > inner.zip` for a
pattern that matches two files, once with `min: 3`, once with `max: 1`, and once with `count: 1` (a theory over the
three constraints).

**Expected**: Each message is the count message for that constraint (`... matched 2 file(s), but expected at least 3`,
`... at most 1`, `... exactly 1`) followed by ` in 'outer.zip > inner.zip'`; exit code is 1.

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

##### FileAssertFile_Run_EachFileTypeBlock_IsEvaluatedForTheMatchedFile

**Scenario**: A directory holds `a.xml`, `a.html`, `a.yaml`, `a.json`, and `a.zip` (an archive with one markdown file).
Five entries each match one of them and declare one file-type block that the file fails: an XML query, an HTML query,
a YAML query, and a JSON query that match nothing, and a zip block whose pattern `*.txt` matches no entry. Each entry is
run against its own silent context.

**Expected**: Every entry reports at least one error, which shows that the matched file was handed to the XML, HTML,
YAML, JSON, and zip assert units. (The text assert is evidenced by the content-rule scenarios above, and the HTML and
PDF asserts also by the out-of-memory scenario below.)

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

##### FileAssertFile_Run_BackslashPattern_MatchesForwardSlashEntries_NoError

**Scenario**: A file `sub/file.txt` exists in a real directory; the entry's pattern is written with a backslash
separator, `sub\file.txt`, with `count: 1`.

**Expected**: The pattern matches the forward-slash entry; no error is written and the exit code is 0.

#### Glob Regression Tests

`FileAssertFileGlobTests.cs` pins the glob matching semantics of the FileScope in-memory matcher that
`FileAssertFile` uses. The file began as the characterization of the Microsoft.Extensions.FileSystemGlobbing
engine that FileAssert used before FileScope. The tests are both regression guards and requirement evidence: the
scenarios that stayed in step with the requirements are linked to them (the glob requirements for wildcards, classes,
anchoring, containment, and zip entries, `-InvalidPattern`, `-LinksFollowed`, and `-OrdinalOrder`), and the other
scenarios are regression guards that are not linked to a requirement. Every expectation that differs from the
previous engine is marked **Changed by the FileScope switch** below and in the test remarks, so the diff of the
file is the record of the user-visible changes (see the User Guide, *Glob patterns*).

The matched set is observed by running `FileAssertFile.Run` with a size limit of zero and recording
which entries the container is asked to size. Pattern-only scenarios use an in-test entry list so that
names with `?`, `[`, or `{` (illegal on Windows) behave the same on every operating system. Directory
scenarios use a scratch folder from the FileScope test fixture. The link scenarios create their links with
the fixture, call `RequireLink` first, and skip with the reported reason where the machine cannot create
the link (a symbolic link on Windows needs Developer Mode); the fixture's require-links environment
variable turns a skip into a failure. No scenario needs administrator rights, and no scenario builds a
link cycle (a known limitation, see the *FileAssertFile* design). The opt-in benchmark in
`FileAssertFileBenchmarkTests.cs` (set `FILEASSERT_BENCHMARK=1`) re-measures file selection over 5,000 files;
it asserts no time and is not linked to a requirement.

##### FileAssertFile_Run_GlobSemantics_WildcardsCaseAndDotNames_SelectExpectedFiles

**Scenario**: `*`, `**/*.TXT`, and `**/.GIT/**` run against a fixed entry list with a dot file and a dot folder.

**Expected**: `*` stays in one segment, `**` spans folders, case is ignored, and dot-prefixed names are matched.

##### FileAssertFile_Run_GlobSemantics_QuestionMarkAndClasses_SelectExpectedFiles

**Scenario**: `?.txt`, `[ab].txt`, `[!a].txt`, and `[?].txt` run against an entry list that includes names with
wildcard characters.

**Expected**: `?` is one character, a class is a set or a negated set, and a bracket class selects a literal `?`.

##### FileAssertFile_Run_GlobSemantics_ContainerRelative_PatternsCannotLexicallyEscape

**Scenario**: A single-leading-slash pattern and a pattern that climbs to the parent folder run against a real
directory that holds the file they name.

**Expected**: The single-leading-slash pattern selects the file at the top of the directory (it anchors the
pattern at the base folder and is not an absolute path); the parent pattern selects nothing. The test covers
the pattern text only; absolute and UNC forms are load errors (see
`FileAssertFile_Create_GlobAbsoluteOrUncPattern_ThrowsInvalidOperationException`), and links are covered by
`FileAssertFile_Run_GlobDirectory_LinkToOutsideTarget_IsFollowedAndRead`.

##### FileAssertFile_Run_GlobSingleLeadingSlash_AnchorsAtBaseFolder

**Scenario**: A base folder holds `tmp/a.txt` and `other/tmp/a.txt`; a sibling of the base folder holds
`tmp/a.txt`. The patterns `/tmp/a.txt` and `\tmp\a.txt` run against the base folder.

**Expected**: Only `tmp/a.txt` below the base folder is selected: the single leading separator is the documented
base-anchored form, so nothing outside the base folder and nothing deeper is selected.

##### FileAssertFile_Run_GlobDirectory_LinkToOutsideTarget_IsFollowedAndRead

**Scenario**: A base folder holds a symbolic link to a file, a junction, or a folder symbolic link; each points
at content that lives beside the base folder (outside it). A pattern selects the file through the link, with a
`count` of 1 and a text rule that requires the outside content.

**Expected**: No error: the link is followed like any other entry, so the file outside the base folder is
matched and read. This is by design (the configuration is written by the user, so the tool is trusted). Each
case is skipped where the machine cannot create that kind of link (no administrator rights are ever required).

##### FileAssertFile_Run_GlobZipSlashAndBackslashVariants_BothMatchedAndSized

**Scenario**: A zip archive stores `a/b.txt` (1 byte) and `a\b.txt` (2 bytes); the pattern `a/b.txt` has `count: 2`
and a size limit of zero.

**Expected**: Both entries match (the count is met) and each is sized as itself: the two messages name
`test.zip > a/b.txt (occurrence 1 of 2)` with 1 byte and `... (occurrence 2 of 2)` with 2 bytes.

##### FileAssertFile_Run_GlobZipEntryWithDotDotAndBackslash_IsMatchedUnderStoredName

**Scenario**: `**` runs against a zip archive whose entries are `x/../y.txt` and `back\slash.txt`, with a size
limit of zero.

**Expected**: Both entries are sized and reported under their stored names, so the two messages name
`test.zip > back/slash.txt` and `test.zip > x/../y.txt`; no `IOException` is thrown.

**Changed by the FileScope switch**: the previous engine reported the cleaned name `y.txt`, which is not an
entry of the archive, and the lookup then failed.

##### FileAssertFile_Create_InvalidPattern_ThrowsInvalidOperationException

**Scenario**: `FileAssertFile.Create` is called with the pattern `src/**.cs` and the test name `Sources`.

**Expected**: An `InvalidOperationException` is thrown whose message starts with
`Invalid pattern 'src/**.cs' in test 'Sources': `.

##### FileAssertFile_Run_GlobMatches_AreVisitedInOrdinalOrder

**Scenario**: A container lists its entries out of order, mixing upper-case and lower-case names, and `**`
runs with a size limit of zero.

**Expected**: The entries are sized in ordinal order (`A.txt`, `B.txt`, `a.txt`, `b.txt`, `sub/a.txt`).

**Changed by the FileScope switch**: the order used to be the enumeration order of the container.

##### FileAssertFile_Run_GlobWildcards_MatchesExpectedEntries

**Scenario**: `*`, `**`, `*.txt`, `**/*.txt`, `sub/**/z.txt`, `*/*.txt`, and similar patterns run against a
fixed entry list.

**Expected**: `*` stays inside one path segment; `**` spans zero or more segments; the matched set equals
the recorded one. A pattern that matches nothing yields an empty set. Unchanged by the FileScope switch.

##### FileAssertFile_Run_GlobDotEntries_MatchesExpectedEntries

**Scenario**: Patterns such as `.*`, `**/.*`, and `**/.git/**` run against names that start with a dot.

**Expected**: Dot-prefixed names and the contents of dot folders are matched by `*` and `**`. Unchanged.

##### FileAssertFile_Run_GlobCase_IgnoresCaseOnEveryOs

**Scenario**: Patterns written in a different case than the entry names, such as `*.TXT` and `SUB/*.TXT`.

**Expected**: The entries match on every operating system. Unchanged.

##### FileAssertFile_Run_GlobNames_SpacesAndUnicode_MatchesExpectedEntries

**Scenario**: Names with a space or a non-ASCII letter, a pattern in a different case, and patterns with a
leading or trailing space.

**Expected**: Spaces and non-ASCII letters match literally and ignore case; a leading or trailing space in a
pattern is significant and matches nothing here.

##### FileAssertFile_Run_GlobQuestionMarkAndClasses_AreWildcards

**Scenario**: `?`, `[ab]`, `[a-z]`, `[!a]`, `[^a]`, `[?]`, and `[[]` in patterns, run against names that contain
those characters.

**Expected**: `?` is one character, a bracket class is a set, a range, or a negated set, and `[?]` and `[[]`
select a literal `?` and `[`.

**Changed by the FileScope switch**: the previous engine treated every one of these characters as a literal.

##### FileAssertFile_Run_GlobBracesAndBang_AreLiteral

**Scenario**: `{a,b}.txt`, `{a,b}*`, `!a.txt`, and `!*` run against names that contain braces and a leading `!`.

**Expected**: Braces and `!` are ordinary characters of a name: each pattern selects only the file with that
literal name. Unchanged.

##### FileAssertFile_Create_GlobInvalidPattern_ThrowsInvalidOperationExceptionNamingPatternAndTest

**Scenario**: `**.txt`, `s**/z.txt`, `sub/**x/z.txt`, `[a.txt`, `a[`, `**/../a.txt`, and `x/*/../y` are passed to
`FileAssertFile.Create` with a test name.

**Expected**: Each raises an `InvalidOperationException` whose message starts with
`Invalid pattern '<pattern>' in test 'My Test':` and whose inner exception is an `ArgumentException`.

**Changed by the FileScope switch**: `**.txt` and `s**/z.txt` were accepted, `[a.txt` was a literal name, and a
`..` after the start of a pattern raised an `ArgumentException` from the first run.

##### FileAssertFile_Create_GlobInvalidPattern_NoTestName_OmitsTestClause

**Scenario**: `**.txt` is passed to `Create` without a test name.

**Expected**: The message is `Invalid pattern '**.txt': ` followed by the reason, with no test clause.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidPattern`.

##### FileAssertFile_Create_GlobPatternWithInvalidCodePoint_ThrowsInvalidOperationExceptionNamingPatternAndTest

**Scenario**: Patterns that hold a noncharacter (U+FFFE, U+FFFF, U+FDD0, U+FDEF, U+1FFFE, U+10FFFF) are passed to
`Create` with a test name.

**Expected**: Each raises an `InvalidOperationException` whose message is exactly
`Invalid pattern '<pattern>' in test 'My Test': a pattern must not contain a lone surrogate or a noncharacter (U+XXXX at position N)`,
naming the character and its index. The runtime's own normalization accepts some of these (U+FFFF) and refuses others
(U+FFFE) with an undocumented `ArgumentException`; FileAssert refuses all of them the same way.

**Boundary / error path**: The whole class of noncharacters, in the middle, at the start, and at the end of a pattern.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidPattern`.

##### FileAssertFile_Create_GlobPatternWithLoneSurrogate_ThrowsInvalidOperationExceptionNamingPatternAndTest

**Scenario**: Patterns with a lone high or low surrogate at the start, in the middle, and at the end are passed to
`Create` with a test name (the surrogate is built in the test, because a theory cannot carry one).

**Expected**: The same message as for a noncharacter, with `U+D800`, `U+DBFF`, `U+DC00`, `U+DFFF`, or `U+D83D` and the
index of the character.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidPattern`.

##### FileAssertFile_Create_GlobFuzzFindingNoncharacterPattern_ThrowsInvalidOperationException

**Scenario**: The 12-byte pattern of the fuzz regression seed `glob/regression-noncharacter-pattern.seed`
(`01 2A EF BF BE BF 2F 07 2A EF BF BF`, which holds U+FFFE and U+FFFF) is decoded as UTF-8 and passed to `Create`.

**Expected**: `InvalidOperationException` (exactly that type; not the `ArgumentException` that FileScope's normalization
threw before) with
`... in test 'Fuzz': a pattern must not contain a lone surrogate or a noncharacter (U+FFFE at position 2)`.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidPattern`.

##### FileAssertFile_Run_GlobPatternWithSurrogatePair_MatchesName

**Scenario**: The pattern `a😀*` (a valid supplementary character) is run against `a😀b.txt` and `ab.txt`.

**Expected**: The pattern is accepted and selects only `a😀b.txt`: a valid surrogate pair is not a lone surrogate.

**Boundary / error path**: The accepted control for the rejection above.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidPattern`.

##### FileAssertFile_Run_GlobEntryNameWithInvalidCodePoint_IsMatchedUnderItsOwnName

**Scenario**: The names `a<U+FFFE>b.exe`, `<U+D800>.exe`, `c<U+1FFFF>d.exe`, and `plain.txt` are listed and matched by
`*.exe` (with `count: 3`) and by `a?b.exe`.

**Expected**: The three names are selected (the count is met), no error and no unexpected failure is reported, and
`a?b.exe` selects `a<U+FFFE>b.exe` under its own name: the single-character wildcard stands for the replaced character.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidCharacterNames`.

##### FileAssertFile_Run_GlobEntryNameWithUnpairedSurrogate_IsMatchedAndTerminates

**Scenario**: One entry whose name holds an unpaired surrogate (low at the start, in the middle, and at the end; high at
the end; high before an ordinary character; two highs; a valid pair before a lone high; a lone high alone) is listed
with `*` and matched with a pattern whose `?` stands for each unpaired surrogate, on a worker with a 30 s limit.

**Expected**: The listing and the match end, no error is written, and the entry is selected under its own name. A high
surrogate at the end of a name once stopped the replacement loop from advancing (a hang).

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidCharacterNames`.

##### FileAssertFile_Run_GlobZipEntriesWithNoncharacter_AreMatchedUnderTheirOwnNames

**Scenario**: A zip archive holds entries named with U+FFFE and U+1FFFF; `*.txt` and `a?b.txt` are matched.

**Expected**: The entries are selected under their own names. Independent of the file system.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidCharacterNames`.

##### FileAssertFile_Run_GlobDirectoryFilesWithNoncharacter_AreMatchedUnderTheirOwnNames

**Scenario**: Files named with U+FFFE and U+1FFFF are created in a directory and `*.txt` and `a?b.txt` are matched.

**Expected**: The files are selected under their own names. The test is skipped, with the reason, on a file system that
refuses to create such a name (macOS fails with an illegal byte sequence error) or lists it under another name.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidCharacterNames`.

##### FileAssertFile_Create_GlobAbsoluteOrUncPattern_ThrowsInvalidOperationException

**Scenario**: `//a.txt`, `//server/share/a.txt`, `\\server\share\a.txt`, `///a.txt`, `/\a.txt`, `C:\a.txt`,
`C:/a.txt`, `C:a.txt`, `c:a.txt`, and the drive forms behind one leading separator (`/C:/a.txt`, `\C:\a.txt`,
`/C:a.txt`, `/c:a.txt`) are passed to `Create` with a test name, on every operating system.

**Expected**: Each raises an `InvalidOperationException` whose message is exactly
`Invalid pattern '<pattern>' in test 'My Test': absolute and UNC paths are not supported; patterns are relative to the configuration folder`.

**Changed by the absolute-pattern fix**: two or more leading separators used to be read as the file below the
base folder, `C:/a.txt` used to match nothing, and `C:a.txt` was an error on Windows only; a drive behind one
leading separator (`/C:/a.txt`) was rewritten to the rooted drive pattern `C:/a.txt` and selected nothing, and
`/C:a.txt` was not given the documented message.

##### FileAssertFile_Create_SingleLeadingSlashBeforeName_IsAccepted

**Scenario**: `/a.txt`, `\a.txt`, `/sub/a.txt`, `/ab:c.txt`, and `/1:a.txt` are passed to `Create` with a test name.

**Expected**: Each is accepted and a `FileAssertFile` is returned: a single leading separator before an ordinary name
is the base-anchored form, and a second character that is a colon after a non-letter or a longer name is not a drive.

**Boundary / error path**: The accepted control for the drive forms that are rejected above.

##### FileAssertFile_Create_GlobAbsoluteOrUncPattern_NoTestName_OmitsTestClause

**Scenario**: `//server/share/a.txt` is passed to `Create` without a test name.

**Expected**: The message is `Invalid pattern '//server/share/a.txt': absolute and UNC paths are not supported;
patterns are relative to the configuration folder`, with no test clause.

##### FileAssertFile_Run_GlobTrailingSlashAndFinalDoubleStar_SelectsFilesBeneath

**Scenario**: `sub/`, `sub/**/`, `*/`, `*/**`, `**/`, `./`, `a.txt/`, `a.txt/**`, and `sub/z.txt/`.

**Expected**: A trailing slash or a final `**` selects the files beneath a folder and never an entry that has
the folder's own name; after a file name it matches nothing. The matched sets equal the ones of the previous
engine.

**Changed by the FileScope switch**: no change in effect, but the pattern is rewritten to `sub/**/*` before it
is compiled, because the matcher alone would also select an entry named exactly `sub` and, for `*/**`, every
top-level file.

##### FileAssertFile_Run_GlobLeadingAndEmptySegments_MatchesExpectedEntries

**Scenario**: `./a.txt`, `/a.txt`, `\a.txt`, `/sub/z.txt`, `\sub\z.txt`, `sub/./z.txt`, `sub//z.txt`, `.`, `sub/.`.

**Expected**: A single leading separator anchors the pattern at the base folder (it is not absolute) and is
dropped, as are `.` segments; an empty segment inside a pattern is one separator, so `sub//z.txt` matches
`sub/z.txt`.

**Changed by the FileScope switch**: `sub//z.txt` used to match `sub/deep/z.txt` (an empty segment acted as a
folder wildcard). **Changed by the absolute-pattern fix**: `//a.txt` is no longer read as `a.txt`; it is a load
error (see above).

##### FileAssertFile_Run_GlobParentPattern_MatchesNothing

**Scenario**: `../a.txt` and `../*.txt`.

**Expected**: No entry matches. Unchanged. (The absolute forms `C:/a.txt` and `/tmp/a.txt` that this test used to
hold moved: `C:/a.txt` is a load error, and `/tmp/a.txt` is the base-anchored form, see
`FileAssertFile_Run_GlobSingleLeadingSlash_AnchorsAtBaseFolder`.)

##### FileAssertFile_Run_GlobDotDotAfterLiteral_IsCollapsed

**Scenario**: `sub/../a.txt`, `sub/deep/../z.txt`, `sub/../sub/z.txt`, and `sub/..`.

**Expected**: A `..` after a literal segment is collapsed: the patterns name `a.txt`, `sub/z.txt`, `sub/z.txt`,
and nothing.

**Changed by the FileScope switch**: the previous engine raised an `ArgumentException` from the first run.

##### FileAssertFile_Run_GlobBackslashes_ReplacedByForwardSlashes

**Scenario**: Patterns with backslash separators such as `sub\*.txt` and `**\*.txt`.

**Expected**: Backslashes are replaced by forward slashes everywhere, so the entries match as with `/`.
Unchanged.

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

##### FileAssertFile_Run_GlobDirectory_ParentPattern_MatchesNothing

**Scenario**: A `../` path of an existing file, on a real directory.

**Expected**: No match.

##### FileAssertFile_Run_GlobDirectory_FolderLink_IsFollowedAndCountedTwice

**Scenario**: A junction (Windows) or folder symbolic link points to a folder that holds a file.

**Expected**: The link is followed, so the file is matched under both the real and the link path. Skipped
where the link cannot be created. Unchanged (the listing still follows links; see the known limitation in the
*FileAssertFile* design).

##### FileAssertFile_Run_GlobDirectory_FileSymbolicLink_CountsByLinkName

**Scenario**: A symbolic link to a file.

**Expected**: Both the link name and the file name are matched. Skipped where the link cannot be created.

##### FileAssertFile_Run_GlobDirectory_HardLink_CountsAsTwoFiles

**Scenario**: A hard link to a file.

**Expected**: Both names are matched.

##### FileAssertFile_Run_GlobZipEntryNames_MatchesExpectedEntries

**Scenario**: A zip archive whose entry names contain folders, a backslash, a directory marker, and the forms
`./c.txt`, `a//b.txt`, `/rooted.txt`, and `x/../y.txt`.

**Expected**: Folders and case behave as for a directory; the directory marker is never matched; odd forms are
matched by their cleaned form and reported under the names the archive stores (`./c.txt`, `a//b.txt`,
`x/../y.txt`); a rooted name never matches.

**Changed by the FileScope switch**: the previous engine reported the cleaned names (`c.txt`, `y.txt`), which
are not entries of the archive, and collapsed `a//b.txt` and `a/b.txt` into one name that was matched twice.
Entries that report the same name (the same stored name twice, or `a/b.txt` and `a\b.txt`) are kept apart; see
`FileAssertFile_Run_GlobZipSlashAndBackslashVariants_BothMatchedAndSized`.

##### FileAssertFile_Run_GlobNestedZip_PatternsMatchAtEveryLevel

**Scenario**: A zip archive nested in a zip archive, with patterns in a different case at every level.

**Expected**: Every level matches and no error is written.

##### FileAssertFile_Run_AsserterThrows_FailsFileAndContinues

**Scenario**: A scripted container lists `a.txt` and `b.txt`; opening `a.txt` throws an `InvalidCastException`, a
type that the text assert does not handle. The entry has a `text:` rule that `b.txt` does not satisfy.

**Expected**: `Run` does not throw; two errors: `File 'a.txt' text checks failed unexpectedly: InvalidCastException:
boom`, then the rule failure of `b.txt`, proving the next entry was checked.

##### FileAssertFile_Run_SizeCheckThrows_FailsFileAndContinues

**Scenario**: Every size query of the scripted container throws an `InvalidOperationException`; each entry also has a
`text:` rule it fails.

**Expected**: Four errors, in order: for each entry the size failure (with the marker and the cause), then its text
rule failure, so the checks after the failed one and the next entry still ran.

##### FileAssertFile_Run_SizeCheckIoFailure_ReportsWithoutMarker

**Scenario**: The size query throws an `IOException`.

**Expected**: One error, `File 'a.txt' size checks could not be completed: file vanished`, without the marker,
because an I/O failure is an expected kind.

##### FileAssertFile_Run_ListingThrows_ReportsPatternFailure

**Scenario**: Listing the container throws an `UnauthorizedAccessException`.

**Expected**: One error, `Pattern '*.txt' in test 'Docs' could not list files: denied`; nothing is thrown.

##### FileAssertFile_Run_ListingThrowsUnexpected_MessageCarriesMarker

**Scenario**: Listing the container throws a `NotSupportedException`.

**Expected**: One error that names the pattern and the test and carries `failed unexpectedly` with the exception type
and message.

##### FileAssertFile_Run_UnexpectedFailure_MessageCarriesMarker

**Scenario**: An entry fails with an `ArithmeticException`, a type no assert unit handles.

**Expected**: `FileAssertFile.UnexpectedFailureMarker` equals `failed unexpectedly` and the single error contains it.

##### FileAssertFile_Run_UnexpectedAndExpectedFailures_UseTypedSignalOnlyForUnexpected

**Scenario**: One entry fails with an `ArithmeticException`, and another file's size query fails with an
`IOException`, each run against a context that records `WriteUnexpectedError` calls apart from `WriteError` calls.

**Expected**: The surprise is reported through `WriteUnexpectedError` (and is an error); the I/O failure is an ordinary
error with no unexpected call.

##### FileAssertFile_Run_OutOfMemoryInBroadParserCatch_IsReportedAsUnexpected

**Scenario**: An HTML file and a PDF file whose entries throw `OutOfMemoryException` when opened, each run against a
context that records unexpected errors apart.

**Expected**: Each produces one unexpected failure naming `OutOfMemoryException`, and none is a parse error: the broad
parser catches of the HTML and PDF units exclude resource exhaustion, so it reaches the safety net.

##### FileAssertFile_Run_FileNamedLikeMarker_IsOrdinaryError

**Scenario**: An entry named `failed unexpectedly.txt` fails a `contains` rule.

**Expected**: The error message holds the marker text, yet no unexpected failure is signaled: the text of a message
is never the signal.
