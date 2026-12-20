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

namespace DemaConsulting.FileAssert.Tests.Utilities;

/// <summary>
///     Unit tests for the <see cref="InputLimits"/> class and the bounded-read helpers it provides.
/// </summary>
[Collection("Sequential")]
public sealed class InputLimitsTests
{
    /// <summary>
    ///     Verifies that the default limits have the documented fixed values.
    /// </summary>
    [Fact]
    public void InputLimits_Default_HasDocumentedValues()
    {
        // Arrange / Act
        var limits = InputLimits.Default;

        // Assert - the values of the user guide, which no configuration can change
        Assert.Equal(64L * 1024 * 1024, limits.MaxContentBytes);
        Assert.Equal(16L * 1024 * 1024, limits.MaxDocumentBytes);
        Assert.Equal(256L * 1024 * 1024, limits.MaxNestedArchiveBytes);
        Assert.Equal(256L * 1024 * 1024, limits.MaxPdfBytes);
        Assert.Equal(268_435_456L, limits.MaxPdfBytes);
        Assert.Equal(8L * 1024 * 1024 * 1024, limits.MaxArchiveExpandedBytes);
        Assert.Equal(500_000, limits.MaxArchiveEntries);
        Assert.Equal(128L * 1024 * 1024, limits.MaxArchiveDirectoryBytes);
        Assert.Equal(1_000, limits.MaxNestingDepth);
    }

    /// <summary>
    ///     Verifies that the small and fuzz profiles have their documented values, so that tests and the harness never
    ///     need a large input, and that every profile size limit is below the default (the fuzz profile keeps the
    ///     default nesting depth).
    /// </summary>
    [Fact]
    public void InputLimits_SmallAndFuzzProfiles_HaveDocumentedValues()
    {
        // Arrange / Act
        var small = InputLimits.Small;
        var fuzz = InputLimits.Fuzz;

        // Assert - every value of the small profile
        Assert.Equal(1024, small.MaxContentBytes);
        Assert.Equal(1024, small.MaxDocumentBytes);
        Assert.Equal(8 * 1024, small.MaxPdfBytes);
        Assert.Equal(4 * 1024, small.MaxNestedArchiveBytes);
        Assert.Equal(16 * 1024, small.MaxArchiveExpandedBytes);
        Assert.Equal(8, small.MaxArchiveEntries);
        Assert.Equal(2 * 1024, small.MaxArchiveDirectoryBytes);
        Assert.Equal(5, small.MaxNestingDepth);

        // Assert - every value of the fuzz profile, whose nesting depth is the default
        Assert.Equal(1024 * 1024, fuzz.MaxContentBytes);
        Assert.Equal(1024 * 1024, fuzz.MaxDocumentBytes);
        Assert.Equal(4L * 1024 * 1024, fuzz.MaxPdfBytes);
        Assert.Equal(1024 * 1024, fuzz.MaxNestedArchiveBytes);
        Assert.Equal(16L * 1024 * 1024, fuzz.MaxArchiveExpandedBytes);
        Assert.Equal(10_000, fuzz.MaxArchiveEntries);
        Assert.Equal(4L * 1024 * 1024, fuzz.MaxArchiveDirectoryBytes);
        Assert.Equal(InputLimits.Default.MaxNestingDepth, fuzz.MaxNestingDepth);

        // Assert - every size and count limit of both profiles is below the default
        Assert.All(
            new[] { small, fuzz },
            limits =>
            {
                Assert.True(limits.MaxContentBytes < InputLimits.Default.MaxContentBytes);
                Assert.True(limits.MaxDocumentBytes < InputLimits.Default.MaxDocumentBytes);
                Assert.True(limits.MaxPdfBytes < InputLimits.Default.MaxPdfBytes);
                Assert.True(limits.MaxNestedArchiveBytes < InputLimits.Default.MaxNestedArchiveBytes);
                Assert.True(limits.MaxArchiveExpandedBytes < InputLimits.Default.MaxArchiveExpandedBytes);
                Assert.True(limits.MaxArchiveEntries < InputLimits.Default.MaxArchiveEntries);
                Assert.True(limits.MaxArchiveDirectoryBytes < InputLimits.Default.MaxArchiveDirectoryBytes);
            });
    }

