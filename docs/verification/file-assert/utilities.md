## Utilities Subsystem Verification

This document describes the subsystem-level verification design for the `Utilities` subsystem. It
defines the integration test approach, subsystem boundary, mocking strategy, and test scenarios
that together verify the `Utilities` subsystem requirements.

### Verification Approach

The `Utilities` subsystem is verified by integration tests defined in `UtilitiesTests.cs`. Each
test exercises the `PathHelpers` unit through realistic path-combination workflows, confirming that
valid paths are resolved correctly and traversal attacks are rejected, that an output file
can be written below a folder that did not exist (the folders are created and the file written in one step),
and that an existing output file is replaced in one step without leaving a temporary file. One test sets a
unique variable in the real process environment (the test collection is
sequential, and the variable is removed in a `finally` block) to confirm that `EnvironmentTemplate`
substitutes from the environment. Another test writes archives (too many entries, a zip bomb, a nested archive
too large to buffer) to a real temporary directory and opens them with the small `InputLimits` profile to confirm that
each fixed limit fails with an exception that names it, without a multi-gigabyte input.

### Dependencies and Mocking Strategy

`PathHelpers` depends only on .NET BCL types for path manipulation, and on FileScope (used as it is, never
mocked) for writing output files. No external dependencies require mocking at the subsystem level.

### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner against
the .NET runtime specified by the build matrix. No special hardware, peripherals, or
environment configuration is required beyond the standard build toolchain.

### Acceptance Criteria

The Utilities subsystem verification passes when all test scenarios listed in
this document execute and pass in the CI pipeline without any test failures, unexpected
exceptions, or assertion errors. Each named scenario must pass on all supported runtime
and platform combinations.

### Test Scenarios

The following integration test scenarios are defined in `UtilitiesTests.cs`.

#### Utilities_SafePathCombine_PreventsPathTraversalToFileSystem

**Scenario**: A path traversal pattern (e.g., `../`) is passed as the relative path argument to
`PathHelpers.SafePathCombine` with a real temporary directory as the base path.

**Expected**: An `ArgumentException` is thrown; no traversal of the file system occurs.

#### Utilities_OutputFileWorkflow_MissingFolder_CreatesFolderForFile

**Scenario**: An output file path below folders that do not exist is built inside a real
temporary directory with `PathHelpers.SafePathCombine`, and the file is written with
`PathHelpers.WriteOutputFile`.

**Expected**: The file can be read back from the newly created folder.

#### Utilities_OutputFileWorkflow_ExistingFile_IsReplacedInOneStep

**Scenario**: A longer output file from an earlier run is written again with `PathHelpers.WriteOutputFile`,
and then a log is opened on the same path with `PathHelpers.OpenLogStream`.

**Expected**: Each step replaces the whole file, and the output file is the only file in its folder (no
temporary file is left).

#### Utilities_FileContainerAbstraction_ZipFileContainer_EndToEnd

**Scenario**: A real in-memory zip archive containing multiple entries is wrapped in a
`ZipFileContainer`, and the full `IFileContainer` surface (`GetEntries`, `OpenEntry`,
`GetEntrySize`, `GetDisplayPath`) is exercised through the abstraction.

**Expected**: All entries are enumerated, content is read back correctly, entry sizes report
the uncompressed lengths, and display paths include the archive breadcrumb prefix.

#### Utilities_EnvironmentSubstitution_ProcessEnvironmentVariable_ReplacesReference

**Scenario**: A unique environment variable is set in the real process environment, an
`EnvironmentTemplate` with a reference to it is resolved with a lookup over the process environment,
and the variable is removed in a `finally` block. The template is then resolved again.

**Expected**: The first resolution replaces the reference with the value of the variable. After the
variable is removed, the second resolution fails and names the variable.

#### Utilities_ResourceLimits_ZipBombAndOversizeContent_FailCleanly

**Scenario**: Three archives are written to a real temporary directory and opened through `DirectoryFileContainer`
and `ZipFileContainer` with the small limits: an archive with one entry more than the entry limit, an archive whose one
entry expands to four times the expanded-bytes budget (a few hundred bytes of zeros compressed), and an archive that
holds an incompressible archive larger than the nested-archive limit. A bounded read of the bomb archive's raw bytes is
also attempted with a limit of 50 bytes.

**Expected**: Opening the first archive throws `InputLimitException` naming the entry limit; reading the bomb entry
throws `InputLimitException` during the read, naming the byte budget; opening the nested archive from the outer
archive's entry stream throws `InputLimitException` naming the nested-archive limit; the bounded read throws
`InputLimitException` naming the 50-byte limit. No scenario crashes or returns truncated content.

#### Utilities_YamlLoading_ForwardAliasKey_ThrowsYamlException

**Scenario**: Two YAML files are written to a real temporary directory and loaded through `DirectoryFileContainer` and
`YamlLoader`: a document whose mapping key is an alias of an anchor defined later, and a document that uses an
alias of an earlier anchor as a value and as a key.

**Expected**: The first load throws `YamlException` that names the alias `'*b'` (as an ordinary YAML error, and the
process survives); the second loads as one document.

**Requirement coverage**: `FileAssert-Utilities-YamlLoading`.

#### Utilities_MessageSafety_HostileText_CannotForgeALogLine

**Scenario**: A hostile archive entry name (a line feed, a carriage return, a paragraph separator, and a forged
`File 'x' passed` message) is passed to `MessageText.Escape` and `MessageText.Sanitize`, the results are placed in
messages, and the messages are written one per line to a real temporary directory through
`PathHelpers.WriteOutputFile` and read back.

