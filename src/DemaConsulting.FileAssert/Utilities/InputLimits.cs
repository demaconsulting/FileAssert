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
using System.Text;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     The fixed resource limits that protect a run from files that are far larger, deeper, or more expanded than
///     any real file, and the bounded-read helpers that enforce them.
/// </summary>
/// <remarks>
///     A file under test may come from a source that is not trusted (a downloaded archive, a build artifact of
///     another party), and a parser turns a small input into a very large in-memory structure. The limits make that
///     a clean failure of one file instead of an exhausted machine. They are <b>fixed</b>: the defaults are constants
///     of the tool, documented in the user guide, and no configuration key or option changes them, so a configuration
///     cannot disable the protection. The values are properties (with <c>init</c> setters) only so that tests and the
///     fuzz harness can inject small values and never need a multi-gigabyte input; production code uses
///     <see cref="Default"/> only.
///     <para>
///         Every limit is enforced on the bytes actually read (see <see cref="OpenBounded"/>), never on a size
///         that a file or an archive header claims, because a header can lie. A limit that is exceeded throws an
///         <see cref="InputLimitException"/> (an <see cref="IOException"/>) whose message names the limit
///         and its value, so the per-file failure handling reports it; nothing is ever truncated silently.
///     </para>
///     Instances are immutable after initialization and safe for concurrent use.
/// </remarks>
internal sealed record InputLimits
{
    /// <summary>
    ///     The number of bytes in one MiB.
    /// </summary>
    private const long MiB = 1024 * 1024;

    /// <summary>
    ///     The number of bytes in one GiB.
    /// </summary>
    private const long GiB = 1024 * MiB;

    /// <summary>
    ///     Gets the largest number of bytes read for the content of a <c>text:</c> or <c>json:</c> check (64 MiB by
    ///     default).
    /// </summary>
    /// <remarks>
    ///     Text becomes one string and JSON a compact document (about twice the input), and no configuration, log, or
    ///     report that is asserted in practice comes near this size.
    /// </remarks>
    public long MaxContentBytes { get; init; } = 64 * MiB;

    /// <summary>
    ///     Gets the largest number of bytes read for the content of an <c>xml:</c>, <c>html:</c>, or <c>yaml:</c>
    ///     check (16 MiB by default).
    /// </summary>
    /// <remarks>
    ///     These parsers build object trees that are ten to a hundred times larger than the input, so the limit is
    ///     lower than <see cref="MaxContentBytes"/>.
    /// </remarks>
    public long MaxDocumentBytes { get; init; } = 16 * MiB;

    /// <summary>
    ///     Gets the largest number of bytes buffered in memory for a zip archive stored inside another archive (256
    ///     MiB by default).
    /// </summary>
    /// <remarks>
    ///     Applies only when the entry stream of the enclosing archive cannot seek, so the nested archive must be
    ///     copied into memory to be read; only the nested archive's own (compressed) bytes are buffered.
    /// </remarks>
    public long MaxNestedArchiveBytes { get; init; } = 256 * MiB;

    /// <summary>
    ///     Gets the largest number of bytes buffered in memory for a PDF file under test, whether it is a file on disk
    ///     or an entry of a zip archive (256 MiB by default).
    /// </summary>
    /// <remarks>
    ///     The PDF reader needs the whole file in memory, and the signature checks read the file a second time, so
    ///     the file is read into memory through <see cref="OpenBounded"/> before PdfKit sees it. Real documents,
    ///     including scanned ones, stay well below the limit.
    /// </remarks>
    public long MaxPdfBytes { get; init; } = 256 * MiB;

    /// <summary>
    ///     Gets the largest total number of bytes that may be read from the entries of one zip archive (8 GiB by
    ///     default).
    /// </summary>
    /// <remarks>
    ///     This is the zip-bomb budget. It is charged by the bytes read through the entry streams, never by the sizes
    ///     that the archive headers claim.
    /// </remarks>
    public long MaxArchiveExpandedBytes { get; init; } = 8 * GiB;

    /// <summary>
    ///     Gets the largest number of entries a zip archive may hold (500,000 by default).
    /// </summary>
    /// <remarks>
    ///     The archive reader parses the whole central directory when it opens the archive, so the count that the
    ///     end record announces is checked before the reader runs (see <see cref="MaxArchiveDirectoryBytes"/>), and
    ///     the count of the opened archive is checked again.
    /// </remarks>
    public int MaxArchiveEntries { get; init; } = 500_000;

