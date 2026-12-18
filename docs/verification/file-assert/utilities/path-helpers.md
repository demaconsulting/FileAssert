### PathHelpers Verification

This document describes the unit-level verification design for the `PathHelpers` unit. It defines
the test scenarios, dependency usage, and requirement coverage for `Utilities/PathHelpers.cs`.

#### Verification Approach

`PathHelpers` is verified with unit tests defined in `PathHelpersTests.cs`. `SafePathCombine`
performs pure path manipulation using only .NET BCL types, so no mocking or test doubles are
needed. Tests call `PathHelpers.SafePathCombine` directly with controlled base and relative path
arguments and assert on the returned string or the thrown exception. `WriteOutputFile` and
`OpenLogStream` are tested with the real FileScope library (it is never mocked) against real folders:
each test creates a FileScope scratch folder with a unique name, which is deleted afterward, and the
hard-link scenarios create a hard link in it with the fixture (no privilege is needed on any operating system).

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Each scenario asserts the
exact return value or the exact exception type produced by `SafePathCombine` for its inputs.
`WriteOutputFile` creates every missing folder of an output file path, replaces an existing file completely,
writes UTF-8 without a byte-order mark, leaves no temporary file, replaces and does not write through a hard
link, throws an `IOException` when a file has the folder's name, and throws `ArgumentNullException` or
`ArgumentException` for a missing or blank path. `OpenLogStream` creates missing folders, replaces the previous
file when it is opened, makes flushed content readable while the stream is open, replaces a hard link, and
rejects a missing path.

#### Dependencies

`PathHelpers` has no dependencies on other tool units. `SafePathCombine` uses only .NET BCL types
(`Path`, `string`); the output methods use FileScope. No mocking is needed at this level.

#### Test Scenarios

##### PathHelpers_SafePathCombine_ValidPaths_CombinesCorrectly

**Scenario**: A relative path (e.g., `"subfolder/file.txt"`) is combined with a base path.

**Expected**: The returned path equals the expected combined result; no exception is thrown.

##### PathHelpers_SafePathCombine_PathTraversalWithDoubleDots_ThrowsArgumentException

**Scenario**: A relative path starting with `"../"` is passed to `SafePathCombine`.

**Expected**: An `ArgumentException` is thrown containing the text "Invalid path component".

**Boundary / error path**: Directory traversal attempt via leading `../`.

##### PathHelpers_SafePathCombine_DoubleDotsInMiddle_ThrowsArgumentException

**Scenario**: A relative path containing `"subfolder/../../../etc/passwd"` is passed to
`SafePathCombine`.

**Expected**: An `ArgumentException` is thrown.

**Boundary / error path**: Directory traversal attempt via embedded `../` sequence.

##### PathHelpers_SafePathCombine_AbsolutePath_ThrowsArgumentException

**Scenario**: An absolute path is passed as the relative argument to `SafePathCombine`.
Sub-cases:

- Unix-style: `"/etc/passwd"` (tested on all platforms).
- Windows-style: `"C:\Windows\System32\file.txt"` (tested only when `OperatingSystem.IsWindows()` is true).

**Expected**: An `ArgumentException` is thrown for each sub-case.

**Boundary / error path**: Absolute path used where a relative path is required.

##### PathHelpers_SafePathCombine_CurrentDirectoryReference_CombinesCorrectly

**Scenario**: A relative path starting with `"./"` (e.g., `"./subfolder/file.txt"`) is combined
with a base path.

**Expected**: The returned path equals the expected combined result; no exception is thrown.

##### PathHelpers_SafePathCombine_NestedPaths_CombinesCorrectly

**Scenario**: A deeply nested relative path (e.g., `"a/b/c/d/file.txt"`) is combined with a
base path.

**Expected**: The returned path equals the expected combined result; no exception is thrown.

##### PathHelpers_SafePathCombine_EmptyRelativePath_ReturnsBasePath

**Scenario**: An empty string is passed as the relative path argument.

**Expected**: The returned path equals the base path; no exception is thrown.

**Boundary / error path**: Empty relative path edge case.

##### PathHelpers_SafePathCombine_DoubleDotInFilename_CombinesCorrectly

**Scenario**: A relative path whose filename starts with `".."` but is not a traversal sequence
(e.g., `"..data/file.txt"`) is combined with a base path.

**Expected**: The returned path equals the expected combined result; no exception is thrown.

**Boundary / error path**: Filename beginning with `".."` must not be misidentified as a traversal.

##### PathHelpers_SafePathCombine_NullBasePath_ThrowsArgumentNullException

