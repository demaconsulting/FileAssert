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

using System.Buffers.Binary;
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
    ///     The size of the end-of-central-directory record without its comment.
    /// </summary>
    private const int EndRecordSize = 22;

    /// <summary>
    ///     The most bytes at the end of an archive that can hold the end record: its size plus the longest comment.
    /// </summary>
    private const int MaxEndRecordSearch = 65_535 + EndRecordSize;

    /// <summary>
    ///     The size of the ZIP64 end-of-central-directory locator.
    /// </summary>
    private const int LocatorSize = 20;

    /// <summary>
    ///     The separator between the archive part and the entry part of a display path.
    /// </summary>
    private const string Separator = " > ";

    /// <summary>
    ///     The number of characters that <see cref="MessageText.Sanitize"/> appends to a shortened text (its ellipsis).
    /// </summary>
    private const int EllipsisLength = 3;

    /// <summary>
    ///     The size of the fixed part of the ZIP64 end-of-central-directory record.
    /// </summary>
    private const int WideRecordSize = 56;

    /// <summary>
    ///     The signature of a central directory file header (0x02014b50), as the first four bytes of a directory.
    /// </summary>
    private const uint DirectoryHeaderSignature = 0x02014b50;

    /// <summary>
    ///     The size of a signature in bytes.
    /// </summary>
    private const int DirectoryHeaderSignatureSize = 4;

    /// <summary>
    ///     The signature of the ZIP64 end-of-central-directory locator (0x07064b50).
    /// </summary>
    private const uint LocatorSignature = 0x07064b50;

    /// <summary>
    ///     The signature of the ZIP64 end-of-central-directory record (0x06064b50).
    /// </summary>
    private const uint WideRecordSignature = 0x06064b50;

    /// <summary>
    ///     The signature of the end-of-central-directory record (0x06054b50), in the order it is stored.
    /// </summary>
    private static ReadOnlySpan<byte> EndRecordSignature => [0x50, 0x4B, 0x05, 0x06];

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
    ///     entry has that name, and otherwise adds a NUL character and the position of the entry in the archive
    ///     (extended with further NUL characters when that equals any name or any key already issued, see
    ///     <see cref="ListFiles"/>), so the duplicates stay distinct.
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
    ///         archive reader, so it is read through a bound of <see cref="InputLimits.MaxNestedArchiveBytes"/> bytes,
    ///         counted as the bytes are read and never sized from a length that the stream or the archive claims (the
    ///         entry streams of <see cref="OpenEntry"/> never seek for this reason, so every nested archive is read
    ///         this way); a stream that can seek is read in place and is not wrapped, so no copy is forced, and must
    ///         report its true length (a file or a memory stream). Before the archive reader
    ///         parses the central directory, the end record is read and an archive that announces more than
    ///         <see cref="InputLimits.MaxArchiveEntries"/> entries, a directory larger than
    ///         <see cref="InputLimits.MaxArchiveDirectoryBytes"/>, or a directory that does not fit in the stream is
    ///         rejected without the directory being materialized. The entry count of the opened archive is checked
    ///         again as defense in depth (the first check already covers it on current runtimes).
    ///         Anything that fails after the archive reader has opened the stream closes the archive, and with it the
    ///         stream, before the exception leaves the constructor.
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
    /// <exception cref="InvalidDataException">
    ///     Thrown when the stream is not a valid zip archive, including an archive that the archive reader refuses with
    ///     an argument or arithmetic exception.
    /// </exception>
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
        // cannot seek is first read into memory through the bound of a nested archive, so that its directory can be
        // checked before the archive reader parses it.
        var source = stream.CanSeek ? stream : BufferNestedArchive(stream, effective);
        try
        {
            // Check what the directory announces before the reader materializes it
            PreflightDirectory(source, effective);
            _archive = OpenArchive(source);
        }
        catch (Exception ex) when (IsReaderRefusal(ex))
        {
            // The preflight reads the stream too, so a refusal of the stream there is a refusal of the archive
            ReleaseCopy(source, stream);
            throw new InvalidDataException(
                $"The zip archive could not be read ({ex.GetType().Name}): {MessageText.Sanitize(ex.Message)}", ex);
        }
        catch
        {
            // The caller releases the stream it passed; the copy made here is released here
            ReleaseCopy(source, stream);
            throw;
        }

        _displayName = displayName;

        // Anything that fails from here on must release the archive, and with it the stream and any buffered copy.
        // The reader materializes the central directory when the entries are first asked for, and decodes the name
        // of each entry when it is read, so these accesses are inside the same translation boundary as the open
        try
        {
            // Backstop (defense in depth): the announced count was checked above, but the archive's own entry list
            // is what is used from here
            var entries = _archive.Entries;
            if (entries.Count > effective.MaxArchiveEntries)
            {
                throw new InputLimitException(
                    $"The zip archive holds {entries.Count.ToString("N0", CultureInfo.InvariantCulture)} entries, more than the " +
                    $"fixed limit of {effective.MaxArchiveEntries.ToString("N0", CultureInfo.InvariantCulture)} entries");
            }

            // List the file entries (directory markers excluded) under their forward-slash names, keeping every one
            _files = ListFiles(entries);
            DuplicateNames = _files
                .GroupBy(file => file.Name, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            _byKey = _files.ToDictionary(file => file.Key, StringComparer.Ordinal);
            _firstByName = _files
                .GroupBy(file => file.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        }
        catch (Exception ex) when (IsReaderRefusal(ex))
        {
            _archive.Dispose();
            throw new InvalidDataException(
                $"The zip archive could not be read ({ex.GetType().Name}): {MessageText.Sanitize(ex.Message)}", ex);
        }
        catch
        {
            _archive.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Releases the in-memory copy of a nested archive, which only this unit holds; the stream that the caller
    ///     passed stays with the caller.
    /// </summary>
    /// <param name="source">The stream the archive was read from: the caller's stream or the copy.</param>
    /// <param name="passed">The stream the caller passed.</param>
    private static void ReleaseCopy(Stream source, Stream passed)
    {
        if (!ReferenceEquals(source, passed))
        {
            source.Dispose();
        }
    }

    /// <summary>
    ///     Lists the file entries of an archive, giving each one an identity that is unique in the archive.
    /// </summary>
    /// <remarks>
    ///     The key of an entry whose name no other entry has is the name. The key of an entry that shares its
    ///     name is the name, a NUL character (which a real name does not hold, though an archive can store one),
    ///     and the position of the entry in the archive. Because a crafted archive can store a name that looks
    ///     like such a key, a candidate key that equals any name or any key already issued gets a further NUL
    ///     character until it is unique. Every key is therefore unique by construction, whatever the names are.
    /// </remarks>
    /// <param name="entries">The entries of the archive.</param>
    /// <returns>The file entries, in archive order.</returns>
    private static List<ZipFileItem> ListFiles(IReadOnlyList<ZipArchiveEntry> entries)
    {
        var listed = entries
            .Select((entry, index) => (Name: entry.FullName.Replace('\\', '/'), Index: index, Entry: entry))
            .Where(file => !file.Name.EndsWith('/'))
            .ToList();
        var counts = listed
            .GroupBy(file => file.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        // No key may equal any reported name, because a caller can pass a plain name in place of a key
        var taken = new HashSet<string>(counts.Keys, StringComparer.Ordinal);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var files = new List<ZipFileItem>(listed.Count);
        foreach (var (name, index, entry) in listed)
        {
            var occurrence = seen.GetValueOrDefault(name);
            seen[name] = occurrence + 1;
            files.Add(CreateFile(name, index, entry, occurrence, counts[name], taken));
        }

        return files;
    }

    /// <summary>
    ///     Opens the archive reader over a stream, reporting every refusal of the reader as an invalid archive.
    /// </summary>
    /// <remarks>
    ///     The reader documents <see cref="InvalidDataException"/> for an archive it cannot read, but a hostile
    ///     structure can also make it raise an argument or arithmetic exception from the stream it was given (for
    ///     example a position or length that the stream refuses). That is the reader refusing the archive, not a defect
    ///     of this tool, so it is reported the same way, with the original exception kept as the inner exception.
    ///     Resource exhaustion and every other exception are not converted.
    /// </remarks>
    /// <param name="source">The seekable stream that holds the archive.</param>
    /// <returns>The archive, which owns <paramref name="source"/>.</returns>
    /// <exception cref="InvalidDataException">Thrown when the reader refuses the archive.</exception>
    private static ZipArchive OpenArchive(Stream source)
    {
        try
        {
            return new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: false);
        }
        catch (Exception ex) when (IsReaderRefusal(ex))
        {
            throw new InvalidDataException(
                $"The zip archive could not be read ({ex.GetType().Name}): {MessageText.Sanitize(ex.Message)}", ex);
        }
    }

    /// <summary>
    ///     Reads a stream that cannot seek into memory, failing when it holds more than a nested archive may.
    /// </summary>
    /// <param name="stream">The stream to read; it is disposed once it has been read.</param>
    /// <param name="limits">The fixed limits.</param>
    /// <returns>A seekable stream over the bytes that were read.</returns>
    /// <exception cref="InputLimitException">Thrown when the stream holds more than the nested archive limit.</exception>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the stream fails while it is read with an exception that is a refusal of the archive reader (see
    ///     <see cref="IsReaderRefusal"/>); an <see cref="InvalidDataException"/> of the stream passes through.
    /// </exception>
    private static MemoryStream BufferNestedArchive(Stream stream, InputLimits limits)
    {
        // The stream is owned by this call and released once its bytes are in memory; the bytes are counted as they
        // are read, never sized from a length the stream reports. The read happens here, so a failure of the stream
        // is translated here, before the constructor has an archive to release
        using var owned = stream;
        try
        {
            return new MemoryStream(InputLimits.ReadAllBytes(owned, limits.MaxNestedArchiveBytes, "A nested zip archive"));
        }
        catch (Exception ex) when (IsReaderRefusal(ex))
        {
            throw new InvalidDataException(
                $"The zip archive could not be read ({ex.GetType().Name}): {MessageText.Sanitize(ex.Message)}", ex);
        }
    }

    /// <summary>
    ///     Checks what the end-of-central-directory record of an archive announces, before the archive reader parses
    ///     the directory it points at.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The archive reader materializes every entry of the central directory when it opens the archive, so an
    ///         archive that announces millions of entries costs memory before any entry limit could be applied to the
    ///         reader's result. This check reads the last 65,535 + 22 bytes at most and considers <b>every</b>
    ///         position in them that holds the end record signature, from the end backwards, because the signature
    ///         can also occur inside the archive comment. A position is accepted as an end record only when its
    ///         comment length reaches exactly the end of the stream, which a signature inside a comment does not
    ///         (unless that fake is itself built to fit, and then it is checked too). The last signature is the one
    ///         the archive reader uses, so it has to be the one and only accepted record: an archive with more than one
    ///         accepted record, or whose last signature is not the accepted record (a signature inside the comment,
    ///         even a partial one at the very end), is refused as ambiguous, because the reader and the structure of the
    ///         archive can disagree about where the directory is, and reading it would silently show the wrong entries
    ///         (for example none). When no record is accepted (an archive with trailing bytes) the last signature is
    ///         checked as it stands, because the reader would use it. For each checked record it
    ///         reads the entry count and the size and offset of the directory, takes the 64-bit values of the ZIP64
    ///         records only where the archive reader does (see <see cref="CheckEndRecord"/>), and rejects an archive that
    ///         announces more entries than <see cref="InputLimits.MaxArchiveEntries"/> or a directory larger than
    ///         <see cref="InputLimits.MaxArchiveDirectoryBytes"/>, or a directory that does not fit in the stream.
    ///         Every checked record counts for the limits, so the most demanding one decides before ambiguity is
    ///         reported.
    ///         Only the tail and the ZIP64 records are read, so the check allocates at most a little over 64 KiB
    ///         whatever the archive claims.
    ///     </para>
    ///     When no signature is found nothing is decided here: the archive reader rejects the stream as not being
    ///     an archive. The position of the stream is restored.
    /// </remarks>
    /// <param name="stream">The seekable stream that holds the archive.</param>
    /// <param name="limits">The fixed limits.</param>
    /// <exception cref="InputLimitException">Thrown when the announced entries or directory exceed a limit.</exception>
    /// <exception cref="InvalidDataException">Thrown when the announced directory does not fit in the stream.</exception>
    private static void PreflightDirectory(Stream stream, InputLimits limits)
    {
        var position = stream.Position;
        try
        {
            var length = stream.Length;
            var tail = new byte[(int)Math.Min(length, MaxEndRecordSearch)];
            if (tail.Length < EndRecordSize)
            {
                return;
            }

            stream.Position = length - tail.Length;
            stream.ReadExactly(tail);

            // A signature too close to the end for a whole record to follow it is a partial end record. It is not a
            // record, and an archive reader that scans for the last signature may stop on it or skip it; refusing
            // such an archive is a deliberate conservative choice (a rare valid archive whose last end-record bytes
            // contain a partial signature is refused too), made before anything else is decided: the preflight
            // proceeds only when the last signature is a whole record
            if (tail.AsSpan().LastIndexOf(EndRecordSignature) > tail.Length - EndRecordSize)
            {
                throw new InvalidDataException(
                    "The zip archive is ambiguous: a partial signature of an end-of-central-directory record follows its end record");
            }

            // Every position of the signature is a candidate. One whose comment reaches the end is an end record. The
            // last signature is the one the archive reader will use, so it must be the one and only record. The
            // preflight proceeds only when no signature exists (the reader rejects the stream), or when the last one
            // is a whole record that is either the only accepted record or, with none accepted, checked as it stands.
            // Besides, every candidate is tested for being self-consistent (see IsSelfConsistent), because a record
            // that describes a real directory is the one that counts, wherever the comment lengths point
            var lastSignature = -1;
            var accepted = 0;
            var consistent = 0;
            var lastConsistent = false;
            for (var end = tail.Length - EndRecordSignature.Length; end >= 0; end--)
            {
                if (!tail.AsSpan(end, EndRecordSignature.Length).SequenceEqual(EndRecordSignature))
                {
                    continue;
                }

                var isLast = lastSignature < 0;
                lastSignature = isLast ? end : lastSignature;
                var record = tail.AsSpan(end, EndRecordSize);
                var recordStart = length - tail.Length + end;
                var fits = FitsEndRecord(tail, end);
                var selfConsistent = IsSelfConsistent(stream, record, recordStart, length);
                accepted += fits ? 1 : 0;
                consistent += selfConsistent ? 1 : 0;
                lastConsistent |= isLast && selfConsistent;

                // A record that fits the end, or that describes a real directory, is one the limits are checked on
                if (fits || selfConsistent)
                {
                    CheckEndRecord(stream, record, recordStart, length, limits);
                }
            }

            // More than one record, or a last signature that is not the record, means the reader and the structure
            // of the archive can disagree about where the directory is, and reading would silently show the wrong
            // entries (for example none): the archive is refused instead of being read through either of them
            if (accepted > 1)
            {
                throw new InvalidDataException(
                    "The zip archive is ambiguous: it holds more than one end-of-central-directory record");
            }

            if (lastSignature >= 0 && !(FitsEndRecord(tail, lastSignature) && accepted == 1))
            {
                if (accepted == 1)
                {
                    throw new InvalidDataException(
                        "The zip archive is ambiguous: a signature of an end-of-central-directory record follows its real end record inside the comment");
                }

                // No record was accepted, so the reader uses this last (whole) signature as it stands; check what it says
                CheckEndRecord(stream, tail.AsSpan(lastSignature, EndRecordSize), length - tail.Length + lastSignature, length, limits);
            }

            // The structural rule: the record the reader uses (the last) has to describe a real directory, and no other
            // record may do so. A fake record appended after the real one, or a real one in front of a fake, fails here
            if (lastSignature >= 0)
            {
                if (consistent > 1 || (consistent == 1 && !lastConsistent))
                {
                    throw new InvalidDataException(
                        "The zip archive is ambiguous: more than one end-of-central-directory record describes a central directory, or the last one does not");
                }

                if (consistent == 0)
                {
                    throw new InvalidDataException(
                        "The zip archive's end-of-central-directory record does not describe a central directory that ends before it");
                }
            }
        }
        finally
        {
            stream.Position = position;
        }
    }

    /// <summary>
    ///     Determines whether an end record describes a central directory that really is where the record says: the
    ///     structural test that tells a real end record from a fake one.
    /// </summary>
    /// <remarks>
    ///     The numbers are those the archive reader will use (see <see cref="ResolveEndRecord"/>), in the coordinates
    ///     of the whole stream. A record is self-consistent when its directory lies within the stream and before the
    ///     record (or before the ZIP64 end record when one is used), and, when the directory is not empty, the bytes at
    ///     the directory offset are the signature of a central directory header (0x02014b50). A directory that is empty
    ///     (no entries and no bytes) is consistent only when it sits exactly at the record, so a zero-entry record
    ///     that is appended after other data is not, while the record of a genuinely empty archive is. An archive that
    ///     is stored inside an entry of the outer archive has an end record whose offsets are relative to the inner
    ///     archive, so the bytes they point at in the outer stream are not a directory header and it is not
    ///     self-consistent. A size of all ones that no ZIP64 record replaces is unknown and is taken as the extent.
    /// </remarks>
    /// <param name="stream">The seekable stream that holds the archive.</param>
    /// <param name="record">The bytes of the end record.</param>
    /// <param name="recordStart">The position of the end record in the stream.</param>
    /// <param name="length">The length of the stream.</param>
    /// <returns>True when the record describes a directory that is where it says.</returns>
    private static bool IsSelfConsistent(Stream stream, ReadOnlySpan<byte> record, long recordStart, long length)
    {
        long entries;
        long size;
        long offset;
        long end;
        try
        {
            (entries, size, offset, end) = ResolveEndRecord(stream, record, recordStart, length);
        }
        catch (InvalidDataException)
        {
            // A locator that does not lead to a ZIP64 record is the reader's error, and not a record that describes
            // a directory
            return false;
        }

        if (offset > end || end > length)
        {
            return false;
        }

        var extent = size == uint.MaxValue ? end - offset : size;
        if (entries == 0 || extent == 0)
        {
            return entries == 0 && extent == 0 && offset == end;
        }

        if (extent > end - offset || offset > length - DirectoryHeaderSignatureSize)
        {
            return false;
        }

        Span<byte> header = stackalloc byte[DirectoryHeaderSignatureSize];
        stream.Position = offset;
        stream.ReadExactly(header);
        return BinaryPrimitives.ReadUInt32LittleEndian(header) == DirectoryHeaderSignature;
    }

    /// <summary>
    ///     Determines whether the tail holds an end-of-central-directory record at a position: a whole record fits
    ///     there, its signature is there, and its comment length reaches exactly the end of the stream.
    /// </summary>
    /// <param name="tail">The last bytes of the stream.</param>
    /// <param name="end">The position in <paramref name="tail"/> to test.</param>
    /// <returns>True when a record of the right shape starts at the position.</returns>
    private static bool FitsEndRecord(byte[] tail, int end)
    {
        if (end > tail.Length - EndRecordSize)
        {
            return false;
        }

        var record = tail.AsSpan(end, EndRecordSize);
        return record[..EndRecordSignature.Length].SequenceEqual(EndRecordSignature)
            && end + EndRecordSize + BinaryPrimitives.ReadUInt16LittleEndian(record[20..]) == tail.Length;
    }

    /// <summary>
    ///     Checks the values that one accepted end record announces.
    /// </summary>
    /// <remarks>
    ///     The numbers checked are the ones <see cref="ZipArchive"/> will use, taken by the same rule (the .NET
    ///     <c>ZipArchive.TryReadZip64EndOfCentralDirectory</c>, which follows the ZIP file format specification, sections 4.4.1.4 and 4.3.14 to 4.3.16:
    ///     a field of the end record that is too small for its value holds all ones, 0xFFFF or 0xFFFFFFFF, and the ZIP64
    ///     end record holds the real value). The ZIP64 records are consulted <b>only</b> when the number of this disk or
    ///     the entry count is 0xFFFF, or the directory offset is 0xFFFFFFFF, which is when <see cref="ZipArchive"/>
    ///     looks for them; otherwise bytes in front of the end record that happen to look like a ZIP64 locator are
    ///     never read. When they are consulted and the locator signature is exactly 20 bytes before the end record,
    ///     the entry count and directory offset of the ZIP64 record <b>replace</b> those of the end record (as
    ///     <see cref="ZipArchive"/> does), and its directory size replaces the size. <see cref="ZipArchive"/> does not
    ///     use the directory size at all, so the memory a directory can take is bounded here by what the directory can
    ///     physically occupy: the larger of the announced size and the extent from the directory offset to the end
    ///     record (or to the ZIP64 end record when one is used). A size field of 0xFFFFFFFF that no ZIP64 record
    ///     replaces is unknown, and no limit is ever skipped because a value is unknown: the extent bounds it, and an
    ///     offset that is unresolved or beyond the records is refused. The rule is the reader's own only where this
    ///     unit needs it to be: a ZIP64 placeholder end record that starts fewer than 20 bytes from the start of the
    ///     stream is refused by .NET as an <see cref="InvalidDataException"/>, while this unit takes the raw values
    ///     of the end record (the archive still ends in an error, because the reader refuses it afterwards).
    /// </remarks>
    /// <param name="stream">The seekable stream that holds the archive.</param>
    /// <param name="record">The bytes of the end record.</param>
    /// <param name="recordStart">The position of the end record in the stream.</param>
    /// <param name="length">The length of the stream.</param>
    /// <param name="limits">The fixed limits.</param>
    private static void CheckEndRecord(Stream stream, ReadOnlySpan<byte> record, long recordStart, long length, InputLimits limits)
    {
        var (entries, size, offset, directoryEnd) = ResolveEndRecord(stream, record, recordStart, length);

        // A size that is all ones and was not replaced is unknown: it is bounded by the extent alone
        ApplyDirectoryLimits(entries, size == uint.MaxValue ? 0 : size, offset, directoryEnd, length, limits);
    }

    /// <summary>
    ///     Resolves the numbers that <see cref="ZipArchive"/> will use for one end record: the entry count, the
    ///     directory size, the directory offset, and where the directory has to end.
    /// </summary>
    /// <remarks>
    ///     See <see cref="CheckEndRecord"/> for the rule that decides when the ZIP64 records replace the fields of the
    ///     end record.
    /// </remarks>
    /// <param name="stream">The seekable stream that holds the archive.</param>
    /// <param name="record">The bytes of the end record.</param>
    /// <param name="recordStart">The position of the end record in the stream.</param>
    /// <param name="length">The length of the stream.</param>
    /// <returns>The entry count, directory size, directory offset, and the position where the directory must end.</returns>
    /// <exception cref="InvalidDataException">Thrown when a ZIP64 locator does not lead to a ZIP64 record.</exception>
    private static (long Entries, long Size, long Offset, long DirectoryEnd) ResolveEndRecord(
        Stream stream, ReadOnlySpan<byte> record, long recordStart, long length)
    {
        var disk = BinaryPrimitives.ReadUInt16LittleEndian(record[4..]);
        var entries = (long)BinaryPrimitives.ReadUInt16LittleEndian(record[10..]);
        var size = (long)BinaryPrimitives.ReadUInt32LittleEndian(record[12..]);
        var offset = (long)BinaryPrimitives.ReadUInt32LittleEndian(record[16..]);

        // The ZIP64 records are looked for in the same circumstances as the archive reader looks for them
        var directoryEnd = recordStart;
        if (disk == ushort.MaxValue || entries == ushort.MaxValue || offset == uint.MaxValue)
        {
            var wide = ReadWideDirectory(stream, recordStart, length);
            if (wide != null)
            {
                (entries, size, offset, directoryEnd) = wide.Value;
            }
        }

        return (entries, size, offset, directoryEnd);
    }

    /// <summary>
    ///     Reads the 64-bit entry count, directory size, and directory offset of the ZIP64 end record, when the locator
    ///     that leads to it is where the archive reader looks for it.
    /// </summary>
    /// <param name="stream">The seekable stream that holds the archive.</param>
    /// <param name="recordStart">The position of the end-of-central-directory record.</param>
    /// <param name="length">The length of the stream.</param>
    /// <returns>
    ///     The announced values and the position of the ZIP64 end record, or null when no ZIP64 locator is directly
    ///     before the end record.
    /// </returns>
    /// <exception cref="InvalidDataException">
    ///     Thrown when a locator is there but does not lead to a ZIP64 end record in the stream, which the archive reader
    ///     rejects too.
    /// </exception>
    private static (long Entries, long Size, long Offset, long RecordStart)? ReadWideDirectory(Stream stream, long recordStart, long length)
    {
        // The locator sits directly before the end record; without one the archive reader uses the end record as it is
        if (recordStart < LocatorSize)
        {
            return null;
        }

        Span<byte> locator = stackalloc byte[LocatorSize];
        stream.Position = recordStart - LocatorSize;
        stream.ReadExactly(locator);
        if (BinaryPrimitives.ReadUInt32LittleEndian(locator) != LocatorSignature)
        {
            return null;
        }

        // The locator names where the ZIP64 end record is, which has to be a whole record inside the stream
        var wideStart = BinaryPrimitives.ReadUInt64LittleEndian(locator[8..]);
        if (length < WideRecordSize || wideStart > (ulong)(length - WideRecordSize))
        {
            throw new InvalidDataException(
                "The zip archive has a ZIP64 end-of-central-directory locator that does not lead to a record inside the archive");
        }

        Span<byte> wide = stackalloc byte[WideRecordSize];
        stream.Position = (long)wideStart;
        stream.ReadExactly(wide);
        if (BinaryPrimitives.ReadUInt32LittleEndian(wide) != WideRecordSignature)
        {
            throw new InvalidDataException(
                "The zip archive has a ZIP64 end-of-central-directory locator that does not lead to a ZIP64 end record");
        }

        return (
            ClampToLong(BinaryPrimitives.ReadUInt64LittleEndian(wide[32..])),
            ClampToLong(BinaryPrimitives.ReadUInt64LittleEndian(wide[40..])),
            ClampToLong(BinaryPrimitives.ReadUInt64LittleEndian(wide[48..])),
            (long)wideStart);
    }

    /// <summary>
    ///     Converts an announced 64-bit value to a signed value, saturating instead of wrapping.
    /// </summary>
    /// <param name="value">The announced value.</param>
    /// <returns>The value, or <see cref="long.MaxValue"/> when it does not fit.</returns>
    private static long ClampToLong(ulong value) => value > long.MaxValue ? long.MaxValue : (long)value;

    /// <summary>
    ///     Rejects announced directory values that exceed a limit or do not fit in the stream.
    /// </summary>
    /// <param name="entries">The announced entry count.</param>
    /// <param name="size">The announced directory size in bytes; 0 when unknown.</param>
    /// <param name="offset">The announced directory offset.</param>
    /// <param name="directoryEnd">The position where the directory must end: the end record or the ZIP64 end record.</param>
    /// <param name="length">The length of the stream.</param>
    /// <param name="limits">The fixed limits.</param>
    /// <exception cref="InputLimitException">Thrown when the entry count or the directory size exceeds its limit.</exception>
    /// <exception cref="InvalidDataException">Thrown when the directory does not fit in the stream.</exception>
    private static void ApplyDirectoryLimits(long entries, long size, long offset, long directoryEnd, long length, InputLimits limits)
    {
        if (entries > limits.MaxArchiveEntries)
        {
            throw new InputLimitException(
                $"The zip archive holds {entries.ToString("N0", CultureInfo.InvariantCulture)} entries, more than " +
                $"the fixed limit of {limits.MaxArchiveEntries.ToString("N0", CultureInfo.InvariantCulture)} entries");
        }

        if (size > limits.MaxArchiveDirectoryBytes)
        {
            throw new InputLimitException(
                $"The zip archive announces a central directory of {size.ToString("N0", CultureInfo.InvariantCulture)} " +
                $"bytes, more than the fixed limit of {limits.MaxArchiveDirectoryBytes.ToString("N0", CultureInfo.InvariantCulture)} bytes");
        }

        if (offset > length || size > length - offset)
        {
            throw new InvalidDataException(
                $"The zip archive announces a central directory of {size.ToString("N0", CultureInfo.InvariantCulture)} " +
                $"bytes at offset {offset.ToString("N0", CultureInfo.InvariantCulture)}, which does not fit in the " +
                $"{length.ToString("N0", CultureInfo.InvariantCulture)} bytes of the archive");
        }

        // The archive reader does not use the size, so the directory is also bounded by what it can occupy: from its
        // offset to the end record. An offset beyond the end record is not a directory the reader can read
        if (offset > directoryEnd)
        {
            throw new InvalidDataException(
                $"The zip archive announces a central directory at offset {offset.ToString("N0", CultureInfo.InvariantCulture)}, " +
                $"which is after the end record at {directoryEnd.ToString("N0", CultureInfo.InvariantCulture)}");
        }

        var extent = directoryEnd - offset;
        if (extent > limits.MaxArchiveDirectoryBytes)
        {
            throw new InputLimitException(
                $"The zip archive has {extent.ToString("N0", CultureInfo.InvariantCulture)} bytes between its central " +
                $"directory offset and its end record, more than the fixed limit of " +
                $"{limits.MaxArchiveDirectoryBytes.ToString("N0", CultureInfo.InvariantCulture)} bytes for a central directory");
        }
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
    /// <param name="taken">
    ///     The names and keys that are already in use; the key of the new entry is added when it is not the name.
    /// </param>
    /// <returns>The entry description.</returns>
    private static ZipFileItem CreateFile(
        string name, int index, ZipArchiveEntry entry, int occurrence, int sameName, HashSet<string> taken)
    {
        // A name that is not shared is its own identity; a shared name is told apart by archive position. The
        // shown name is bounded here, before the occurrence suffix is appended, so the suffix is never cut off.
        var shown = MessageText.Sanitize(name);
        if (sameName == 1)
        {
            return new ZipFileItem(name, name, shown, entry);
        }

        // A name that looks like a key must not take the key of another entry, so the key grows until it is new
        var padding = 0;
        string key;
        do
        {
            key = $"{name}\0{index}{new string('\0', padding)}";
            padding++;
        }
        while (!taken.Add(key));

        return new ZipFileItem(name, key, $"{shown} (occurrence {occurrence + 1} of {sameName})", entry);
    }

    /// <summary>
    ///     Opens the zip archive entry at the specified path and returns a readable stream.
    /// </summary>
    /// <remarks>
    ///     The stream is charged to the byte budget of the archive (<see cref="InputLimits.MaxArchiveExpandedBytes"/>):
    ///     every byte actually read, from every entry stream, counts, and the read that passes the limit throws an
    ///     <see cref="InputLimitException"/>. The size that the entry header claims is never trusted (see
    ///     <see cref="GetEntrySize"/>).
    ///     <para>
    ///         An entry that the archive reader cannot decode, because it is encrypted or uses a compression method
    ///         that the reader does not support, fails as an <see cref="InvalidDataException"/> that names the entry
    ///         and the reason, like every other unreadable entry (see <see cref="OpenDecoded"/>).
    ///     </para>
    /// </remarks>
    /// <param name="entryPath">
    ///     The relative path of the entry to open. Must match a value returned by
    ///     <see cref="GetEntries"/>. Must not be null.
    /// </param>
    /// <returns>A readable <see cref="Stream"/> over the entry content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entryPath"/> is null.</exception>
    /// <exception cref="IOException">Thrown when the entry cannot be found or opened.</exception>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the entry is corrupt, encrypted, or uses an unsupported compression method.
    /// </exception>
    public Stream OpenEntry(string entryPath)
    {
        var file = FindEntry(entryPath);

        // Forward-only: the archive reader's stream can report a length or position taken from the entry header,
        // and a reader of the runtime (a stored entry) can offer a seekable stream where another cannot. Hiding both
        // means every consumer, a nested archive above all, reads the actual bytes through the budget. The reads of
        // the entry are translated too: the reader decodes lazily, so a damaged entry fails in Read, not in Open
        var decoded = new ReaderFaultStream(OpenDecoded(file), file.Display);
        return new InputLimits.BoundedReadStream(decoded, _expandedBudget, forwardOnly: true);
    }

    /// <summary>
    ///     Determines whether an exception is the archive reader refusing the archive or an entry with an exception
    ///     that it does not document.
    /// </summary>
    /// <remarks>
    ///     Argument, not-supported, and arithmetic exceptions are what a hostile structure makes the reader raise from
    ///     the stream it was given. Resource exhaustion is never a refusal (an argument exception never is one). Pure
    ///     function.
    /// </remarks>
    /// <param name="ex">The exception. Must not be null.</param>
    /// <returns>True when the exception is to be reported as an invalid archive or entry.</returns>
    private static bool IsReaderRefusal(Exception ex) =>
        ex is ArgumentException or NotSupportedException or OverflowException && !InputLimits.IsResourceFatal(ex);

    /// <summary>
    ///     A read-only stream that reports the refusals of the archive reader during a read as invalid data.
    /// </summary>
    /// <remarks>
    ///     <see cref="ZipArchiveEntry.Open()"/> returns a stream that decodes while it is read, so a damaged entry fails
    ///     in <c>Read</c>, after the exceptions of the open were translated. An <see cref="InvalidDataException"/> of
    ///     the reader is already the right type and passes through; an exception for which <see cref="IsReaderRefusal"/>
    ///     is true becomes an <see cref="InvalidDataException"/> that names the entry, with the original as the inner
    ///     exception; every other exception, and a limit exception, passes through unchanged.
    /// </remarks>
    /// <param name="inner">The stream the reader returned; disposed with this stream.</param>
    /// <param name="display">The name of the entry, used in the message.</param>
    private sealed class ReaderFaultStream(Stream inner, string display) : Stream
    {
        /// <inheritdoc/>
        public override bool CanRead => inner.CanRead;

        /// <inheritdoc/>
        public override bool CanSeek => false;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc/>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public override void Flush()
        {
            // Read-only: nothing is buffered for writing
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        /// <inheritdoc/>
        public override int Read(Span<byte> buffer)
        {
            try
            {
                return inner.Read(buffer);
            }
            catch (Exception ex) when (IsReaderRefusal(ex))
            {
                throw new InvalidDataException(
                    $"Zip entry '{display}' could not be read ({ex.GetType().Name}): {MessageText.Sanitize(ex.Message)}", ex);
            }
        }

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///     Opens the decoded content of an entry, mapping every refusal of the archive reader to decode it to an
    ///     error that names the entry.
    /// </summary>
    /// <remarks>
    ///     An encrypted entry is refused here, before the reader is asked to open it, because the readers of the
    ///     supported runtimes differ: one opens it and hands out the encrypted bytes as if they were content, another
    ///     refuses it as <see cref="InvalidDataException"/> (a password is required) or as
    ///     <see cref="NotSupportedException"/> (an encryption method it does not know). Refusing it first gives one
    ///     answer on every runtime. A <see cref="NotSupportedException"/> of the reader for any other entry is reported
    ///     as an unsupported compression method, and an <see cref="InvalidDataException"/> keeps the reason of the
    ///     reader (an unsupported compression method, a damaged local header) and gains the name of the entry.
    ///     The original exception is kept as the inner exception wherever the reader raised one.
    /// </remarks>
    /// <param name="file">The entry to open.</param>
    /// <returns>The stream of the decoded content.</returns>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the entry is encrypted, uses an unsupported compression method, or cannot be opened.
    /// </exception>
    private static Stream OpenDecoded(ZipFileItem file)
    {
        if (file.Entry.IsEncrypted)
        {
            throw new InvalidDataException($"Zip entry '{file.Display}' is encrypted, which is not supported");
        }

        try
        {
            return file.Entry.Open();
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException(
                $"Zip entry '{file.Display}' uses a compression method that is not supported", ex);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(
                $"Zip entry '{file.Display}' could not be opened: {MessageText.Sanitize(ex.Message)}", ex);
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException && !InputLimits.IsResourceFatal(ex))
        {
            // The reader refused a position or size of the entry header that the stream under it cannot hold
            throw new InvalidDataException(
                $"Zip entry '{file.Display}' could not be opened ({ex.GetType().Name}): {MessageText.Sanitize(ex.Message)}", ex);
        }
    }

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
    private ZipFileItem FindEntry(string entryPath) =>
        TryFindEntry(entryPath)
            ?? throw new IOException(
                $"Zip entry '{MessageText.Sanitize(entryPath)}' not found in " +
                $"'{MessageText.Sanitize(_displayName, MessageText.MaxPathLength)}'");

    /// <summary>
    ///     Looks up the file entry that a key or a reported name refers to.
    /// </summary>
    /// <param name="entryPath">A key or a reported name. Must not be null.</param>
    /// <returns>The file entry, or null when no file entry has that key or name.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entryPath"/> is null.</exception>
    private ZipFileItem? TryFindEntry(string entryPath)
    {
        // Validate the entry path before searching the archive
        ArgumentNullException.ThrowIfNull(entryPath);

        // Look the entry up by its identity first, then by its forward-slash name, which finds it under
        // whatever name it is stored
        var normalized = entryPath.Replace('\\', '/');
        return _byKey.GetValueOrDefault(normalized) ?? _firstByName.GetValueOrDefault(normalized);
    }

    /// <summary>
    ///     Returns a display path for the specified entry for use in error messages.
    /// </summary>
    /// <remarks>
    ///     The entry is found like <see cref="OpenEntry"/> finds it: backslashes are replaced by forward slashes, a
    ///     key finds its own entry, and a plain name finds the first entry that carries it. An entry whose name
    ///     another entry also has is shown as <c>name (occurrence N of M)</c> so that a message about one of them
    ///     cannot be mistaken for a message about the other. The name is escaped and bounded (see
    ///     <see cref="MessageText"/>), so an entry name cannot add a line to a message or make it very long. The
    ///     whole path is bounded to <see cref="MessageText.MaxPathLength"/> characters whatever the nesting depth:
    ///     the entry part is kept in full and the archive part at the start is cut, so the innermost entry stays
    ///     visible.
    /// </remarks>
    /// <param name="entryPath">The relative path (key or name) of the entry. Must not be null.</param>
    /// <returns>
    ///     A breadcrumb-style display path of the form <c>"{displayName} > {entryPath}"</c>, at most
    ///     <see cref="MessageText.MaxPathLength"/> characters long.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entryPath"/> is null.</exception>
    public string GetDisplayPath(string entryPath)
    {
        // A path that is not an entry of the archive is shown as given, escaped and bounded like a name
        var entryPart = TryFindEntry(entryPath)?.Display ?? MessageText.Sanitize(entryPath);

        // The archive part gets what is left of the bound after the entry part and the separator, less the
        // three characters of the ellipsis that Sanitize may append, so the whole path never exceeds the bound
        var prefixBudget = MessageText.MaxPathLength - Separator.Length - entryPart.Length - EllipsisLength;
        var prefix = MessageText.Sanitize(_displayName, Math.Max(prefixBudget, 0));
        return $"{prefix}{Separator}{entryPart}";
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
