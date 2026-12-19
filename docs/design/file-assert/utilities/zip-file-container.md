### ZipFileContainer Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`ZipFileContainer` is the zip archive implementation of `IFileContainer`. It wraps a `ZipArchive`
opened from a caller-supplied `Stream`, exposing the archive's file entries as a virtual container.
It supports nested zip assertion by accepting a stream rather than a file path, enabling
zip-in-zip scenarios where the outer archive's entry stream is directly wrapped as an inner
`ZipFileContainer`.

#### Class Structure

##### Constructor

```csharp
internal ZipFileContainer(Stream stream, string displayName, InputLimits? limits = null)
```

Opens a `ZipArchive` from `stream` with `ZipArchiveMode.Read` and `leaveOpen: false`. The
`displayName` is stored for use in `GetDisplayPath`. Both parameters are validated non-null. `limits` are the fixed
limits to apply (null means `InputLimits.Default`; see *InputLimits Design*). Three of them apply here:

1. **Nested archive buffer.** A stream that cannot seek (the entry stream of a compressed entry of an outer
   archive) is read into memory through `ReadAllBytes` bounded by `MaxNestedArchiveBytes`, so its directory can be
   checked before the archive reader runs; a larger archive throws `InputLimitException` while it is read. A stream
   that can seek is read in place, is not copied, and so is not subject to the buffer limit.
2. **Directory preflight and entry count.** The archive reader materializes every entry of the central directory when
   it opens, so before it runs the constructor reads at most the last 65,557 bytes of the stream and looks at every
   position that holds the end-of-central-directory signature, from the end backwards, because the signature can also
   occur inside the archive comment. A position is accepted as the end record only when its comment length reaches
   exactly the end of the stream. The last signature is the one the archive reader uses, so it has to be the one and
   only accepted record: an archive with more than one accepted record, or whose last signature is not the accepted
   record (a signature inside the comment), is refused with `InvalidDataException`
   as ambiguous, and so is an archive that ends with a partial signature (fewer than 22 bytes remain after it), which is
   refused before anything else is decided. The preflight therefore proceeds only when no signature exists (the reader
   rejects the stream), or when the last signature is a whole record that is either the only accepted record or, with
   none accepted, checked as it stands (an archive with trailing bytes); an inner archive stored in an entry holds an
   earlier signature that is not the last and does not count. The refusal is made because the reader and the structure
   of the archive can disagree about where the directory is and
   reading it would silently show the wrong entries (for example none). When no record is accepted (an archive with
   trailing bytes) the last signature is checked as it stands, because the reader would use it. Whatever the comment
   lengths say, every candidate is also tested structurally: a record is *self-consistent* when the directory it
   describes (resolved as `ZipArchive` will, in the coordinates of the whole stream) lies within the stream and before
   the record (or before its ZIP64 end record), and, when the directory is not empty, the bytes at its offset are a
   central directory header signature (0x02014b50); an empty directory is consistent only when it sits exactly at the
   record, so a genuinely empty archive is, and a zero-entry record appended after other data is not. The record
   `ZipArchive` uses (the last) has to be self-consistent, and no other candidate may be: an archive with a second
   self-consistent record, or whose only self-consistent record is not the last, is refused as ambiguous (a fake
   appended after a real archive, which would make the reader show an empty archive), and one whose last record
   describes no directory is refused as inconsistent. A stored inner archive has an end record with offsets relative
   to the inner archive, which do not point at a directory header in the outer stream, so it is not self-consistent
   and does not count. Every accepted or self-consistent record is limit-checked. For each checked
   record the constructor reads the announced entry count and the size and offset of the directory. It uses the
   numbers `ZipArchive` will use, by the same rule as .NET's `ZipArchive.TryReadZip64EndOfCentralDirectory` (ZIP file
   format specification, sections 4.4.1.4 and 4.3.14 to 4.3.16: a field too small for its value holds all ones and the
   ZIP64 record holds the real
   value): the ZIP64 locator and record are consulted only when the disk number or the entry count is 0xFFFF or the
   directory offset is 0xFFFFFFFF, so bytes before an ordinary end record that look like a ZIP64 locator are never read.
   When they are consulted and the locator signature is exactly 20 bytes before the end record, the ZIP64 entry count
   and offset replace those of the end record (and the ZIP64 size replaces the size); a locator that does not lead to a
   ZIP64 record inside the stream throws `InvalidDataException`, as in `ZipArchive`. `ZipArchive` ignores the directory
   size, so the memory a directory can take is bounded by what it can physically occupy: the larger of the announced
   size and the extent from the directory offset to the end record (or to the ZIP64 end record when one is used) is
   compared with `MaxArchiveDirectoryBytes`. A size of 0xFFFFFFFF that no ZIP64 record replaces is unknown and is
   bounded by the extent alone; no limit is ever skipped because a value is unknown, and an offset that is unresolved
   (all ones with no ZIP64 record) or lies after the end record is refused with `InvalidDataException`. Only that tail
   and the ZIP64 records are read, so nothing proportional to
   the claim is allocated. An archive that announces more than `MaxArchiveEntries` entries or a directory larger
   than `MaxArchiveDirectoryBytes` throws `InputLimitException`; a directory that does not fit in the stream throws
   `InvalidDataException`; when several records are checked the most demanding one decides; the stream position is
   restored. A stream that cannot seek is first read into memory (item 1 above), so nested archives and top-level
   files take the same path. When no signature is found nothing is decided and the reader rejects the stream as
   invalid data. After the archive opens, its entry count is compared with `MaxArchiveEntries` again as a backstop
   (an end record can announce fewer entries than the directory holds); an archive over the limit is disposed and
   `InputLimitException` is thrown before any entry is listed or indexed. The directory bytes are bounded by
   `MaxArchiveDirectoryBytes`, so the memory the reader can use for a lying end record is bounded too (about 46
   bytes of directory per entry).