**Scenario**: `null` is passed as the `basePath` argument to `SafePathCombine`.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null guard on `basePath`.

##### PathHelpers_SafePathCombine_NullRelativePath_ThrowsArgumentNullException

**Scenario**: `null` is passed as the `relativePath` argument to `SafePathCombine`.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null guard on `relativePath`.

##### PathHelpers_SafePathCombine_RootedPathInsideBase_RejectsIt

**Scenario**: An absolute path that resolves underneath the base directory (e.g., a child of
`Path.GetTempPath()` while `basePath` is `Path.GetTempPath()` itself) is passed as the
`relativePath` argument to `SafePathCombine`.

**Expected**: An `ArgumentException` containing `"Invalid path component"` is thrown.

**Boundary / error path**: Rooted relative paths are rejected even when the resolved location
is inside `basePath`, because `Path.Combine` discards `basePath` whenever the second argument
is rooted.

##### PathHelpers_WriteOutputFile_MissingFolder_CreatesFolderAndFile

**Scenario**: A file path two folder levels below a folder that does not exist is passed to `WriteOutputFile`.

**Expected**: Both folders are created and the file holds exactly the text.

##### PathHelpers_WriteOutputFile_ExistingFile_ReplacesContentAndKeepsNeighbors

**Scenario**: A longer existing file is written again with shorter text, next to an unrelated file.

**Expected**: The file holds only the new text and the unrelated file is unchanged.

##### PathHelpers_WriteOutputFile_NonAsciiText_WritesUtf8WithoutByteOrderMark

**Scenario**: The text `é` is written.

**Expected**: The file holds exactly the two UTF-8 bytes of the letter and nothing before them.

##### PathHelpers_WriteOutputFile_Success_LeavesNoTemporaryFile

**Scenario**: A file is written into an empty folder.

**Expected**: The destination is the only file in the folder afterward.

##### PathHelpers_WriteOutputFile_HardLinkAtPath_ReplacesLinkNotTarget

**Scenario**: The destination is a second name (hard link) of an existing file.

**Expected**: The destination name holds the new text and the other name keeps its content.

##### PathHelpers_WriteOutputFile_FolderIsFile_ThrowsIOException

**Scenario**: A path whose folder name is taken by an existing file is passed.

**Expected**: An `IOException` (a `FileNotFoundException`) is thrown, so the caller can report the failure.

**Boundary / error path**: Folder that cannot be created.

##### PathHelpers_WriteOutputFile_FolderAtDestination_Throws

**Scenario**: A folder stands at the destination.

**Expected**: An exception is thrown and the folder is still there.

**Boundary / error path**: A folder is never replaced by a file.

##### PathHelpers_WriteOutputFile_NullArguments_ThrowsArgumentNullException

**Scenario**: `null` is passed as the file path, and `null` as the content.

**Expected**: An `ArgumentNullException` is thrown for each.

**Boundary / error path**: Null guards.

##### PathHelpers_WriteOutputFile_EmptyPath_ThrowsArgumentException

**Scenario**: An empty string and a blank string are passed as the file path.

**Expected**: An `ArgumentException` is thrown for each.

**Boundary / error path**: A path that names no file.

##### PathHelpers_OpenLogStream_MissingFolder_CreatesFolderAndFile

**Scenario**: A log path below folders that do not exist is opened and one line is written.

**Expected**: The folders are created and the file holds the line.

##### PathHelpers_OpenLogStream_ExistingLog_IsReplacedAtOpen

**Scenario**: A log from an earlier run exists; the stream is opened and nothing is written.

**Expected**: The file is empty as soon as the stream is open.

##### PathHelpers_OpenLogStream_FlushedEntry_IsReadableWhileOpen

**Scenario**: A writer with automatic flush writes one entry; another reader that shares read, write, and
delete access reads the file while the stream is still open.

**Expected**: The entry is already in the file.

##### PathHelpers_OpenLogStream_HardLinkAtPath_ReplacesLinkNotTarget

**Scenario**: The log path is a hard link of an existing file.

**Expected**: The log path holds the log and the other name keeps its content.

##### PathHelpers_OpenLogStream_FolderIsFile_ThrowsIOException

**Scenario**: A log path whose folder name is taken by an existing file.

**Expected**: An `IOException` is thrown.

**Boundary / error path**: Folder that cannot be created.

##### PathHelpers_OpenLogStream_NullOrEmptyPath_Throws

**Scenario**: `null`, an empty string, and a blank string are passed.

**Expected**: `ArgumentNullException` for `null` and `ArgumentException` for the others.

**Boundary / error path**: A path that names no file.
