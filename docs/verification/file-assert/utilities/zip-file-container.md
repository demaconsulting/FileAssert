### ZipFileContainer Verification

This document describes the unit-level verification design for the `ZipFileContainer` class.
It defines the test scenarios, dependency usage, and requirement coverage for
`Utilities/ZipFileContainer.cs`.

#### Verification Approach

`ZipFileContainer` is verified with unit tests defined in `IFileContainerTests.cs`. Tests
exercise all four `IFileContainer` interface members against in-memory zip archives constructed
with `System.IO.Compression.ZipArchive` using `MemoryStream`; archives that the platform writer cannot produce
(ZIP64 placeholders, lying headers, fake end records, encrypted entries, unsupported compression methods) are built by
patching the bytes of a valid archive. No mocking or test doubles are needed because the class interacts only with
the in-memory `ZipArchive` API. A small tracking stream records whether it was closed and a small non-seekable
wrapper stands in for the entry stream of an outer archive.

The tests of this unit evidence only the requirements of this unit. The behavior of the callers that consume the
container (the warning for shared names, the failure of one entry, the glob match of shared names) is verified
in the documents of `FileAssertZipAssert` and `FileAssertFile`.

Several requirements are grouping nodes (`EntryCountLimit`, `DuplicateNames`, `NestedArchiveLimit`, and the existing
`EntryEnumeration`, `BreadcrumbDisplayPath`, and `OpenEntry`); their children are the independently verifiable
criteria and the scenarios below name the child they evidence. `EntryCountLimit` also parents the other preflight
requirements (`DirectorySizeLimit`, `DirectoryFit`, `AmbiguousEndRecord`) and `ReleasesStream`, which is verified
together with the failures of the constructor.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. The test
collection is marked `[Collection("Sequential")]` to serialize tests that share temporary
directory and stream resources. No special hardware, peripherals, or environment configuration
is required beyond the standard build toolchain.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. The IO behaviors documented in
the design (entry enumeration, lookup, size reporting, display-path formatting) all return the
documented value or raise the documented exception type for each scenario.

#### Dependencies

`ZipFileContainer` depends on `System.IO.Compression.ZipArchive` and `ZipArchiveEntry`, on `InputLimits` (the
limits, the read budget, and the bounded stream; the tests use `InputLimits.Small` where a limit must be reached
cheaply), and on `MessageText` (escaping of entry names). No mocking is needed at this level.

#### Test Scenarios

##### ZipFileContainer_GetEntries_ReturnsFileEntriesWithForwardSlashes

**Scenario**: A `ZipFileContainer` is created from an in-memory zip containing two entries
`"lib/a.dll"` and `"lib/b.dll"`.

**Expected**: `GetEntries()` returns exactly 2 entries with forward slashes; directory marker
entries (names ending in `/`) are excluded.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryEnumeration`,
`FileAssert-ZipFileContainer-SlashNormalization`.

##### ZipFileContainer_GetEntries_ExcludesDirectoryMarkers

**Scenario**: A `ZipFileContainer` is created from an in-memory zip containing a directory
marker entry `"lib/"` and a file entry `"lib/a.dll"`.

**Expected**: `GetEntries()` returns only `"lib/a.dll"`; the directory marker entry (name ending
in `/`) is excluded.

**Boundary / error path**: Directory marker exclusion during entry enumeration.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectoryMarkerExclusion`.

##### ZipFileContainer_OpenEntry_ExistingEntry_ReturnsStream

**Scenario**: A zip containing `"readme.txt"` with content `"zip content"` is opened; `OpenEntry("readme.txt")`
is called.

**Expected**: The returned stream reads `"zip content"`.

**Requirement coverage**: `FileAssert-ZipFileContainer-OpenEntry`.

##### ZipFileContainer_OpenEntry_NonExistentEntry_ThrowsIOException

**Scenario**: `OpenEntry("missing.txt")` is called on a `ZipFileContainer` wrapping an empty zip.

**Expected**: An `IOException` is thrown with a message containing the missing entry name.

**Boundary / error path**: Missing zip entry uses `IOException` rather than `FileNotFoundException`,
since zip entries are not file-system files.

**Requirement coverage**: `FileAssert-ZipFileContainer-MissingEntryException`.

