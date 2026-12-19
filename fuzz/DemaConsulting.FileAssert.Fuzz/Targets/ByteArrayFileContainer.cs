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

using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     An <see cref="IFileContainer"/> over named byte arrays held in memory.
/// </summary>
/// <remarks>
///     The fuzz targets use it to hand the bytes of one fuzz input to the real assert units as if they were a file
///     of a directory, without touching the file system, so an input reproduces identically on every machine.
///     Every <see cref="OpenEntry"/> returns a new read-only stream over a private copy of the bytes.
/// </remarks>
internal sealed class ByteArrayFileContainer : IFileContainer
{
    /// <summary>
    ///     The entries, by name, in the order they were added.
    /// </summary>
    private readonly List<KeyValuePair<string, byte[]>> _entries;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ByteArrayFileContainer"/> class with one entry.
    /// </summary>
    /// <param name="name">The relative forward-slash name of the entry.</param>
    /// <param name="data">The content of the entry; copied.</param>
    internal ByteArrayFileContainer(string name, ReadOnlySpan<byte> data)
    {
        _entries = [new KeyValuePair<string, byte[]>(name, data.ToArray())];
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ByteArrayFileContainer"/> class with several empty entries.
    /// </summary>
    /// <param name="names">The relative forward-slash names of the entries, each with no content.</param>
    internal ByteArrayFileContainer(IEnumerable<string> names)
    {
        _entries = [.. names.Select(name => new KeyValuePair<string, byte[]>(name, []))];
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetEntries() => [.. _entries.Select(entry => entry.Key)];

    /// <inheritdoc />
    public Stream OpenEntry(string entryPath) => new MemoryStream(Find(entryPath), writable: false);

    /// <inheritdoc />
    public long GetEntrySize(string entryPath) => Find(entryPath).Length;

    /// <inheritdoc />
    public string GetDisplayPath(string entryPath) => entryPath;

    /// <summary>
    ///     Finds the content of an entry.
    /// </summary>
    /// <param name="entryPath">The name of the entry.</param>
    /// <returns>The content of the entry.</returns>
    /// <exception cref="FileNotFoundException">Thrown when no entry has that name.</exception>
    private byte[] Find(string entryPath)
    {
        var found = _entries.FirstOrDefault(entry => entry.Key == entryPath);
        return found.Value ?? throw new FileNotFoundException($"No entry '{entryPath}'", entryPath);
    }
}
