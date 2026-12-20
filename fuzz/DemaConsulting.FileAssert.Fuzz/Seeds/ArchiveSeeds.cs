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
using System.Text;

namespace DemaConsulting.FileAssert.Fuzz.Seeds;

/// <summary>
///     Builds the seeds of the zip target with the .NET zip writer.
/// </summary>
/// <remarks>
///     The seeds hold entries of every content type the fixed zip configuration checks, a nested archive, an
///     archive that stores one name twice, and an archive of stored (uncompressed) entries, so the fuzzer starts
///     with every branch of the entry loop and the nested-archive path reachable.
/// </remarks>
internal static class ArchiveSeeds
{
    /// <summary>
    ///     Creates the zip seeds.
    /// </summary>
    /// <returns>The seeds.</returns>
    internal static IEnumerable<SeedGenerator.Seed> All()
    {
        (string Name, byte[] Data)[] content =
        [
            Entry("readme.txt", "Hello a world, version v12\n"),
            Entry("data/doc.xml", "<root><a id=\"1\">x</a></root>"),
            Entry("data/doc.json", "{\"a\":{\"b\":1}}"),
            Entry("data/doc.yaml", "a:\n  b: 1\n"),
            Entry("web/index.html", "<html><body><a href=\"x\">x</a></body></html>")
        ];

        var inner = Zip(content.Take(2), CompressionLevel.Optimal);
        yield return Seed("documents", Zip(content, CompressionLevel.Optimal));
        yield return Seed("stored", Zip(content, CompressionLevel.NoCompression));
        yield return Seed("nested", Zip([("inner.zip", inner), Entry("top.txt", "a top level text")], CompressionLevel.Optimal));
        yield return Seed("duplicate-names", Zip([Entry("same.txt", "first a"), Entry("same.txt", "second a")], CompressionLevel.Optimal));
        yield return Seed("folders", Zip([Entry("dir/", string.Empty), Entry("dir/sub/", string.Empty), Entry("dir/sub/deep.txt", "a deep file")], CompressionLevel.Optimal));
        yield return Seed("empty", Zip([], CompressionLevel.Optimal));
        yield return Seed("zip64", ToZip64(Zip(content.Take(2), CompressionLevel.Optimal)));
    }

    /// <summary>
    ///     Converts an archive to the ZIP64 layout: a ZIP64 end record and locator are added before the ordinary end
    ///     record, whose counts become the "see ZIP64" placeholders, so the fuzzer starts with the ZIP64 branches of the
    ///     end-record check reachable.
    /// </summary>
    /// <param name="zip">The archive bytes.</param>
    /// <returns>The ZIP64 archive bytes.</returns>
    private static byte[] ToZip64(byte[] zip)
    {
        // The ordinary end record is the last one; the archive has no comment
        var end = zip.AsSpan().LastIndexOf<byte>([0x50, 0x4B, 0x05, 0x06]);
        var entries = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(end + 10));
        var size = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(end + 12));
        var offset = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(end + 16));

        // The ZIP64 end record (56 bytes), its locator (20 bytes), then the ordinary end record
        var result = new byte[zip.Length + 76];
        zip.AsSpan(0, end).CopyTo(result);
        var wide = result.AsSpan(end, 56);
        BinaryPrimitives.WriteUInt32LittleEndian(wide, 0x06064b50);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[4..], 44);
        BinaryPrimitives.WriteUInt16LittleEndian(wide[12..], 45);
        BinaryPrimitives.WriteUInt16LittleEndian(wide[14..], 45);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[24..], entries);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[32..], entries);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[40..], size);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[48..], offset);
        var locator = result.AsSpan(end + 56, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(locator, 0x07064b50);
        BinaryPrimitives.WriteUInt64LittleEndian(locator[8..], (ulong)end);
        BinaryPrimitives.WriteUInt32LittleEndian(locator[16..], 1);
        zip.AsSpan(end).CopyTo(result.AsSpan(end + 76));
        var newEnd = end + 76;
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(newEnd + 8), ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(newEnd + 10), ushort.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(newEnd + 12), uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(newEnd + 16), uint.MaxValue);
        return result;
    }

    /// <summary>
    ///     Creates a seed.
    /// </summary>
    /// <param name="name">The file name without the extension.</param>
    /// <param name="data">The bytes of the archive.</param>
    /// <returns>The seed.</returns>
    private static SeedGenerator.Seed Seed(string name, byte[] data) => new("zip", name, data);

    /// <summary>
    ///     Creates an archive entry from text.
    /// </summary>
    /// <param name="name">The name of the entry; a name ending in a slash is a folder.</param>
    /// <param name="text">The text of the entry, stored as UTF-8.</param>
    /// <returns>The entry.</returns>
    private static (string Name, byte[] Data) Entry(string name, string text) => (name, Encoding.UTF8.GetBytes(text));

    /// <summary>
    ///     Builds an archive of byte entries.
    /// </summary>
    /// <param name="entries">The entries: a name (a name ending in a slash is a folder) and its content.</param>
    /// <param name="level">The compression level.</param>
    /// <returns>The bytes of the archive.</returns>
    private static byte[] Zip(IEnumerable<(string Name, byte[] Data)> entries, CompressionLevel level)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data) in entries)
            {
                var entry = archive.CreateEntry(name, level);

                // A folder entry has no content
                if (data.Length > 0)
                {
                    using var entryStream = entry.Open();
                    entryStream.Write(data);
                }
            }
        }

        return stream.ToArray();
    }
}
