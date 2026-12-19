// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Globalization;
using System.IO.Compression;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     Implements <see cref="IFileContainer"/> over a <see cref="ZipArchive"/>.
/// </summary>
/// <remarks>
///     ZipFileContainer is constructed by FileAssertZipAssert.Run to expose the contents
///     of a zip archive entry as a container that nested FileAssertFile instances can
///     query and open. It wraps a ZipArchive and must be disposed when file assertions
///     are complete so that the underlying stream is released.
/// </remarks>
internal sealed class ZipFileContainer : IFileContainer, IDisposable
{
    /// <summary>
    ///     The underlying zip archive opened from the provided stream.
    /// </summary>
    private readonly ZipArchive _archive;

    /// <summary>
    ///     Every file entry of the archive (directory markers excluded), in archive order.
    /// </summary>
    /// <remarks>
    ///     An archive may store a name with backslashes (written by some Windows tools) or store the same
    ///     name more than once, and <c>a/b.txt</c> and <c>a\b.txt</c> are two entries that report the same
    ///     forward-slash name. No entry is ever dropped: each one keeps an identity (its key) that is
    ///     unique in the archive, so each can be counted, sized, opened, and displayed on its own.
    /// </remarks>
    private readonly IReadOnlyList<ZipFileItem> _files;

    /// <summary>
    ///     The entries of <see cref="_files"/> by their key, the identity that <see cref="GetFileEntries"/>
    ///     reports and that <see cref="OpenEntry"/>, <see cref="GetEntrySize"/>, and
    ///     <see cref="GetDisplayPath"/> accept.
    /// </summary>
    private readonly Dictionary<string, ZipFileItem> _byKey;

    /// <summary>
    ///     The first entry that carries each reported name, used when a caller passes a plain name rather than
    ///     a key.
    /// </summary>
    private readonly Dictionary<string, ZipFileItem> _firstByName;

    /// <summary>
    ///     Describes one file entry of the archive.
    /// </summary>
    /// <param name="Name">The reported name: the stored name with backslashes replaced by forward slashes.</param>
    /// <param name="Key">
    ///     The identity of the entry, unique in the archive. It equals <paramref name="Name"/> when no other
    ///     entry has that name, and otherwise adds the position of the entry in the archive after a NUL
    ///     character (which a real name never holds), so the duplicates stay distinct.
    /// </param>
    /// <param name="Display">The name used in messages, which tells duplicates of one name apart.</param>
    /// <param name="Entry">The archive entry that holds the content.</param>
    private sealed record ZipFileItem(string Name, string Key, string Display, ZipArchiveEntry Entry);

    /// <summary>
    ///     The display name of this container used in error message breadcrumbs.
    /// </summary>
    private readonly string _displayName;