    /// <summary>
    ///     Gets the largest size in bytes that the end record of a zip archive may announce for its central directory
    ///     (128 MiB by default).
    /// </summary>
    /// <remarks>
    ///     A directory entry takes 46 bytes plus its name, extra data, and comment, so 500,000 entries with long
    ///     names fit with room to spare. The cap bounds the memory the archive reader uses for a directory whose
    ///     real entry count differs from the count the end record announces.
    /// </remarks>
    public long MaxArchiveDirectoryBytes { get; init; } = 128 * MiB;

    /// <summary>
    ///     Gets the deepest element nesting accepted in an XML or HTML document (1,000 levels by default).
    /// </summary>
    /// <remarks>
    ///     The cost of building and querying the document grows quadratically with the nesting, and no real document
    ///     nests this deep.
    /// </remarks>
    public int MaxNestingDepth { get; init; } = 1_000;

    /// <summary>
    ///     Gets the limits every run uses.
    /// </summary>
    public static InputLimits Default { get; } = new();

    /// <summary>
    ///     Gets small limits for tests that must exceed a limit without a large input.
    /// </summary>
    /// <remarks>
    ///     1 KiB of text, JSON, XML, HTML, or YAML content; 8 KiB for a PDF file; 4 KiB for a nested archive; 16 KiB
    ///     expanded, 8 entries, and 2 KiB of central directory for an archive; a nesting depth of 5.
    /// </remarks>
    public static InputLimits Small { get; } = new()
    {
        MaxContentBytes = 1024,
        MaxDocumentBytes = 1024,
        MaxPdfBytes = 8 * 1024,
        MaxNestedArchiveBytes = 4 * 1024,
        MaxArchiveExpandedBytes = 16 * 1024,
        MaxArchiveEntries = 8,
        MaxArchiveDirectoryBytes = 2 * 1024,
        MaxNestingDepth = 5
    };

    /// <summary>
    ///     Gets the limits the fuzz harness uses, small enough that a fuzzing run stays fast and its memory stays low.
    /// </summary>
    /// <remarks>
    ///     1 MiB of content, document, or nested archive; 4 MiB for a PDF file; 16 MiB expanded, 10,000 entries, and
    ///     4 MiB of central directory for an archive; the default nesting depth, which is already cheap.
    /// </remarks>
    public static InputLimits Fuzz { get; } = new()
    {
        MaxContentBytes = MiB,
        MaxDocumentBytes = MiB,
        MaxPdfBytes = 4 * MiB,
        MaxNestedArchiveBytes = MiB,
        MaxArchiveExpandedBytes = 16 * MiB,
        MaxArchiveEntries = 10_000,
        MaxArchiveDirectoryBytes = 4 * MiB
    };

    /// <summary>
    ///     Determines whether an exception reports that the process ran out of a resource that makes continuing to
    ///     parse unsafe or meaningless: memory or execution stack.
    /// </summary>
    /// <remarks>
    ///     A parser-specific catch that turns "anything the parser throws" into an ordinary parse failure must not
    ///     include these: they say that FileAssert (or a library it uses) used too much of a resource for a file, which
    ///     is a defect to be seen, not a problem with the data. Such a catch excludes them with
    ///     <c>when (!InputLimits.IsResourceFatal(ex))</c>, so they reach the safety net of
    ///     <c>FileAssertFile</c>, which still contains them to the one file but reports them as unexpected (through
    ///     <see cref="Cli.IContext.WriteUnexpectedError"/>), and the fuzz harness treats them as a crash. Pure function.
    ///     <see cref="StackOverflowException"/> and <see cref="AccessViolationException"/> cannot normally be caught
    ///     and are listed so that a type that is raised explicitly is treated alike.
    /// </remarks>
    /// <param name="ex">The exception. Must not be null.</param>
    /// <returns>True for out-of-memory, insufficient-stack, stack-overflow, and access-violation exceptions.</returns>
    public static bool IsResourceFatal(Exception ex) =>
        ex is OutOfMemoryException or InsufficientExecutionStackException or StackOverflowException or AccessViolationException;