    /// <summary>
    ///     Verifies that only resource-exhaustion exceptions are classified as fatal for the parser catches.
    /// </summary>
    [Fact]
    public void InputLimits_IsResourceFatal_ClassifiesExceptions()
    {
        // Act and Assert - exhaustion is fatal (including a derived type); data and I/O problems are not
        Assert.True(InputLimits.IsResourceFatal(new OutOfMemoryException()));
        Assert.True(InputLimits.IsResourceFatal(new InsufficientMemoryException()));
        Assert.True(InputLimits.IsResourceFatal(new InsufficientExecutionStackException()));
        Assert.True(InputLimits.IsResourceFatal(new StackOverflowException()));
        Assert.True(InputLimits.IsResourceFatal(new AccessViolationException()));
        Assert.False(InputLimits.IsResourceFatal(new InvalidOperationException()));
        Assert.False(InputLimits.IsResourceFatal(new IOException()));
        Assert.False(InputLimits.IsResourceFatal(new Exception()));
    }

    /// <summary>
    ///     Verifies that a stream of exactly the limit is read completely.
    /// </summary>
    [Fact]
    public void InputLimits_ReadAllBytes_ExactlyAtLimit_Succeeds()
    {
        // Arrange - ten bytes and a limit of ten
        using var stream = new MemoryStream(new byte[10]);

        // Act
        var bytes = InputLimits.ReadAllBytes(stream, 10, "The test data");

        // Assert - nothing is lost at the boundary
        Assert.Equal(10, bytes.Length);
    }

    /// <summary>
    ///     Verifies that a stream one byte over the limit fails, naming what was read and the limit.
    /// </summary>
    [Fact]
    public void InputLimits_ReadAllBytes_OneOverLimit_ThrowsInputLimitException()
    {
        // Arrange - eleven bytes and a limit of ten
        using var stream = new MemoryStream(new byte[11]);

        // Act
        var ex = Assert.Throws<InputLimitException>(() => InputLimits.ReadAllBytes(stream, 10, "The test data"));

        // Assert - the message names what exceeded the limit and the value of the limit
        Assert.Equal("The test data exceeds the fixed limit of 10 bytes", ex.Message);
    }

    /// <summary>
    ///     Verifies that the limit message formats a large limit with thousands separators that do not depend on the
    ///     current culture.
    /// </summary>
    [Fact]
    public void InputLimits_ReadBudget_LargeLimit_MessageUsesInvariantSeparators()
    {
        // Arrange - a budget that is exceeded at once
        var budget = new InputLimits.ReadBudget(67_108_864, "The text content");

        // Act
        var ex = Assert.Throws<InputLimitException>(() => budget.Charge(67_108_865));

        // Assert
        Assert.Equal("The text content exceeds the fixed limit of 67,108,864 bytes", ex.Message);
    }

    /// <summary>
    ///     Verifies that an unlimited-length stream whose length is unknown is counted by the bytes actually read, and
    ///     stops after one byte more than the limit.
    /// </summary>
    [Fact]
    public void InputLimits_ReadAllBytes_UnknownLengthStream_CountsActualBytes()
    {
        // Arrange - an endless stream that reports no length (and would never end)
        using var stream = new EndlessStream();

        // Act
        var ex = Assert.Throws<InputLimitException>(() => InputLimits.ReadAllBytes(stream, 1000, "The endless data"));

        // Assert - it failed on the limit, and read no more than one byte beyond it
        Assert.Contains("1,000 bytes", ex.Message, StringComparison.Ordinal);
        Assert.Equal(1001, stream.BytesProduced);
    }

    /// <summary>
    ///     Verifies that a stream whose length claim is smaller than its content is still bounded by what it holds.
    /// </summary>
    [Fact]
    public void InputLimits_ReadAllBytes_LyingLength_IsIgnored()
    {
        // Arrange - a stream that claims to be empty but holds 100 bytes
        using var stream = new LyingLengthStream(100);

        // Act / Assert - the claim is not trusted, so a limit of 50 is exceeded
        Assert.Throws<InputLimitException>(() => InputLimits.ReadAllBytes(stream, 50, "The data"));
    }

