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
stream (the folder flush that the default durable setting adds on Linux and macOS is a power-loss guarantee that these
tests cannot observe, so it is taken from the library's own verification). A FileScope upgrade that changes one of those
behaviors fails the pin tests first. The tests run on every operating system and .NET version in the CI matrix, and
their TRX results are consumed by ReqStream.

### Test Environment

The standard `dotnet test` runner on the supported .NET runtimes (net10.0, net11.0). The tests that need a hard link use
the FileScope scratch folder, which creates hard links without any privilege on every operating system.

### Acceptance Criteria

- The named tests pass on every operating system and .NET version in the CI matrix.
- The requirements `FileAssert-OTS-FileScope-GlobSyntax`, `FileAssert-OTS-FileScope-InMemoryMatching`,
  `FileAssert-OTS-FileScope-AtomicWrite`, and `FileAssert-OTS-FileScope-CrashSafeLog` are linked to their named tests in
  the ReqStream trace matrix.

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

**Scenario**: Parsing `**` inside a segment, an unclosed class, a parent segment after a wildcard, and an empty pattern.

**Expected**: Each raises a `PathException`, which is an argument exception.

**Requirement coverage**: `FileAssert-OTS-FileScope-GlobSyntax`.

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

#### FileAssertFile_Run_GlobMatches_AreVisitedInOrdinalOrder

**Scenario**: FileAssert matches a container that lists its entries out of order.

**Expected**: The matched entries are visited in ordinal order.

**Requirement coverage**: `FileAssert-OTS-FileScope-InMemoryMatching`.

#### FileScope_WriteAllText_MissingFolders_AreCreated

**Scenario**: An atomic write to a path below folders that do not exist.

**Expected**: The folders are created and the file holds the text.

**Requirement coverage**: `FileAssert-OTS-FileScope-AtomicWrite`.

#### FileScope_WriteAllText_ExistingFile_IsReplacedWithoutTemporaryFile

**Scenario**: An atomic write over a longer existing file.

**Expected**: The file holds exactly the new UTF-8 bytes without a byte-order mark, and no temporary file remains.

**Requirement coverage**: `FileAssert-OTS-FileScope-AtomicWrite`.

#### FileScope_WriteAllText_HardLinkAtDestination_IsReplacedNotWrittenThrough

**Scenario**: An atomic write to a name that is a hard link of another file.

**Expected**: The link name holds the new text and the other name keeps its content.

**Requirement coverage**: `FileAssert-OTS-FileScope-AtomicWrite`.

#### FileScope_WriteAllText_FileWhereFolderExpected_ThrowsFileNotFoundException

**Scenario**: An atomic write below a path component that is a file.

**Expected**: A `FileNotFoundException` is thrown.

**Requirement coverage**: `FileAssert-OTS-FileScope-AtomicWrite`.

#### FileScope_CreateOrReplace_ExistingFile_IsReplacedAtOpen

**Scenario**: A replace-at-open stream is opened on an existing file and nothing is written.

**Expected**: The file is empty as soon as the stream is open.

**Requirement coverage**: `FileAssert-OTS-FileScope-CrashSafeLog`.

#### FileScope_CreateOrReplace_FlushedEntry_IsReadableWhileOpenAndAfterScopeDisposed

**Scenario**: A stream is opened from a trusted scope that is then disposed; an entry is written and flushed.

**Expected**: The entry is readable by another reader while the stream is still open.

**Requirement coverage**: `FileAssert-OTS-FileScope-CrashSafeLog`.

#### FileScope_CreateOrReplace_HardLinkAtDestination_IsReplacedNotWrittenThrough

**Scenario**: A replace-at-open stream is opened on a name that is a hard link of another file.

**Expected**: The link name holds the log and the other name keeps its content.

**Requirement coverage**: `FileAssert-OTS-FileScope-CrashSafeLog`.