##### ZipFileContainer_OpenEntry_EncryptedEntry_ThrowsInvalidDataExceptionNamingEntry

**Scenario**: A zip holds an entry whose general-purpose flag marks it as encrypted (the flag is set in both the local
and the central header of a valid archive). The test lists the entries and calls `OpenEntry` for it, and again for an
ordinary entry of the same archive.

**Expected**: The encrypted entry is listed. Opening it throws `InvalidDataException` whose message names the entry and
says it is encrypted, and whose inner exception is the platform's `NotSupportedException`; the ordinary entry still
opens and reads correctly.

**Boundary / error path**: An entry that cannot be read is invalid data, not an unexpected failure.

**Requirement coverage**: `FileAssert-ZipFileContainer-EncryptedEntry`.

##### ZipFileContainer_OpenEntry_UnsupportedCompressionMethod_ThrowsInvalidDataException

**Scenario**: A zip holds an entry whose compression method is patched to a value the platform does not support (in both
headers), and the entry is opened.

**Expected**: `InvalidDataException` whose message names the entry and says that its compression method is not
supported; the inner exception is the platform's `NotSupportedException`.

**Requirement coverage**: `FileAssert-ZipFileContainer-EncryptedEntry`.

##### ZipFileContainer_GetEntrySize_ReturnsUncompressedLength

**Scenario**: A zip containing a single entry with 5 ASCII characters is created; `GetEntrySize` is called.

**Expected**: Returns `5L` (the uncompressed `ZipArchiveEntry.Length` value).

**Requirement coverage**: `FileAssert-ZipFileContainer-EntrySize`.

##### ZipFileContainer_GetDisplayPath_ReturnsDisplayNamePrefixedPath

**Scenario**: A `ZipFileContainer` is constructed with display name `"outer.zip"`; `GetDisplayPath("inner.txt")`
is called.

**Expected**: Returns `"outer.zip > inner.txt"`.

**Requirement coverage**: `FileAssert-ZipFileContainer-BreadcrumbDisplayPath`.

##### ZipFileContainer_GetDisplayPath_NameWithLineFeed_IsEscaped

**Scenario**: A zip stores an entry whose name contains a line feed and a forged second line
(`"a\nFile 'x' forged.txt"`). The test calls `GetDisplayPath` for it, and opens a missing name that contains a line
feed.

**Expected**: The display path is one line: the line feed appears as the two characters `\n`. The `IOException` of the
missing name is one line too.

**Boundary / error path**: Names that come from the archive cannot forge a line of the report.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryNameDisplay`.

##### ZipFileContainer_GetDisplayPath_BackslashPath_ResolvesLikeOpenEntry

**Scenario**: A zip stores `"lib/a.dll"`. The test calls `GetDisplayPath("lib\\a.dll")` and
`GetDisplayPath("lib/a.dll")`.
A second archive stores two entries named `a.txt`, and the test calls `GetDisplayPath("a.txt")`.

**Expected**: Both spellings show `"{display} > lib/a.dll"`. The plain name of the shared entries shows the first entry
(`... (occurrence 1 of 2)`), as `OpenEntry` opens it.

**Requirement coverage**: `FileAssert-ZipFileContainer-SlashNormalization`.

##### ZipFileContainer_BackslashEntryPath_OpensAndSizesAfterNormalization

**Scenario**: A zip stores entry `"lib/a.dll"` (forward slash). The test calls
`OpenEntry("lib\\a.dll")` and `GetEntrySize("lib\\a.dll")` using a backslash separator.

**Expected**: `OpenEntry` returns a stream that reads the entry's content; `GetEntrySize`
returns the uncompressed length of the entry. Both APIs locate the entry by normalizing
backslashes to forward slashes before the lookup.

**Boundary / error path**: Backslash-separator normalization in `OpenEntry` and `GetEntrySize`.

**Requirement coverage**: `FileAssert-ZipFileContainer-SlashNormalization`,
`FileAssert-ZipFileContainer-EntrySize`.

##### ZipFileContainer_OpenEntry_StoredOddNames_OpensUnderReportedNames

**Scenario**: A zip stores the entries `back\slash.txt`, `./c.txt`, and `x/../y.txt`. The test lists the
entries, asks for the size of every listed name, and opens `back/slash.txt`.

**Expected**: The listed names are `./c.txt`, `back/slash.txt`, and `x/../y.txt` (the stored names, with only
the backslash replaced); every listed name can be sized and opened, and `back/slash.txt` reads its content.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReportedNameLookup`.

