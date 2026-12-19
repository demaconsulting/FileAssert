### ZipFileContainer Verification

This document describes the unit-level verification design for the `ZipFileContainer` class.
It defines the test scenarios, dependency usage, and requirement coverage for
`Utilities/ZipFileContainer.cs`.

#### Verification Approach

`ZipFileContainer` is verified with unit tests defined in `IFileContainerTests.cs`. Tests
exercise all four `IFileContainer` interface members against in-memory zip archives constructed
with `System.IO.Compression.ZipArchive` using `MemoryStream`. No mocking or test doubles are
needed because the class interacts only with the in-memory `ZipArchive` API.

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

`ZipFileContainer` depends on `System.IO.Compression.ZipArchive` and `ZipArchiveEntry`. No
mocking is needed at this level.

#### Test Scenarios

##### ZipFileContainer_GetEntries_ReturnsFileEntriesWithForwardSlashes

**Scenario**: A `ZipFileContainer` is created from an in-memory zip containing two entries
`"lib/a.dll"` and `"lib/b.dll"`.

**Expected**: `GetEntries()` returns exactly 2 entries with forward slashes; directory marker
entries (names ending in `/`) are excluded.

##### ZipFileContainer_GetEntries_ExcludesDirectoryMarkers

**Scenario**: A `ZipFileContainer` is created from an in-memory zip containing a directory
marker entry `"lib/"` and a file entry `"lib/a.dll"`.

**Expected**: `GetEntries()` returns only `"lib/a.dll"`; the directory marker entry (name ending
in `/`) is excluded.

**Boundary / error path**: Directory marker exclusion during entry enumeration.

##### ZipFileContainer_OpenEntry_ExistingEntry_ReturnsStream

**Scenario**: A zip containing `"readme.txt"` with content `"zip content"` is opened; `OpenEntry("readme.txt")`
is called.

**Expected**: The returned stream reads `"zip content"`.

##### ZipFileContainer_OpenEntry_NonExistentEntry_ThrowsIOException

**Scenario**: `OpenEntry("missing.txt")` is called on a `ZipFileContainer` wrapping an empty zip.

**Expected**: An `IOException` is thrown with a message containing the missing entry name.

**Boundary / error path**: Missing zip entry uses `IOException` rather than `FileNotFoundException`,
since zip entries are not file-system files.

##### ZipFileContainer_GetEntrySize_ReturnsUncompressedLength

**Scenario**: A zip containing a single entry with 5 ASCII characters is created; `GetEntrySize` is called.

**Expected**: Returns `5L` (the uncompressed `ZipArchiveEntry.Length` value).

##### ZipFileContainer_GetDisplayPath_ReturnsDisplayNamePrefixedPath

**Scenario**: A `ZipFileContainer` is constructed with display name `"outer.zip"`; `GetDisplayPath("inner.txt")`
is called.

**Expected**: Returns `"outer.zip > inner.txt"`.

##### ZipFileContainer_BackslashEntryPath_OpensAndSizesAfterNormalization

**Scenario**: A zip stores entry `"lib/a.dll"` (forward slash). The test calls
`OpenEntry("lib\\a.dll")` and `GetEntrySize("lib\\a.dll")` using a backslash separator.

**Expected**: `OpenEntry` returns a stream that reads the entry's content; `GetEntrySize`
returns the uncompressed length of the entry. Both APIs locate the entry by normalizing
backslashes to forward slashes before the lookup.

**Boundary / error path**: Backslash-separator normalization in `OpenEntry` and `GetEntrySize`.

##### ZipFileContainer_StoredOddNames_AreOpenableUnderReportedNames

**Scenario**: A zip stores the entries `back\slash.txt`, `./c.txt`, and `x/../y.txt`. The test lists the
entries, asks for the size of every listed name, and opens `back/slash.txt`.

**Expected**: The listed names are `./c.txt`, `back/slash.txt`, and `x/../y.txt` (the stored names, with only
the backslash replaced); every listed name can be sized and opened, and `back/slash.txt` reads its content.

**Changed by the FileScope switch**: before the container indexed its entries, an entry stored with a
backslash or with `..` in its name was listed but could not be opened. The fix is made in this unit because
the glob matcher now reports entries under the names the container lists.

**Requirement coverage**: `FileAssert-ZipFileContainer-ReportedNameLookup`.

##### ZipFileContainer_SlashAndBackslashVariants_BothKeptWithDistinctKeys

**Scenario**: A zip stores `a/b.txt` (`first`) and `a\b.txt` (`second!`), which report the same forward-slash
name. The test lists the names and the (name, key) pairs, then reads, sizes, and displays each entry by its key.

**Expected**: Both entries are listed (`a/b.txt` twice) with two distinct keys; the keys read `first` and
`second!`, size 5 and 7, and display as `archive.zip > a/b.txt (occurrence 1 of 2)` and `... (occurrence 2 of 2)`;
`DuplicateNames` is `a/b.txt` with 2.

