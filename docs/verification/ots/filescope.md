## DemaConsulting.FileScope Verification

This document provides the verification evidence for the `DemaConsulting.FileScope` OTS software item. Requirements
for this OTS item are defined in the FileScope OTS Software Requirements document.

### Required Functionality

FileScope provides the in-memory glob matcher that selects the files of a directory and of a zip archive, and the
atomic output operations that write the results and log files.

### Verification Approach

The library has no self-validation mode. It is verified in two ways, and it is never mocked. First, FileAssert's own
file-selection tests run the real assertion pipeline with the real matcher and check which files are selected. Second, a
small set of pin tests in the `Ots` folder of the test project call the documented public API of the library directly to
record the behaviors FileAssert depends on and the pipeline cannot show on its own: the exact syntax that is accepted
and refused, how odd entry names are treated, and the file-system guarantees of an atomic write and of a replace-at-open
stream (folder creation, the replacement of a hard link or symbolic link as a name, the encoding, and the flushed
content of the log stream). A FileScope upgrade that changes one of those behaviors fails the pin tests first. What the
library adds beyond that (its default durable setting flushes the folder after a replacement on Linux and macOS) is a
power-loss guarantee that these tests cannot observe; no FileAssert requirement states it, so it is not verified here.
The tests run on every operating system and .NET version in the CI matrix, and their TRX results are consumed by
ReqStream.

### Test Environment

The standard `dotnet test` runner on the supported .NET runtimes (net10.0, net11.0). The tests that need a hard link use
the FileScope scratch folder, which creates hard links without any privilege on every operating system. The tests that
need a symbolic link use the same folder and are skipped when the machine cannot create one (on Windows, without
Developer Mode or an administrator); the `FILESCOPE_REQUIRE_LINKS` environment variable of the fixture turns that skip
into a failure for a CI step that must provide symbolic links.

### Acceptance Criteria

- The named tests pass on every operating system and .NET version in the CI matrix; a symbolic-link test that is skipped
  because the machine cannot create the link is not a failure unless the CI step requires links.
- The requirements `FileAssert-OTS-FileScope-GlobSyntax`, `FileAssert-OTS-FileScope-MalformedPattern`,
  `FileAssert-OTS-FileScope-InMemoryMatching`, `FileAssert-OTS-FileScope-AtomicWrite`,
  `FileAssert-OTS-FileScope-OutputFolders`, `FileAssert-OTS-FileScope-TextEncoding`,
  `FileAssert-OTS-FileScope-CrashSafeLog`, and `FileAssert-OTS-FileScope-FlushedStream` are linked to their named tests
  in the ReqStream trace matrix.

### Test Scenarios

#### FileScope_GlobPattern_WildcardsClassesCaseAndDotNames_MatchPaths

**Scenario**: Patterns with `*`, `**`, `?`, and bracket classes are matched against paths in another case and against
dot-prefixed names.

**Expected**: Each wildcard and class selects exactly the paths its meaning allows, case is ignored, and dot-prefixed
names are matched.

**Requirement coverage**: `FileAssert-OTS-FileScope-GlobSyntax`.

#### FileScope_GlobPattern_BracesAndLeadingBang_AreLiteral

**Scenario**: A pattern with braces, a pattern with a leading exclamation mark, and a class that holds a question mark.

**Expected**: The braces and the exclamation mark are ordinary characters, and the class matches the literal question
mark.

**Requirement coverage**: `FileAssert-OTS-FileScope-GlobSyntax`.

#### FileScope_GlobPattern_MalformedPattern_ThrowsPathException

**Scenario**: Parsing `**` inside a segment (alone, after text, and before text), an unclosed class (at the start and
at the end), a parent segment after a wildcard (directly and after a segment), and an empty pattern.

**Expected**: Each raises a `PathException`, which is an argument exception.

**Requirement coverage**: `FileAssert-OTS-FileScope-MalformedPattern`.

#### FileScope_GlobPattern_LoneSurrogatePatternOrName_ThrowsArgumentException

**Scenario**: Parsing a pattern, and matching a name with a compiled pattern, where the text holds a lone high
surrogate, a lone low surrogate, or the last character of the basic plane (U+FFFE).

**Expected**: Each raises an argument exception (the one that the Unicode normalization of the runtime throws, not the
documented `PathException`, which is also accepted). This is the behavior that FileAssert guards against: it refuses
such a pattern itself and matches such a name with a replacement character. The test fails when a FileScope version
accepts these texts, which tells that the guard can be reviewed.

**Requirement coverage**: `FileAssert-OTS-FileScope-MalformedPattern`.

#### FileAssertFile_Create_InvalidPattern_ThrowsInvalidOperationException

**Scenario**: FileAssert creates a file assertion whose pattern has `**` inside a segment.

**Expected**: A configuration error that names the pattern and the test, which shows that the refusal of the matcher
reaches the author when the configuration is loaded.

**Requirement coverage**: `FileAssert-OTS-FileScope-MalformedPattern`.

#### FileAssertFile_Run_GlobSemantics_WildcardsCaseAndDotNames_SelectExpectedFiles

**Scenario**: FileAssert selects files with wildcards in another case, including a dot file and a dot folder.

**Expected**: The selected files are exactly the expected ones.

**Requirement coverage**: `FileAssert-OTS-FileScope-GlobSyntax`.

#### FileAssertFile_Run_GlobSemantics_QuestionMarkAndClasses_SelectExpectedFiles

