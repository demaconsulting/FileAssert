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

using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Unit tests for the <see cref="FileAssertTextAssert"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertTextAssertTests
{
    /// <summary>
    ///     Verifies that Create succeeds given valid data.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Create_ValidData_CreatesTextAssert()
    {
        // Arrange
        var data = new List<FileAssertRuleData>
        {
            new() { Contains = "hello" }
        };

        // Act
        var textAssert = FileAssertTextAssert.Create(data);

        // Assert
        Assert.NotNull(textAssert);
        Assert.Single(textAssert.Rules);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Create_NullData_ThrowsArgumentNullException()
    {
        // Arrange: no setup required - null is passed directly to the method under test

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertTextAssert.Create(null!));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when the rule list is empty.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Create_EmptyRuleList_ThrowsInvalidOperationException()
    {
        // Arrange - no rules declared at all
        var data = new List<FileAssertRuleData>();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertTextAssert.Create(data));

        // Assert
        Assert.Equal("Text assertion must specify at least one rule", ex.Message);
    }

    /// <summary>
    ///     Verifies that Run produces no error when the file contains the required text.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_FileContainsText_NoError()
    {
        // Arrange - create a temp file with content that satisfies the rule
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "hello world", System.Text.Encoding.UTF8);
            var data = new List<FileAssertRuleData> { new() { Contains = "hello" } };
            var textAssert = FileAssertTextAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            textAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file does not contain the required text.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_FileMissingText_WritesError()
    {
        // Arrange - create a temp file with content that does NOT satisfy the rule
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "goodbye world", System.Text.Encoding.UTF8);
            var data = new List<FileAssertRuleData> { new() { Contains = "hello" } };
            var textAssert = FileAssertTextAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            textAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file cannot be read (I/O error).
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_NonExistentFile_WritesError()
    {
        // Arrange - use a filename that does not exist inside the temp directory to trigger an I/O failure
        var missingFileName = $"does_not_exist_{Guid.NewGuid():N}.txt";
        var data = new List<FileAssertRuleData> { new() { Contains = "hello" } };
        var textAssert = FileAssertTextAssert.Create(data);
        using var context = Context.Create(["--silent"]);
        using var container = new DirectoryFileContainer(Path.GetTempPath());

        // Act
        textAssert.Run(context, container, missingFileName);

        // Assert - an error was reported
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(1, context.ErrorCount);
    }

    /// <summary>
    ///     Verifies that Run evaluates all rules and reports multiple errors without
    ///     short-circuiting on the first failure.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_MultipleRulesMultipleViolations_WritesMultipleErrors()
    {
        // Arrange - create a temp file whose content satisfies neither rule
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "no matches here", System.Text.Encoding.UTF8);
            var data = new List<FileAssertRuleData>
            {
                new() { Contains = "first-missing" },
                new() { Contains = "second-missing" }
            };
            var textAssert = FileAssertTextAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            textAssert.Run(context, container, fileName);

            // Assert - both rules must have been evaluated (no short-circuit)
            Assert.Equal(2, context.ErrorCount);
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that a regular expression rule that times out fails that rule only: the rules after it still
    ///     run and report, and nothing is thrown.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_RegexRuleTimesOut_OtherRulesStillRun()
    {
        // Arrange - a file that defeats the first rule's expression, followed by a rule it also fails
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, new string('a', 64) + "!");
            var textAssert = FileAssertTextAssert.Create(
                [
                    new FileAssertRuleData { Matches = "(a+)+$" },
                    new FileAssertRuleData { Contains = "missing-text" }
                ],
                TimeSpan.FromMilliseconds(50));
            using var context = Context.Create(["--silent"]);
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            // Act
            textAssert.Run(context, container, Path.GetFileName(tempFile));

            // Assert - the timeout is a failure of its rule, and the second rule was still evaluated
            Assert.Equal(2, context.ErrorCount);
            Assert.Contains("could not be evaluated", context.ErrorMessages[0], StringComparison.Ordinal);
            Assert.Contains("does not contain expected text 'missing-text'", context.ErrorMessages[1], StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that an entry stream that fails with <see cref="InvalidDataException"/> (the exception that
    ///     corrupt archive data raises) fails that file with the reason and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_CorruptEntryStream_FailsFileWithReason()
    {
        // Arrange - an entry whose stream reports corrupt data on the first read
        var textAssert = FileAssertTextAssert.Create([new FileAssertRuleData { Contains = "x" }]);
        using var context = Context.Create(["--silent"]);
        var container = new FaultingFileContainer(new InvalidDataException("A local file header is corrupt."));

        // Act
        textAssert.Run(context, container, "data");

        // Assert - one failure naming the file and the reason
        Assert.Equal(1, context.ExitCode);
        var message = Assert.Single(context.ErrorMessages);
        Assert.Equal("File 'data' could not be read as text: A local file header is corrupt.", message);
    }

    /// <summary>
    ///     Verifies that a reason that carries a line feed (a hostile entry or parser message) is escaped, so the
    ///     failure stays one line and cannot forge a further message.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped()
    {
        // Arrange - an entry whose stream fails with a message that tries to forge a second line
        var textAssert = FileAssertTextAssert.Create([new FileAssertRuleData { Contains = "x" }]);
        using var context = Context.Create(["--silent"]);
        var container = new FaultingFileContainer(new InvalidDataException("bad\r\nFile 'x' forged"));

        // Act
        textAssert.Run(context, container, "data");

        // Assert - one failure on one line, with the escaped text
        var message = Assert.Single(context.ErrorMessages);
        Assert.DoesNotContain('\n', message);
        Assert.DoesNotContain('\r', message);
        Assert.Equal("File 'data' could not be read as text: bad\\r\\nFile 'x' forged", message);
    }

    /// <summary>
    ///     Runs a text assertion that requires the text <c>a</c> against a file with the given content, under the
    ///     given limits, and returns the errors it wrote.
    /// </summary>
    /// <param name="content">The bytes of the file to check.</param>
    /// <param name="limits">The fixed limits to apply.</param>
    /// <returns>The error messages and the name of the file.</returns>
    private static (List<string> Errors, string FileName) RunWithLimits(byte[] content, InputLimits limits)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, content);
            var textAssert = FileAssertTextAssert.Create([new FileAssertRuleData { Contains = "a" }], limits: limits);
            using var context = Context.Create(["--silent"]);
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            textAssert.Run(context, container, Path.GetFileName(tempFile));

            return ([.. context.ErrorMessages], container.GetDisplayPath(Path.GetFileName(tempFile)));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that a file larger than the content limit fails with a message that names the limit, and that no
    ///     rule is applied to a truncated text.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_OverContentLimit_FailsFileNamingLimit()
    {
        // Arrange - 1,025 bytes against a limit of 1,024; the text would satisfy the rule if it were truncated
        var content = new byte[1025];
        Array.Fill(content, (byte)'a');

        // Act
        var (errors, fileName) = RunWithLimits(content, InputLimits.Small);

        // Assert - one failure that names the file and the limit, and not a rule result
        var error = Assert.Single(errors);
        Assert.Equal(
            $"File '{fileName}' could not be read as text: The text content exceeds the fixed limit of 1,024 bytes",
            error);
    }

    /// <summary>
    ///     Verifies that a file of exactly the content limit is checked normally.
    /// </summary>
    [Fact]
    public void FileAssertTextAssert_Run_AtContentLimit_IsChecked()
    {
        // Arrange - exactly 1,024 bytes
        var content = new byte[1024];
        Array.Fill(content, (byte)'a');

        // Act
        var (errors, _) = RunWithLimits(content, InputLimits.Small);

        // Assert - the rule ran and passed
        Assert.Empty(errors);
    }

    /// <summary>
    ///     A file container whose entry opens normally but whose stream fails with the given exception on the
    ///     first read, to simulate corrupt archive data.
    /// </summary>
    /// <param name="fault">The exception that every read of the entry stream throws.</param>
    private sealed class FaultingFileContainer(Exception fault) : IFileContainer
    {
        /// <inheritdoc/>
        public IReadOnlyList<string> GetEntries() => ["data"];

        /// <inheritdoc/>
        public Stream OpenEntry(string entryPath) => new FaultingStream(fault);

        /// <inheritdoc/>
        public long GetEntrySize(string entryPath) => 0;

        /// <inheritdoc/>
        public string GetDisplayPath(string entryPath) => entryPath;
    }

    /// <summary>
    ///     A readable stream whose reads always fail with the given exception.
    /// </summary>
    /// <param name="fault">The exception that every read throws.</param>
    private sealed class FaultingStream(Exception fault) : Stream
    {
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
        public override int Read(byte[] buffer, int offset, int count) => throw fault;

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