##### ZipFileContainer_SlashAndBackslashVariants_BothKeptWithDistinctKeys

**Scenario**: A zip stores `a/b.txt` (`first`) and `a\b.txt` (`second!`), which report the same forward-slash
name. The test lists the names and the (name, key) pairs, then reads, sizes, and displays each entry by its key.

**Expected**: Both entries are listed (`a/b.txt` twice) with two distinct keys; the keys read `first` and
`second!`, size 5 and 7, and display as `archive.zip > a/b.txt (occurrence 1 of 2)` and `... (occurrence 2 of 2)`;
`DuplicateNames` is `a/b.txt` with 2.

**Boundary / error path**: Two stored names that report one name; none is dropped.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNamesKept`,
`FileAssert-ZipFileContainer-DuplicateIdentity`, `FileAssert-ZipFileContainer-DuplicateNamesReported`.

##### ZipFileContainer_IdenticalNamesStoredTwice_BothKeptAndPlainNameIsFirst

**Scenario**: A zip stores `a.txt`, `other.txt`, and `a.txt` again, with different content.

**Expected**: Three entries in archive order; `other.txt` has itself as its key; the keys read `one`, `x`, and
`two`; the plain name `a.txt` opens the first entry; `DuplicateNames` is `a.txt` with 2.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNamesKept`,
`FileAssert-ZipFileContainer-DuplicateIdentity`, `FileAssert-ZipFileContainer-DuplicateNamesReported`.

##### ZipFileContainer_DistinctNames_HaveNoDuplicatesAndNameIsKey

**Scenario**: A zip stores `a.txt` and `b.txt`.

**Expected**: Each key equals its name and `DuplicateNames` is empty.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNamesReported`.

##### ZipFileContainer_Constructor_NulNameCollidingWithDuplicateKey_KeepsEveryEntryDistinct

**Scenario**: A zip stores entries named `a<NUL>2`, `a`, and `a` (the first name is the key the container would
build for the second `a`). Further cases nest the collision: the stored names also include the first-level key with an
extra NUL and a shared name that already ends in NUL and a number.

**Expected**: The container opens and lists every entry; all keys are distinct; opening each entry by its key reads
that entry's own content and sizes it; every entry displays differently; `DuplicateNames` reports `a` with 2.

**Boundary / error path**: Stored names that contain the separator character of the key cannot make two entries
share an identity, and the constructor cannot fail because of the names an archive holds.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateIdentity`.

##### ZipFileContainer_Constructor_TooManyEntries_ThrowsInputLimitException

**Scenario**: An archive of nine entries is opened with the small limits (eight entries).

**Expected**: `InputLimitException` with the message `The zip archive holds 9 entries, more than the fixed limit of 8
entries`.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_AnnouncedEntriesOverLimit_ThrowsBeforeReadingDirectory

**Scenario**: A valid two-entry archive whose end record is changed to announce 65,535 entries is opened with the small
limits.

**Expected**: `InputLimitException` naming 65,535 entries and the limit of 8; the stream position is restored. The
directory (two entries) was never parsed.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64EntriesOverLimit_ThrowsInputLimitException

**Scenario**: A valid archive converted to ZIP64 (placeholders in the ordinary end record) announces 2^40 entries, and
another announces `ulong.MaxValue`.

**Expected**: `InputLimitException` naming 1,099,511,627,776 entries, and 9,223,372,036,854,775,807 entries (saturated).

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64WithinLimits_Opens

**Scenario**: A valid two-entry archive converted to ZIP64 that announces its true values is opened.

**Expected**: The archive opens, lists both entries, and reads the second: ZIP64 archives are unaffected.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64DiskNumberPlaceholder_UsesZip64Values

**Scenario**: A valid archive is converted to ZIP64 with the placeholder in the disk-number field only (the entry count
and the directory offset hold their real values in the ordinary end record), and the ZIP64 record announces more
entries than the limit.

