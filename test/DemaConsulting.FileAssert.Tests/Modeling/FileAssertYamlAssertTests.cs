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
///     Unit tests for the <see cref="FileAssertYamlAssert"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertYamlAssertTests
{
    private const string SampleYaml = """
        tools:
          - name: tool1
          - name: tool2
          - name: tool3
        version: "1.0.0"
        """;

    /// <summary>
    ///     Verifies that Create succeeds given valid query data.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_ValidData_CreatesYamlAssert()
    {
        // Arrange
        var data = new List<FileAssertQueryData>
        {
            new() { Query = "tools", Count = 3 }
        };

        // Act
        var yamlAssert = FileAssertYamlAssert.Create(data);

        // Assert
        Assert.NotNull(yamlAssert);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertYamlAssert.Create(null!));
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file cannot be parsed as YAML.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_InvalidFile_WritesError()
    {
        // Arrange - write malformed YAML content that will cause a parse error
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "key: [unclosed");
            var data = new List<FileAssertQueryData> { new() { Query = "key", Count = 1 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the sequence count matches exactly.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_SequenceCount_Matches_NoError()
    {
        // Arrange - sample YAML has 3 tools entries; assert count = 3
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleYaml);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Count = 3 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the sequence count does not match exactly.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_SequenceCount_Mismatch_WritesError()
    {
        // Arrange - sample YAML has 3 tools but we assert count = 5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleYaml);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Count = 5 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the sequence count is within min/max bounds.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MinMaxCount_WithinBounds_NoError()
    {
        // Arrange - sample YAML has 3 tools entries; assert min=2, max=5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleYaml);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Min = 2, Max = 5 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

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
    public void FileAssertYamlAssert_Run_ScalarValue_CountsAsOne_NoError()
    {
        // Arrange - sample YAML has a scalar "version" key; assert count = 1
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleYaml);
            var data = new List<FileAssertQueryData> { new() { Query = "version", Count = 1 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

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
    public void FileAssertYamlAssert_Run_MinCount_BelowMinimum_WritesError()
    {
        // Arrange - sample YAML has 3 tools; assert min=5 (3 < 5, should fail)
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleYaml);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Min = 5 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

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
    public void FileAssertYamlAssert_Run_MaxCount_ExceedsMaximum_WritesError()
    {
        // Arrange - sample YAML has 3 tools; assert max=2 (3 > 2, should fail)
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleYaml);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Max = 2 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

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
    public void FileAssertYamlAssert_Create_EmptyQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = "   " } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertYamlAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when query has a trailing dot.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_TrailingDotQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = "tools." } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertYamlAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when query has a leading dot.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_LeadingDotQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = ".tools" } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertYamlAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when query has consecutive dots.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_ConsecutiveDotsQuery_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new List<FileAssertQueryData> { new() { Query = "a..b" } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertYamlAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when the query list is empty.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_EmptyQueryList_ThrowsInvalidOperationException()
    {
        // Arrange - no queries declared at all
        var data = new List<FileAssertQueryData>();

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertYamlAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when a query's min
    ///     constraint exceeds its max constraint.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_QueryMinGreaterThanMax_ThrowsInvalidOperationException()
    {
        // Arrange - min is greater than max
        var data = new List<FileAssertQueryData> { new() { Query = "tools", Min = 5, Max = 2 } };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertYamlAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Run reports zero matches for all queries when the YAML file has no documents.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_EmptyDocument_ReportsZeroCount()
    {
        // Arrange - write an empty file; YamlStream.Load produces no documents
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, string.Empty);
            var data = new List<FileAssertQueryData> { new() { Query = "tools", Min = 1 } };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

            // Assert - no documents means 0 matches; min=1 constraint is violated
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that when the YAML file cannot be parsed, only the parse error is reported
    ///     and the remaining configured query assertions are skipped.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_InvalidFile_RemainingAssertionsSkipped()
    {
        // Arrange - malformed YAML with two configured queries
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "key: [unclosed");
            var data = new List<FileAssertQueryData>
            {
                new() { Query = "tools", Count = 3 },
                new() { Query = "version", Count = 1 }
            };
            var yamlAssert = FileAssertYamlAssert.Create(data);
            var context = new CapturingContext();

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            yamlAssert.Run(context, container, fileName);

            // Assert - exactly one error (the parse failure); the queries are not evaluated
            var error = Assert.Single(context.Errors);
            Assert.Contains("could not be parsed", error);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Runs the YAML assertion for one query against the given content and returns the errors it wrote.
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
            var assertion = FileAssertYamlAssert.Create([query]);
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
    public void FileAssertYamlAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError()
    {
        // Arrange - a query that is absent from the content and declares no constraint
        var query = new FileAssertQueryData { Query = "missing" };

        // Act
        var errors = RunQuery("items:\n  - a\n", query);

        // Assert - the implicit minimum of one match is violated and the message names the query
        var error = Assert.Single(errors);
        Assert.Contains("query 'missing' matched nothing", error);
        Assert.Contains("must match at least once", error);
    }

    /// <summary>
    ///     Verifies that Run reports no error when a query that declares no constraint matches once or more.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_QueryWithoutConstraint_Matches_NoError()
    {
        // Arrange - a query that is present in the content and declares no constraint
        var query = new FileAssertQueryData { Query = "items" };

        // Act
        var errors = RunQuery("items:\n  - a\n", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>count: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_CountZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit count of zero states that the emptiness is intended
        var query = new FileAssertQueryData { Query = "missing", Count = 0 };

        // Act
        var errors = RunQuery("items:\n  - a\n", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>min: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MinZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit minimum of zero is the documented opt-out of the implicit minimum
        var query = new FileAssertQueryData { Query = "missing", Min = 0 };

        // Act
        var errors = RunQuery("items:\n  - a\n", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a query with only a maximum does not get the implicit minimum.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MaxOnly_MatchesNothing_NoError()
    {
        // Arrange - any declared constraint replaces the default, so a lone maximum accepts no match
        var query = new FileAssertQueryData { Query = "missing", Max = 5 };

        // Act
        var errors = RunQuery("items:\n  - a\n", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that Create accepts a query that declares none of count, min, or max, which means at
    ///     least one match at run time.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Create_QueryWithoutConstraint_CreatesYamlAssert()
    {
        // Arrange - a valid path but no count/min/max constraint
        var data = new List<FileAssertQueryData> { new() { Query = "tools" } };

        // Act
        var yamlAssert = FileAssertYamlAssert.Create(data);

        // Assert
        Assert.NotNull(yamlAssert);
    }

    /// <summary>
    ///     Verifies that a query that declares no constraint fails on an empty document, which has zero matches.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_QueryWithoutConstraint_EmptyDocument_WritesError()
    {
        // Arrange - an empty file has no document at all
        var query = new FileAssertQueryData { Query = "tools" };

        // Act
        var errors = RunQuery(string.Empty, query);

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("query 'tools' matched nothing", error);
    }

    /// <summary>
    ///     Verifies that a document nested far beyond the YAML parser's depth limit fails that file with the
    ///     reason instead of escaping as an <see cref="InvalidOperationException"/>. The parser's limit is an
    ///     inherited property, so this test also pins it against a library upgrade.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_ExcessiveNesting_FailsFileCleanly()
    {
        // Arrange - 100,000 nested flow sequences
        var query = new FileAssertQueryData { Query = "name" };

        // Act
        var errors = RunQuery(new string('[', 100_000), query);

        // Assert - one failure that names the file kind and carries the parser's reason
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document: ", error, StringComparison.Ordinal);
        Assert.Contains("maximum depth", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a malformed plain scalar that makes the YAML scanner throw an
    ///     <see cref="InvalidOperationException"/> fails that file cleanly (regression found by fuzzing).
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MalformedPlainScalar_FailsFileCleanly()
    {
        // Arrange - the smallest document found that made the scanner throw: a key-less flow value and a scalar
        var query = new FileAssertQueryData { Query = "name" };

        // Act
        var errors = RunQuery(": [\ne", query);

        // Assert - one parse failure for the file
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document that makes the YAML parser throw <see cref="ArgumentException"/> (an alias after a
    ///     NUL character in a plain scalar, found by fuzzing) fails that file cleanly and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_AliasAfterNulInScalar_FailsFileCleanly()
    {
        // Arrange - the smallest document found that made the node loader throw ArgumentException
        var query = new FileAssertQueryData { Query = "name" };

        // Act
        var errors = RunQuery(": a\0*b", query);

        // Assert - one parse failure for the file
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a mapping key that is an alias of an anchor defined later (which makes YamlDotNet overflow
    ///     the stack, found by fuzzing) fails that file cleanly instead of ending the process.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_ForwardAliasKey_FailsFileCleanly()
    {
        // Arrange - the smallest document found that made the node loader recurse without end
        var query = new FileAssertQueryData { Query = "a" };

        // Act
        var errors = RunQuery("a: 1\n*b: &b 1\n", query);

        // Assert - one parse failure for the file
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document whose mapping key is an alias of a collection that contains itself (the hash code of
    ///     the key then recurses without end, found by fuzzing) fails that file cleanly instead of ending the process.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_CollectionAliasKey_FailsFileCleanly()
    {
        // Arrange - the smallest document found that made the node loader hash a collection that contains itself
        var query = new FileAssertQueryData { Query = "a" };

        // Act
        var errors = RunQuery("&base\n  : *x *base\n  : *base\n  :", query);

        // Assert - one parse failure for the file
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an entry stream that fails with <see cref="InvalidDataException"/> (the exception that
    ///     corrupt archive data raises) fails that file with the reason and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_CorruptEntryStream_FailsFileWithReason()
    {
        // Arrange - an entry whose stream reports corrupt data on the first read
        var assertion = FileAssertYamlAssert.Create([new FileAssertQueryData { Query = "name" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new InvalidDataException("A local file header is corrupt."));

        // Act
        assertion.Run(context, container, "data");

        // Assert - one failure naming the file and the reason
        var error = Assert.Single(context.Errors);
        Assert.Equal(
            "File 'data' could not be parsed as a YAML document: A local file header is corrupt.", error);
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
    ///     Runs the YAML assertion for one query against the given content under the given limits and returns the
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
            var assertion = FileAssertYamlAssert.Create([new FileAssertQueryData { Query = "a" }], limits);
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
    ///     Verifies that a YAML file larger than the document limit fails with a message that names the limit.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_OverDocumentLimit_FailsFileNamingLimit()
    {
        // Arrange - a valid document of more than 1,024 bytes
        var content = "a: 1\npad: " + new string('x', 1100) + "\n";

        // Act
        var (errors, fileName) = RunWithLimits(content, InputLimits.Small);

        // Assert
        var error = Assert.Single(errors);
        Assert.Equal(
            $"File '{fileName}' could not be parsed as a YAML document: " +
            "The YAML document exceeds the fixed limit of 1,024 bytes",
            error);
    }

    /// <summary>
    ///     Verifies that a YAML file within the document limit is parsed and queried normally.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_WithinDocumentLimit_IsChecked()
    {
        // Arrange - a small valid document
        var (errors, _) = RunWithLimits("a: 1\n", InputLimits.Small);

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