    /// <summary>
    ///     Verifies that a reader over a bounded stream fails during the read that passes the limit, not before.
    /// </summary>
    [Fact]
    public void InputLimits_OpenReader_OverLimit_ThrowsDuringRead()
    {
        // Arrange - 20 characters and a limit of 10 bytes: opening the reader is fine
        using var stream = new MemoryStream("abcdefghijklmnopqrst"u8.ToArray());
        using var reader = InputLimits.OpenReader(stream, 10, "The text content");

        // Act / Assert - the read throws, and no truncated text is returned
        var ex = Assert.Throws<InputLimitException>(() => reader.ReadToEnd());
        Assert.Contains("The text content exceeds the fixed limit of 10 bytes", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a reader at exactly the limit returns the whole text, and decodes a UTF-8 byte order mark
    ///     as a plain reader does.
    /// </summary>
    [Fact]
    public void InputLimits_OpenReader_AtLimitWithByteOrderMark_ReturnsText()
    {
        // Arrange - a UTF-8 byte order mark and five characters, which is exactly eight bytes
        byte[] content = [0xEF, 0xBB, 0xBF, .. "hello"u8];
        using var stream = new MemoryStream(content);
        using var reader = InputLimits.OpenReader(stream, content.Length, "The text content");

        // Act
        var text = reader.ReadToEnd();

        // Assert - the mark is consumed, not part of the text
        Assert.Equal("hello", text);
    }

    /// <summary>
    ///     Verifies that disposing a bounded reader leaves the source stream open for its owner.
    /// </summary>
    [Fact]
    public void InputLimits_OpenReader_Disposed_LeavesSourceStreamOpen()
    {
        // Arrange
        using var stream = new MemoryStream("abc"u8.ToArray());
        using (var reader = InputLimits.OpenReader(stream, 10, "The text content"))
        {
            _ = reader.ReadToEnd();
        }

        // Assert - disposing the reader left the stream with its owner, who can still use it
        Assert.True(stream.CanRead);
    }

    /// <summary>
    ///     Verifies that a bounded wrapper of a seekable stream stays seekable (forwarding <c>Seek</c> and
    ///     <c>Position</c>, and charging a re-read after a seek again), that a wrapper of a non-seekable stream stays
    ///     non-seekable, and that neither wrapper is writable, so a consumer that needs to seek is not forced to copy.
    /// </summary>
    [Fact]
    public void InputLimits_OpenBounded_ForwardsSeeking()
    {
        // Arrange - a limit of six bytes over a four-byte seekable stream
        using var seekable = new MemoryStream(new byte[4]);
        using var endless = new EndlessStream();

        // Act
        using var wrappedSeekable = InputLimits.OpenBounded(seekable, 6, "The data");
        using var wrappedEndless = InputLimits.OpenBounded(endless, 100, "The data");

        // Assert - capabilities are forwarded and neither wrapper can be written
        Assert.True(wrappedSeekable.CanSeek);
        Assert.Equal(4, wrappedSeekable.Length);
        Assert.False(wrappedEndless.CanSeek);
        Assert.False(wrappedSeekable.CanWrite);
        Assert.False(wrappedEndless.CanWrite);

        // Assert - Seek and Position reach the source stream
        Assert.Equal(2, wrappedSeekable.Seek(2, SeekOrigin.Begin));
        Assert.Equal(2, wrappedSeekable.Position);
        wrappedSeekable.Position = 0;
        Assert.Equal(0, seekable.Position);

        // Assert - reading all four bytes fits the budget; reading them again after a seek is charged again and
        // passes the limit of six
        var buffer = new byte[4];
        Assert.Equal(4, wrappedSeekable.Read(buffer, 0, buffer.Length));
        wrappedSeekable.Seek(0, SeekOrigin.Begin);
        Assert.Throws<InputLimitException>(() => wrappedSeekable.Read(buffer, 0, buffer.Length));
    }

    /// <summary>
    ///     Verifies that a forward-only bounded wrapper hides the seeking, the length, and the position of a seekable
    ///     source, still reads and counts the bytes, and that <see cref="Stream.CopyTo(Stream)"/> never asks the source for
    ///     its length.
    /// </summary>
    [Fact]
    public void InputLimits_BoundedReadStream_ForwardOnly_HidesSeekingLengthAndPosition()
    {
        // Arrange - a seekable source that claims a length of 4 GiB and holds four bytes
        using var source = new ClaimedLengthStream(new byte[4], 4L * 1024 * 1024 * 1024);
        var budget = new InputLimits.ReadBudget(10, "The data");
        using var wrapped = new InputLimits.BoundedReadStream(source, budget, leaveOpen: true, forwardOnly: true);

        // Act
        using var copy = new MemoryStream();
        wrapped.CopyTo(copy);

        // Assert - nothing about the source's seeking could be asked or used, and the actual bytes were read and counted
        Assert.False(wrapped.CanSeek);
        Assert.Throws<NotSupportedException>(() => wrapped.Length);
        Assert.Throws<NotSupportedException>(() => wrapped.Position);
        Assert.Throws<NotSupportedException>(() => wrapped.Position = 1);
        Assert.Throws<NotSupportedException>(() => wrapped.Seek(0, SeekOrigin.Begin));
        Assert.Equal(4, copy.Length);
        Assert.Equal(6, budget.Remaining);
        Assert.Equal(0, source.LengthReads);
    }

    /// <summary>
    ///     A seekable stream that claims a length that its bytes do not have, and counts how often the length is read.
    /// </summary>
    /// <param name="bytes">The bytes the stream holds.</param>
    /// <param name="claimed">The length that the stream reports.</param>
    private sealed class ClaimedLengthStream(byte[] bytes, long claimed) : Stream
    {
        private readonly MemoryStream _inner = new(bytes);

        /// <summary>
        ///     Gets how many times <see cref="Length"/> was read.
        /// </summary>
        public int LengthReads { get; private set; }

        /// <inheritdoc/>
        public override bool CanRead => true;

        /// <inheritdoc/>
        public override bool CanSeek => true;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length
        {
            get
            {
                LengthReads++;
                return claimed;
            }
        }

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
    ///     Verifies that streams that share a budget are charged together, so the limit holds for their total.
    /// </summary>
    [Fact]
    public void InputLimits_ReadBudget_SharedBetweenStreams_CountsTotal()
    {
        // Arrange - two streams of six bytes each that share a budget of ten
        var budget = new InputLimits.ReadBudget(10, "The archive");
        using var first = new InputLimits.BoundedReadStream(new MemoryStream(new byte[6]), budget);
        using var second = new InputLimits.BoundedReadStream(new MemoryStream(new byte[6]), budget);
        var buffer = new byte[16];

        // Act - the first stream reads its six bytes, the second can read only four more
        var firstRead = first.Read(buffer, 0, buffer.Length);
        var secondRead = Assert.Throws<InputLimitException>(() => second.Read(buffer, 0, buffer.Length));

        // Assert
        Assert.Equal(6, firstRead);
        Assert.Contains("The archive exceeds the fixed limit of 10 bytes", secondRead.Message, StringComparison.Ordinal);
        Assert.Equal(0, budget.Remaining);
    }

    /// <summary>
    ///     Verifies that disposing a bounded stream that owns its source disposes the source, and that one created
    ///     by the helper does not.
    /// </summary>
    [Fact]
    public void InputLimits_BoundedReadStream_Dispose_FollowsLeaveOpen()
    {
        // Arrange
        using var owned = new MemoryStream(new byte[2]);
        using var borrowed = new MemoryStream(new byte[2]);
        var budget = new InputLimits.ReadBudget(10, "The data");

        // Act
        new InputLimits.BoundedReadStream(owned, budget).Dispose();
        new InputLimits.BoundedReadStream(borrowed, budget, leaveOpen: true).Dispose();

        // Assert
        Assert.False(owned.CanRead);
        Assert.True(borrowed.CanRead);
    }

    /// <summary>
    ///     Verifies that the nesting exception names the limit and what was nested too deeply.
    /// </summary>
    [Fact]
    public void InputLimits_NestingExceeded_MessageNamesLimit()
    {
        // Arrange / Act
        var ex = InputLimits.NestingExceeded(1000, "The XML document");

        // Assert
        Assert.Equal("The XML document is nested deeper than the fixed limit of 1,000 levels", ex.Message);
    }

    /// <summary>
    ///     Verifies that the helpers reject null arguments.
    /// </summary>
    [Fact]
    public void InputLimits_Helpers_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        using var stream = new MemoryStream();

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => InputLimits.ReadAllBytes(null!, 1, "x"));
        Assert.Throws<ArgumentNullException>(() => InputLimits.ReadAllBytes(stream, 1, null!));
        Assert.Throws<ArgumentNullException>(() => InputLimits.OpenReader(null!, 1, "x"));
        Assert.Throws<ArgumentNullException>(() => InputLimits.OpenReader(stream, 1, null!));
        Assert.Throws<ArgumentNullException>(() => InputLimits.OpenBounded(null!, 1, "x"));
        Assert.Throws<ArgumentNullException>(() => InputLimits.OpenBounded(stream, 1, null!));
    }

    /// <summary>
    ///     A readable, non-seekable stream that produces zero bytes without end and reports no length.
    /// </summary>
    private sealed class EndlessStream : Stream
    {
        /// <summary>Gets the number of bytes handed to readers so far.</summary>
        public long BytesProduced { get; private set; }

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
        public override int Read(byte[] buffer, int offset, int count)
        {
            Array.Clear(buffer, offset, count);
            BytesProduced += count;
            return count;
        }

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>
    ///     A readable stream that holds the given number of bytes but claims to have length zero.
    /// </summary>
    /// <param name="actual">The number of bytes the stream really holds.</param>
    private sealed class LyingLengthStream(int actual) : Stream
    {
        private int _remaining = actual;

        /// <inheritdoc/>
        public override bool CanRead => true;

        /// <inheritdoc/>
        public override bool CanSeek => false;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length => 0;

        /// <inheritdoc/>
        public override long Position
        {
            get => 0;
            set => throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public override void Flush()
        {
            // Nothing is buffered
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = Math.Min(count, _remaining);
            _remaining -= n;
            return n;
        }

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