    /// <summary>
    ///     Reads a stream to its end into memory, failing as soon as it holds more than the given number of bytes.
    /// </summary>
    /// <remarks>
    ///     The bytes are counted as they are read, so a stream whose length is unknown or wrong cannot exceed the
    ///     limit. The caller keeps ownership of <paramref name="stream"/> and disposes it.
    /// </remarks>
    /// <param name="stream">The stream to read. Must be readable and not null.</param>
    /// <param name="max">The largest number of bytes accepted. Must not be negative.</param>
    /// <param name="what">What is being read, used in the message of the exception (for example "XML content").</param>
    /// <returns>All bytes of the stream.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="what"/> is null.</exception>
    /// <exception cref="InputLimitException">Thrown when the stream holds more than <paramref name="max"/> bytes.</exception>
    /// <exception cref="IOException">Thrown when the stream cannot be read.</exception>
    public static byte[] ReadAllBytes(Stream stream, long max, string what)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(what);

        // Copy through the bounded stream, never sizing the buffer from a length the source reports
        using var bounded = new BoundedReadStream(stream, new ReadBudget(max, what), leaveOpen: true);
        using var buffer = new MemoryStream();
        bounded.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    ///     Opens a text reader over a stream that fails as soon as the stream holds more than the given number of
    ///     bytes.
    /// </summary>
    /// <remarks>
    ///     The reader detects a byte order mark and otherwise decodes UTF-8 (or the given encoding), as a plain
    ///     <see cref="StreamReader"/> does, so replacing a plain reader keeps the text the same. The limit is
    ///     enforced while the reader consumes the stream: the exception is thrown from the read call that passes the
    ///     limit. Disposing the reader leaves <paramref name="stream"/> open; the caller disposes it.
    /// </remarks>
    /// <param name="stream">The stream to read. Must be readable and not null.</param>
    /// <param name="max">The largest number of bytes accepted. Must not be negative.</param>
    /// <param name="what">What is being read, used in the message of the exception (for example "text content").</param>
    /// <param name="encoding">The encoding used when no byte order mark is found, or null for UTF-8.</param>
    /// <returns>A reader over the bounded stream.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="what"/> is null.</exception>
    public static StreamReader OpenReader(Stream stream, long max, string what, Encoding? encoding = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(what);

        return new StreamReader(OpenBounded(stream, max, what), encoding ?? Encoding.UTF8);
    }

    /// <summary>
    ///     Wraps a stream so that reading more than the given number of bytes from it throws.
    /// </summary>
    /// <remarks>
    ///     Disposing the returned stream leaves <paramref name="stream"/> open; the caller disposes it. The wrapper
    ///     forwards seeking when the source can seek, so a consumer that needs a seekable stream still gets one.
    /// </remarks>
    /// <param name="stream">The stream to wrap. Must be readable and not null.</param>
    /// <param name="max">The largest number of bytes accepted. Must not be negative.</param>
    /// <param name="what">What is being read, used in the message of the exception.</param>
    /// <returns>The bounded stream.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="what"/> is null.</exception>
    public static Stream OpenBounded(Stream stream, long max, string what)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(what);

