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
using System.IO.Compression;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests.Utilities;

/// <summary>
///     Unit tests for <see cref="DirectoryFileContainer"/> and <see cref="ZipFileContainer"/>.
/// </summary>
[Collection("Sequential")]
public sealed class IFileContainerTests
{
    // ---------------------------------------------------------------------------
    // DirectoryFileContainer tests
    // ---------------------------------------------------------------------------

    /// <summary>
    ///     Verifies that GetEntries returns all files recursively with forward-slash paths.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetEntries_ReturnsAllFilesWithForwardSlashes()
    {
        // Arrange - create a small directory tree
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "a");
        var subDir = Directory.CreateDirectory(Path.Combine(tempDir.DirectoryPath, "sub"));
        File.WriteAllText(Path.Combine(subDir.FullName, "b.txt"), "b");
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        var entries = container.GetEntries().ToList();

        // Assert - both files are returned with forward slashes
        Assert.Equal(2, entries.Count);
        Assert.Contains("a.txt", entries);
        Assert.Contains("sub/b.txt", entries);
    }

    /// <summary>
    ///     Verifies that GetEntries returns an empty list when the directory is empty.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetEntries_EmptyDirectory_ReturnsEmpty()
    {
        // Arrange - create an empty directory
        using var tempDir = new TemporaryDirectory();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        var entries = container.GetEntries().ToList();

        // Assert
        Assert.Empty(entries);
    }

    /// <summary>
    ///     Verifies that GetEntries returns an empty list when the directory does not exist.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetEntries_NonExistentDirectory_ReturnsEmpty()
    {
        // Arrange - a directory that does not exist
        var missingDir = Path.Combine(Path.GetTempPath(), $"no_such_dir_{Guid.NewGuid():N}");
        using var container = new DirectoryFileContainer(missingDir);

        // Act
        var entries = container.GetEntries().ToList();

        // Assert
        Assert.Empty(entries);
    }

    /// <summary>
    ///     Verifies that OpenEntry returns a readable stream for an existing file.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_OpenEntry_ExistingFile_ReturnsStream()
    {
        // Arrange - write a file with known content
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("data.txt"), "hello");
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        using var stream = container.OpenEntry("data.txt");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd();

        // Assert
        Assert.Equal("hello", text);
    }

    /// <summary>
    ///     Verifies that OpenEntry throws <see cref="IOException"/> for a non-existent entry.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_OpenEntry_NonExistentFile_ThrowsIOException()
    {
        // Arrange - empty directory; entry does not exist
        using var tempDir = new TemporaryDirectory();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act & Assert - a missing file is an IOException (the file system reports the more specific type)
        Assert.ThrowsAny<IOException>(() => container.OpenEntry("missing.txt"));
    }

    /// <summary>
    ///     Verifies that GetEntrySize returns the byte length of an existing file.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetEntrySize_ReturnsCorrectSize()
    {
        // Arrange - write a file with 5 ASCII bytes
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("size.txt"), "hello");
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        var size = container.GetEntrySize("size.txt");

        // Assert
        Assert.Equal(5L, size);
    }

    /// <summary>
    ///     Verifies that GetDisplayPath returns the full file-system path for a root-level entry.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetDisplayPath_RootEntry_ReturnsFullPath()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        var displayPath = container.GetDisplayPath("report.pdf");

        // Assert - the display path is the full file-system path, useful in error messages
        var expectedPath = Path.Combine(tempDir.DirectoryPath, "report.pdf");
        Assert.Equal(expectedPath, displayPath);
    }

    /// <summary>
    ///     Verifies that GetDisplayPath bounds a very long path with the ellipsis marker while the entry itself is
    ///     still resolved by its full value.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetDisplayPath_VeryLongPath_IsBoundedWithEllipsis()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        var entryPath = string.Join('/', Enumerable.Repeat(new string('d', 100), 7)) + "/report.pdf";

        // Act
        var displayPath = container.GetDisplayPath(entryPath);

        // Assert - the first 512 characters of the full path, then the ellipsis
        var fullPath = Path.Combine(tempDir.DirectoryPath, entryPath);
        Assert.Equal(fullPath[..MessageText.MaxPathLength] + "...", displayPath);
    }

    // ---------------------------------------------------------------------------
    // ZipFileContainer tests
    // ---------------------------------------------------------------------------

    /// <summary>
    ///     Creates a zip archive byte array in memory containing the specified entries.
    /// </summary>
    /// <param name="entries">Entry name/content pairs.</param>
    /// <returns>A byte array containing the zip archive.</returns>
    private static byte[] CreateZipBytes(IEnumerable<(string name, string content)> entries) =>
        ZipTestData.CreateZipBytes(entries);

    /// <summary>
    ///     Finds the end-of-central-directory record of an archive.
    /// </summary>
    /// <param name="zip">The archive bytes.</param>
    /// <returns>The offset of the record.</returns>
    private static int FindEndRecord(byte[] zip) => ZipTestData.FindEndRecord(zip);

    /// <summary>
    ///     Converts an archive to ZIP64 with the announced entry count and directory size.
    /// </summary>
    /// <param name="zip">The archive bytes.</param>
    /// <param name="entries">The entry count to announce, or null for the real count.</param>
    /// <param name="size">The directory size to announce, or null for the real size.</param>
    /// <returns>The ZIP64 archive bytes.</returns>
    private static byte[] ToZip64(byte[] zip, ulong? entries, ulong? size) => ZipTestData.ToZip64(zip, entries, size);

    /// <summary>
    ///     Verifies that GetEntries returns entry names with forward slashes, excluding directory entries.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetEntries_ReturnsFileEntriesWithForwardSlashes()
    {
        // Arrange - build a zip in memory with two file entries
        var bytes = CreateZipBytes([("lib/a.dll", "a"), ("lib/b.dll", "b")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act
        var entries = container.GetEntries().ToList();

        // Assert
        Assert.Equal(2, entries.Count);
        Assert.Contains("lib/a.dll", entries);
        Assert.Contains("lib/b.dll", entries);
    }

    /// <summary>
    ///     Verifies that OpenEntry returns a readable stream for an existing zip entry.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_ExistingEntry_ReturnsStream()
    {
        // Arrange - zip containing one entry with known content
        var bytes = CreateZipBytes([("readme.txt", "zip content")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act
        using var entryStream = container.OpenEntry("readme.txt");
        using var reader = new StreamReader(entryStream);
        var text = reader.ReadToEnd();

        // Assert
        Assert.Equal("zip content", text);
    }

    /// <summary>
    ///     Verifies that OpenEntry throws <see cref="IOException"/> for a missing entry.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_NonExistentEntry_ThrowsIOException()
    {
        // Arrange - empty zip
        var bytes = CreateZipBytes([]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act & Assert
        Assert.Throws<IOException>(() => container.OpenEntry("missing.txt"));
    }

    /// <summary>
    ///     Verifies that GetEntrySize returns the uncompressed length of a zip entry.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetEntrySize_ReturnsUncompressedLength()
    {
        // Arrange - zip containing an entry with 5 ASCII chars
        var bytes = CreateZipBytes([("data.txt", "hello")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act
        var size = container.GetEntrySize("data.txt");

        // Assert
        Assert.Equal(5L, size);
    }

    /// <summary>
    ///     Verifies that GetDisplayPath returns the display name prefixed path for a zip entry.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_ReturnsDisplayNamePrefixedPath()
    {
        // Arrange - zip container with display name "outer.zip"
        var bytes = CreateZipBytes([("inner.txt", "x")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "outer.zip");

        // Act
        var displayPath = container.GetDisplayPath("inner.txt");

        // Assert
        Assert.Equal("outer.zip > inner.txt", displayPath);
    }

    /// <summary>
    ///     Verifies that GetEntries excludes zip directory marker entries (names ending in '/').
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetEntries_ExcludesDirectoryMarkers()
    {
        // Arrange - build a zip containing a directory marker entry and a file entry
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            // Directory marker entry (name ends in '/', no content)
            zip.CreateEntry("lib/");

            // Regular file entry within that directory
            var fileEntry = zip.CreateEntry("lib/a.dll");
            using var w = new StreamWriter(fileEntry.Open());
            w.Write("a");
        }

        var bytes = ms.ToArray();
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act
        var entries = container.GetEntries().ToList();

        // Assert - only the file entry is returned; the directory marker is excluded
        Assert.Single(entries);
        Assert.Contains("lib/a.dll", entries);
        Assert.DoesNotContain("lib/", entries);
    }

    /// <summary>
    ///     Verifies that OpenEntry and GetEntrySize accept entry paths that use backslash
    ///     separators by normalizing them to forward slashes before lookup.
    /// </summary>
    [Fact]
    public void ZipFileContainer_BackslashEntryPath_OpensAndSizesAfterNormalization()
    {
        // Arrange - zip stores the entry with a forward-slash separator
        var bytes = CreateZipBytes([("lib/a.dll", "abc")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act - look the entry up using a backslash path
        using var entryStream = container.OpenEntry("lib\\a.dll");
        using var reader = new StreamReader(entryStream);
        var content = reader.ReadToEnd();
        var size = container.GetEntrySize("lib\\a.dll");

        // Assert - both APIs resolve the entry through backslash normalization
        Assert.Equal("abc", content);
        Assert.Equal(3L, size);
    }

    /// <summary>
    ///     Verifies that an entry stored with backslashes in its name is reported under the forward-slash
    ///     name and can be opened and sized under that reported name, and that an entry stored with
    ///     <c>./</c> or <c>..</c> in its name is reported exactly as stored.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_StoredOddNames_OpensUnderReportedNames()
    {
        // Arrange - names a Windows archiver or a hand-built archive may store
        var bytes = CreateZipBytes([("back\\slash.txt", "abc"), ("./c.txt", "d"), ("x/../y.txt", "ef")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act - ask for every reported name, as a glob match does
        var entries = container.GetEntries().Order(StringComparer.Ordinal).ToList();
        var sizes = entries.Select(container.GetEntrySize).ToList();
        using var entryStream = container.OpenEntry("back/slash.txt");
        using var reader = new StreamReader(entryStream);
        var content = reader.ReadToEnd();

        // Assert - the reported names are the stored names (separators aside) and every one resolves
        Assert.Equal(["./c.txt", "back/slash.txt", "x/../y.txt"], entries);
        Assert.Equal([1L, 3L, 2L], sizes);
        Assert.Equal("abc", content);
    }

    /// <summary>
    ///     Verifies that two stored names that differ only in separator are both kept: each is listed under the
    ///     forward-slash name with its own key, and each key opens, sizes, and displays its own entry.
    /// </summary>
    [Fact]
    public void ZipFileContainer_SlashAndBackslashVariants_BothKeptWithDistinctKeys()
    {
        // Arrange - a/b.txt and a\b.txt report the same forward-slash name
        var bytes = CreateZipBytes([("a/b.txt", "first"), ("a\\b.txt", "second!")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act
        var names = container.GetEntries();
        var entries = container.GetFileEntries();
        var contents = entries.Select(entry => ReadEntry(container, entry.Key)).ToList();
        var sizes = entries.Select(entry => container.GetEntrySize(entry.Key)).ToList();
        var displays = entries.Select(entry => container.GetDisplayPath(entry.Key)).ToList();

        // Assert - both entries are listed, none is dropped, and the keys tell them apart
        Assert.Equal(["a/b.txt", "a/b.txt"], names);
        Assert.Equal(["a/b.txt", "a/b.txt"], entries.Select(entry => entry.Name));
        Assert.Equal(2, entries.Select(entry => entry.Key).Distinct().Count());
        Assert.Equal(["first", "second!"], contents);
        Assert.Equal([5L, 7L], sizes);
        Assert.Equal(
            ["archive.zip > a/b.txt (occurrence 1 of 2)", "archive.zip > a/b.txt (occurrence 2 of 2)"], displays);
        Assert.Equal(new Dictionary<string, int> { ["a/b.txt"] = 2 }, container.DuplicateNames);
    }

    /// <summary>
    ///     Verifies that an archive that stores the same name twice keeps both entries, and that the plain
    ///     name refers to the first of them.
    /// </summary>
    [Fact]
    public void ZipFileContainer_IdenticalNamesStoredTwice_BothKeptAndPlainNameIsFirst()
    {
        // Arrange - the same stored name twice, with different content
        var bytes = CreateZipBytes([("a.txt", "one"), ("other.txt", "x"), ("a.txt", "two")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act
        var entries = container.GetFileEntries();
        var contents = entries.Select(entry => ReadEntry(container, entry.Key)).ToList();

        // Assert - three entries in archive order, the unshared name is its own key, a plain name is the first
        Assert.Equal(["a.txt", "other.txt", "a.txt"], entries.Select(entry => entry.Name));
        Assert.Equal("other.txt", entries[1].Key);
        Assert.Equal(["one", "x", "two"], contents);
        Assert.Equal("one", ReadEntry(container, "a.txt"));
        Assert.Equal(new Dictionary<string, int> { ["a.txt"] = 2 }, container.DuplicateNames);
    }

    /// <summary>
    ///     Verifies that an archive whose names are all distinct reports no duplicate names and uses the name
    ///     as the key.
    /// </summary>
    [Fact]
    public void ZipFileContainer_DistinctNames_HaveNoDuplicatesAndNameIsKey()
    {
        // Arrange
        var bytes = CreateZipBytes([("a.txt", "1"), ("b.txt", "2")]);
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Act
        var entries = container.GetFileEntries();

        // Assert
        Assert.Equal([("a.txt", "a.txt"), ("b.txt", "b.txt")], entries);
        Assert.Empty(container.DuplicateNames);
    }

    /// <summary>
    ///     Verifies that a stored name that looks like the key of a duplicate (the name, a NUL character, and the
    ///     archive position) cannot take that key: the keys stay distinct whatever the names are, and every key opens,
    ///     sizes, and displays its own entry.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NulNameCollidingWithDuplicateKey_KeepsEveryEntryDistinct()
    {
        // Arrange - each variant stores a name equal to the key a duplicate of "a" would get at its position,
        // including a chain of such names, a name that is only the padded key, and a collision with the plain name
        string[][] variants =
        [
            ["a\u00002", "a", "a"],
            ["a\u00001", "a", "a"],
            ["a\u00001", "a", "a\u00001\u0000", "a"],
            ["a\u00001", "a\u00001\u0000", "a\u00001\u0000\u0000", "a", "a"],
            ["a", "a", "a\u00001", "a\u00002", "a\u00002\u0000"],
            ["a\\b", "a/b", "a\u0000b", "a/b"]
        ];

        foreach (var names in variants)
        {
            var bytes = CreateZipBytes(names.Select((name, index) => (name, $"content-{index}")));
            using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip");

            // Act
            var entries = container.GetFileEntries();
            var contents = entries.Select(entry => ReadEntry(container, entry.Key)).ToList();
            var sizes = entries.Select(entry => container.GetEntrySize(entry.Key)).ToList();
            var displays = entries.Select(entry => container.GetDisplayPath(entry.Key)).ToList();

            // Assert - no entry was dropped or merged, and each key reaches the entry at its own position
            Assert.Equal(names.Length, entries.Count);
            Assert.Equal(names.Length, entries.Select(entry => entry.Key).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(names.Select((_, index) => $"content-{index}"), contents);
            Assert.Equal(contents.Select(content => (long)content.Length), sizes);
            Assert.Equal(names.Length, displays.Distinct(StringComparer.Ordinal).Count());
        }

        // Act - the case the review found: a\u00002 is the key that the first duplicate "a" (position 1) would get
        var collision = CreateZipBytes([("a\u00002", "nul"), ("a", "first"), ("a", "second")]);
        using var collisionContainer = new ZipFileContainer(new MemoryStream(collision), "archive.zip");

        // Assert - the NUL name keeps its own key, the duplicates get other keys, and the plain name is the first
        Assert.Equal(["a\u00002", "a", "a"], collisionContainer.GetEntries());
        Assert.Equal("nul", ReadEntry(collisionContainer, "a\u00002"));
        Assert.Equal("first", ReadEntry(collisionContainer, "a"));
        Assert.Equal(new Dictionary<string, int> { ["a"] = 2 }, collisionContainer.DuplicateNames);
    }

    /// <summary>
    ///     Verifies that a failure after the archive reader has opened the stream (here a damaged central directory
    ///     entry, which the reader parses when the entries are first listed) closes the stream before the exception
    ///     leaves the constructor.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_FailureAfterArchiveOpened_ClosesStream()
    {
        // Arrange - the file name length of the central directory entry claims far more than the archive holds
        var bytes = CreateZipBytes([("a.txt", "x")]);
        var central = bytes.AsSpan().IndexOf<byte>([0x50, 0x4B, 0x01, 0x02]);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(central + 28), ushort.MaxValue);

        // The premise: the reader opens the archive and fails only when the entries are listed
        using (var probe = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read, leaveOpen: false))
        {
            Assert.Throws<InvalidDataException>(() => probe.Entries.Count);
        }

        using var stream = new MemoryStream(bytes);

        // Act
        Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip"));

        // Assert - the stream was closed by the container (a closed MemoryStream can no longer be read)
        Assert.False(stream.CanRead);
    }

    /// <summary>
    ///     Verifies that disposing the container closes the stream it was given, and that disposing it again is
    ///     harmless.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Dispose_ClosesStream()
    {
        // Arrange
        using var stream = new MemoryStream(CreateZipBytes([("a.txt", "x")]));
        using var container = new ZipFileContainer(stream, "archive.zip");
        Assert.True(stream.CanRead);

        // Act - the explicit disposal is the subject of the test; the using declarations repeat it harmlessly
        container.Dispose();
        var second = Record.Exception(container.Dispose);

        // Assert
        Assert.False(stream.CanRead);
        Assert.Null(second);
    }

    /// <summary>
    ///     Verifies that an encrypted entry is listed, fails to open as an <see cref="InvalidDataException"/> that
    ///     names the entry and the reason (with the original exception kept), and leaves the other entries readable.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_EncryptedEntry_ThrowsInvalidDataExceptionNamingEntry()
    {
        // Arrange - the encryption flag is set in both headers of one of two entries
        var bytes = CreateZipBytes([("secret.txt", "s"), ("plain.txt", "p")]);
        PatchEntryHeaders(bytes, "secret.txt", flags => (ushort)(flags | 1), null);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip");

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => container.OpenEntry("secret.txt"));
        var plain = ReadEntry(container, "plain.txt");

        // Assert - the entry is listed, the failure names it and the reason, and the other entry is unaffected
        Assert.Equal(["secret.txt", "plain.txt"], container.GetEntries());
        Assert.Equal("Zip entry 'secret.txt' is encrypted, which is not supported", ex.Message);
        Assert.Equal("p", plain);
    }

    /// <summary>
    ///     Verifies that an entry that uses a compression method the archive reader does not support fails to open as
    ///     an <see cref="InvalidDataException"/> that names the entry and the reason.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_UnsupportedCompressionMethod_ThrowsInvalidDataException()
    {
        // Arrange - method 99 (a vendor method) in both headers of one entry
        var bytes = CreateZipBytes([("odd.txt", "o"), ("plain.txt", "p")]);
        PatchEntryHeaders(bytes, "odd.txt", null, 99);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip");

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => container.OpenEntry("odd.txt"));

        // Assert - the failure names the entry and keeps the reason of the archive reader (its wording is the
        // runtime's, so only the part that says what is wrong is pinned), and the other entry is unaffected
        Assert.StartsWith("Zip entry 'odd.txt' could not be opened: ", ex.Message, StringComparison.Ordinal);
        Assert.Contains("compression method", ex.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidDataException>(ex.InnerException);
        Assert.Equal("p", ReadEntry(container, "plain.txt"));
    }

    /// <summary>
    ///     Verifies that an entry name with a line feed is shown escaped, in the display path and in the text of the
    ///     error for a missing entry, so it cannot add a line to a message.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_NameWithLineFeed_IsEscaped()
    {
        // Arrange
        var bytes = CreateZipBytes([("bad\nname.txt", "x")]);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip");

        // Act
        var display = container.GetDisplayPath("bad\nname.txt");
        var missing = Assert.Throws<IOException>(() => container.OpenEntry("no\nsuch.txt"));

        // Assert
        Assert.Equal("archive.zip > bad\\nname.txt", display);
        Assert.Equal("Zip entry 'no\\nsuch.txt' not found in 'archive.zip'", missing.Message);
        Assert.DoesNotContain('\n', display);
        Assert.DoesNotContain('\n', missing.Message);
    }

    /// <summary>
    ///     Verifies that a display path stays within the path bound at any nesting depth: every level cuts the
    ///     archive part at the start and keeps the innermost entry visible.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_NestedLongNames_StaysWithinPathBound()
    {
        // Arrange - an archive nested four levels deep whose names are far longer than the bound allows
        var archiveName = new string('a', 600);
        var entryName = new string('e', 150) + ".zip";
        var displayName = archiveName;
        string? lastPath = null;
        for (var level = 0; level < 4; level++)
        {
            using var container = new ZipFileContainer(new MemoryStream(CreateZipBytes([(entryName, "x")])), displayName);

            // Act - the display path of the entry becomes the display name of the next level
            lastPath = container.GetDisplayPath(entryName);
            displayName = lastPath;

            // Assert - every level is bounded
            Assert.True(lastPath.Length <= MessageText.MaxPathLength, $"level {level}: length {lastPath.Length}");
        }

        // Assert - the innermost entry is still shown, and the cut archive part is marked
        Assert.EndsWith(" > " + entryName, lastPath);
        Assert.Contains("...", lastPath);
    }

    /// <summary>
    ///     Verifies that a very long entry name that several entries share keeps its occurrence suffix, so the
    ///     bound on the name never hides which of the entries a message is about.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_LongEntryName_KeepsOccurrenceSuffix()
    {
        // Arrange - two entries with the same very long name
        var longName = new string('n', 400);
        var bytes = CreateZipBytes([(longName, "one"), (longName, "two")]);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip");
        var entries = container.GetFileEntries();

        // Act
        var first = container.GetDisplayPath(entries[0].Key);
        var second = container.GetDisplayPath(entries[1].Key);

        // Assert - each display path is bounded, shows the cut name, and ends with its occurrence
        Assert.EndsWith("... (occurrence 1 of 2)", first);
        Assert.EndsWith("... (occurrence 2 of 2)", second);
        Assert.True(first.Length <= MessageText.MaxPathLength, $"length {first.Length}");
        Assert.True(second.Length <= MessageText.MaxPathLength, $"length {second.Length}");
    }

    /// <summary>
    ///     Verifies that control characters in the archive name and in the entry name are escaped in the display
    ///     path, also when the entry is not in the archive.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_ControlCharacters_AreEscaped()
    {
        // Arrange - an archive name with a bidi override and an entry name with an escape character
        var bytes = CreateZipBytes([("bad-name\u001B.txt", "x")]);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive\u202E.zip");

        // Act
        var present = container.GetDisplayPath("bad-name\u001B.txt");
        var absent = container.GetDisplayPath("no-such\u0007.txt");

        // Assert
        Assert.Equal("archive\\u202E.zip > bad-name\\u001B.txt", present);
        Assert.Equal("archive\\u202E.zip > no-such\\u0007.txt", absent);
    }

    /// <summary>
    ///     Verifies that a display path cannot be shortened below the entry: a very long entry that is not in the
    ///     archive is bounded too.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_VeryLongMissingEntry_IsBounded()
    {
        // Arrange
        var bytes = CreateZipBytes([("a.txt", "x")]);
        using var container = new ZipFileContainer(new MemoryStream(bytes), new string('z', 2000));

        // Act
        var display = container.GetDisplayPath(new string('m', 2000));

        // Assert
        Assert.True(display.Length <= MessageText.MaxPathLength, $"length {display.Length}");
        Assert.Contains(" > ", display);
    }

    /// <summary>
    ///     Verifies that the display path finds its entry like <see cref="ZipFileContainer.OpenEntry"/> does: a
    ///     backslash path resolves to the forward-slash name, and a plain name that is shared is the first entry.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_BackslashPath_ResolvesLikeOpenEntry()
    {
        // Arrange - one unshared name and one name that two entries share
        var bytes = CreateZipBytes([("lib/a.dll", "a"), ("s.txt", "1"), ("s.txt", "2")]);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip");

        // Act
        var backslash = container.GetDisplayPath("lib\\a.dll");
        var forward = container.GetDisplayPath("lib/a.dll");
        var shared = container.GetDisplayPath("s.txt");

        // Assert
        Assert.Equal("archive.zip > lib/a.dll", forward);
        Assert.Equal(forward, backslash);
        Assert.Equal("archive.zip > s.txt (occurrence 1 of 2)", shared);
    }

    /// <summary>
    ///     Verifies that the constructor rejects a null stream and a null display name.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        using var stream = new MemoryStream(CreateZipBytes([("a.txt", "x")]));

        // Act and Assert
        Assert.Throws<ArgumentNullException>(() => new ZipFileContainer(null!, "archive.zip"));
        Assert.Throws<ArgumentNullException>(() => new ZipFileContainer(stream, null!));
    }

    /// <summary>
    ///     Verifies that OpenEntry rejects a null path.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_NullPath_ThrowsArgumentNullException()
    {
        using var container = new ZipFileContainer(new MemoryStream(CreateZipBytes([("a.txt", "x")])), "archive.zip");
        Assert.Throws<ArgumentNullException>(() => container.OpenEntry(null!));
    }

    /// <summary>
    ///     Verifies that GetEntrySize rejects a null path.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetEntrySize_NullPath_ThrowsArgumentNullException()
    {
        using var container = new ZipFileContainer(new MemoryStream(CreateZipBytes([("a.txt", "x")])), "archive.zip");
        Assert.Throws<ArgumentNullException>(() => container.GetEntrySize(null!));
    }

    /// <summary>
    ///     Verifies that GetDisplayPath rejects a null path.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetDisplayPath_NullPath_ThrowsArgumentNullException()
    {
        using var container = new ZipFileContainer(new MemoryStream(CreateZipBytes([("a.txt", "x")])), "archive.zip");
        Assert.Throws<ArgumentNullException>(() => container.GetDisplayPath(null!));
    }

    /// <summary>
    ///     Changes the flags and the compression method in the local and central directory headers of one entry of an
    ///     archive that was created in memory, to simulate an encrypted entry or an unsupported compression method.
    /// </summary>
    /// <param name="archive">The archive bytes, changed in place.</param>
    /// <param name="entryName">The stored name of the entry (ASCII).</param>
    /// <param name="flags">Computes the new general-purpose flags from the old, or null to keep them.</param>
    /// <param name="method">The compression method to store, or null to keep it.</param>
    internal static void PatchEntryHeaders(byte[] archive, string entryName, Func<ushort, ushort>? flags, ushort? method)
    {
        var name = System.Text.Encoding.ASCII.GetBytes(entryName);
        var patched = 0;
        for (var i = 0; i + 46 <= archive.Length; i++)
        {
            // A local header keeps flags at 6, the method at 8, the name length at 26, and the name at 30; a central
            // directory header keeps them at 8, 10, 28, and 46
            var signature = BinaryPrimitives.ReadUInt32LittleEndian(archive.AsSpan(i));
            var local = signature == 0x04034b50;
            if (!local && signature != 0x02014b50)
            {
                continue;
            }

            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(archive.AsSpan(i + (local ? 26 : 28)));
            var nameStart = i + (local ? 30 : 46);
            if (nameLength != name.Length || nameStart + nameLength > archive.Length
                || !archive.AsSpan(nameStart, nameLength).SequenceEqual(name))
            {
                continue;
            }

            var flagsAt = i + (local ? 6 : 8);
            var oldFlags = BinaryPrimitives.ReadUInt16LittleEndian(archive.AsSpan(flagsAt));
            BinaryPrimitives.WriteUInt16LittleEndian(archive.AsSpan(flagsAt), flags?.Invoke(oldFlags) ?? oldFlags);
            if (method.HasValue)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(archive.AsSpan(flagsAt + 2), method.Value);
            }

            patched++;
        }

        // Both headers of the entry must have been found, or the test would pass without the change
        Assert.Equal(2, patched);
    }

    /// <summary>
    ///     Rewrites the uncompressed size that the local and central headers of one entry claim, to simulate an entry
    ///     whose header lies about its size.
    /// </summary>
    /// <param name="archive">The archive bytes, changed in place.</param>
    /// <param name="entryName">The name of the entry whose two headers are changed.</param>
    /// <param name="claimed">The uncompressed size to claim.</param>
    internal static void PatchEntryClaimedSize(byte[] archive, string entryName, uint claimed)
    {
        var name = System.Text.Encoding.ASCII.GetBytes(entryName);
        var patched = 0;
        for (var i = 0; i + 46 <= archive.Length; i++)
        {
            // A local header keeps the uncompressed size at 22, the name length at 26, and the name at 30; a central
            // directory header keeps them at 24, 28, and 46
            var signature = BinaryPrimitives.ReadUInt32LittleEndian(archive.AsSpan(i));
            var local = signature == 0x04034b50;
            if (!local && signature != 0x02014b50)
            {
                continue;
            }

            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(archive.AsSpan(i + (local ? 26 : 28)));
            var nameStart = i + (local ? 30 : 46);
            if (nameLength != name.Length || nameStart + nameLength > archive.Length
                || !archive.AsSpan(nameStart, nameLength).SequenceEqual(name))
            {
                continue;
            }

            BinaryPrimitives.WriteUInt32LittleEndian(archive.AsSpan(i + (local ? 22 : 24)), claimed);
            patched++;
        }

        // Both headers of the entry must have been found, or the test would pass without the lie
        Assert.Equal(2, patched);
    }

    /// <summary>
    ///     Reads an entry of a container as text.
    /// </summary>
    /// <param name="container">The container that holds the entry.</param>
    /// <param name="key">The key or name of the entry.</param>
    /// <returns>The entry content.</returns>
    private static string ReadEntry(IFileContainer container, string key)
    {
        using var reader = new StreamReader(container.OpenEntry(key));
        return reader.ReadToEnd();
    }

    // ---------------------------------------------------------------------------
    // ZipFileContainer fixed-limit tests
    // ---------------------------------------------------------------------------

    /// <summary>
    ///     Verifies that an archive with more entries than the limit is rejected as soon as it is opened, naming the
    ///     limit.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_TooManyEntries_ThrowsInputLimitException()
    {
        // Arrange - nine entries against a limit of eight
        var bytes = CreateZipBytes(Enumerable.Range(1, 9).Select(i => ($"f{i}.txt", "x")));
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert - the message names the count and the limit
        Assert.Equal("The zip archive holds 9 entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that an archive with exactly the permitted number of entries opens.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_EntriesAtLimit_Opens()
    {
        // Arrange - eight entries against a limit of eight
        var bytes = CreateZipBytes(Enumerable.Range(1, 8).Select(i => ($"f{i}.txt", "x")));
        using var stream = new MemoryStream(bytes);

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);

        // Assert
        Assert.Equal(8, container.GetEntries().Count);
    }

    /// <summary>
    ///     Verifies that the default limits apply when none are given: an ordinary archive opens.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NoLimits_UsesDefaults()
    {
        // Arrange - more entries than the small limit allows, far fewer than the default
        var bytes = CreateZipBytes(Enumerable.Range(1, 20).Select(i => ($"f{i}.txt", "x")));
        using var stream = new MemoryStream(bytes);

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip");

        // Assert
        Assert.Equal(20, container.GetEntries().Count);
    }

    /// <summary>
    ///     Verifies that an end record that announces more entries than the limit is rejected before the central
    ///     directory is read, although the directory itself holds only two entries.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_AnnouncedEntriesOverLimit_ThrowsBeforeReadingDirectory()
    {
        // Arrange - a valid two-entry archive whose end record claims 65,535 entries
        var bytes = CreateZipBytes([("a.txt", "1"), ("b.txt", "2")]);
        var end = FindEndRecord(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(end + 10), 65_535);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert - the announced count is named, and the position of the stream was restored
        Assert.Equal("The zip archive holds 65,535 entries, more than the fixed limit of 8 entries", ex.Message);
        Assert.Equal(0, stream.Position);
    }

    /// <summary>
    ///     Verifies that an end record that announces a central directory larger than the limit is rejected, naming
    ///     the limit.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_AnnouncedDirectoryOverLimit_ThrowsInputLimitException()
    {
        // Arrange - a valid archive whose end record claims a 1 MiB directory against a 2 KiB limit
        var bytes = CreateZipBytes([("a.txt", "1")]);
        var end = FindEndRecord(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(end + 12), 1024 * 1024);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("a central directory of 1,048,576 bytes", ex.Message, StringComparison.Ordinal);
        Assert.Contains("fixed limit of 2,048 bytes", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a directory that is within the limit but does not fit in the archive is rejected as invalid
    ///     data.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_DirectoryBeyondStream_ThrowsInvalidDataException()
    {
        // Arrange - a valid archive whose end record claims a 1,500 byte directory that starts past the end
        var bytes = CreateZipBytes([("a.txt", "1")]);
        var end = FindEndRecord(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(end + 12), 1500);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(end + 16), (uint)bytes.Length);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("does not fit in the", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a ZIP64 end record that announces more entries than the limit is rejected when the ordinary
    ///     end record holds only the placeholder, including a count that does not fit in a signed 64-bit number.
    /// </summary>
    /// <param name="announced">The entry count in the ZIP64 end record.</param>
    /// <param name="expected">The count the message names.</param>
    [Theory]
    [InlineData(1UL << 40, "1,099,511,627,776")]
    [InlineData(ulong.MaxValue, "9,223,372,036,854,775,807")]
    public void ZipFileContainer_Constructor_Zip64EntriesOverLimit_ThrowsInputLimitException(ulong announced, string expected)
    {
        // Arrange - a valid archive converted to ZIP64 with an enormous announced count
        var bytes = ToZip64(CreateZipBytes([("a.txt", "1")]), announced, null);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Equal($"The zip archive holds {expected} entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that a ZIP64 end record that announces an oversized central directory is rejected.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_Zip64DirectoryOverLimit_ThrowsInputLimitException()
    {
        // Arrange - a valid archive converted to ZIP64 with a 1 TiB announced directory
        var bytes = ToZip64(CreateZipBytes([("a.txt", "1")]), null, 1UL << 40);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("a central directory of 1,099,511,627,776 bytes", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a ZIP64 archive that announces its true counts passes the check and opens.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_Zip64WithinLimits_Opens()
    {
        // Arrange - a valid archive converted to ZIP64 that announces what it really holds
        var bytes = ToZip64(CreateZipBytes([("a.txt", "one"), ("b.txt", "two")]), null, null);
        using var stream = new MemoryStream(bytes);

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);

        // Assert
        Assert.Equal(["a.txt", "b.txt"], container.GetEntries());
        Assert.Equal("two", ReadEntry(container, "b.txt"));
    }

    /// <summary>
    ///     Verifies that the ZIP64 records are consulted when only the disk number of the ordinary end record is the
    ///     placeholder (the entry count and the directory offset are real there), as the archive reader does: the
    ///     ZIP64 count decides, and a count over the limit is rejected naming it.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_Zip64DiskNumberPlaceholder_UsesZip64Values()
    {
        // Arrange - an archive converted to ZIP64 with an enormous ZIP64 count, whose ordinary end record is then put
        // back to the real count and offset with only the disk number set to the placeholder
        var original = CreateZipBytes([("a.txt", "1")]);
        var realOffset = BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(FindEndRecord(original) + 16));
        var bytes = ToZip64(original, 1UL << 40, null);
        var end = FindEndRecord(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(end + 4), ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(end + 10), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(end + 16), realOffset);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert - the ZIP64 count, not the real count of the ordinary record, was used
        Assert.Equal("The zip archive holds 1,099,511,627,776 entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that the end record of a nested archive that cannot seek is checked too, after the archive has been
    ///     buffered.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NonSeekableAnnouncedEntriesOverLimit_Throws()
    {
        // Arrange - a valid archive that claims too many entries, offered through a stream that cannot seek
        var bytes = CreateZipBytes([("a.txt", "1")]);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 10), 9);
        using var stream = new NonSeekableStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "outer.zip > inner.zip", InputLimits.Small));

        // Assert
        Assert.Equal("The zip archive holds 9 entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that data without an end record is not decided by the check but rejected by the archive reader as
    ///     invalid data.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NoEndRecord_ThrowsInvalidDataException()
    {
        // Arrange - bytes that are not an archive, long enough to hold an end record
        using var stream = new MemoryStream(new byte[300]);

        // Act and Assert
        Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));
    }

    /// <summary>
    ///     Verifies that an archive with two valid end records (the real one, then a fake that announces no entries as
    ///     the whole comment) is refused as ambiguous: the archive reader would use the fake and show an empty archive.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_TwoValidEndRecords_IsRefusedAsAmbiguous()
    {
        // Arrange - a two-entry archive whose comment is exactly a zero-entry fake record
        var bytes = CreateZipBytes([("a.txt", "one"), ("b.txt", "two")]);
        using var stream = new MemoryStream(WithComment(bytes, FakeEndRecord(0)));

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Equal("The zip archive is ambiguous: it holds more than one end-of-central-directory record", ex.Message);
    }

    /// <summary>
    ///     Verifies that a partial end record signature at the very end of the archive is refused as ambiguous.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_PartialSignatureAtEnd_IsRefusedAsAmbiguous()
    {
        // Arrange - a comment that ends with the four signature bytes, where no whole record can fit
        var bytes = CreateZipBytes([("a.txt", "one")]);
        using var stream = new MemoryStream(WithComment(bytes, [.. "text"u8.ToArray(), 0x50, 0x4B, 0x05, 0x06]));

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("is ambiguous", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an archive that stores another archive in an entry opens: the end record of the inner archive
    ///     is not the last signature and does not count.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_InnerArchiveStoredInEntry_Opens()
    {
        // Arrange - an archive that stores another archive (with its own end record) as an entry
        var inner = CreateZipBytes([("x.txt", "inner")]);
        using var outerStream = new MemoryStream();
        using (var outer = new ZipArchive(outerStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = outer.CreateEntry("inner.zip", CompressionLevel.NoCompression).Open();
            entry.Write(inner);
        }

        outerStream.Position = 0;

        // Act
        using var container = new ZipFileContainer(outerStream, "outer.zip", InputLimits.Small);

        // Assert
        Assert.Equal(["inner.zip"], container.GetEntries());
    }

    /// <summary>
    ///     Verifies that a fake end record inside the comment does not hide what the real end record announces:
    ///     the fake says zero entries and fits no comment length, and the real record announces too many entries.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_FakeEndRecordInComment_RealRecordStillChecked()
    {
        // Arrange - a real record that announces 65,535 entries, and a comment that holds a zero-entry fake followed by
        // text, so the fake does not reach the end of the stream
        var bytes = CreateZipBytes([("a.txt", "1"), ("b.txt", "2")]);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 10), 65_535);
        using var stream = new MemoryStream(WithComment(bytes, [.. FakeEndRecord(0), .. "trailing text"u8.ToArray()]));

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert - the message comes from the real record, which only the preflight reads
        Assert.Equal("The zip archive holds 65,535 entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that an archive whose comment holds a fake end record after the real one is refused as ambiguous
    ///     instead of being read through the fake (the archive reader would show no entries, a silent wrong result).
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_FakeEndRecordInComment_NormalArchiveIsRefusedAsAmbiguous()
    {
        // Arrange - a normal two-entry archive whose comment holds the signature, followed by text
        var bytes = CreateZipBytes([("a.txt", "one"), ("b.txt", "two")]);
        using var stream = new MemoryStream(WithComment(bytes, [.. FakeEndRecord(0), .. "trailing text"u8.ToArray()]));

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("is ambiguous", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an archive with an ordinary comment opens, so the check of the comment length does not reject
    ///     a legitimate archive.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_OrdinaryComment_Opens()
    {
        // Arrange - a two-entry archive with a comment of some length
        var bytes = CreateZipBytes([("a.txt", "one"), ("b.txt", "two")]);
        using var stream = new MemoryStream(WithComment(bytes, "A harmless archive comment."u8.ToArray()));

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);

        // Assert
        Assert.Equal(["a.txt", "b.txt"], container.GetEntries());
    }

    /// <summary>
    ///     Verifies that valid archive bytes followed by trailing bytes that hold a partial end record signature are
    ///     refused as ambiguous, whether or not the real record is over a limit.
    /// </summary>
    /// <param name="announcedEntries">The entry count of the real record.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(65_535)]
    public void ZipFileContainer_Constructor_TrailingPartialSignatureAfterRecord_IsRefusedAsAmbiguous(int announcedEntries)
    {
        // Arrange - an end record (valid, or announcing too many entries) followed by a byte and a partial signature
        var bytes = CreateZipBytes([("a.txt", "1")]);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 10), (ushort)announcedEntries);
        using var stream = new MemoryStream([.. bytes, 0x00, 0x50, 0x4B, 0x05, 0x06]);

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("is ambiguous", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a complete zero-entry fake end record appended after a real archive is refused: the real record no
    ///     longer reaches the end, and the archive reader would use the fake and show an empty archive. A real archive
    ///     that is over a limit fails on its limit first.
    /// </summary>
    /// <param name="entries">The number of entries of the real archive.</param>
    /// <param name="expectLimit">True when the real archive is over the small limits.</param>
    [Theory]
    [InlineData(2, false)]
    [InlineData(9, true)]
    public void ZipFileContainer_Constructor_AppendedZeroEntryFakeRecord_IsRefused(int entries, bool expectLimit)
    {
        // Arrange - a real archive followed by a whole zero-entry end record
        var real = CreateZipBytes(Enumerable.Range(1, entries).Select(i => ($"f{i}.txt", "x")));
        using var stream = new MemoryStream([.. real, .. FakeEndRecord(0)]);

        // Act
        var failure = Record.Exception(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert - an over-limit real record fails on its limit; a normal one is refused as ambiguous
        if (expectLimit)
        {
            Assert.IsType<InputLimitException>(failure);
        }
        else
        {
            var invalid = Assert.IsType<InvalidDataException>(failure);
            Assert.Contains("is ambiguous", invalid.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that a fake end record that describes an empty directory at its own position, appended after a
    ///     real archive, is refused as ambiguous because two records are self-consistent.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_AppendedSelfDescribingEmptyRecord_IsRefusedAsAmbiguous()
    {
        // Arrange - a fake record with no entries whose directory offset is its own position
        var real = CreateZipBytes([("a.txt", "one"), ("b.txt", "two")]);
        var fake = FakeEndRecord(0);
        BinaryPrimitives.WriteUInt32LittleEndian(fake.AsSpan(16), (uint)real.Length);
        using var stream = new MemoryStream([.. real, .. fake]);

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("is ambiguous", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the end record of a genuinely empty archive (the whole stream is that one record) is
    ///     self-consistent, so an empty archive opens.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_GenuinelyEmptyArchive_Opens()
    {
        // Arrange
        using var stream = new MemoryStream(CreateZipBytes([]));

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);

        // Assert
        Assert.Empty(container.GetEntries());
    }

    /// <summary>
    ///     Verifies that an end record that describes no directory in the stream (its offset and size point at bytes that
    ///     are not a directory header) is refused, not read.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_EndRecordDescribingNoDirectory_IsRefused()
    {
        // Arrange - a normal archive whose directory offset is moved to the start of the first entry's data
        var bytes = CreateZipBytes([("a.txt", "one")]);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 16), 0);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("does not describe a central directory", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an end record followed by extra bytes (so its comment does not reach the end) is still checked,
    ///     because the archive reader would use it.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_EndRecordWithTrailingBytes_StillChecked()
    {
        // Arrange - a record that announces 65,535 entries, followed by one byte that no comment covers
        var bytes = CreateZipBytes([("a.txt", "1")]);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 10), 65_535);
        using var stream = new MemoryStream([.. bytes, 0x00]);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Equal("The zip archive holds 65,535 entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that when a fake end record inside the comment is itself built to reach the end of the stream, the
    ///     most demanding record decides, so an over-limit fake is rejected.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_FitFakeEndRecordOverLimit_IsRejected()
    {
        // Arrange - a normal archive whose comment is exactly a fake record that announces 65,535 entries
        var bytes = CreateZipBytes([("a.txt", "one")]);
        using var stream = new MemoryStream(WithComment(bytes, FakeEndRecord(65_535)));

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Equal("The zip archive holds 65,535 entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that a ZIP64 locator that points outside the archive is refused as invalid data, as the archive
    ///     reader refuses it, instead of being followed or ignored.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_Zip64LocatorPointingOutside_IsRefusedAsInvalidData()
    {
        // Arrange - a ZIP64 conversion that announces 2^40 entries, with its locator changed to point past the end
        var bytes = ToZip64(CreateZipBytes([("a.txt", "one")]), 1UL << 40, null);
        var locator = FindEndRecord(bytes) - 20;
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(locator + 8), (ulong)bytes.Length * 4);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Default));

        // Assert
        Assert.Contains("does not lead to a record inside the archive", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that bytes in front of an ordinary end record that look like a ZIP64 locator and record claiming a
    ///     huge count are never consulted, because the end record holds no placeholder: the archive reader does not
    ///     consult them either, so the archive opens.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_FakeZip64RecordsBeforeOrdinaryEndRecord_ArchiveOpens()
    {
        // Arrange - a normal two-entry archive with a fake ZIP64 record and locator between the directory and the end
        // record; the end record holds ordinary values
        var zip = CreateZipBytes([("a.txt", "one"), ("b.txt", "two")]);
        var end = FindEndRecord(zip);
        var bytes = new byte[zip.Length + 76];
        zip.AsSpan(0, end).CopyTo(bytes);
        var wide = bytes.AsSpan(end, 56);
        BinaryPrimitives.WriteUInt32LittleEndian(wide, 0x06064b50);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[32..], 1UL << 40);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[40..], 1UL << 40);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[48..], 1UL << 40);
        var locator = bytes.AsSpan(end + 56, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(locator, 0x07064b50);
        BinaryPrimitives.WriteUInt64LittleEndian(locator[8..], (ulong)end);
        zip.AsSpan(end).CopyTo(bytes.AsSpan(end + 76));
        using var stream = new MemoryStream(bytes);

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);

        // Assert - the records were not consulted, so the real count of two entries is what was seen
        Assert.Equal(["a.txt", "b.txt"], container.GetEntries());
    }

    /// <summary>
    ///     Verifies that a genuine ZIP64 archive (the end record holds the placeholders) whose ZIP64 record announces
    ///     more entries than the limit is still rejected, and that the values of the ZIP64 record replace those of the
    ///     end record rather than being combined with them.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_GenuineZip64OverLimit_IsRejected()
    {
        // Arrange - a ZIP64 archive that announces 100 entries while its ordinary end record holds only placeholders
        var bytes = ToZip64(CreateZipBytes([("a.txt", "one")]), 100, null);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert - 100, not the 65,535 of the placeholder
        Assert.Equal("The zip archive holds 100 entries, more than the fixed limit of 8 entries", ex.Message);
    }

    /// <summary>
    ///     Verifies that a directory size of all ones (unknown), which no ZIP64 record replaces, does not skip the bound
    ///     on the directory: a real directory over the limit is rejected by its extent.
    /// </summary>
    /// <param name="claimedSize">The size field of the end record: the placeholder, or a small lie.</param>
    [Theory]
    [InlineData(uint.MaxValue)]
    [InlineData(10U)]
    public void ZipFileContainer_Constructor_UnknownOrUnderstatedDirectorySize_OversizedDirectoryRejectedByExtent(uint claimedSize)
    {
        // Arrange - eight entries (the limit) with long names, so the real directory is over the 2 KiB limit
        var bytes = CreateZipBytes(Enumerable.Range(1, 8).Select(i => ($"{new string('n', 300)}{i}.txt", "x")));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 12), claimedSize);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert - the extent between the directory offset and the end record is what is bounded
        Assert.Contains("between its central directory offset and its end record", ex.Message, StringComparison.Ordinal);
        Assert.Contains("fixed limit of 2,048 bytes", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a directory size of all ones (unknown) on an archive with a small directory does not stop it from
    ///     opening, because the archive reader does not use the size.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_UnknownDirectorySize_SmallDirectoryOpens()
    {
        // Arrange - a normal two-entry archive whose size field holds the placeholder
        var bytes = CreateZipBytes([("a.txt", "one"), ("b.txt", "two")]);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 12), uint.MaxValue);
        using var stream = new MemoryStream(bytes);

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);

        // Assert
        Assert.Equal(["a.txt", "b.txt"], container.GetEntries());
    }

    /// <summary>
    ///     Verifies that an unresolved directory offset (all ones with no ZIP64 record) is refused as invalid data
    ///     instead of leaving the directory unbounded.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_UnresolvedDirectoryOffset_IsRefusedAsInvalidData()
    {
        // Arrange - a normal archive whose offset field holds the placeholder and which has no ZIP64 locator
        var bytes = CreateZipBytes([("a.txt", "one")]);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(FindEndRecord(bytes) + 16), uint.MaxValue);
        using var stream = new MemoryStream(bytes);

        // Act and Assert
        Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));
    }

    /// <summary>
    ///     Verifies that a ZIP64 archive whose ZIP64 record places the directory after that record is refused as invalid
    ///     data, because no directory can be read from there.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_Zip64DirectoryOffsetAfterRecord_IsRefusedAsInvalidData()
    {
        // Arrange - a ZIP64 archive whose ZIP64 record puts the directory after the ZIP64 record itself
        var bytes = ToZip64(CreateZipBytes([("a.txt", "one")]), null, null);
        var wideStart = FindEndRecord(bytes) - 20 - 56;
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(wideStart + 48), (ulong)wideStart + 10);
        using var stream = new MemoryStream(bytes);

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.Contains("which is after the end record", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Appends a comment to an archive that has none and updates the comment length of its end record.
    /// </summary>
    /// <param name="zip">The archive bytes; its end record has no comment.</param>
    /// <param name="comment">The comment bytes.</param>
    /// <returns>The archive bytes with the comment.</returns>
    private static byte[] WithComment(byte[] zip, byte[] comment)
    {
        var result = new byte[zip.Length + comment.Length];
        zip.CopyTo(result, 0);
        comment.CopyTo(result, zip.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(FindEndRecord(zip) + 20), (ushort)comment.Length);
        return result;
    }

    /// <summary>
    ///     Builds an end-of-central-directory record with no comment that announces the given entry count.
    /// </summary>
    /// <param name="entries">The entry count to announce.</param>
    /// <returns>The 22 bytes of the record.</returns>
    private static byte[] FakeEndRecord(ushort entries)
    {
        var record = new byte[22];
        BinaryPrimitives.WriteUInt32LittleEndian(record, 0x06054b50);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8), entries);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(10), entries);
        return record;
    }

    /// <summary>
    ///     Verifies that reading an entry fails during the read that passes the byte budget of the archive, naming the
    ///     limit.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_ExpandedBudgetExceeded_ThrowsDuringRead()
    {
        // Arrange - one entry of 100 KiB that compresses to a few hundred bytes, against a 16 KiB budget
        var bytes = CreateZipBytes([("bomb.txt", new string('a', 100 * 1024))]);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip", InputLimits.Small);
        using var entry = container.OpenEntry("bomb.txt");
        var buffer = new byte[4096];
        long total = 0;

        // Act - read until the budget fails the read
        var ex = Assert.Throws<InputLimitException>(() =>
        {
            int read;
            while ((read = entry.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
            }
        });

        // Assert - no more than the budget was handed out, and the message names the limit
        Assert.True(total <= 16 * 1024);
        Assert.Equal("The expanded content of one zip archive exceeds the fixed limit of 16,384 bytes", ex.Message);
    }

    /// <summary>
    ///     Verifies that the byte budget is shared by every entry of the archive, so many small entries cannot
    ///     together pass it.
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_BudgetSharedAcrossEntries_ThrowsOnTotal()
    {
        // Arrange - two entries of 10 KiB each against a 16 KiB budget: each alone is fine
        var bytes = CreateZipBytes([("a.txt", new string('a', 10 * 1024)), ("b.txt", new string('b', 10 * 1024))]);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip", InputLimits.Small);

        // Act
        var first = ReadEntry(container, "a.txt");
        var ex = Assert.Throws<InputLimitException>(() => ReadEntry(container, "b.txt"));

        // Assert
        Assert.Equal(10 * 1024, first.Length);
        Assert.Contains("fixed limit of 16,384 bytes", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an entry whose header claims a smaller size than its data cannot be used to read more than
    ///     the byte budget: the bytes are counted as they are read, whatever the header says and however the runtime
    ///     reacts to the lie (it may clamp the read or fail it).
    /// </summary>
    [Fact]
    public void ZipFileContainer_OpenEntry_HeaderSizeLies_ReadsClampedAndCounted()
    {
        // Arrange - 200 KiB of data in an entry whose headers claim only 1 KiB
        var bytes = CreateZipBytes([("lie.txt", new string('a', 200 * 1024))]);
        PatchUncompressedSize(bytes, 1024);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip", InputLimits.Small);
        var claimed = container.GetEntrySize("lie.txt");
        using var entry = container.OpenEntry("lie.txt");
        var buffer = new byte[4096];
        long total = 0;
        Exception? failure = null;

        // Act - read to the end or until the read fails
        try
        {
            int read;
            while ((read = entry.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
            }
        }
        catch (Exception ex) when (ex is InputLimitException or InvalidDataException)
        {
            failure = ex;
        }

        // Assert - the header claim is what GetEntrySize reports, and no more than the budget was ever handed out,
        // whether the runtime clamped the data to the claim (no failure) or failed the read
        Assert.Equal(1024, claimed);
        Assert.True(total <= 16 * 1024);
        Assert.True(failure is null || total <= 1024 || failure is InputLimitException);
    }

    /// <summary>
    ///     Verifies that an entry whose header claims a larger size than its data is reported with that claim and
    ///     still read by the bytes it holds.
    /// </summary>
    [Fact]
    public void ZipFileContainer_GetEntrySize_HeaderSizeOverstated_ReportsClaimAndCountsReads()
    {
        // Arrange - 100 bytes of data in an entry whose headers claim 5 KiB
        var bytes = CreateZipBytes([("big.txt", new string('a', 100))]);
        PatchUncompressedSize(bytes, 5 * 1024);
        using var container = new ZipFileContainer(new MemoryStream(bytes), "archive.zip", InputLimits.Small);
        var claimed = container.GetEntrySize("big.txt");
        long total = 0;

        // Act - read what the entry yields (it may end early or fail as a corrupt entry)
        try
        {
            using var entry = container.OpenEntry("big.txt");
            var buffer = new byte[4096];
            int read;
            while ((read = entry.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
            }
        }
        catch (InvalidDataException)
        {
            // A runtime that checks the claimed size against the data fails the read: also acceptable
        }

        // Assert
        Assert.Equal(5 * 1024, claimed);
        Assert.True(total <= 100);
    }

    /// <summary>
    ///     Verifies that a nested archive that cannot seek is buffered only up to the nested-archive limit: a larger one
    ///     is rejected while it is read, naming the limit.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NonSeekableStreamOverNestedLimit_ThrowsInputLimitException()
    {
        // Arrange - an archive of about 8 KiB of incompressible data against a nested limit of 4 KiB
        var bytes = CreateZipBytes([("data.bin", RandomText(8 * 1024))]);
        using var stream = new NonSeekableStream(bytes);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => new ZipFileContainer(stream, "outer.zip > inner.zip", InputLimits.Small));

        // Assert
        Assert.Equal("A nested zip archive exceeds the fixed limit of 4,096 bytes", ex.Message);
    }

    /// <summary>
    ///     Verifies that a nested archive that cannot seek and is within the limit is read normally.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NonSeekableStreamWithinNestedLimit_Opens()
    {
        // Arrange - a small archive behind a stream that cannot seek
        var bytes = CreateZipBytes([("a.txt", "inner")]);
        using var stream = new NonSeekableStream(bytes);
        using var container = new ZipFileContainer(stream, "outer.zip > inner.zip", InputLimits.Small);

        // Act
        var text = ReadEntry(container, "a.txt");

        // Assert
        Assert.Equal("inner", text);
    }

    /// <summary>
    ///     Verifies that an archive on a stream that can seek is read in place and is not subject to the
    ///     nested-archive buffer limit, which exists only for streams that must be copied into memory.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_SeekableStream_NotSubjectToNestedLimit()
    {
        // Arrange - an archive larger than the 4 KiB nested limit, on a seekable stream
        var bytes = CreateZipBytes([("data.bin", RandomText(8 * 1024))]);
        Assert.True(bytes.Length > InputLimits.Small.MaxNestedArchiveBytes);
        using var stream = new MemoryStream(bytes);

        // Act
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);

        // Assert
        Assert.Single(container.GetEntries());
    }

    /// <summary>
    ///     Verifies that the stream of an entry never seeks and never reports a length or position, whatever the entry
    ///     and the runtime: a length that comes from the archive must never size or position anything.
    /// </summary>
    /// <param name="level">The compression of the entry: stored or deflated.</param>
    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Optimal)]
    public void ZipFileContainer_OpenEntry_EntryStream_IsForwardOnly(CompressionLevel level)
    {
        // Arrange
        using var outerStream = new MemoryStream();
        using (var outer = new ZipArchive(outerStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(outer.CreateEntry("a.txt", level).Open());
            writer.Write("inner text");
        }

        outerStream.Position = 0;
        using var container = new ZipFileContainer(outerStream, "outer.zip", InputLimits.Small);

        // Act
        using var entry = container.OpenEntry("a.txt");

        // Assert - nothing about the length or the position of the entry can be asked, and the bytes are still read
        Assert.False(entry.CanSeek);
        Assert.Throws<NotSupportedException>(() => entry.Length);
        Assert.Throws<NotSupportedException>(() => entry.Position);
        Assert.Throws<NotSupportedException>(() => entry.Position = 0);
        Assert.Throws<NotSupportedException>(() => entry.Seek(0, SeekOrigin.Begin));
        using var reader = new StreamReader(entry);
        Assert.Equal("inner text", reader.ReadToEnd());
    }

    /// <summary>
    ///     Verifies that a nested archive that is stored in an entry whose header claims a length far beyond the
    ///     entry (a claim that is not even a valid array length) is read by the bytes it holds: it opens, or it fails
    ///     as an invalid archive on a runtime that checks the claim, and it never fails with anything else.
    /// </summary>
    /// <remarks>
    ///     Regression of the fuzz finding in which such an entry ended in an unexpected argument exception.
    /// </remarks>
    [Fact]
    public void ZipFileContainer_Constructor_NestedStoredArchiveClaimingHugeLength_ReadByBytesNotClaim()
    {
        // Arrange - a valid inner archive, stored in the outer archive, whose headers claim 0xFF000112 bytes
        var outerBytes = StoreInOuterArchive(CreateZipBytes([("x.txt", "inner")]), 0xFF000112);
        using var outer = new ZipFileContainer(new MemoryStream(outerBytes), "outer.zip", InputLimits.Small);

        // Act
        try
        {
            using var nested = new ZipFileContainer(outer.OpenEntry("inner.zip"), "outer.zip > inner.zip", InputLimits.Small);

            // Assert - the entries of the nested archive are read, though the claim was huge
            Assert.Equal(["x.txt"], nested.GetEntries());
            Assert.Equal("inner", ReadEntry(nested, "x.txt"));
        }
        catch (InvalidDataException)
        {
            // A runtime that checks the claimed size against the data fails the read of the entry as an invalid
            // archive: also acceptable. Any other exception fails the test
        }
    }

    /// <summary>
    ///     Verifies that bytes which are not an archive, stored in an entry whose header claims a huge length, fail as
    ///     an invalid archive and nothing else (the shape of the fuzz finding).
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NestedNonArchiveClaimingHugeLength_ThrowsInvalidDataException()
    {
        // Arrange - 167 bytes that are not an archive, stored with a claimed length of 0xFF000112 bytes
        var outerBytes = StoreInOuterArchive(RandomBytes(167), 0xFF000112);
        using var outer = new ZipFileContainer(new MemoryStream(outerBytes), "outer.zip", InputLimits.Small);

        // Act and assert - an invalid archive: exactly the exception that the callers report as a failed archive
        Assert.Throws<InvalidDataException>(() =>
            new ZipFileContainer(outer.OpenEntry("inner.zip"), "outer.zip > inner.zip", InputLimits.Small));
    }

    /// <summary>
    ///     Verifies that a nested archive that is larger than the nested-archive limit is refused by the bytes that
    ///     are read, whatever length its entry claims.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_NestedArchiveOverLimitClaimingSmallLength_ThrowsInputLimitOrInvalidData()
    {
        // Arrange - 8 KiB of incompressible bytes stored in an entry that claims only 100 bytes
        var outerBytes = StoreInOuterArchive(RandomBytes(8 * 1024), 100);
        using var outer = new ZipFileContainer(new MemoryStream(outerBytes), "outer.zip", InputLimits.Small);

        // Act - the nested limit of 4 KiB is enforced on the bytes read: a runtime that clamps the entry to its claim
        // hands out 100 bytes (not an archive); a runtime that does not hands out 8 KiB (over the limit)
        var ex = Record.Exception(() =>
            new ZipFileContainer(outer.OpenEntry("inner.zip"), "outer.zip > inner.zip", InputLimits.Small));

        // Assert
        Assert.True(ex is InputLimitException or InvalidDataException, $"Unexpected: {ex}");
    }

    /// <summary>
    ///     Verifies that an argument exception that the archive reader raises from the stream it was given is an
    ///     invalid archive, with the original exception kept.
    /// </summary>
    [Fact]
    public void ZipFileContainer_Constructor_ReaderRaisesArgumentException_ThrowsInvalidDataException()
    {
        // Arrange - a valid archive on a stream that refuses every seek the way a memory stream refuses a huge offset
        using var stream = new SeekRefusingStream(CreateZipBytes([("a.txt", "inner")]));

        // Act
        var ex = Assert.Throws<InvalidDataException>(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        Assert.IsType<ArgumentOutOfRangeException>(ex.InnerException);
        Assert.StartsWith(
            "The zip archive could not be read (ArgumentOutOfRangeException): ", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an exception that the archive reader raises while the stream of a nested archive is read (the
    ///     read happens in the constructor) is reported as an invalid archive, that an
    ///     <see cref="InvalidDataException"/> and a limit pass through, and that resource exhaustion is never converted.
    /// </summary>
    /// <param name="kind">The exception: 0 argument, 1 not supported, 2 overflow, 3 invalid data, 4 out of memory.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ZipFileContainer_Constructor_NestedStreamFailsDuringRead_IsTranslated(int kind)
    {
        // Arrange - a stream that cannot seek and throws when it is read, as the stream of a damaged entry does
        using var stream = new ThrowingReadStream(ReadFailure(kind));

        // Act
        var ex = Record.Exception(() => new ZipFileContainer(stream, "outer.zip > inner.zip", InputLimits.Small));

        // Assert - refusals of the reader are invalid data with the original kept; the rest is unchanged
        if (kind <= 2)
        {
            var invalid = Assert.IsType<InvalidDataException>(ex);
            Assert.StartsWith("The zip archive could not be read (", invalid.Message, StringComparison.Ordinal);
            Assert.Same(stream.Failure, invalid.InnerException);
        }
        else
        {
            Assert.Same(stream.Failure, ex);
        }
    }

    /// <summary>
    ///     Verifies that an exception that the archive reader raises while an entry stream is read (the entry decodes
    ///     lazily, so it is not raised by the open) is reported as invalid data that names the entry, and that resource
    ///     exhaustion is never converted.
    /// </summary>
    /// <param name="kind">The exception: 0 argument, 1 not supported, 2 overflow, 3 invalid data, 4 out of memory.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ZipFileContainer_OpenEntry_EntryStreamFailsDuringRead_IsTranslated(int kind)
    {
        // Arrange - a stored entry on a stream that fails when the entry data is read, after the open has succeeded
        var bytes = CreateStoredZipBytes("a.txt", "hello world");
        var failure = ReadFailure(kind);
        using var stream = new FailingRegionStream(bytes, from: 35, to: 46, failure);
        using var container = new ZipFileContainer(stream, "archive.zip", InputLimits.Small);
        using var entry = container.OpenEntry("a.txt");

        // Act
        var ex = Record.Exception(() => entry.ReadByte());

        // Assert
        if (kind <= 2)
        {
            var invalid = Assert.IsType<InvalidDataException>(ex);
            Assert.StartsWith("Zip entry 'a.txt' could not be read (", invalid.Message, StringComparison.Ordinal);
            Assert.Same(failure, invalid.InnerException);
        }
        else
        {
            Assert.Same(failure, ex);
        }
    }

    /// <summary>
    ///     Verifies that an exception raised by the stream while the directory is checked, before the archive reader runs,
    ///     is reported as an invalid archive, that an <see cref="InvalidDataException"/> passes through, and that
    ///     resource exhaustion is never converted.
    /// </summary>
    /// <param name="kind">The exception: 0 argument, 1 not supported, 2 overflow, 3 invalid data, 4 out of memory.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ZipFileContainer_Constructor_PreflightFails_IsTranslated(int kind)
    {
        // Arrange - a small archive: the preflight reads all of it from position 0, which is where this stream fails
        var bytes = CreateStoredZipBytes("a.txt", "hello world");
        var failure = ReadFailure(kind);
        using var stream = new FailingRegionStream(bytes, from: 0, to: 1, failure);

        // Act
        var ex = Record.Exception(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        if (kind <= 2)
        {
            var invalid = Assert.IsType<InvalidDataException>(ex);
            Assert.StartsWith("The zip archive could not be read (", invalid.Message, StringComparison.Ordinal);
            Assert.Same(failure, invalid.InnerException);
        }
        else
        {
            Assert.Same(failure, ex);
        }
    }

    /// <summary>
    ///     Verifies that an exception raised while the entries of the archive are materialized (the reader reads the
    ///     central directory when the entries are first asked for, after the archive has opened) is reported as an
    ///     invalid archive, that an <see cref="InvalidDataException"/> passes through, and that resource exhaustion is
    ///     never converted.
    /// </summary>
    /// <param name="kind">The exception: 0 argument, 1 not supported, 2 overflow, 3 invalid data, 4 out of memory.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ZipFileContainer_Constructor_EntriesFailWhenMaterialized_IsTranslated(int kind)
    {
        // Arrange - a stream that fails only for the larger reads of the central directory (46 to 70), which come
        // after the archive has opened and the preflight has read its four bytes
        var bytes = CreateStoredZipBytes("a.txt", "hello world");
        var failure = ReadFailure(kind);
        using var stream = new FailingRegionStream(bytes, from: 46, to: 70, failure, minCount: 16);

        // Act
        var ex = Record.Exception(() => new ZipFileContainer(stream, "archive.zip", InputLimits.Small));

        // Assert
        if (kind <= 2)
        {
            var invalid = Assert.IsType<InvalidDataException>(ex);
            Assert.StartsWith("The zip archive could not be read (", invalid.Message, StringComparison.Ordinal);
            Assert.Same(failure, invalid.InnerException);
        }
        else
        {
            Assert.Same(failure, ex);
        }
    }

    /// <summary>
    ///     Creates the exception that a stream of a test throws.
    /// </summary>
    /// <param name="kind">0 argument, 1 not supported, 2 overflow, 3 invalid data, 4 out of memory.</param>
    /// <returns>The exception.</returns>
    private static Exception ReadFailure(int kind) => kind switch
    {
        0 => new ArgumentOutOfRangeException(nameof(kind), "Stream length must be non-negative"),
        1 => new NotSupportedException("not supported"),
        2 => new OverflowException("overflow"),
        3 => new InvalidDataException("invalid data"),
        _ => new OutOfMemoryException("memory")
    };

    /// <summary>
    ///     Creates an archive with one stored entry.
    /// </summary>
    /// <param name="name">The name of the entry.</param>
    /// <param name="content">The text of the entry.</param>
    /// <returns>The bytes of the archive.</returns>
    private static byte[] CreateStoredZipBytes(string name, string content)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry(name, CompressionLevel.NoCompression).Open());
            writer.Write(content);
        }

        return stream.ToArray();
    }

    /// <summary>
    ///     A stream that cannot seek and throws when it is read.
    /// </summary>
    /// <param name="failure">The exception to throw.</param>
    private sealed class ThrowingReadStream(Exception failure) : Stream
    {
        /// <summary>
        ///     Gets the exception that every read throws.
        /// </summary>
        public Exception Failure => failure;

        /// <inheritdoc/>
        public override bool CanRead => true;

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
            // Nothing is buffered
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count) => throw failure;

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>
    ///     A seekable stream over bytes that throws when a read starts inside a region, as a stream that fails while the
    ///     data of one entry is read.
    /// </summary>
    /// <param name="bytes">The bytes the stream holds.</param>
    /// <param name="from">The first position of the region.</param>
    /// <param name="to">The position after the region.</param>
    /// <param name="failure">The exception to throw.</param>
    /// <param name="minCount">The smallest read that fails; smaller reads succeed.</param>
    private sealed class FailingRegionStream(byte[] bytes, long from, long to, Exception failure, int minCount = 0) : Stream
    {
        private readonly MemoryStream _inner = new(bytes);

        /// <inheritdoc/>
        public override bool CanRead => true;

        /// <inheritdoc/>
        public override bool CanSeek => true;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length => _inner.Length;

        /// <inheritdoc/>
        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        /// <inheritdoc/>
        public override void Flush()
        {
            // Nothing is buffered
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count) =>
            count >= minCount && _inner.Position >= from && _inner.Position < to
                ? throw failure
                : _inner.Read(buffer, offset, count);

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///     Creates an archive with one stored entry, <c>inner.zip</c>, whose local and central headers claim a length.
    /// </summary>
    /// <param name="content">The bytes of the entry.</param>
    /// <param name="claimed">The uncompressed size to claim in both headers.</param>
    /// <returns>The bytes of the archive.</returns>
    private static byte[] StoreInOuterArchive(byte[] content, uint claimed)
    {
        using var stream = new MemoryStream();
        using (var outer = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = outer.CreateEntry("inner.zip", CompressionLevel.NoCompression).Open();
            entry.Write(content);
        }

        // The one local header is at the start; the one central directory header is the last signature of its kind
        // (the entry content can hold signatures of its own, which are not touched)
        var bytes = stream.ToArray();
        var central = bytes.AsSpan().LastIndexOf(new byte[] { 0x50, 0x4B, 0x01, 0x02 });
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(22), claimed);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(central + 24), claimed);
        return bytes;
    }

    /// <summary>
    ///     Creates bytes that are not an archive, from a fixed seed.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    /// <returns>The bytes.</returns>
    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        new Random(4711).NextBytes(bytes);
        return bytes;
    }

    /// <summary>
    ///     A seekable stream whose <see cref="Seek"/> refuses with an <see cref="ArgumentOutOfRangeException"/>, as a
    ///     memory stream does for an offset beyond 2 GiB, while reading and positioning by <see cref="Position"/> work.
    /// </summary>
    /// <param name="bytes">The bytes the stream holds.</param>
    private sealed class SeekRefusingStream(byte[] bytes) : Stream
    {
        private readonly MemoryStream _inner = new(bytes);

        /// <inheritdoc/>
        public override bool CanRead => true;

        /// <inheritdoc/>
        public override bool CanSeek => true;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length => _inner.Length;

        /// <inheritdoc/>
        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        /// <inheritdoc/>
        public override void Flush()
        {
            // Nothing is buffered
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) =>
            throw new ArgumentOutOfRangeException(nameof(offset), "Stream length must be non-negative and less than the maximum array length");

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///     Creates incompressible text of the given length, so that an archive holding it is about as large as the text.
    /// </summary>
    /// <param name="length">The number of characters.</param>
    /// <returns>Pseudo-random letters from a fixed seed.</returns>
    private static string RandomText(int length)
    {
        var random = new Random(12345);
        return string.Create(length, random, static (span, rng) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = (char)('a' + rng.Next(26));
            }
        });
    }

    /// <summary>
    ///     Rewrites the uncompressed-size field of every local and central directory header of an archive that was
    ///     created in memory, to simulate a header that lies about the size of the entry.
    /// </summary>
    /// <param name="archive">The archive bytes, changed in place.</param>
    /// <param name="claimed">The size to claim.</param>
    private static void PatchUncompressedSize(byte[] archive, int claimed)
    {
        // The signatures of a local file header and a central directory header, and where each keeps the size
        byte[] local = [0x50, 0x4B, 0x03, 0x04];
        byte[] central = [0x50, 0x4B, 0x01, 0x02];
        var span = archive.AsSpan();
        var patched = 0;
        for (var i = 0; i + 4 <= archive.Length; i++)
        {
            var offset = -1;
            if (span.Slice(i, 4).SequenceEqual(local))
            {
                offset = 22;
            }
            else if (span.Slice(i, 4).SequenceEqual(central))
            {
                offset = 24;
            }

            if (offset > 0)
            {
                BitConverter.TryWriteBytes(span.Slice(i + offset, 4), claimed);
                patched++;
            }
        }

        // Both headers of the one entry must have been found, or the test would pass without a lie
        Assert.Equal(2, patched);
    }

    /// <summary>
    ///     A readable stream over bytes that cannot seek, like the stream of a compressed archive entry.
    /// </summary>
    /// <param name="bytes">The bytes the stream holds.</param>
    private sealed class NonSeekableStream(byte[] bytes) : Stream
    {
        private readonly MemoryStream _inner = new(bytes);

        /// <inheritdoc/>
        public override bool CanRead => true;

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
            // Nothing is buffered
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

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
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    // ---------------------------------------------------------------------------
    // DirectoryFileContainer null-input tests
    // ---------------------------------------------------------------------------

    /// <summary>
    ///     Verifies that the constructor rejects a null base path.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_Constructor_NullBasePath_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new DirectoryFileContainer(null!));
    }

    /// <summary>
    ///     Verifies that OpenEntry rejects a null entry path.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_OpenEntry_NullEntryPath_ThrowsArgumentNullException()
    {
        using var tempDir = new TemporaryDirectory();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        Assert.Throws<ArgumentNullException>(() => container.OpenEntry(null!));
    }

    /// <summary>
    ///     Verifies that GetEntrySize rejects a null entry path.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetEntrySize_NullEntryPath_ThrowsArgumentNullException()
    {
        using var tempDir = new TemporaryDirectory();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        Assert.Throws<ArgumentNullException>(() => container.GetEntrySize(null!));
    }

    /// <summary>
    ///     Verifies that GetDisplayPath rejects a null entry path.
    /// </summary>
    [Fact]
    public void DirectoryFileContainer_GetDisplayPath_NullEntryPath_ThrowsArgumentNullException()
    {
        using var tempDir = new TemporaryDirectory();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        Assert.Throws<ArgumentNullException>(() => container.GetDisplayPath(null!));
    }
}
