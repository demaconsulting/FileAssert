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
///     Unit tests for the <see cref="FileAssertXmlAssert"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertXmlAssertTests
{
    private const string SampleXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <root>
          <item>one</item>
          <item>two</item>
          <item>three</item>
        </root>
        """;

    /// <summary>
    ///     Verifies that Create succeeds given valid query data.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Create_ValidData_CreatesXmlAssert()
    {
        // Arrange
        var data = new List<FileAssertQueryData>
        {
            new() { Query = "//item", Count = 3 }
        };

        // Act
        var xmlAssert = FileAssertXmlAssert.Create(data);

        // Assert
        Assert.NotNull(xmlAssert);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertXmlAssert.Create(null!));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when a query is blank.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Create_BlankQuery_ThrowsInvalidOperationException()
    {
        // Arrange: query data whose query string is blank (whitespace)
        var data = new List<FileAssertQueryData>
        {
            new() { Query = "   ", Count = 1 }
        };

        // Act / Assert: a blank query is rejected
        Assert.Throws<InvalidOperationException>(() => FileAssertXmlAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file cannot be parsed as XML.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_InvalidFile_WritesError()
    {
        // Arrange - create a non-XML file
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "this is not XML");
            var data = new List<FileAssertQueryData> { new() { Query = "//item", Count = 1 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the XPath count matches exactly.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_ExactCount_Matches_NoError()
    {
        // Arrange - write sample XML with 3 item elements
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item", Count = 3 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the XPath count does not match exactly.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_ExactCount_Mismatch_WritesError()
    {
        // Arrange - sample XML has 3 items but we assert count = 5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item", Count = 5 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when the XPath count is within min/max bounds.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_MinMaxCount_WithinBounds_NoError()
    {
        // Arrange - sample XML has 3 items; assert min=2, max=5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item", Min = 2, Max = 5 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the XPath query is invalid syntax.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_InvalidXPathQuery_WritesError()
    {
        // Arrange - valid XML but an XPath expression with invalid syntax
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item[invalid", Count = 1 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when an XPath query selects nodes by exact text content.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_XPathExactTextMatch_Matches_NoError()
    {
        // Arrange - sample XML has an item with text "two"; query for exact match should return 1
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item[text()='two']", Count = 1 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the XPath query result exceeds the maximum count.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_MaxCount_Exceeded_WritesError()
    {
        // Arrange - sample XML has 3 items; assert max=1 so 3 > 1 is a violation
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item", Max = 1 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the XPath query result is below the minimum count.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_MinCount_NotMet_WritesError()
    {
        // Arrange - sample XML has 3 items; assert min=10 so 3 < 10 is a violation
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item", Min = 10 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when an XPath exact text query finds no matching nodes.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_XPathExactTextMatch_NoMatch_WritesError()
    {
        // Arrange - no item has text "four"; exact match query should return 0 nodes
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item[text()='four']", Min = 1 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when an XPath contains() predicate matches a node.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_XPathContainsText_Matches_NoError()
    {
        // Arrange - sample XML has an item with text "three"; substring "hre" matches
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item[contains(text(),'hre')]", Count = 1 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when an XPath contains() predicate finds no matching nodes.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_XPathContainsText_NoMatch_WritesError()
    {
        // Arrange - no item contains "xyz"; contains() query returns 0 nodes
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleXml);
            var data = new List<FileAssertQueryData> { new() { Query = "//item[contains(text(),'xyz')]", Min = 1 } };
            var xmlAssert = FileAssertXmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            xmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Runs the XML assertion for one query against the given content and returns the errors it wrote.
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
            var assertion = FileAssertXmlAssert.Create([query]);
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
    public void FileAssertXmlAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError()
    {
        // Arrange - a query that is absent from the content and declares no constraint
        var query = new FileAssertQueryData { Query = "//missing" };

        // Act
        var errors = RunQuery("<root><item/></root>", query);

        // Assert - the implicit minimum of one match is violated and the message names the query
        var error = Assert.Single(errors);
        Assert.Contains("query '//missing' matched nothing", error);
        Assert.Contains("must match at least once", error);
    }

    /// <summary>
    ///     Verifies that Run reports no error when a query that declares no constraint matches once or more.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_QueryWithoutConstraint_Matches_NoError()
    {
        // Arrange - a query that is present in the content and declares no constraint
        var query = new FileAssertQueryData { Query = "//item" };

        // Act
        var errors = RunQuery("<root><item/></root>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>count: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_CountZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit count of zero states that the emptiness is intended
        var query = new FileAssertQueryData { Query = "//missing", Count = 0 };

        // Act
        var errors = RunQuery("<root><item/></root>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>min: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_MinZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit minimum of zero is the documented opt-out of the implicit minimum
        var query = new FileAssertQueryData { Query = "//missing", Min = 0 };

        // Act
        var errors = RunQuery("<root><item/></root>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a query with only a maximum does not get the implicit minimum.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_MaxOnly_MatchesNothing_NoError()
    {
        // Arrange - any declared constraint replaces the default, so a lone maximum accepts no match
        var query = new FileAssertQueryData { Query = "//missing", Max = 5 };

        // Act
        var errors = RunQuery("<root><item/></root>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when the query list is empty.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Create_EmptyQueryList_ThrowsInvalidOperationException()
    {
        // Arrange - no queries declared at all
        var data = new List<FileAssertQueryData>();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertXmlAssert.Create(data));

        // Assert
        Assert.Contains("XML assertion must specify at least one query", ex.Message);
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
}