**Expected**: `InputLimitException` naming the ZIP64 count: the disk-number placeholder is one of the triggers that
makes the ZIP64 record authoritative, exactly as for the archive reader.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_NonSeekableAnnouncedEntriesOverLimit_Throws

**Scenario**: An archive whose end record announces nine entries is offered through a stream that cannot seek.

**Expected**: `InputLimitException` for nine entries: the stream is buffered and checked like a top-level file.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_FakeEndRecordInComment_RealRecordStillChecked

**Scenario**: A two-entry archive whose real end record announces 65,535 entries and whose comment holds a fake record
announcing zero entries followed by text.

**Expected**: `InputLimitException` naming 65,535 entries: the fake, which the comment length does not let reach the
end, does not hide the real record.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_FitFakeEndRecordOverLimit_IsRejected

**Scenario**: A normal archive whose whole comment is a fake record that announces 65,535 entries.

**Expected**: `InputLimitException` naming 65,535 entries: a fake that does reach the end is checked too.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_FakeZip64RecordsBeforeOrdinaryEndRecord_ArchiveOpens

**Scenario**: A normal two-entry archive with a fake ZIP64 record and locator (claiming 2^40 entries) between the
directory and an end record that holds ordinary values.

**Expected**: The archive opens and lists both entries: the ZIP64 records are consulted only when the end record holds a
placeholder, as the archive reader does, so bytes that merely look like them are never read.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_GenuineZip64OverLimit_IsRejected

**Scenario**: A ZIP64 archive whose end record holds the placeholders and whose ZIP64 record announces 100 entries.

**Expected**: `InputLimitException` naming 100 entries: the ZIP64 value replaces the placeholder, it is not combined
with it.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_EndRecordWithTrailingBytes_StillChecked

**Scenario**: An end record that announces 65,535 entries is followed by one extra byte, so its comment length does not
reach the end of the stream.

**Expected**: `InputLimitException` naming 65,535 entries: the last signature is the one the archive reader uses, so it
is checked even when it is not accepted as the end record.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_EntriesAtLimit_Opens

**Scenario**: An archive of exactly eight entries is opened with the small limits.

**Expected**: The archive opens and lists eight entries (the boundary is inclusive).

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_NoLimits_UsesDefaults

**Scenario**: An archive of 20 entries is opened without limits.

**Expected**: The archive opens: the defaults apply and allow it.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_AnnouncedDirectoryOverLimit_ThrowsInputLimitException

**Scenario**: A valid archive whose end record announces a 1 MiB central directory is opened with the small limits
(2 KiB).

**Expected**: `InputLimitException` naming 1,048,576 bytes and the limit of 2,048 bytes.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectorySizeLimit`.

##### ZipFileContainer_Constructor_Zip64DirectoryOverLimit_ThrowsInputLimitException

**Scenario**: A valid archive converted to ZIP64 announces a 1 TiB central directory.

**Expected**: `InputLimitException` naming the 1,099,511,627,776 byte directory.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectorySizeLimit`.

##### ZipFileContainer_Constructor_UnknownOrUnderstatedDirectorySize_OversizedDirectoryRejectedByExtent

**Scenario**: An archive of eight entries with long names, whose real directory is over the 2 KiB limit, is opened with
the size field of the end record holding the placeholder (all ones) and, in a second case, a small lie (10).

**Expected**: `InputLimitException` that names the bytes between the directory offset and the end record and the limit:
an unknown or understated size never skips the bound, the physical extent is bounded instead.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectorySizeLimit`.

##### ZipFileContainer_Constructor_UnknownDirectorySize_SmallDirectoryOpens

**Scenario**: A normal two-entry archive whose size field holds the placeholder.

**Expected**: The archive opens and lists both entries, because the archive reader does not use the size and the extent
is small.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectorySizeLimit`.

##### ZipFileContainer_Constructor_NoEndRecord_ThrowsInvalidDataException

**Scenario**: 300 zero bytes (no end record) are opened as an archive.

**Expected**: `InvalidDataException` from the archive reader: the preflight decides nothing without an end record.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectoryFit`.

##### ZipFileContainer_Constructor_DirectoryBeyondStream_ThrowsInvalidDataException

**Scenario**: A valid archive whose end record announces a 1,500-byte directory that starts at the end of the stream.

**Expected**: `InvalidDataException` saying the directory does not fit in the archive.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectoryFit`.