        return new BoundedReadStream(stream, new ReadBudget(max, what), leaveOpen: true);
    }

    /// <summary>
    ///     Creates the exception for an element nesting deeper than the limit.
    /// </summary>
    /// <param name="max">The deepest nesting accepted.</param>
    /// <param name="what">What was nested too deeply, used in the message (for example "an XML document").</param>
    /// <returns>The exception to throw.</returns>
    public static InputLimitException NestingExceeded(int max, string what) =>
        new($"{what} is nested deeper than the fixed limit of {max.ToString("N0", CultureInfo.InvariantCulture)} levels");

    /// <summary>
    ///     Counts the bytes read from the streams that share it and fails when the total passes a limit.
    /// </summary>
    /// <remarks>
    ///     One budget serves every entry stream of one archive, so the limit holds for the archive as a whole. Not
    ///     safe for concurrent use; the entries of an archive are read one after the other.
    /// </remarks>
    /// <param name="max">The largest total number of bytes accepted. Must not be negative.</param>
    /// <param name="what">What is being counted, used in the message of the exception.</param>
    internal sealed class ReadBudget(long max, string what)
    {
        /// <summary>
        ///     The number of bytes read so far.
        /// </summary>
        private long _used;

        /// <summary>
        ///     Gets the number of bytes that may still be read before the limit is passed.
        /// </summary>
        public long Remaining => Math.Max(0, max - _used);

        /// <summary>
        ///     Records bytes that were read and fails when the total passes the limit.
        /// </summary>
        /// <param name="count">The number of bytes read. Must not be negative.</param>
        /// <exception cref="InputLimitException">Thrown when the total number of bytes read exceeds the limit.</exception>
        public void Charge(int count)
        {
            // Add to the running total first so that every later read of an exceeded budget fails as well
            _used += count;
            if (_used > max)
            {
                throw new InputLimitException(
                    $"{what} exceeds the fixed limit of {max.ToString("N0", CultureInfo.InvariantCulture)} bytes");
            }
        }
    }

    /// <summary>
    ///     A read-only stream that charges the bytes read through it to a <see cref="ReadBudget"/>.
    /// </summary>
    /// <remarks>
    ///     A read is never given more than one byte beyond the remaining budget, so the stream never hands a caller
    ///     more than the limit allows and detects an over-long source with a single extra byte instead of reading it
    ///     all. Seeking is forwarded when the source can seek (a re-read is charged again, which keeps the budget a
    ///     bound on the work done); a stream that does not seek stays non-seekable, so a consumer that must buffer
    ///     it (a nested archive) buffers through this wrapper and is bounded. A <em>forward-only</em> wrapper never
    ///     seeks, whatever the source does: the entry streams of an archive use it, because the length and the
    ///     position that the stream of an archive entry reports can come from the archive (a crafted header can
    ///     claim any size, and a reader may report it as the length), so a consumer must never size, seek, or check
    ///     anything from them and instead reads the bytes (through the budget) and counts what it gets.
    /// </remarks>
    /// <param name="inner">The wrapped stream.</param>
    /// <param name="budget">The budget the bytes read are charged to.</param>
    /// <param name="leaveOpen">Whether disposing this stream leaves <paramref name="inner"/> open.</param>
    /// <param name="forwardOnly">
    ///     True to hide the seeking, the length, and the position of <paramref name="inner"/>: <see cref="CanSeek"/>
    ///     is false and the members that need a seekable stream throw <see cref="NotSupportedException"/>.
    /// </param>
    internal sealed class BoundedReadStream(
        Stream inner, ReadBudget budget, bool leaveOpen = false, bool forwardOnly = false) : Stream
    {
        /// <inheritdoc/>
        public override bool CanRead => inner.CanRead;

        /// <inheritdoc/>
        public override bool CanSeek => !forwardOnly && inner.CanSeek;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length => forwardOnly ? throw new NotSupportedException() : inner.Length;

        /// <inheritdoc/>
        public override long Position
        {
            get => forwardOnly ? throw new NotSupportedException() : inner.Position;
            set
            {
                if (forwardOnly)
                {
                    throw new NotSupportedException();
                }

                inner.Position = value;
            }
        }

        /// <inheritdoc/>
        public override void Flush()
        {
            // Read-only: nothing is buffered for writing
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));

        /// <inheritdoc/>
        public override int Read(Span<byte> buffer)
        {
            // Ask for at most one byte more than the budget allows, so that an over-long source is detected
            // without reading it all
            var remaining = budget.Remaining;
            var allowed = remaining >= buffer.Length ? buffer.Length : (int)remaining + 1;
            var read = inner.Read(buffer[..allowed]);
            budget.Charge(read);
            return read;
        }

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) =>
            forwardOnly ? throw new NotSupportedException() : inner.Seek(offset, origin);

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            // Release the wrapped stream with this one unless the caller keeps ownership of it
            if (disposing && !leaveOpen)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}

/// <summary>
///     The exception thrown when an input is larger, deeper, or more expanded than a fixed limit of
///     <see cref="InputLimits"/> allows.
/// </summary>
/// <remarks>
///     It derives from <see cref="IOException"/> (the framework's <see cref="InvalidDataException"/> is sealed and
///     cannot be a base class), so the handlers that already keep a failed read to the one file or archive that raised
///     it (the safety net of <c>FileAssertFile</c>, <c>Program.IsExpectedError</c>) treat a limit as an expected
///     failure. The file-type assert units catch it ahead of their plain I/O handlers so that the message, which names
///     the limit and its value, reaches the user. The message never contains file content.
/// </remarks>
/// <param name="message">The message that names the limit and its value.</param>
internal sealed class InputLimitException(string message) : IOException(message);