**Scenario**: FileAssert selects files with `?`, a set, a negated set, and a class holding a question mark.

**Expected**: The selected files are exactly the expected ones.

**Requirement coverage**: `FileAssert-OTS-FileScope-GlobSyntax`.

#### FileScope_GlobPattern_NamesThatDoNotExist_AreMatchedFromTextAlone

**Scenario**: A pattern whose folder exists nowhere on the machine is matched against a path.

**Expected**: The matching and non-matching paths are decided without any file-system access.

**Requirement coverage**: `FileAssert-OTS-FileScope-InMemoryMatching`.

#### FileScope_GlobPattern_OddAndRootedNames_AreCleanedOrNeverMatch

**Scenario**: Paths with `./`, `..`, repeated separators, a root, and a leading parent segment are matched.

**Expected**: The dot segments and repeated separators are cleaned; the rooted path and the parent path never match.

**Requirement coverage**: `FileAssert-OTS-FileScope-InMemoryMatching`.

#### FileAssertFile_Run_GlobSemantics_ContainerRelative_PatternsCannotLexicallyEscape

**Scenario**: FileAssert matches a single-leading-slash pattern and a pattern that climbs to the parent folder
against a real directory.

**Expected**: Only the single-leading-slash pattern selects the file (it is anchored at the base folder, not
absolute); the parent pattern selects nothing. (Matching decides from
the pattern text and the names only; the directory listing follows links, which is by design. Absolute and UNC
patterns are rejected when the pattern is created.)

**Requirement coverage**: `FileAssert-OTS-FileScope-InMemoryMatching`.

#### FileScope_WriteAllText_MissingFolders_AreCreated

**Scenario**: An atomic write to a path below folders that do not exist.

**Expected**: The folders are created and the file holds the text.

**Requirement coverage**: `FileAssert-OTS-FileScope-OutputFolders`.

#### FileScope_CreateOrReplace_MissingFolders_AreCreated

**Scenario**: A replace-at-open stream is opened on a path below folders that do not exist, and is closed at once.

**Expected**: The folders are created and the new file is empty.

**Requirement coverage**: `FileAssert-OTS-FileScope-OutputFolders`.

#### FileScope_WriteAllText_ExistingFile_IsReplacedWithoutTemporaryFile

**Scenario**: An atomic write over a longer existing file.

**Expected**: The file holds exactly the new UTF-8 bytes without a byte-order mark, and no temporary file remains.

**Requirement coverage**: `FileAssert-OTS-FileScope-AtomicWrite`, `FileAssert-OTS-FileScope-TextEncoding`.

#### FileScope_WriteAllText_NonAsciiText_IsUtf8WithoutByteOrderMark

**Scenario**: An atomic write of text with an e with an acute accent (two bytes in UTF-8) and the euro sign (three
bytes) to a new file.

**Expected**: The file holds exactly the five UTF-8 bytes, so no byte-order mark precedes them.

**Requirement coverage**: `FileAssert-OTS-FileScope-TextEncoding`.

#### FileScope_WriteAllText_HardLinkAtDestination_IsReplacedNotWrittenThrough

**Scenario**: An atomic write to a name that is a hard link of another file.

**Expected**: The link name holds the new text and the other name keeps its content.

**Requirement coverage**: `FileAssert-OTS-FileScope-AtomicWrite`.

#### FileScope_WriteAllText_SymbolicLinkAtDestination_IsReplacedNotWrittenThrough

**Scenario**: An atomic write to a name that is a symbolic link to another file. The test is skipped when the machine
cannot create a symbolic link.

**Expected**: The name holds the new text and is no longer a link, and the target keeps its content.

**Requirement coverage**: `FileAssert-OTS-FileScope-AtomicWrite`.

#### FileScope_WriteAllText_FileWhereFolderExpected_ThrowsFileNotFoundException

**Scenario**: An atomic write below a path component that is a file.

**Expected**: A `FileNotFoundException` is thrown.

**Requirement coverage**: none. The test is a defensive check of an error behavior that FileAssert reports as a failure
to write the file; no requirement states it.

#### FileScope_CreateOrReplace_ExistingFile_IsReplacedAtOpen

**Scenario**: A replace-at-open stream is opened on an existing file and nothing is written.

**Expected**: The file is empty as soon as the stream is open.

**Requirement coverage**: `FileAssert-OTS-FileScope-CrashSafeLog`.

#### FileScope_CreateOrReplace_FlushedEntry_IsReadableWhileOpenAndAfterScopeDisposed

**Scenario**: A stream is opened from a trusted scope that is then disposed; an entry is written and flushed.

**Expected**: The entry is readable by another reader while the stream is still open.

**Requirement coverage**: `FileAssert-OTS-FileScope-FlushedStream`.

#### FileScope_CreateOrReplace_HardLinkAtDestination_IsReplacedNotWrittenThrough

**Scenario**: A replace-at-open stream is opened on a name that is a hard link of another file.

**Expected**: The link name holds the log and the other name keeps its content.

**Requirement coverage**: `FileAssert-OTS-FileScope-CrashSafeLog`.

#### FileScope_CreateOrReplace_SymbolicLinkAtDestination_IsReplacedNotWrittenThrough

**Scenario**: A replace-at-open stream is opened on a name that is a symbolic link to another file. The test is skipped
when the machine cannot create a symbolic link.

**Expected**: The name holds the log and is no longer a link, and the target keeps its content.

**Requirement coverage**: `FileAssert-OTS-FileScope-CrashSafeLog`.
