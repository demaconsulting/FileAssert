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

using System.Collections.ObjectModel;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Unit tests for the <see cref="FileAssertJsonAssert"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertJsonAssertTests
{
    private const string SampleJson = """
        {
          "tools": [
            { "name": "tool1" },
            { "name": "tool2" },
            { "name": "tool3" }
          ],
          "version": "1.0.0"
        }
        """;

    /// <summary>
    ///     Verifies that Create succeeds given valid query data.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Create_ValidData_CreatesJsonAssert()
    {
        // Arrange
        var data = new List<FileAssertQueryData>
        {
            new() { Query = "tools", Count = 3 }
        };

        // Act
        var jsonAssert = FileAssertJsonAssert.Create(data);

        // Assert
        Assert.NotNull(jsonAssert);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertJsonAssert.Create(null!));
    }

    /// <summary>
    ///     Verifies that a query with a control character, a bidirectional control, and far more characters than the
    ///     text bound allows is escaped and bounded in the message of a query that matches nothing and in the
    ///     message of a query that is rejected when the assertion is created.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_UnsafeQuery_MessageIsEscapedAndBounded()
    {
        // Arrange - a query that matches nothing
        using var temp = new TemporaryDirectory();
        File.WriteAllText(temp.GetFilePath("data.json"), SampleJson);
        var jsonAssert = FileAssertJsonAssert.Create(
            [new FileAssertQueryData { Query = "\u0001\u202E" + new string('q', 300) }]);
        using var context = Context.Create(["--silent"]);
        using var container = new DirectoryFileContainer(temp.DirectoryPath);

        // Act
        jsonAssert.Run(context, container, "data.json");
        var rejected = Assert.Throws<InvalidOperationException>(() => FileAssertJsonAssert.Create(
            [new FileAssertQueryData { Query = ".\u0001\u202E" + new string('q', 300) }]));

        // Assert - the run message and the creation message show the query escaped and cut at the text bound
        Assert.Single(context.ErrorMessages);
        foreach (var message in context.ErrorMessages)
        {
            Assert.DoesNotContain(new string('q', 200), message, StringComparison.Ordinal);
            Assert.Contains(new string('q', 100), message, StringComparison.Ordinal);
            Assert.Contains("...", message, StringComparison.Ordinal);
            Assert.DoesNotContain('\u0001', message);
            Assert.DoesNotContain('\u202E', message);
        }

        Assert.Contains("\\u0001\\u202E", context.ErrorMessages[0], StringComparison.Ordinal);
        Assert.Contains("malformed path", rejected.Message, StringComparison.Ordinal);
        Assert.Contains("\\u0001\\u202E", rejected.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('q', 200), rejected.Message, StringComparison.Ordinal);
        Assert.DoesNotContain('\u0001', rejected.Message);
        Assert.DoesNotContain('\u202E', rejected.Message);
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file cannot be parsed as JSON.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_InvalidFile_WritesError()
    {
        // Arrange - create a non-JSON file
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "this is not JSON");
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Count = 1 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the array count matches exactly.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_ArrayCount_Matches_NoError()
    {
        // Arrange - sample JSON has 3 tools entries; assert count = 3
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleJson);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Count = 3 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the array count does not match exactly.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_ArrayCount_Mismatch_WritesError()
    {
        // Arrange - sample JSON has 3 tools but we assert count = 5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleJson);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Count = 5 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the array count is within min/max bounds.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_MinMaxCount_WithinBounds_NoError()
    {
        // Arrange - sample JSON has 3 tools entries; assert min=2, max=5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleJson);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Min = 2, Max = 5 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that a scalar value counts as 1.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_ScalarValue_CountsAsOne_NoError()
    {
        // Arrange - sample JSON has a scalar "version" key; assert count = 1
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleJson);
            var data = new List<FileAssertQueryData> { new() { Query = "version", Count = 1 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the count is below the minimum.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_MinCount_BelowMinimum_WritesError()
    {
        // Arrange - sample JSON has 3 tools; assert min=5 (3 < 5, should fail)
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleJson);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Min = 5 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert - min violation produces an error
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the count exceeds the maximum.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_MaxCount_ExceedsMaximum_WritesError()
    {
        // Arrange - sample JSON has 3 tools; assert max=2 (3 > 2, should fail)
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleJson);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Max = 2 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert - max violation produces an error
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when query string is empty.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Create_EmptyQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = "   " } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertJsonAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when query has a trailing dot.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Create_TrailingDotQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = "tools." } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertJsonAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when query has a leading dot.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Create_LeadingDotQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = ".tools" } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertJsonAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when query has consecutive dots.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Create_ConsecutiveDotsQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = "a..b" } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertJsonAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Run reports a parse-specific error message when the file is not valid JSON.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_InvalidJson_WritesParseError()
    {
        // Arrange - create a non-JSON file
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "this is not JSON");
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Count = 1 } };
            var jsonAssert = FileAssertJsonAssert.Create(data);
            var context = new CapturingContext();

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            jsonAssert.Run(context, container, fileName);

            // Assert: the error identifies a parse failure, not an IO failure
            var error = Assert.Single(context.Errors);
            Assert.Contains("could not be parsed as a JSON document", error);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an IO-specific error message when the entry cannot be read.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_IOError_WritesReadError()
    {
        // Arrange - a container whose OpenEntry raises an IO failure
        var data = new List<FileAssertQueryData> { new() { Query = "tools", Count = 1 } };
        var jsonAssert = FileAssertJsonAssert.Create(data);
        var context = new CapturingContext();
        var container = new ThrowingFileContainer();

        // Act
        jsonAssert.Run(context, container, "data.json");

        // Assert: the error identifies an IO failure, not a parse failure
        var error = Assert.Single(context.Errors);
        Assert.Contains("could not be read", error);
    }

    /// <summary>
    ///     Runs the JSON assertion for one query against the given content and returns the errors it wrote.
    /// </summary>
    /// <param name="content">The content of the file to check.</param>
    /// <param name="query">The query data to apply.</param>
    /// <returns>The error messages written while the assertion ran.</returns>
    private static List<string> RunQuery(string content, FileAssertQueryData query)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, content);
            var assertion = FileAssertJsonAssert.Create([query]);
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            assertion.Run(context, container, Path.GetFileName(tempFile));

            return [.. context.Errors];
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error naming the query when a query that declares none of
    ///     count, min, or max matches nothing.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError()
    {
        // Arrange - a query that is absent from the content and declares no constraint
        var query = new FileAssertQueryData { Query = "missing" };

        // Act
        var errors = RunQuery("{\"items\":[1,2]}", query);

        // Assert - the implicit minimum of one match is violated and the message names the query
        var error = Assert.Single(errors);
        Assert.Contains("query 'missing' matched nothing", error);
        Assert.Contains("must match at least once", error);
    }

    /// <summary>
    ///     Verifies that Run reports no error when a query that declares no constraint matches once or more.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_QueryWithoutConstraint_Matches_NoError()
    {
        // Arrange - a query that is present in the content and declares no constraint
        var query = new FileAssertQueryData { Query = "items" };

        // Act
        var errors = RunQuery("{\"items\":[1,2]}", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>count: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_CountZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit count of zero states that the emptiness is intended
        var query = new FileAssertQueryData { Query = "missing", Count = 0 };

        // Act
        var errors = RunQuery("{\"items\":[1,2]}", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>min: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_MinZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit minimum of zero is the documented opt-out of the implicit minimum
        var query = new FileAssertQueryData { Query = "missing", Min = 0 };

        // Act
        var errors = RunQuery("{\"items\":[1,2]}", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a query with only a maximum does not get the implicit minimum.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_MaxOnly_MatchesNothing_NoError()
    {
        // Arrange - any declared constraint replaces the default, so a lone maximum accepts no match
        var query = new FileAssertQueryData { Query = "missing", Max = 5 };

        // Act
        var errors = RunQuery("{\"items\":[1,2]}", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when the query list is empty.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Create_EmptyQueryList_ThrowsInvalidOperationException()
    {
        // Arrange - no queries declared at all
        var data = new List<FileAssertQueryData>();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertJsonAssert.Create(data));

        // Assert
        Assert.Contains("JSON assertion must specify at least one query", ex.Message);
    }
    /// <summary>
    ///     Verifies that a query that declares no constraint fails when it names an empty array, because an
    ///     empty array counts as zero matches.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_QueryWithoutConstraint_EmptyArray_WritesError()
    {
        // Arrange - the property exists but holds an empty array
        var query = new FileAssertQueryData { Query = "items" };

        // Act
        var errors = RunQuery("{\"items\":[]}", query);

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("query 'items' matched nothing", error);
    }

    /// <summary>
    ///     Verifies that an entry stream that fails with <see cref="InvalidDataException"/> (the exception that
    ///     corrupt archive data raises) fails that file with the reason and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_CorruptEntryStream_FailsFileWithReason()
    {
        // Arrange - an entry whose stream reports corrupt data on the first read
        var assertion = FileAssertJsonAssert.Create([new FileAssertQueryData { Query = "name" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new InvalidDataException("A local file header is corrupt."));

        // Act
        assertion.Run(context, container, "data");

        // Assert - one failure naming the file and the reason
        var error = Assert.Single(context.Errors);
        Assert.Equal("File 'data' could not be read as JSON: A local file header is corrupt.", error);
    }

    /// <summary>
    ///     Verifies that a reason that carries a line feed (a hostile entry or parser message) is escaped, so the
    ///     failure stays one line and cannot forge a further message.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped()
    {
        // Arrange - an entry whose stream fails with a message that tries to forge a second line
        var assertion = FileAssertJsonAssert.Create([new FileAssertQueryData { Query = "name" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new InvalidDataException("bad\r\nFile 'x' forged"));

        // Act
        assertion.Run(context, container, "data");

        // Assert - one failure on one line, with the escaped text
        var error = Assert.Single(context.Errors);
        Assert.DoesNotContain('\n', error);
        Assert.DoesNotContain('\r', error);
        Assert.Equal("File 'data' could not be read as JSON: bad\\r\\nFile 'x' forged", error);
    }

    /// <summary>
    ///     Verifies that a property name holding an escaped lone surrogate, which System.Text.Json refuses to
    ///     compare with an <see cref="InvalidOperationException"/>, fails that query only (regression found by
    ///     fuzzing).
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_EscapedLoneSurrogateInPropertyName_FailsQueryCleanly()
    {
        // Arrange - the smallest document that made the property lookup throw: a high surrogate with no low one
        var query = new FileAssertQueryData { Query = "name" };

        // Act
        var errors = RunQuery("{\"\\ud83d\":1}", query);

        // Assert - the failure names the query and carries the parser's reason
        var error = Assert.Single(errors);
        Assert.Contains("query 'name' could not be evaluated", error, StringComparison.Ordinal);
        Assert.Contains("surrogate", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Captures error messages written via <see cref="WriteError"/> for assertion in tests.
    /// </summary>
    private sealed class CapturingContext : IContext
    {
        private readonly List<string> _errors = [];

        /// <summary>Gets all error messages captured since this context was created.</summary>
        public ReadOnlyCollection<string> Errors => _errors.AsReadOnly();

        /// <inheritdoc/>
        public void WriteLine(string message) { }

        /// <inheritdoc/>
        public void WriteError(string message) => _errors.Add(message);

        /// <inheritdoc/>
        public void WriteWarning(string message) { }
    }

    /// <summary>
    ///     A file container whose <see cref="OpenEntry"/> raises an <see cref="UnauthorizedAccessException"/>
    ///     to simulate an IO failure while reading an entry.
    /// </summary>
    private sealed class ThrowingFileContainer : IFileContainer
    {
        /// <inheritdoc/>
        public IReadOnlyList<string> GetEntries() => ["data.json"];

        /// <inheritdoc/>
        public Stream OpenEntry(string entryPath) => throw new UnauthorizedAccessException("denied");

        /// <inheritdoc/>
        public long GetEntrySize(string entryPath) => 0;

        /// <inheritdoc/>
        public string GetDisplayPath(string entryPath) => entryPath;
    }

    /// <summary>
    ///     Runs the JSON assertion for one query against the given content under the given limits and returns the
    ///     errors it wrote.
    /// </summary>
    /// <param name="content">The content of the file to check.</param>
    /// <param name="limits">The fixed limits to apply.</param>
    /// <returns>The error messages and the name of the file.</returns>
    private static (List<string> Errors, string FileName) RunWithLimits(string content, InputLimits limits)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, content);
            var assertion = FileAssertJsonAssert.Create([new FileAssertQueryData { Query = "a" }], limits);
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            assertion.Run(context, container, Path.GetFileName(tempFile));

            return ([.. context.Errors], container.GetDisplayPath(Path.GetFileName(tempFile)));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that a JSON file larger than the content limit fails with a message that names the limit.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_OverContentLimit_FailsFileNamingLimit()
    {
        // Arrange - a valid document of more than 1,024 bytes
        var content = "{\"a\":1,\"pad\":\"" + new string('x', 1100) + "\"}";

        // Act
        var (errors, fileName) = RunWithLimits(content, InputLimits.Small);

        // Assert
        var error = Assert.Single(errors);
        Assert.Equal(
            $"File '{fileName}' could not be read as JSON: The JSON content exceeds the fixed limit of 1,024 bytes",
            error);
    }

    /// <summary>
    ///     Verifies that a JSON file within the content limit is parsed and queried normally.
    /// </summary>
    [Fact]
    public void FileAssertJsonAssert_Run_WithinContentLimit_IsChecked()
    {
        // Arrange - a small valid document
        var (errors, _) = RunWithLimits("{\"a\":1}", InputLimits.Small);

        // Assert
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