    /// <summary>
    ///     The budget of bytes that may be read from the entries of this archive, shared by every entry stream that
    ///     <see cref="OpenEntry"/> returns.
    /// </summary>
    private readonly InputLimits.ReadBudget _expandedBudget;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ZipFileContainer"/> class from a stream.
    /// </summary>
    /// <remarks>
    ///     Opening from a stream (rather than a file path) supports the zip-in-zip scenario
    ///     where FileAssertZipAssert opens an entry stream from a parent ZipFileContainer.
    ///     The archive takes ownership of the stream and closes it on disposal.
    ///     <para>
    ///         The fixed limits of <see cref="InputLimits"/> apply. A stream that cannot seek is copied into memory by the
    ///         archive reader, so it is read through a bound of <see cref="InputLimits.MaxNestedArchiveBytes"/> bytes; a
    ///         stream that can seek is read in place and is not wrapped, so no copy is forced. An archive that holds
    ///         more than <see cref="InputLimits.MaxArchiveEntries"/> entries is rejected as soon as it opens (the
    ///         reader has parsed the whole central directory by then; the directory is bounded by the archive size).
    ///         The bytes later read from the entries are bounded by <see cref="InputLimits.MaxArchiveExpandedBytes"/>
    ///         (see <see cref="OpenEntry"/>).
    ///     </para>
    /// </remarks>
    /// <param name="stream">The stream containing zip archive data. Must not be null.</param>
    /// <param name="displayName">
    ///     The display name of this container, used as a breadcrumb prefix in error messages.
    ///     Must not be null.
    /// </param>
    /// <param name="limits">The fixed limits to apply, or null for <see cref="InputLimits.Default"/>.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="stream"/> or <paramref name="displayName"/> is null.
    /// </exception>
    /// <exception cref="InvalidDataException">Thrown when the stream is not a valid zip archive.</exception>
    /// <exception cref="InputLimitException">
    ///     Thrown when a fixed limit is exceeded: the archive holds too many entries, or the nested archive is larger
    ///     than may be buffered in memory.
    /// </exception>
    internal ZipFileContainer(Stream stream, string displayName, InputLimits? limits = null)
    {
        // Validate required parameters before opening the archive
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(displayName);
        var effective = limits ?? InputLimits.Default;
        _expandedBudget = new InputLimits.ReadBudget(
            effective.MaxArchiveExpandedBytes, "The expanded content of one zip archive");

        // Open the archive in read mode; leaveOpen: false so the stream is closed with the archive. A stream that
        // cannot seek is buffered by the reader, so it is read through the bound of a nested archive.
        _archive = new ZipArchive(
            stream.CanSeek
                ? stream
                : new InputLimits.BoundedReadStream(
                    stream, new InputLimits.ReadBudget(effective.MaxNestedArchiveBytes, "A nested zip archive")),
            ZipArchiveMode.Read,
            leaveOpen: false);
        _displayName = displayName;

        // Reject an archive with more entries than the limit before any entry is listed or indexed
        if (_archive.Entries.Count > effective.MaxArchiveEntries)
        {
            var count = _archive.Entries.Count;
            _archive.Dispose();
            throw new InputLimitException(
                $"The zip archive holds {count.ToString("N0", CultureInfo.InvariantCulture)} entries, more than the " +
                $"fixed limit of {effective.MaxArchiveEntries.ToString("N0", CultureInfo.InvariantCulture)} entries");
        }

        // List the file entries (directory markers excluded) under their forward-slash names, keeping every
        // one: an entry whose name another entry also has gets a key that includes its archive position
        var named = _archive.Entries
            .Select((entry, index) => (Name: entry.FullName.Replace('\\', '/'), Index: index, Entry: entry))
            .Where(file => !file.Name.EndsWith('/'))
            .GroupBy(file => file.Name, StringComparer.Ordinal)
            .ToList();
        DuplicateNames = named
            .Where(group => group.Count() > 1)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        _files =
        [
            .. named
                .SelectMany(group => group.Select((file, occurrence) => (file.Index, Item: CreateFile(
                    file.Name, file.Index, file.Entry, occurrence, group.Count()))))
                .OrderBy(file => file.Index)
                .Select(file => file.Item)
        ];
        _byKey = _files.ToDictionary(file => file.Key, StringComparer.Ordinal);
        _firstByName = _files
            .GroupBy(file => file.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets the names that more than one file entry of the archive carries, with the number of entries
    ///     that carry each.
    /// </summary>
    /// <remarks>
    ///     Two entries have the same name when the archive stores the same name twice or stores two names
    ///     that differ only in the separator (<c>a/b.txt</c> and <c>a\b.txt</c>). Every one of the entries
    ///     is listed, counted, and checked; the caller reports the names so that a person knows the archive
    ///     is ambiguous (see <c>FileAssertZipAssert.Run</c>).
    /// </remarks>
    internal IReadOnlyDictionary<string, int> DuplicateNames { get; }

    /// <summary>
    ///     Returns the name of every file entry in the zip archive, normalized to forward slashes and
    ///     excluding directory markers. A name that more than one entry carries appears once for each.
    /// </summary>
    /// <remarks>
    ///     The names are the stored names (with only backslashes replaced), not lexically cleaned: an entry
    ///     stored as <c>./a.txt</c> or <c>x/../y.txt</c> is reported under exactly that name. Deciding whether
    ///     a name matches a glob pattern (where such forms are cleaned) is the job of the caller. A name
    ///     that appears more than once cannot say which entry it means: pass the keys from
    ///     <see cref="GetFileEntries"/> to <see cref="OpenEntry"/> and <see cref="GetEntrySize"/> to
    ///     reach each of them, because the plain name always refers to the first.
    /// </remarks>
    /// <returns>
    ///     A read-only list of forward-slash-separated entry names. Directory entries (whose
    ///     names end with '/') are excluded.
    /// </returns>
    public IReadOnlyList<string> GetEntries() => [.. _files.Select(file => file.Name)];

    /// <summary>
    ///     Returns every file entry in the zip archive with its name and its identity, so that entries that
    ///     share a name can be told apart.
    /// </summary>
    /// <returns>
    ///     A read-only list with one item per file entry, in archive order, giving the reported name and the
    ///     key that identifies the entry in <see cref="OpenEntry"/>, <see cref="GetEntrySize"/>, and
    ///     <see cref="GetDisplayPath"/>.
    /// </returns>
    public IReadOnlyList<(string Name, string Key)> GetFileEntries() =>
        [.. _files.Select(file => (file.Name, file.Key))];

    /// <summary>
    ///     Creates the description of one file entry.
    /// </summary>
    /// <param name="name">The reported name of the entry.</param>
    /// <param name="index">The position of the entry in the archive.</param>
    /// <param name="entry">The archive entry.</param>
    /// <param name="occurrence">The zero-based position of the entry among the entries with the same name.</param>
    /// <param name="sameName">The number of entries that carry the name.</param>
    /// <returns>The entry description.</returns>
    private static ZipFileItem CreateFile(string name, int index, ZipArchiveEntry entry, int occurrence, int sameName)
    {
        // A name that is not shared is its own identity; a shared name is told apart by archive position
        if (sameName == 1)
        {
            return new ZipFileItem(name, name, name, entry);
        }

        return new ZipFileItem(
            name, $"{name}\0{index}", $"{name} (occurrence {occurrence + 1} of {sameName})", entry);
    }

    /// <summary>
    ///     Opens the zip archive entry at the specified path and returns a readable stream.
    /// </summary>
    /// <remarks>
    ///     The stream is charged to the byte budget of the archive (<see cref="InputLimits.MaxArchiveExpandedBytes"/>):
    ///     every byte actually read, from every entry stream, counts, and the read that passes the limit throws an
    ///     <see cref="InputLimitException"/>. The size that the entry header claims is never trusted (see
    ///     <see cref="GetEntrySize"/>).
    /// </remarks>
    /// <param name="entryPath">
    ///     The relative path of the entry to open. Must match a value returned by
    ///     <see cref="GetEntries"/>. Must not be null.
    /// </param>
    /// <returns>A readable <see cref="Stream"/> over the entry content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entryPath"/> is null.</exception>
    /// <exception cref="IOException">Thrown when the entry cannot be found or opened.</exception>
    public Stream OpenEntry(string entryPath) =>
        new InputLimits.BoundedReadStream(FindEntry(entryPath).Entry.Open(), _expandedBudget);

    /// <summary>
    ///     Returns the uncompressed size of the specified zip archive entry in bytes.
    /// </summary>
    /// <remarks>
    ///     This is the size the entry header claims, which a crafted archive can set to any value. It is used only
    ///     to evaluate the size constraints of a file entry; no limit relies on it, because every limit is enforced on
    ///     the bytes actually read.
    /// </remarks>
    /// <param name="entryPath">
    ///     The relative path of the entry. Must match a value returned by <see cref="GetEntries"/>.
    ///     Must not be null.
    /// </param>
    /// <returns>The uncompressed size of the entry in bytes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entryPath"/> is null.</exception>
    /// <exception cref="IOException">Thrown when the entry cannot be found.</exception>
    public long GetEntrySize(string entryPath) => FindEntry(entryPath).Entry.Length;

    /// <summary>
    ///     Finds the file entry that a key or a reported name refers to.
    /// </summary>
    /// <remarks>
    ///     Backslashes in the requested path are replaced by forward slashes first so that callers using
    ///     either separator can locate entries; this mirrors the normalization in <see cref="GetEntries"/>.
    ///     A key from <see cref="GetFileEntries"/> finds exactly its own entry. A plain name finds the first
    ///     entry that carries it, which is the only entry for a name that is not shared.
    /// </remarks>
    /// <param name="entryPath">A key or a reported name. Must not be null.</param>
    /// <returns>The file entry.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entryPath"/> is null.</exception>
    /// <exception cref="IOException">Thrown when no file entry has that key or name.</exception>
    private ZipFileItem FindEntry(string entryPath)
    {
        // Validate the entry path before searching the archive
        ArgumentNullException.ThrowIfNull(entryPath);

        // Look the entry up by its identity first, then by its forward-slash name, which finds it under
        // whatever name it is stored
        var normalized = entryPath.Replace('\\', '/');
        return _byKey.GetValueOrDefault(normalized)
            ?? _firstByName.GetValueOrDefault(normalized)
            ?? throw new IOException($"Zip entry '{entryPath}' not found in '{_displayName}'");
    }

    /// <summary>
    ///     Returns a display path for the specified entry for use in error messages.
    /// </summary>
    /// <remarks>
    ///     An entry whose name another entry also has is shown as <c>name (occurrence N of M)</c> so that a
    ///     message about one of them cannot be mistaken for a message about the other.
    /// </remarks>
    /// <param name="entryPath">The relative path (key) of the entry. Must not be null.</param>
    /// <returns>
    ///     A breadcrumb-style display path of the form <c>"{displayName} > {entryPath}"</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entryPath"/> is null.</exception>
    public string GetDisplayPath(string entryPath)
    {
        // Validate the entry path before constructing the display string
        ArgumentNullException.ThrowIfNull(entryPath);

        // Prefix the entry name with the archive display name as a navigation breadcrumb; a key that is
        // not an entry of the archive is shown as given
        var display = _byKey.TryGetValue(entryPath, out var file) ? file.Display : entryPath;
        return $"{_displayName} > {display}";
    }

    /// <summary>
    ///     Disposes the underlying <see cref="ZipArchive"/> and its associated stream.
    /// </summary>
    public void Dispose()
    {
        // Dispose the archive to release the underlying stream and any unmanaged resources
        _archive.Dispose();
    }
}