##### ZipFileContainer_Constructor_Zip64LocatorPointingOutside_IsRefusedAsInvalidData

**Scenario**: A ZIP64 archive whose end record holds the placeholders and whose locator points past the end of the
archive.

**Expected**: `InvalidDataException` saying the locator does not lead to a record inside the archive, as the archive
reader refuses it.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectoryFit`.

##### ZipFileContainer_Constructor_UnresolvedDirectoryOffset_IsRefusedAsInvalidData

**Scenario**: A normal archive whose offset field holds the placeholder and which has no ZIP64 locator.

**Expected**: `InvalidDataException`: an unresolved offset leaves the directory unbounded, so the archive is refused.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectoryFit`.

##### ZipFileContainer_Constructor_Zip64DirectoryOffsetAfterRecord_IsRefusedAsInvalidData

**Scenario**: A ZIP64 archive whose ZIP64 record puts the directory after the ZIP64 record itself.

**Expected**: `InvalidDataException`, `... which is after the end record ...`: no directory can be read from there.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectoryFit`.

##### ZipFileContainer_Constructor_EndRecordDescribingNoDirectory_IsRefused

**Scenario**: A normal archive whose directory offset is changed to 0, the start of the first local header, so the
bytes at the offset are not a central directory header.

**Expected**: `InvalidDataException`, `... does not describe a central directory that ends before it`: the bytes at the
offset are not a directory header.

**Requirement coverage**: `FileAssert-ZipFileContainer-DirectoryFit`.

##### ZipFileContainer_Constructor_FakeEndRecordInComment_NormalArchiveIsRefusedAsAmbiguous

**Scenario**: A normal two-entry archive whose comment holds a fake end record and text.

**Expected**: `InvalidDataException` that says the archive is ambiguous (the archive reader would read the fake and
show no entries, so reading it would be a silent wrong result).

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_TrailingPartialSignatureAfterRecord_IsRefusedAsAmbiguous

**Scenario**: An end record (valid in one case, announcing 65,535 entries in the other) is followed by a byte and the
four bytes of the end record signature, where no whole record can fit.

**Expected**: `InvalidDataException` that says the archive is ambiguous, in both cases: a trailing partial signature is
refused before anything else is decided. This is a deliberate conservative refusal (see the design).

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_AppendedZeroEntryFakeRecord_IsRefused

**Scenario**: A real archive (two entries, and in a second case nine entries against a limit of eight) followed by a
whole zero-entry end record.

**Expected**: The two-entry archive is refused as ambiguous (the real record no longer reaches the end and the reader
would show an empty archive); the nine-entry archive fails on its entry limit, because its real record describes a real
directory and is checked.

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_AppendedSelfDescribingEmptyRecord_IsRefusedAsAmbiguous

**Scenario**: A real archive followed by a fake record with no entries whose directory offset is its own position.

**Expected**: `InvalidDataException` that says the archive is ambiguous: two records are self-consistent.

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_TwoValidEndRecords_IsRefusedAsAmbiguous

**Scenario**: A two-entry archive whose whole comment is a fake end record that announces no entries.

**Expected**: `InvalidDataException`, `The zip archive is ambiguous: it holds more than one end-of-central-directory
record`: the archive reader would use the fake and show an empty archive.

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_PartialSignatureAtEnd_IsRefusedAsAmbiguous

**Scenario**: A comment that ends with the four signature bytes, where no whole record fits.

**Expected**: `InvalidDataException` that says the archive is ambiguous.

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_GenuinelyEmptyArchive_Opens

**Scenario**: An archive with no entries, whose whole stream is the one end record.

**Expected**: The archive opens with no entries: its empty directory sits exactly at the record.

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_OrdinaryComment_Opens

**Scenario**: A two-entry archive with an ordinary text comment is opened.

**Expected**: The archive opens and lists both entries.

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Constructor_InnerArchiveStoredInEntry_Opens

**Scenario**: An archive stores another archive, with its own end record, as an uncompressed entry.

**Expected**: The outer archive opens and lists the inner entry: a record inside entry data is not the last signature
and does not count.

**Requirement coverage**: `FileAssert-ZipFileContainer-AmbiguousEndRecord`.

##### ZipFileContainer_Dispose_ClosesStream

**Scenario**: A valid archive is opened on a tracking stream, and the container is disposed.

**Expected**: The tracking stream is closed, and disposing a second time does not throw.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReleasesStream`.