3. **Expanded bytes.** The container creates one `ReadBudget` of `MaxArchiveExpandedBytes` that every stream
   returned by `OpenEntry` is charged to (see `OpenEntry`).

The constructor also lists the file entries (directory markers excluded) under their forward-slash name and
gives each an identity (a *key*) that is unique in the archive. No entry is ever dropped: when two entries
report the same name (the same name stored twice, or `a/b.txt` and `a\b.txt`), both are kept. The key of an
entry with a unique name is the name itself; the key of an entry whose name is shared is the name, a NUL
character, and the position of the entry in the archive, so the duplicates stay distinct. The constructor also
records which names are shared, and how many entries carry each, in `DuplicateNames`.

The `leaveOpen: false` parameter means that when `ZipFileContainer` is disposed, the `ZipArchive`
closes the underlying `stream` automatically.

**Exceptions thrown:**

| Exception | Condition |
| :--------------------- | :----------------------------------------------- |
| `ArgumentNullException` | `stream` or `displayName` is null. |
| `InvalidDataException` | Stream is not a valid zip archive, or its end record is ambiguous or inconsistent. |
| `InputLimitException` | A fixed limit is exceeded: entries, central directory size, or nested archive size. |

##### GetEntries Method

```csharp
public IReadOnlyList<string> GetEntries()
```

Returns the names of all non-directory entries in the zip archive as a read-only list with
forward slashes. Directory entries (whose names end with `/`) are excluded. The names are the stored
names with only backslashes replaced: an entry stored as `./a.txt` or `x/../y.txt` is reported exactly so,
and the glob matcher (which cleans such forms) is the caller's concern.

**Steps:**

1. Take the name of every listed entry (`FullName.Replace('\\', '/')` of each non-directory entry).
2. Return them as a read-only list in archive order. A shared name appears once for each entry that carries
   it, so the count of a pattern includes every entry.

##### GetFileEntries Method

```csharp
public IReadOnlyList<(string Name, string Key)> GetFileEntries()
```

Returns every file entry as a (name, key) pair in archive order. `FileAssertFile.Run` matches the glob
against the name and carries the key to the asserters, which pass it back to `OpenEntry`, `GetEntrySize`,
and `GetDisplayPath`, so each matched entry is read, measured, and reported as itself even when another entry
has the same name.

##### DuplicateNames Property

```csharp
internal IReadOnlyDictionary<string, int> DuplicateNames { get; }
```