**Boundary / error path**: Two stored names that report one name; none is dropped.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNames`.

##### ZipFileContainer_IdenticalNamesStoredTwice_BothKeptAndPlainNameIsFirst

**Scenario**: A zip stores `a.txt`, `other.txt`, and `a.txt` again, with different content.

**Expected**: Three entries in archive order; `other.txt` has itself as its key; the keys read `one`, `x`, and
`two`; the plain name `a.txt` opens the first entry; `DuplicateNames` is `a.txt` with 2.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNames`.

##### ZipFileContainer_DistinctNames_HaveNoDuplicatesAndNameIsKey

**Scenario**: A zip stores `a.txt` and `b.txt`.

**Expected**: Each key equals its name and `DuplicateNames` is empty.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNames`.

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

##### ZipFileContainer_Constructor_AnnouncedDirectoryOverLimit_ThrowsInputLimitException

**Scenario**: A valid archive whose end record announces a 1 MiB central directory is opened with the small limits
(2 KiB).

**Expected**: `InputLimitException` naming 1,048,576 bytes and the limit of 2,048 bytes.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_DirectoryBeyondStream_ThrowsInvalidDataException

**Scenario**: A valid archive whose end record announces a 1,500-byte directory that starts at the end of the stream.

**Expected**: `InvalidDataException` saying the directory does not fit in the archive.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64EntriesOverLimit_ThrowsInputLimitException

**Scenario**: A valid archive converted to ZIP64 (placeholders in the ordinary end record) announces 2^40 entries, and
another announces `ulong.MaxValue`.

**Expected**: `InputLimitException` naming 1,099,511,627,776 entries, and 9,223,372,036,854,775,807 entries (saturated).

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64DirectoryOverLimit_ThrowsInputLimitException

**Scenario**: A valid archive converted to ZIP64 announces a 1 TiB central directory.

**Expected**: `InputLimitException` naming the 1,099,511,627,776 byte directory.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64WithinLimits_Opens

**Scenario**: A valid two-entry archive converted to ZIP64 that announces its true values is opened.

**Expected**: The archive opens, lists both entries, and reads the second: ZIP64 archives are unaffected.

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

##### ZipFileContainer_Constructor_FakeEndRecordInComment_NormalArchiveIsRefusedAsAmbiguous

**Scenario**: A normal two-entry archive whose comment holds a fake end record and text.

**Expected**: `InvalidDataException` that says the archive is ambiguous (the archive reader would read the fake and
show no entries, so reading it would be a silent wrong result).

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_FitFakeEndRecordOverLimit_IsRejected

**Scenario**: A normal archive whose whole comment is a fake record that announces 65,535 entries.

**Expected**: `InputLimitException` naming 65,535 entries: a fake that does reach the end is checked too.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64LocatorPointingOutside_IsRefusedAsInvalidData

**Scenario**: A ZIP64 archive whose end record holds the placeholders and whose locator points past the end of the
archive.

**Expected**: `InvalidDataException` saying the locator does not lead to a record inside the archive, as the archive
reader refuses it.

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

##### ZipFileContainer_Constructor_UnknownOrUnderstatedDirectorySize_OversizedDirectoryRejectedByExtent

**Scenario**: An archive of eight entries with long names, whose real directory is over the 2 KiB limit, is opened with
the size field of the end record holding the placeholder (all ones) and, in a second case, a small lie (10).

**Expected**: `InputLimitException` that names the bytes between the directory offset and the end record and the limit:
an unknown or understated size never skips the bound, the physical extent is bounded instead.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_UnknownDirectorySize_SmallDirectoryOpens

**Scenario**: A normal two-entry archive whose size field holds the placeholder.

**Expected**: The archive opens and lists both entries, because the archive reader does not use the size and the extent
is small.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_UnresolvedDirectoryOffset_IsRefusedAsInvalidData

**Scenario**: A normal archive whose offset field holds the placeholder and which has no ZIP64 locator.

**Expected**: `InvalidDataException`: an unresolved offset leaves the directory unbounded, so the archive is refused.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_Zip64DirectoryOffsetAfterRecord_IsRefusedAsInvalidData

**Scenario**: A ZIP64 archive whose ZIP64 record puts the directory after the ZIP64 record itself.

**Expected**: `InvalidDataException`, `... which is after the end record ...`: no directory can be read from there.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_OrdinaryComment_Opens

**Scenario**: A two-entry archive with an ordinary text comment is opened.

**Expected**: The archive opens and lists both entries.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_EndRecordWithTrailingBytes_StillChecked

**Scenario**: An end record that announces 65,535 entries is followed by one extra byte, so its comment length does not
reach the end of the stream.

**Expected**: `InputLimitException` naming 65,535 entries: the last signature is the one the archive reader uses, so it
is checked even when it is not accepted as the end record.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_TrailingPartialSignatureAfterRecord_IsRefusedAsAmbiguous

**Scenario**: An end record (valid in one case, announcing 65,535 entries in the other) is followed by a byte and the
four bytes of the end record signature, where no whole record can fit.

**Expected**: `InvalidDataException` that says the archive is ambiguous, in both cases: a trailing partial signature is
refused before anything else is decided.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_AppendedZeroEntryFakeRecord_IsRefused

**Scenario**: A real archive (two entries, and in a second case nine entries against a limit of eight) followed by a
whole zero-entry end record.

**Expected**: The two-entry archive is refused as ambiguous (the real record no longer reaches the end and the reader
would show an empty archive); the nine-entry archive fails on its entry limit, because its real record describes a real
directory and is checked.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_AppendedSelfDescribingEmptyRecord_IsRefusedAsAmbiguous

**Scenario**: A real archive followed by a fake record with no entries whose directory offset is its own position.

**Expected**: `InvalidDataException` that says the archive is ambiguous: two records are self-consistent.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_GenuinelyEmptyArchive_Opens

**Scenario**: An archive with no entries, whose whole stream is the one end record.

**Expected**: The archive opens with no entries: its empty directory sits exactly at the record.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_EndRecordDescribingNoDirectory_IsRefused

**Scenario**: A normal archive whose directory offset is moved to the start of the first entry data.

**Expected**: `InvalidDataException`, `... does not describe a central directory that ends before it`: the bytes at the
offset are not a directory header.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_TwoValidEndRecords_IsRefusedAsAmbiguous

**Scenario**: A two-entry archive whose whole comment is a fake end record that announces no entries.

**Expected**: `InvalidDataException`, `The zip archive is ambiguous: it holds more than one end-of-central-directory
record`: the archive reader would use the fake and show an empty archive.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_PartialSignatureAtEnd_IsRefusedAsAmbiguous

**Scenario**: A comment that ends with the four signature bytes, where no whole record fits.

**Expected**: `InvalidDataException` that says the archive is ambiguous.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_InnerArchiveStoredInEntry_Opens

**Scenario**: An archive stores another archive, with its own end record, as an uncompressed entry.

**Expected**: The outer archive opens and lists the inner entry: a record inside entry data is not the last signature
and does not count.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_NoEndRecord_ThrowsInvalidDataException

**Scenario**: 300 zero bytes (no end record) are opened as an archive.

**Expected**: `InvalidDataException` from the archive reader: the preflight decides nothing without an end record.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_EntriesAtLimit_Opens

**Scenario**: An archive of exactly eight entries is opened with the small limits.

**Expected**: The archive opens and lists eight entries (the boundary is inclusive).

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_Constructor_NoLimits_UsesDefaults

**Scenario**: An archive of 20 entries is opened without limits.

**Expected**: The archive opens: the defaults apply and allow it.

**Requirement coverage**: `FileAssert-ZipFileContainer-EntryCountLimit`.

##### ZipFileContainer_OpenEntry_ExpandedBudgetExceeded_ThrowsDuringRead

**Scenario**: An entry of 100 KiB that compresses to a few hundred bytes is read with a 16 KiB budget.

**Expected**: The read that passes the budget throws `InputLimitException` (`The expanded content of one zip archive
exceeds the fixed limit of 16,384 bytes`); no more than 16 KiB was handed out.

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_OpenEntry_BudgetSharedAcrossEntries_ThrowsOnTotal

**Scenario**: Two entries of 10 KiB each are read in turn with a 16 KiB budget.

**Expected**: The first reads completely; reading the second throws `InputLimitException`: the budget is shared.

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_HeaderSizeLies_ReadsClampedAndCounted

**Scenario**: An entry of 200 KiB whose local and central headers both claim 1 KiB is read with a 16 KiB budget.

**Expected**: `GetEntrySize` reports the claim (1,024); no more than the budget is ever handed out, whether the runtime
clamps the read to the claim or fails it. The assertion holds on every runtime, which is why it does not require one
behavior: the limit counts the bytes actually read.

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_HeaderSizeOverstated_SizeIsTheClaimAndReadsAreCounted

**Scenario**: An entry of 100 bytes whose headers claim 5 KiB is sized and read.

**Expected**: `GetEntrySize` reports the claim; the read yields no more than the 100 bytes that exist (or fails as a
corrupt entry).

**Requirement coverage**: `FileAssert-ZipFileContainer-ExpandedSizeLimit`.

##### ZipFileContainer_NestedNonSeekableStream_OverLimit_Throws

**Scenario**: An archive of about 8 KiB behind a stream that cannot seek is opened with a 4 KiB nested limit.

**Expected**: `InputLimitException`: `A nested zip archive exceeds the fixed limit of 4,096 bytes`.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedArchiveLimit`.

##### ZipFileContainer_NestedNonSeekableStream_WithinLimit_Opens

**Scenario**: A small archive behind a stream that cannot seek is opened with the small limits.

**Expected**: The archive opens and its entry reads correctly.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedArchiveLimit`.

##### ZipFileContainer_SeekableStream_NotSubjectToNestedLimit

**Scenario**: An archive larger than the nested limit on a seekable stream is opened.

**Expected**: The archive opens: a seekable stream is read in place and is not buffered, so the buffer limit does not
apply.

**Requirement coverage**: `FileAssert-ZipFileContainer-NestedArchiveLimit`.