##### ZipFileContainer_Constructor_FailureAfterArchiveOpened_ClosesStream

**Scenario**: A valid archive is patched so that the end record is acceptable but a central directory header inside the
directory is corrupt, so the constructor fails after the `ZipArchive` has been created, on a tracking stream.

**Expected**: The constructor throws `InvalidDataException`, and the tracking stream is closed: a failed construction
does not leave the archive or the stream open.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReleasesStream`.

##### ZipFileContainer_OpenEntry_ExpandedBudgetExceeded_ThrowsDuringRead

**Scenario**: An entry of 100 KiB that compresses to a few hundred bytes is read with a 16 KiB budget.

**Expected**: The read that passes the budget throws `InputLimitException` (`The expanded content of one zip archive
exceeds the fixed limit of 16,384 bytes`); no more than 16 KiB was handed out.

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_OpenEntry_BudgetSharedAcrossEntries_ThrowsOnTotal

**Scenario**: Two entries of 10 KiB each are read in turn with a 16 KiB budget.

**Expected**: The first reads completely; reading the second throws `InputLimitException`: the budget is shared.

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_OpenEntry_HeaderSizeLies_ReadsClampedAndCounted

**Scenario**: An entry of 200 KiB whose local and central headers both claim 1 KiB is read with a 16 KiB budget.

**Expected**: `GetEntrySize` reports the claim (1,024); no more than the budget is ever handed out, whether the runtime
clamps the read to the claim or fails it. The assertion holds on every runtime, which is why it does not require one
behavior: the limit counts the bytes actually read.

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_GetEntrySize_HeaderSizeOverstated_ReportsClaimAndCountsReads

**Scenario**: An entry of 100 bytes whose headers claim 5 KiB is sized and read.

**Expected**: `GetEntrySize` reports the claim; the read yields no more than the 100 bytes that exist (or fails as a
corrupt entry).

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_Constructor_NonSeekableStreamOverNestedLimit_ThrowsInputLimitException

**Scenario**: An archive of about 8 KiB behind a stream that cannot seek is opened with a 4 KiB nested limit.

**Expected**: `InputLimitException`: `A nested zip archive exceeds the fixed limit of 4,096 bytes`.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedBufferLimit`.

##### ZipFileContainer_Constructor_NonSeekableStreamWithinNestedLimit_Opens

**Scenario**: A small archive behind a stream that cannot seek is opened with the small limits.

**Expected**: The archive opens and its entry reads correctly.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedBufferLimit`.

##### ZipFileContainer_OpenEntry_EntryStream_IsForwardOnly

**Scenario**: A stored entry and a deflated entry of an archive are opened; the stream is asked for `CanSeek`,
`Length`, `Position` (read and written), and `Seek`, and is then read as text.

**Expected**: `CanSeek` is false and the other four throw `NotSupportedException`, whatever the compression of the
entry; the text is read in full. A consumer therefore never sizes, positions, or checks anything from a length that
comes from the archive.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedBufferLimit`.

##### ZipFileContainer_Constructor_NestedStoredArchiveClaimingHugeLength_ReadByBytesNotClaim

**Scenario**: A valid archive is stored in an entry whose local and central headers claim 0xFF000112 bytes (more than
4 GiB, not a valid array length), and the entry is opened as a nested archive.

**Expected**: The nested archive opens and its entry reads correctly, or, on a runtime that checks the claim against
the data, it fails as `InvalidDataException`. Never any other exception.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedBufferLimit`.

##### ZipFileContainer_Constructor_NestedNonArchiveClaimingHugeLength_ThrowsInvalidDataException

**Scenario**: 167 bytes that are not an archive are stored in an entry that claims 0xFF000112 bytes (the shape of the
fuzz finding), and the entry is opened as a nested archive.

**Expected**: `InvalidDataException`.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedBufferLimit`.

##### ZipFileContainer_Constructor_NestedArchiveOverLimitClaimingSmallLength_ThrowsInputLimitOrInvalidData

