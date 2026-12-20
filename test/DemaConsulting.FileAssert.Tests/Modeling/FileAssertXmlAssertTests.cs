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
    ///     Verifies that a query with a control character, a bidirectional control, and far more characters than the
    ///     text bound allows is escaped and bounded in every message that echoes it: an invalid expression, an
    ///     expression that matches nothing, and a query that is rejected when the assertion is created.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_UnsafeQuery_MessageIsEscapedAndBounded()
    {
        // Arrange - one query that is not valid XPath and one that is valid but matches nothing
        using var temp = new TemporaryDirectory();
        File.WriteAllText(temp.GetFilePath("data.xml"), SampleXml);
        var invalidQuery = "//\u0001\u202E" + new string('q', 300);
        var unmatchedQuery = "//" + new string('q', 300);
        var xmlAssert = FileAssertXmlAssert.Create(
        [
            new FileAssertQueryData { Query = invalidQuery },
            new FileAssertQueryData { Query = unmatchedQuery }
        ]);
        using var context = Context.Create(["--silent"]);
        using var container = new DirectoryFileContainer(temp.DirectoryPath);

        // Act
        xmlAssert.Run(context, container, "data.xml");

        // Assert - both messages show the query escaped and cut at the text bound
        Assert.Equal(2, context.ErrorMessages.Count);
        foreach (var message in context.ErrorMessages)
        {
            Assert.DoesNotContain(new string('q', 200), message, StringComparison.Ordinal);
            Assert.Contains(new string('q', 100), message, StringComparison.Ordinal);
            Assert.Contains("...", message, StringComparison.Ordinal);
            Assert.DoesNotContain('\u0001', message);
            Assert.DoesNotContain('\u202E', message);
        }

        Assert.Contains("\\u0001\\u202E", context.ErrorMessages[0], StringComparison.Ordinal);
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
    ///     Runs the XML assertion for one query against the given raw bytes and returns the errors it wrote.
    /// </summary>
    /// <param name="content">The bytes of the file to check.</param>
    /// <param name="query">The query data to apply.</param>
    /// <returns>The error messages written while the assertion ran.</returns>
    private static List<string> RunBytes(byte[] content, FileAssertQueryData query)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, content);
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
    ///     Verifies that a query that does not select elements (a number, a string, a Boolean, an attribute, or
    ///     text) fails that query with a clear message instead of throwing.
    /// </summary>
    /// <param name="xpath">The query that does not select elements.</param>
    [Theory]
    [InlineData("count(//item)")]
    [InlineData("string(//item)")]
    [InlineData("not(//item)")]
    [InlineData("//item/@id")]
    [InlineData("//item/text()")]
    public void FileAssertXmlAssert_Run_NonElementQuery_FailsWithClearMessage(string xpath)
    {
        // Arrange - the evaluator throws InvalidOperationException for these results
        var query = new FileAssertQueryData { Query = xpath, Min = 0 };

        // Act
        var errors = RunQuery("<root><item id=\"1\">one</item></root>", query);

        // Assert - one failure that names the query and says what a query must select
        var error = Assert.Single(errors);
        Assert.Contains($"query '{xpath}' must select elements", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a malformed XPath expression still reports the invalid-expression message.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_MalformedXPath_ReportsInvalidExpression()
    {
        // Arrange - an expression with an unbalanced predicate
        var query = new FileAssertQueryData { Query = "//item[", Min = 0 };

        // Act
        var errors = RunQuery("<root><item/></root>", query);

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("is not a valid XPath expression", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document that uses a DTD to define nested entities (an entity-expansion bomb) is inert:
    ///     the DTD is ignored, no entity is expanded, and a reference to such an entity fails the file at once.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_DtdEntityBomb_IsInertAndFailsFile()
    {
        // Arrange - each entity is ten copies of the previous one; fully expanded the last is 10^9 characters
        var entities = string.Concat(Enumerable.Range(1, 9).Select(i => $"<!ENTITY e{i} \"&e{i - 1};&e{i - 1};&e{i - 1};&e{i - 1};&e{i - 1};&e{i - 1};&e{i - 1};&e{i - 1};&e{i - 1};&e{i - 1};\">"));
        var bomb = $"<?xml version=\"1.0\"?><!DOCTYPE root [<!ENTITY e0 \"ha\">{entities}]><root>&e9;</root>";
        var query = new FileAssertQueryData { Query = "//root", Min = 0 };

        // Act
        var errors = RunQuery(bomb, query);

        // Assert - the file fails to parse (the entity is undeclared once the DTD is ignored)
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as an XML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document that merely carries a document type declaration (a DOCTYPE with an internal
    ///     subset) is still accepted and queried: the declaration is skipped, not rejected.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_DoctypeDeclaration_IsAcceptedAndIgnored()
    {
        // Arrange - a DOCTYPE with an internal subset that no content refers to
        var query = new FileAssertQueryData { Query = "//item", Count = 1 };

        // Act
        var errors = RunQuery("<!DOCTYPE root [<!ENTITY x \"y\">]><root><item/></root>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a document type declaration that names an external DTD is accepted and that nothing
    ///     is fetched: no resolver is set, so the reference is never followed.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_ExternalDtdReference_IsNotFollowed()
    {
        // Arrange - an external DTD on a port that cannot be reached; following it would fail or hang
        var query = new FileAssertQueryData { Query = "//item", Count = 1 };

        // Act
        var errors = RunQuery("<!DOCTYPE root SYSTEM \"http://127.0.0.1:9/never.dtd\"><root><item/></root>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a reference to an entity that no DTD of the document is read to declare fails the file
    ///     as a file that cannot be parsed.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_UndeclaredEntityReference_FailsFile()
    {
        // Arrange - a custom entity reference with no DTD in the document
        var query = new FileAssertQueryData { Query = "//root", Min = 0 };

        // Act
        var errors = RunQuery("<root>&custom;</root>", query);

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as an XML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an XML declaration that holds bytes the reader cannot decode, which made the XML reader
    ///     throw an <see cref="ArgumentOutOfRangeException"/>, fails that file with the reason (regression found
    ///     by fuzzing).
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_UndecodableBytesInDeclaration_FailsFileCleanly()
    {
        // Arrange - the smallest input found: one 0xFF byte inside the version value of the declaration
        var content = new List<byte>();
        content.AddRange(System.Text.Encoding.ASCII.GetBytes("<?xml version=\"1.0"));
        content.Add(0xFF);
        content.AddRange(System.Text.Encoding.ASCII.GetBytes("\" encoding=\"utf-8\"?><root/>"));
        var query = new FileAssertQueryData { Query = "//root", Min = 0 };

        // Act
        var errors = RunBytes([.. content], query);

        // Assert - one failure for the file, whichever way the reader reported the problem
        var error = Assert.Single(errors);
        Assert.Contains("could not be parsed as an XML document", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an entry stream that fails with <see cref="InvalidDataException"/> (the exception that
    ///     corrupt archive data raises) fails that file with the reason and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_CorruptEntryStream_FailsFileWithReason()
    {
        // Arrange - an entry whose stream reports corrupt data on the first read
        var assertion = FileAssertXmlAssert.Create([new FileAssertQueryData { Query = "//item" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new InvalidDataException("A local file header is corrupt."));

        // Act
        assertion.Run(context, container, "data");

        // Assert - one failure naming the file and the reason
        var error = Assert.Single(context.Errors);
        Assert.Equal(
            "File 'data' could not be parsed as an XML document: A local file header is corrupt.", error);
    }

    /// <summary>
    ///     Verifies that a reason that carries a line feed (a hostile entry or parser message) is escaped, so the
    ///     failure stays one line and cannot forge a further message.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped()
    {
        // Arrange - an entry whose stream fails with a message that tries to forge a second line
        var assertion = FileAssertXmlAssert.Create([new FileAssertQueryData { Query = "//item" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new InvalidDataException("bad\r\nFile 'x' forged"));

        // Act
        assertion.Run(context, container, "data");

        // Assert - one failure on one line, with the escaped text
        var error = Assert.Single(context.Errors);
        Assert.DoesNotContain('\n', error);
        Assert.DoesNotContain('\r', error);
        Assert.Equal(
            "File 'data' could not be parsed as an XML document: bad\\r\\nFile 'x' forged", error);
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
    ///     Runs the XML assertion for one query against the given content under the given limits and returns the
    ///     errors it wrote.
    /// </summary>
    /// <param name="content">The content of the file to check.</param>
    /// <param name="limits">The fixed limits to apply, or null for the defaults.</param>
    /// <returns>The error messages and the name of the file.</returns>
    private static (List<string> Errors, string FileName) RunWithLimits(string content, InputLimits? limits)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, content);
            var assertion = FileAssertXmlAssert.Create([new FileAssertQueryData { Query = "//a", Min = 0 }], limits);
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
    ///     Builds an XML document whose elements nest the given number of levels.
    /// </summary>
    /// <param name="levels">The number of nested elements.</param>
    /// <param name="close">Whether to write the closing tags, which makes the document well-formed.</param>
    /// <returns>The document text.</returns>
    private static string NestedXml(int levels, bool close) =>
        string.Concat(Enumerable.Repeat("<a>", levels)) + (close ? string.Concat(Enumerable.Repeat("</a>", levels)) : string.Empty);

    /// <summary>
    ///     Verifies that an XML file larger than the document limit fails with a message that names the limit.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_OverDocumentLimit_FailsFileNamingLimit()
    {
        // Arrange - a well-formed document of more than 1,024 bytes
        var content = "<a>" + new string('x', 1100) + "</a>";

        // Act
        var (errors, fileName) = RunWithLimits(content, InputLimits.Small);

        // Assert
        var error = Assert.Single(errors);
        Assert.Equal(
            $"File '{fileName}' could not be parsed as an XML document: " +
            "The XML document exceeds the fixed limit of 1,024 bytes",
            error);
    }

    /// <summary>
    ///     Verifies that a document nested deeper than the limit fails with a message that names the limit.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_NestingOverLimit_FailsFile()
    {
        // Arrange - six levels against a limit of five
        var content = NestedXml(6, close: true);

        // Act
        var (errors, fileName) = RunWithLimits(content, InputLimits.Small);

        // Assert
        var error = Assert.Single(errors);
        Assert.Equal(
            $"File '{fileName}' could not be parsed as an XML document: " +
            "The XML document is nested deeper than the fixed limit of 5 levels",
            error);
    }

    /// <summary>
    ///     Verifies that a document nested exactly as deep as the limit is parsed and queried.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_NestingAtLimit_IsChecked()
    {
        // Arrange - five levels against a limit of five
        var content = NestedXml(5, close: true);

        // Act
        var (errors, _) = RunWithLimits(content, InputLimits.Small);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a document nested 100,000 levels deep, which would take half a minute to parse without the
    ///     guard, fails with the nesting limit of the default limits.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_VeryDeepDocument_FailsWithDefaultNestingLimit()
    {
        // Arrange - 100,000 unclosed elements (the guard stops long before the end)
        var content = NestedXml(100_000, close: false);

        // Act
        var (errors, fileName) = RunWithLimits(content, null);

        // Assert
        var error = Assert.Single(errors);
        Assert.Equal(
            $"File '{fileName}' could not be parsed as an XML document: " +
            "The XML document is nested deeper than the fixed limit of 1,000 levels",
            error);
    }

    /// <summary>
    ///     Verifies that a document nested exactly as deep as the default limit is parsed and queried.
    /// </summary>
    [Fact]
    public void FileAssertXmlAssert_Run_DepthAtDefaultLimit_IsChecked()
    {
        // Arrange - 1,000 levels against the default limit of 1,000
        var content = NestedXml(1000, close: true);

        // Act
        var (errors, _) = RunWithLimits(content, null);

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
