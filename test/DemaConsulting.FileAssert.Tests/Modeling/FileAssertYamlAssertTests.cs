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
    ///     Verifies that a query with a control character, a bidirectional control, and far more characters than the
    ///     text bound allows is escaped and bounded in the message of a query that matches nothing and in the
    ///     message of a query that is rejected when the assertion is created.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_UnsafeQuery_MessageIsEscapedAndBounded()
    {
        // Arrange - a query that matches nothing
        using var temp = new TemporaryDirectory();
        File.WriteAllText(temp.GetFilePath("data.yaml"), SampleYaml);
        var yamlAssert = FileAssertYamlAssert.Create(
            [new FileAssertQueryData { Query = "\u0001\u202E" + new string('q', 300) }]);
        using var context = Context.Create(["--silent"]);
        using var container = new DirectoryFileContainer(temp.DirectoryPath);

        // Act
        yamlAssert.Run(context, container, "data.yaml");
        var rejected = Assert.Throws<InvalidOperationException>(() => FileAssertYamlAssert.Create(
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
    ///     Verifies that an empty YAML file (a stream with no documents) counts zero matches for every query: a
    ///     <c>min: 1</c> query is below its minimum, a query with no constraint matches nothing, and a
    ///     <c>count: 0</c> query passes.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_EmptyDocument_ReportsZeroCount()
    {
        // Act - an empty file; an empty stream has no document
        var belowMinimum = RunQuery(string.Empty, new FileAssertQueryData { Query = "tools", Min = 1 });
        var noConstraint = RunQuery(string.Empty, new FileAssertQueryData { Query = "tools" });
        var countZero = RunQuery(string.Empty, new FileAssertQueryData { Query = "tools", Count = 0 });

        // Assert - no documents means 0 matches
        Assert.Multiple(
            () => Assert.Contains("which is below the minimum of 1", Assert.Single(belowMinimum), StringComparison.Ordinal),
            () => Assert.Contains("matched nothing", Assert.Single(noConstraint), StringComparison.Ordinal),
            () => Assert.Empty(countZero));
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
    private static List<string> RunQuery(string content, FileAssertQueryData query) =>
        RunQueryWith(File.WriteAllText, content, query);

    /// <summary>
    ///     Runs the YAML assertion for one query against the given bytes and returns the errors it wrote.
    /// </summary>
    /// <param name="content">The bytes of the file to check.</param>
    /// <param name="query">The query data to apply.</param>
    /// <returns>The error messages written while the assertion ran.</returns>
    private static List<string> RunQuery(byte[] content, FileAssertQueryData query) =>
        RunQueryWith(File.WriteAllBytes, content, query);

    /// <summary>
    ///     Writes the content to a temporary file with the given writer, runs the assertion on it, and removes the file.
    /// </summary>
    /// <typeparam name="T">The type of the content.</typeparam>
    /// <param name="write">The writer of the content to a path.</param>
    /// <param name="content">The content of the file to check.</param>
    /// <param name="query">The query data to apply.</param>
    /// <returns>The error messages written while the assertion ran.</returns>
    private static List<string> RunQueryWith<T>(Action<string, T> write, T content, FileAssertQueryData query)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            write(tempFile, content);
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
    ///     Verifies that a document nested far beyond the fixed nesting limit (64 levels) fails that file with the
    ///     reason instead of escaping as an exception.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_ExcessiveNesting_FailsFileCleanly()
    {
        // Arrange - 100,000 nested flow sequences
        var query = new FileAssertQueryData { Query = "name" };

        // Act
        var errors = RunQuery(new string('[', 100_000), query);

        // Assert - one failure that names the file kind and carries the reason, which names the limit
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document: ", error, StringComparison.Ordinal);
        Assert.Contains("maximum nesting depth of 64", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a malformed plain scalar (regression found by fuzzing) fails that file cleanly.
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
    ///     Verifies that a document with an alias after a NUL character in a plain scalar (found by fuzzing) fails
    ///     that file cleanly and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_AliasAfterNulInScalar_FailsFileCleanly()
    {
        // Arrange - the smallest document found that made the node loader throw ArgumentException
        var query = new FileAssertQueryData { Query = "name" };

        // Act
        var errors = RunQuery(": a\0*b", query);

        // Assert - one parse failure for the file, with a reason
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document: ", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a mapping key that is an alias of an anchor that is not defined before it (found by fuzzing)
    ///     fails that file cleanly instead of ending the process.
    /// </summary>
    /// <param name="content">A document with an alias key of an anchor defined later or never.</param>
    [Theory]
    [InlineData("a: 1\n*b: &b 1\n")]
    [InlineData("a: 1\n*b : &b 1\n")]
    [InlineData("{a: 1, *b : &b 1}")]
    [InlineData("a: 1\n? *b\n: &b 1\n")]
    public void FileAssertYamlAssert_Run_ForwardAliasKey_FailsFileCleanly(string content)
    {
        // Arrange
        var query = new FileAssertQueryData { Query = "a" };

        // Act
        var errors = RunQuery(content, query);

        // Assert - one parse failure for the file
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document whose mapping key is an alias of a collection that contains itself (found by
    ///     fuzzing) fails that file cleanly instead of ending the process.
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
    ///     Verifies that a mapping key that is a collection reached through an alias (which the old loader refused)
    ///     loads, and the queries of the document are still answered.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_CollectionAliasKeyThatLoads_IsQueriedWithoutCrash()
    {
        // Arrange - the key is an alias of a sequence; no query can name it
        var query = new FileAssertQueryData { Query = "x", Count = 1 };

        // Act
        var errors = RunQuery("x: &a [1]\n*a : 1\n", query);

        // Assert - the sequence 'x' has one item, and nothing failed
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a document whose aliases expand beyond the fixed bound fails that file cleanly, with the
    ///     reason, instead of expanding without end.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_AliasExpansionBomb_FailsFileCleanly()
    {
        // Arrange - six levels of flow sequences of nine aliases of the level below
        var text = new System.Text.StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            text.Append($"l{level}: &l{level} [{items}]\n");
        }

        // Act
        var errors = RunQuery(text.ToString(), new FileAssertQueryData { Query = "l0" });

        // Assert - one failure that names the bound
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document: ", error, StringComparison.Ordinal);
        Assert.Contains("100,000", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a byte that is not UTF-8 is replaced by U+FFFD and does not fail the file, so the document
    ///     is still queried.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_InvalidUtf8Bytes_LoadsWithReplacementCharacters()
    {
        // Arrange - "a: " followed by the byte 0xFF, which is not UTF-8
        byte[] content = [0x61, 0x3A, 0x20, 0xFF, 0x0A];

        // Act
        var errors = RunQuery(content, new FileAssertQueryData { Query = "a", Count = 1 });

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a UTF-16 document with a byte order mark is decoded and queried.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_Utf16Bom_IsDecoded()
    {
        // Arrange - the bytes of "a: 1" in UTF-16 with a byte order mark
        var content = System.Text.Encoding.Unicode.GetPreamble()
            .Concat(System.Text.Encoding.Unicode.GetBytes("a: 1\n"))
            .ToArray();

        // Act
        var errors = RunQuery(content, new FileAssertQueryData { Query = "a", Count = 1 });

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a key written twice fails the file, with the reason and the position of the second key.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_DuplicateKey_FailsFileCleanly()
    {
        // Act
        var errors = RunQuery("a: 1\nb: 2\na: 3\n", new FileAssertQueryData { Query = "a" });

        // Assert
        var error = Assert.Single(errors);
        Assert.EndsWith(
            "could not be parsed as a YAML document: Duplicate key a (line 3, column 1)",
            error,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that numeric and null keys are queried by their text.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_NumericAndNullKeys_AreQueriedByText()
    {
        // Arrange - a numeric key, a key of 'null', and a nested numeric key
        const string Content = "1: a\nnull: b\nx:\n  2: c\n";

        // Act - each query matches the one key by its written text
        var errors = new List<string>();
        foreach (var query in new[] { "1", "null", "x.2" })
        {
            errors.AddRange(RunQuery(Content, new FileAssertQueryData { Query = query, Count = 1 }));
        }

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that only the first document of a stream is queried.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MultiDocument_QueriesFirstDocumentOnly()
    {
        // Arrange
        const string Content = "a: 1\n---\nb: 2\n";

        // Act
        var first = RunQuery(Content, new FileAssertQueryData { Query = "a", Count = 1 });
        var second = RunQuery(Content, new FileAssertQueryData { Query = "b", Count = 0 });

        // Assert - 'a' is found and 'b' (second document) is not
        Assert.Empty(first);
        Assert.Empty(second);
    }

    /// <summary>
    ///     Verifies that a syntax error in a later document fails the file, as it does when the document is the first.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MalformedSecondDocument_FailsFile()
    {
        // Act
        var errors = RunQuery("a: 1\n---\nb: [unclosed\n", new FileAssertQueryData { Query = "a" });

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document: ", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a key written twice in a later document fails the file, although only the first document is
    ///     queried, and that no query is evaluated.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_DuplicateKeyInLaterDocument_FailsFile()
    {
        // Act - the first document is valid and holds 'a'; the second repeats 'b' on line 5
        var errors = RunQuery("a: 1\n---\nb: 1\nc: 2\nb: 3\n", new FileAssertQueryData { Query = "a", Count = 1 });

        // Assert - one parse failure (a passing query would write nothing, a failing one would be a second error)
        var error = Assert.Single(errors);
        Assert.Contains(
            "could not be parsed as a YAML document: Duplicate key b (line 5, column 1)",
            error,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an I/O or access failure while the entry is read fails the file as one that could not be
    ///     read, with no reason, no position, and no exception text.
    /// </summary>
    /// <param name="accessDenied">True for an access failure; false for an I/O failure.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FileAssertYamlAssert_Run_ReadFailure_ReportsCouldNotBeRead(bool accessDenied)
    {
        // Arrange - an entry whose stream fails on the first read, with a message that holds an absolute path
        Exception fault = accessDenied
            ? new UnauthorizedAccessException(@"Access to the path 'C:\secret\data.yaml' is denied.")
            : new IOException(@"The file 'C:\secret\data.yaml' is in use.");
        var assertion = FileAssertYamlAssert.Create([new FileAssertQueryData { Query = "name" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(fault);

        // Act
        assertion.Run(context, container, "data");

        // Assert - exactly the one fixed message
        var error = Assert.Single(context.Errors);
        Assert.Equal("File 'data' could not be read as a YAML document", error);
    }

    /// <summary>
    ///     Verifies that a duplicate key whose text holds a line feed is reported on one line, so the text of a file
    ///     cannot forge a second line of the log.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_DuplicateKeyWithEscapedLineFeed_ErrorIsOneLine()
    {
        // Act - a quoted key with an escaped line feed and carriage return, written twice
        var errors = RunQuery(
            "\"k\\n\\rERROR: forged\": 1\n\"k\\n\\rERROR: forged\": 2\n",
            new FileAssertQueryData { Query = "a" });

        // Assert
        var error = Assert.Single(errors);
        Assert.Multiple(
            () => Assert.DoesNotContain('\n', error),
            () => Assert.DoesNotContain('\r', error),
            () => Assert.Contains("Duplicate key k\\n\\rERROR: forged", error, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that a path that continues through a sequence counts zero, because only mapping keys are followed.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_PathThroughSequence_CountsZero()
    {
        // Arrange - 'servers' is a sequence of two mappings that each hold a 'name'
        const string Content = "app:\n  servers:\n    - name: one\n    - name: two\n";

        // Act
        var sequence = RunQuery(Content, new FileAssertQueryData { Query = "app.servers", Count = 2 });
        var through = RunQuery(Content, new FileAssertQueryData { Query = "app.servers.name", Count = 0 });

        // Assert - the sequence counts its two items; the path through it counts zero
        Assert.Empty(sequence);
        Assert.Empty(through);
    }

    /// <summary>
    ///     Verifies that a key that contains a dot cannot be addressed, because the query is split at every dot.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_KeyContainingDot_CannotBeQueried()
    {
        // Act - the only key is 'a.b'; the query a.b is the path 'a' then 'b'
        var errors = RunQuery("a.b: 1\n", new FileAssertQueryData { Query = "a.b", Count = 0 });

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that tags are data: a tagged node counts like an untagged one.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_TagsAreData_CountLikeUntaggedNodes()
    {
        // Arrange - a tagged scalar, a custom-tagged mapping, a tagged sequence, and a tagged empty mapping
        const string Content = "s: !!str 5\nm: !custom {x: 1}\nq: !!seq [1, 2]\ne: !!map {}\n";

        // Act
        var errors = new List<string>();
        errors.AddRange(RunQuery(Content, new FileAssertQueryData { Query = "s", Count = 1 }));
        errors.AddRange(RunQuery(Content, new FileAssertQueryData { Query = "m", Count = 1 }));
        errors.AddRange(RunQuery(Content, new FileAssertQueryData { Query = "m.x", Count = 1 }));
        errors.AddRange(RunQuery(Content, new FileAssertQueryData { Query = "q", Count = 2 }));
        errors.AddRange(RunQuery(Content, new FileAssertQueryData { Query = "e", Count = 1 }));

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a malformed tag (a tag with no name) fails the file cleanly.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MalformedTag_FailsFileCleanly()
    {
        // Act
        var errors = RunQuery("a: !! x\n", new FileAssertQueryData { Query = "a" });

        // Assert - one clean parse failure for the file, with a reason
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document: ", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that <c>yes</c>, <c>no</c>, <c>on</c>, and <c>off</c> are strings (YAML 1.2), so a query for the
    ///     key still counts them as one scalar.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_YesNoOnOff_AreStrings()
    {
        // Act
        var errors = new List<string>();
        foreach (var query in new[] { "a", "b", "c", "d" })
        {
            errors.AddRange(RunQuery("a: yes\nb: no\nc: on\nd: off\n", new FileAssertQueryData { Query = query, Count = 1 }));
        }

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a merge key is an ordinary key and is not expanded.
    /// </summary>
    [Fact]
    public void FileAssertYamlAssert_Run_MergeKey_IsNotExpanded()
    {
        // Arrange - 'd' merges the anchor 'base' with a merge key
        const string Content = "base: &b {x: 1}\nd:\n  <<: *b\n";

        // Act
        var merged = RunQuery(Content, new FileAssertQueryData { Query = "d.<<", Count = 1 });
        var expanded = RunQuery(Content, new FileAssertQueryData { Query = "d.x", Count = 0 });

        // Assert
        Assert.Empty(merged);
        Assert.Empty(expanded);
    }

    /// <summary>
    ///     Verifies that NUL and other control characters fail the file cleanly.
    /// </summary>
    /// <param name="content">A document with a control character.</param>
    [Theory]
    [InlineData("a: b\0c\n")]
    [InlineData("a: b\u0001c\n")]
    public void FileAssertYamlAssert_Run_NulAndControlCharacters_FailFileCleanly(string content)
    {
        // Act
        var errors = RunQuery(content, new FileAssertQueryData { Query = "a" });

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as a YAML document: ", error, StringComparison.Ordinal);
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