The names that more than one entry carries, with the number of entries for each. The container has no access
to the run context, so the caller emits the warning: `FileAssertZipAssert.Run` writes one warning per shared
name (`Zip archive '{archive}' holds {n} entries named '{name}'; every one is counted and checked`) through
`IContext.WriteWarning` before it runs the file assertions. A warning does not change the exit code; the
failures of the individual entries do.

##### OpenEntry Method

```csharp
public Stream OpenEntry(string entryPath)
```

Finds the zip entry that the given key or reported name refers to and opens it for reading via
`entry.Open()`. The supplied `entryPath` is normalized by replacing any `\` with `/` before the
lookup, mirroring the normalization performed by `GetEntries()` so that
callers using either separator can locate entries, and so that an entry stored with backslashes
(which `_archive.GetEntry` would not find under the forward-slash name) is found. The lookup tries the key
first (which finds exactly one entry), then the plain name (which finds the first entry that carries it, the
only one for a name that is not shared). Throws `IOException` with a descriptive message when neither is found.

The stream that `entry.Open()` returns is wrapped in a `BoundedReadStream` charged to the container's expanded-bytes
budget (`MaxArchiveExpandedBytes`). The budget counts the bytes **actually read**, across every entry stream of the
archive, and the read that passes the limit throws `InputLimitException`; the size that an entry header claims is never
used. This is deliberate: a crafted archive can make a header claim any size. On .NET 10 the runtime clamps a read to
the size in the header (so a header that under-reports cannot be used to expand more than it claims), but another
runtime version might not, so the budget does not depend on that behavior and a test pins the property on every
supported runtime (`ZipFileContainer_HeaderSizeLies_ReadsClampedAndCounted`).

**Why `IOException` rather than `FileNotFoundException`:** `FileNotFoundException` implies a
file-system file. Inside a zip archive the abstraction is a "stream entry", so the more general
`IOException` (which `FileNotFoundException` is a subclass of) is appropriate and consistent
with the asserters' catch clauses.

##### GetEntrySize Method

```csharp
public long GetEntrySize(string entryPath)
```

Returns `entry.Length` (the uncompressed size) for the named entry. The supplied `entryPath`
is normalized by replacing any `\` with `/` before the index lookup, mirroring `OpenEntry` and
`GetEntries`. Throws `IOException` when the entry is not found. The size is the one the entry header **claims**; it is
used only to evaluate the size constraints of a file entry (`min-size`, `max-size`), and no resource limit relies on it.

##### GetDisplayPath Method

```csharp
public string GetDisplayPath(string entryPath)
```

Returns `"{_displayName} > {entry}"`. This provides a breadcrumb-style path that includes
the archive name, enabling users to trace nested errors back through the archive hierarchy. An entry whose
name is shared is shown as `{name} (occurrence N of M)` so a message about one cannot be mistaken for a
message about another.

For example, if `displayName` is `"outer.zip"` and `entryPath` is `"lib/inner.dll"`, the
display path is `"outer.zip > lib/inner.dll"`.

For nested archives where the outer `ZipFileContainer` was created with display name
`"outer.zip > inner.zip"`, the display path of a further-nested entry would be
`"outer.zip > inner.zip > entry.txt"`.

##### Dispose Method

```csharp
public void Dispose()
```

Disposes `_archive`. Because the `ZipArchive` was opened with `leaveOpen: false`, disposing
it also closes and disposes the underlying stream.

#### Design Decisions

- **Stream-based constructor**: Accepting a `Stream` rather than a file path allows the same class
  to be used when the zip archive is itself a zip entry in an outer archive. The outer asserter
  opens the entry as a stream and passes it directly.
- **`leaveOpen: false`**: Closing the stream on archive disposal simplifies ownership. The caller
  that opened the entry stream via `DirectoryFileContainer.OpenEntry` or an outer
  `ZipFileContainer.OpenEntry` transfers ownership to `ZipFileContainer`.
- **`IOException` on missing entry**: Using the parent type rather than `FileNotFoundException`
  avoids conflating file-system semantics with archive-entry semantics. All callers catch
  `IOException` for I/O failures.
- **Directory marker exclusion**: Zip archives may contain explicit directory entries whose names
  end with `/`. These markers carry no file content, so `GetEntries` filters them out and exposes
  only real file entries to the asserters.
- **Index by reported name**: Names are reported with forward slashes, but an archive may store a
  backslash. Looking an entry up by the stored name (`ZipArchive.GetEntry`) would fail for a reported
  name, so the container looks entries up in its own index; every listed entry can be opened and sized.
  (Before the index existed, an entry stored with a backslash, or with `..` in its name, was listed but
  could not be opened.)
- **Never drop an entry (fail loudly)**: An archive can hold several entries under one reported name. Keeping
  only the first (as an earlier version did) would let the others be neither counted nor checked, with no
  sign of it. Each entry has a unique key instead, and the caller warns about the shared names, so the
  counts include every entry and every matched entry is asserted. `FileAssertFile` treats the key as an
  opaque string, so the asserters are unchanged.
- **Display name as breadcrumb prefix**: Embedding the archive name in `GetDisplayPath` makes
  error messages self-explanatory without requiring the asserter to format the path itself.
- **Limits counted on bytes read (fail loudly)**: A zip bomb stores kilobytes that expand to gigabytes, and a header
  can lie about sizes. The entry count is checked after the archive opens, the expanded bytes are charged as they
  are read, and a nested archive on a stream that cannot seek is buffered through a bound. Each limit throws an
  `InputLimitException` that names the limit and its value; nothing is truncated silently. The limits are fixed
  (see *InputLimits Design*).
- **A seekable stream is not wrapped**: Wrapping it in a non-seekable wrapper would make the archive reader copy
  it into memory, so a stored nested archive would be buffered for nothing; the buffer bound applies only to a
  stream that cannot seek.

#### Data Model

| Field | Type | Description |
| :------------- | :------------ | :------------------------------------------------------- |
| `_archive` | `ZipArchive` | The open zip archive wrapping the supplied stream. |
| `_files` | `IReadOnlyList<ZipFileItem>` | Every file entry (name, key, display, archive entry), in order. |
| `_byKey` | `Dictionary<string, ZipFileItem>` | The entries by key; the identity that the members accept. |
| `_firstByName` | `Dictionary<string, ZipFileItem>` | The first entry with each name (plain-name lookup). |
| `DuplicateNames` | `IReadOnlyDictionary<string, int>` | The shared names with the number of entries for each. |
| `_displayName` | `string` | The archive's display name for breadcrumb path building. |
| `_expandedBudget` | `InputLimits.ReadBudget` | The bytes read from all entry streams, against the limit. |

#### Key Methods

| Method | Description |
| :---------------------------------------- | :------------------------------------------------------------------- |
| `ZipFileContainer(Stream, string, InputLimits?)` | Constructor: opens `ZipArchive` from stream, with limits. |
| `GetEntries() → IReadOnlyList<string>` | Name of every file entry (no directory markers) with `/` paths. |
| `GetFileEntries() → IReadOnlyList<(Name, Key)>` | Name and unique identity of every file entry. |
| `OpenEntry(string) → Stream` | Open a named entry, within the byte budget; `IOException` if missing. |
| `GetEntrySize(string) → long` | Return the uncompressed size of a named entry. |
| `GetDisplayPath(string) → string` | Return `"{displayName} > {entryPath}"` for error messages. |
| `Dispose()` | Dispose the `ZipArchive` (also closes the underlying stream). |

#### Error Handling

| Scenario | Handling |
| :------------------------------- | :------------------------------------------------------------------ |
| Stream is not a valid zip file | `InvalidDataException` thrown by `ZipArchive` constructor. |
| Over the entry or nested-archive limit | `InputLimitException` from the constructor (archive disposed). |
| Reads pass the expanded-bytes budget | `InputLimitException` from that read; every later read fails too. |
| Entry not found on `OpenEntry` | `IOException` thrown with `"Zip entry '{name}' not found"` message. |
| Null `stream` or `displayName` | `ArgumentNullException` thrown in constructor. |
| Null `entryPath` | `ArgumentNullException` thrown before archive lookup. |

#### Dependencies

- `System.IO.Compression.ZipArchive`, `ZipArchiveEntry`
- `InputLimits` (the limits, the read budget, and the bounded stream)

#### Callers

- `FileAssertZipAssert.Run` — creates a `ZipFileContainer` from the zip entry's stream, then
  runs all configured file assertions against it.
- Test project `IFileContainerTests.cs` — verifies entry enumeration, stream opening, size
  reporting, and display path generation.
