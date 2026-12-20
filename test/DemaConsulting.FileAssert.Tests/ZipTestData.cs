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

namespace DemaConsulting.FileAssert.Tests;

/// <summary>
///     Test data helper that builds zip archives in memory, including archives whose end record announces
///     counts or sizes that differ from the real content.
/// </summary>
internal static class ZipTestData
{
    /// <summary>
    ///     Creates a zip archive byte array in memory containing the specified entries.
    /// </summary>
    /// <param name="entries">Entry name/content pairs.</param>
    /// <returns>A byte array containing the zip archive.</returns>
    public static byte[] CreateZipBytes(IEnumerable<(string name, string content)> entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = zip.CreateEntry(name);
                using var w = new StreamWriter(entry.Open());
                w.Write(content);
            }
        }

        return ms.ToArray();
    }

    /// <summary>
    ///     Finds the end-of-central-directory record of an archive.
    /// </summary>
    /// <param name="zip">The archive bytes.</param>
    /// <returns>The offset of the record.</returns>
    public static int FindEndRecord(byte[] zip) => zip.AsSpan().LastIndexOf<byte>([0x50, 0x4B, 0x05, 0x06]);

    /// <summary>
    ///     Converts an archive to ZIP64 by adding the ZIP64 end record and locator and replacing the counts of the
    ///     ordinary end record with their placeholders.
    /// </summary>
    /// <param name="zip">The archive bytes.</param>
    /// <param name="entries">The entry count to announce, or null for the real count.</param>
    /// <param name="size">The directory size to announce, or null for the real size.</param>
    /// <returns>The ZIP64 archive bytes.</returns>
    public static byte[] ToZip64(byte[] zip, ulong? entries, ulong? size)
    {
        var end = FindEndRecord(zip);
        var realEntries = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(end + 10));
        var realSize = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(end + 12));
        var realOffset = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(end + 16));

        // The ZIP64 end record, then its locator, then the ordinary end record with placeholders
        var result = new byte[end + 56 + 20 + (zip.Length - end)];
        zip.AsSpan(0, end).CopyTo(result);
        var wide = result.AsSpan(end, 56);
        BinaryPrimitives.WriteUInt32LittleEndian(wide, 0x06064b50);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[4..], 44);
        BinaryPrimitives.WriteUInt16LittleEndian(wide[12..], 45);
        BinaryPrimitives.WriteUInt16LittleEndian(wide[14..], 45);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[24..], entries ?? realEntries);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[32..], entries ?? realEntries);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[40..], size ?? realSize);
        BinaryPrimitives.WriteUInt64LittleEndian(wide[48..], realOffset);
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
}