**Scenario**: 8 KiB of incompressible bytes are stored in an entry that claims only 100 bytes, and the entry is opened
as a nested archive with a nested limit of 4 KiB.

**Expected**: `InputLimitException` (the runtime handed out all 8 KiB, which pass the limit) or `InvalidDataException`
(the runtime clamped the entry to the 100 bytes it claims, which are not an archive): the limit is enforced on the bytes
read, never on the claim.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedBufferLimit`.

##### ZipFileContainer_Constructor_ReaderRaisesArgumentException_ThrowsInvalidDataException

**Scenario**: A valid archive is opened on a seekable stream whose `Seek` refuses with `ArgumentOutOfRangeException`,
as a memory stream does for an offset beyond 2 GiB.

**Expected**: `InvalidDataException` whose message starts with
`The zip archive could not be read (ArgumentOutOfRangeException): ` and whose inner exception is the
`ArgumentOutOfRangeException`.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReaderRefusal`.

##### ZipFileContainer_Constructor_NestedStreamFailsDuringRead_IsTranslated

**Scenario**: A nested archive is opened from a stream that cannot seek and throws when it is read, with an argument,
not-supported, overflow, invalid-data, or out-of-memory exception.

**Expected**: The first three are reported as `InvalidDataException` (`The zip archive could not be read (Type): ...`,
original as the inner exception); the invalid-data and out-of-memory exceptions leave the constructor unchanged.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReaderRefusal`.

##### ZipFileContainer_Constructor_PreflightFails_IsTranslated

**Scenario**: A small valid archive is opened on a seekable stream that fails, with the same five exceptions, on the
read of the directory check (before the archive reader runs).

**Expected**: The first three are reported as `InvalidDataException` (`The zip archive could not be read (Type): ...`,
original as the inner exception); the other two leave the constructor unchanged.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReaderRefusal`.

##### ZipFileContainer_Constructor_EntriesFailWhenMaterialized_IsTranslated

**Scenario**: A valid archive is opened on a seekable stream that fails, with the same five exceptions, only for the
larger reads of the central directory, which the archive reader makes when the entries are first asked for (after the
archive has opened and the preflight has read its four bytes).

**Expected**: The first three are reported as `InvalidDataException` (`The zip archive could not be read (Type): ...`,
original as the inner exception); the other two leave the constructor unchanged; the archive is released.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReaderRefusal`.

##### ZipFileContainer_OpenEntry_EntryStreamFailsDuringRead_IsTranslated

**Scenario**: A stored entry is opened on a stream that throws when the data of the entry is read (after the open
succeeded), with the same five exceptions.

**Expected**: The first three are reported by the read as `InvalidDataException` that starts with
`Zip entry 'a.txt' could not be read (` and keeps the original; the other two pass through unchanged.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReaderRefusal`.

##### ZipFileContainer_Constructor_SeekableStream_NotSubjectToNestedLimit

**Scenario**: An archive larger than the nested limit on a seekable stream is opened.

**Expected**: The archive opens: a seekable stream is read in place and is not buffered, so the buffer limit does not
apply.

**Requirement coverage**: `FileAssert-ZipFileContainer-SeekableInPlace`.

##### ZipFileContainer_Constructor_NullArguments_ThrowArgumentNullException

**Scenario**: The constructor is called with a null stream, and with a null display name.

**Expected**: `ArgumentNullException` in both cases.

**Boundary / error path**: Argument validation. No requirement covers it; it documents the contract of the design.

##### ZipFileContainer_OpenEntry_NullPath_ThrowsArgumentNullException

**Scenario**: `OpenEntry(null)` is called.

**Expected**: `ArgumentNullException`, before any lookup.

**Boundary / error path**: Argument validation, as above.

##### ZipFileContainer_GetEntrySize_NullPath_ThrowsArgumentNullException

**Scenario**: `GetEntrySize(null)` is called.

**Expected**: `ArgumentNullException`, before any lookup.

**Boundary / error path**: Argument validation, as above.

##### ZipFileContainer_GetDisplayPath_NullPath_ThrowsArgumentNullException

**Scenario**: `GetDisplayPath(null)` is called.

**Expected**: `ArgumentNullException`, before any lookup.

**Boundary / error path**: Argument validation, as above.