**Expected**: The result of both methods holds no line break and no separator, the line breaks appear as the escapes
`\r` and `\n`, and the file read back holds exactly as many lines as messages were written.

**Requirement coverage**: `FileAssert-Utilities-MessageSafety`.

### TemporaryDirectory Verification

The `TemporaryDirectory` unit is verified by the unit tests defined in `TemporaryDirectoryTests.cs`.
Each test exercises construction, path resolution, and disposal against the real file system.

#### TemporaryDirectory Test Scenarios

- **TemporaryDirectory_Constructor_CreatesDirectory** – confirms the directory exists on disk
  immediately after construction.
- **TemporaryDirectory_Constructor_CreatesUniqueDirectories** – confirms two instances produce
  distinct directory paths.
- **TemporaryDirectory_GetFilePath_SimpleFile_ReturnsPathUnderDirectory** – confirms that a simple
  relative filename resolves to a path under the temporary directory.
- **TemporaryDirectory_GetFilePath_NestedPath_CreatesIntermediateDirectories** – confirms that
  intermediate subdirectories are created automatically for nested relative paths.
- **TemporaryDirectory_GetFilePath_TraversalAttempt_ThrowsArgumentException** – confirms that a
  path-traversal attempt (e.g., `"../escaped.txt"`) is rejected with `ArgumentException`.
- **TemporaryDirectory_Dispose_DeletesDirectory** – confirms the directory and its contents are
  deleted when the instance is disposed.
- **TemporaryDirectory_Dispose_AlreadyDeleted_DoesNotThrow** – confirms that disposal does not
  throw when the directory has already been removed externally.

### IFileContainer Verification

The `IFileContainer` interface and its two implementations (`DirectoryFileContainer`,
`ZipFileContainer`) are verified by the unit tests defined in `IFileContainerTests.cs`.
Each test exercises all four interface members against real filesystem directories and
in-memory zip archives.

#### IFileContainer Test Scenarios

- **DirectoryFileContainer_GetEntries_ReturnsAllFilesWithForwardSlashes** – confirms recursive
  enumeration with forward-slash separator normalization.
- **DirectoryFileContainer_GetEntries_EmptyDirectory_ReturnsEmpty** – confirms empty list for
  an empty directory.
- **DirectoryFileContainer_GetEntries_NonExistentDirectory_ReturnsEmpty** – confirms empty list
  (no exception) when the base directory does not exist.
- **DirectoryFileContainer_OpenEntry_ExistingFile_ReturnsStream** – confirms a readable stream
  is returned for an existing file.
- **DirectoryFileContainer_OpenEntry_NonExistentFile_ThrowsIOException** – confirms
  `FileNotFoundException` is thrown for a missing file.
- **DirectoryFileContainer_GetEntrySize_ReturnsCorrectSize** – confirms the correct byte count
  is returned.
- **DirectoryFileContainer_GetDisplayPath_RootEntry_ReturnsFullPath** – confirms the full
  file-system path is returned.
- **ZipFileContainer_GetEntries_ReturnsFileEntriesWithForwardSlashes** – confirms zip entry
  enumeration with forward slashes, excluding directory markers.
- **ZipFileContainer_GetEntries_ExcludesDirectoryMarkers** – confirms that zip directory marker
  entries (names ending in `/`) are excluded from `GetEntries()`.
- **ZipFileContainer_OpenEntry_ExistingEntry_ReturnsStream** – confirms a readable stream for
  an existing zip entry.
- **ZipFileContainer_OpenEntry_NonExistentEntry_ThrowsIOException** – confirms `IOException`
  for a missing zip entry.
- **ZipFileContainer_GetEntrySize_ReturnsUncompressedLength** – confirms the uncompressed byte
  count is returned.
- **ZipFileContainer_GetDisplayPath_ReturnsDisplayNamePrefixedPath** – confirms the
  breadcrumb-style display path `"displayName > entryPath"`.

### InputLimits Verification

The `InputLimits` unit is verified by the unit tests defined in `InputLimitsTests.cs`, which cover the documented
default values, the bounded read at, one over, and far over a limit (including streams of unknown or wrong length),
shared byte budgets, forwarding of seeking, and ownership of the wrapped stream. The fixed limits of
`ZipFileContainer` (entry count, expanded bytes, nested archive buffer, and a header that lies about sizes) are
verified in `IFileContainerTests.cs`. See the unit verification documents of both.

### MessageText Verification

The `MessageText` unit is verified by the unit tests defined in `MessageTextTests.cs`, which cover the escaping of every
character class (the short escapes, controls, separators, bidirectional controls, lone surrogates, and the characters
beside those ranges), the length bound at, one over, and far over a limit (never inside an escape or a pair), the list
summary, and null and invalid arguments. See the unit verification document.

### YamlLoader Verification

The `YamlLoader` unit is verified by the unit tests defined in `YamlLoaderTests.cs`, which cover the fixed nesting and
alias expansion limits (at the limit, one beyond, and a hundred thousand levels; an alias bomb and a document just
below the bound), an alias that cannot be resolved (undefined, forward, self-referencing, in a later document, and
the `*a:` form), a key that repeats (with its position and a truncated message), the handling of several documents,
an empty text, and a document marker alone, control characters, the one-based positions, and null arguments. See the
unit verification document.
