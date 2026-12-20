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
///     Unit tests for the <see cref="FileAssertHtmlAssert"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertHtmlAssertTests
{
    private const string SampleHtml = """
        <!DOCTYPE html>
        <html>
        <head><title>Test Page</title></head>
        <body>
          <h1>Header One</h1>
          <h2>Header Two</h2>
          <p>Paragraph one</p>
          <p>Paragraph two</p>
        </body>
        </html>
        """;

    /// <summary>
    ///     Verifies that Create succeeds given valid query data.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Create_ValidData_CreatesHtmlAssert()
    {
        // Arrange
        var data = new List<FileAssertQueryData>
        {
            new() { Query = "//p", Count = 2 }
        };

        // Act
        var htmlAssert = FileAssertHtmlAssert.Create(data);

        // Assert
        Assert.NotNull(htmlAssert);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertHtmlAssert.Create(null!));
    }

    /// <summary>
    ///     Verifies that a query with a control character, a bidirectional control, and far more characters than the
    ///     text bound allows is escaped and bounded in every message that echoes it: an invalid expression and an
    ///     expression that matches nothing.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_UnsafeQuery_MessageIsEscapedAndBounded()
    {
        // Arrange - one query that is not valid XPath and one that is valid but matches nothing
        using var temp = new TemporaryDirectory();
        File.WriteAllText(temp.GetFilePath("page.html"), SampleHtml);
        var htmlAssert = FileAssertHtmlAssert.Create(
        [
            new FileAssertQueryData { Query = "//\u0001\u202E" + new string('q', 300) + "[" },
            new FileAssertQueryData { Query = "//" + new string('q', 300) }
        ]);
        using var context = Context.Create(["--silent"]);
        using var container = new DirectoryFileContainer(temp.DirectoryPath);

        // Act
        htmlAssert.Run(context, container, "page.html");

        // Assert - one message for each query, each showing the query escaped and cut at the text bound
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
    ///     Verifies that Run produces no error when the XPath count matches exactly.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_ExactCount_Matches_NoError()
    {
        // Arrange - write sample HTML with 2 paragraph elements
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p", Count = 2 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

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
    public void FileAssertHtmlAssert_Run_ExactCount_Mismatch_WritesError()
    {
        // Arrange - sample HTML has 2 paragraphs but we assert count = 5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p", Count = 5 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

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
    public void FileAssertHtmlAssert_Run_MinMaxCount_WithinBounds_NoError()
    {
        // Arrange - sample HTML has 2 paragraphs; assert min=1, max=4
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p", Min = 1, Max = 4 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run parses syntactically imperfect HTML (missing closing tags) leniently
    ///     and still evaluates XPath queries successfully.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_MalformedHtml_ParsesAndQueriesSuccessfully_NoError()
    {
        // Arrange - HTML with missing closing </li>, </ul>, </body>, and </html> tags
        const string malformedHtml = """
            <html>
            <body>
            <ul>
              <li>Item one
              <li>Item two
              <li>Item three
            """;
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, malformedHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//li", Count = 3 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act - the lenient parser repairs the markup so the XPath query can run
            htmlAssert.Run(context, container, fileName);

            // Assert - all three list items are found despite the missing closing tags
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file does not exist and cannot be parsed.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_NonExistentFile_WritesError()
    {
        // Arrange - use a filename that does not exist inside the temp directory to trigger a parse failure
        var missingFileName = $"does_not_exist_{Guid.NewGuid():N}.html";
        var data = new List<FileAssertQueryData> { new() { Query = "//p", Count = 1 } };
        var htmlAssert = FileAssertHtmlAssert.Create(data);
        using var context = Context.Create(["--silent"]);
        using var container = new DirectoryFileContainer(Path.GetTempPath());

        // Act
        htmlAssert.Run(context, container, missingFileName);

        // Assert
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that Run reports an error when the XPath query has invalid syntax.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_InvalidXPathQuery_WritesError()
    {
        // Arrange - valid HTML but an XPath expression with invalid syntax
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p[invalid", Count = 1 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when an XPath query selects HTML nodes by exact text.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_XPathExactTextMatch_Matches_NoError()
    {
        // Arrange - sample HTML has a <p> with text "Paragraph one"; query for exact match
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p[text()='Paragraph one']", Count = 1 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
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
    public void FileAssertHtmlAssert_Run_XPathExactTextMatch_NoMatch_WritesError()
    {
        // Arrange - no <p> has text "No such paragraph"; query should return 0 nodes
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p[text()='No such paragraph']", Min = 1 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when an XPath contains() predicate matches an HTML node.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_XPathContainsText_Matches_NoError()
    {
        // Arrange - sample HTML has paragraphs containing "Paragraph"; substring query returns 2
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p[contains(text(),'Paragraph')]", Count = 2 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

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
    public void FileAssertHtmlAssert_Run_XPathContainsText_NoMatch_WritesError()
    {
        // Arrange - no <p> contains "xyz"; contains() query returns 0 nodes
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p[contains(text(),'xyz')]", Min = 1 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the node count is below the minimum.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_MinCount_BelowMinimum_WritesError()
    {
        // Arrange - sample HTML has 2 paragraphs; assert min = 5
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p", Min = 5 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the node count exceeds the maximum.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_MaxCount_ExceedsMaximum_WritesError()
    {
        // Arrange - sample HTML has 2 paragraphs; assert max = 1
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, SampleHtml);
            var data = new List<FileAssertQueryData> { new() { Query = "//p", Max = 1 } };
            var htmlAssert = FileAssertHtmlAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            htmlAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run reports an IO error when the entry cannot be opened.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_UnauthorizedAccess_WritesError()
    {
        // Arrange - a container whose OpenEntry raises an access-denied failure
        var data = new List<FileAssertQueryData> { new() { Query = "//p", Count = 1 } };
        var htmlAssert = FileAssertHtmlAssert.Create(data);
        var context = new CapturingContext();
        var container = new ThrowingFileContainer();

        // Act
        htmlAssert.Run(context, container, "page.html");

        // Assert: the IO failure is reported
        var error = Assert.Single(context.Errors);
        Assert.Contains("could not be parsed as an HTML document", error);
    }

    /// <summary>
    ///     Runs the HTML assertion for one query against the given content and returns the errors it wrote.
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
            var assertion = FileAssertHtmlAssert.Create([query]);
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
    public void FileAssertHtmlAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError()
    {
        // Arrange - a query that is absent from the content and declares no constraint
        var query = new FileAssertQueryData { Query = "//missing" };

        // Act
        var errors = RunQuery("<html><body><p>x</p></body></html>", query);

        // Assert - the implicit minimum of one match is violated and the message names the query
        var error = Assert.Single(errors);
        Assert.Contains("query '//missing' matched nothing", error);
        Assert.Contains("must match at least once", error);
    }

    /// <summary>
    ///     Verifies that Run reports no error when a query that declares no constraint matches once or more.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_QueryWithoutConstraint_Matches_NoError()
    {
        // Arrange - a query that is present in the content and declares no constraint
        var query = new FileAssertQueryData { Query = "//p" };

        // Act
        var errors = RunQuery("<html><body><p>x</p></body></html>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>count: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_CountZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit count of zero states that the emptiness is intended
        var query = new FileAssertQueryData { Query = "//missing", Count = 0 };

        // Act
        var errors = RunQuery("<html><body><p>x</p></body></html>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that an explicit <c>min: 0</c> replaces the implicit minimum, so no match is accepted.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_MinZero_MatchesNothing_NoError()
    {
        // Arrange - an explicit minimum of zero is the documented opt-out of the implicit minimum
        var query = new FileAssertQueryData { Query = "//missing", Min = 0 };

        // Act
        var errors = RunQuery("<html><body><p>x</p></body></html>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a query with only a maximum does not get the implicit minimum.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_MaxOnly_MatchesNothing_NoError()
    {
        // Arrange - any declared constraint replaces the default, so a lone maximum accepts no match
        var query = new FileAssertQueryData { Query = "//missing", Max = 5 };

        // Act
        var errors = RunQuery("<html><body><p>x</p></body></html>", query);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when the query list is empty.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Create_EmptyQueryList_ThrowsInvalidOperationException()
    {
        // Arrange - no queries declared at all
        var data = new List<FileAssertQueryData>();

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertHtmlAssert.Create(data));

        // Assert
        Assert.Contains("HTML assertion must specify at least one query", ex.Message);
    }

    /// <summary>
    ///     Verifies that a parser failure of a type the HTML unit does not know (HtmlAgilityPack throws a plain
    ///     exception for some documents) fails that file with the reason instead of escaping.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_ParserThrowsUnexpectedException_FailsFileWithReason()
    {
        // Arrange - an entry whose stream fails with an exception type outside the I/O family
        var assertion = FileAssertHtmlAssert.Create([new FileAssertQueryData { Query = "//p" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new NotSupportedException("parser gave up"));

        // Act
        assertion.Run(context, container, "page.html");

        // Assert - one failure naming the file and the reason
        var error = Assert.Single(context.Errors);
        Assert.Equal("File 'page.html' could not be parsed as an HTML document: parser gave up", error);
    }

    /// <summary>
    ///     Verifies that an entry stream that fails with <see cref="InvalidDataException"/> (the exception that
    ///     corrupt archive data raises) fails that file with the reason and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_CorruptEntryStream_FailsFileWithReason()
    {
        // Arrange - an entry whose stream reports corrupt data on the first read
        var assertion = FileAssertHtmlAssert.Create([new FileAssertQueryData { Query = "//p" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new InvalidDataException("A local file header is corrupt."));

        // Act
        assertion.Run(context, container, "page.html");

        // Assert - one failure naming the file and the reason
        var error = Assert.Single(context.Errors);
        Assert.Equal(
            "File 'page.html' could not be parsed as an HTML document: A local file header is corrupt.", error);
    }

    /// <summary>
    ///     Verifies that a reason that carries a line feed (a hostile entry or parser message) is escaped, so the
    ///     failure stays one line and cannot forge a further message.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_InvalidDataExceptionMessageWithLineFeed_IsEscaped()
    {
        // Arrange - an entry whose stream fails with a message that tries to forge a second line
        var assertion = FileAssertHtmlAssert.Create([new FileAssertQueryData { Query = "//p" }]);
        var context = new CapturingContext();
        var container = new FaultingFileContainer(new InvalidDataException("bad\r\nFile 'x' forged"));

        // Act
        assertion.Run(context, container, "page.html");

        // Assert - one failure on one line, with the escaped text
        var error = Assert.Single(context.Errors);
        Assert.DoesNotContain('\n', error);
        Assert.DoesNotContain('\r', error);
        Assert.Equal(
            "File 'page.html' could not be parsed as an HTML document: bad\\r\\nFile 'x' forged", error);
    }

    /// <summary>
    ///     Verifies that resource exhaustion raised while an HTML document is parsed is not turned into an ordinary
    ///     parse error: it propagates to the caller (the safety net of the file), while a plain exception is still a
    ///     parse failure of that file.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_OutOfMemoryWhileParsing_PropagatesInsteadOfParseError()
    {
        // Arrange - an entry whose stream runs out of memory on the first read, and one that fails with a plain exception
        var assertion = FileAssertHtmlAssert.Create([new FileAssertQueryData { Query = "//p" }]);
        var memoryContext = new CapturingContext();
        var plainContext = new CapturingContext();

        // Act
        var thrown = Assert.Throws<OutOfMemoryException>(
            () => assertion.Run(memoryContext, new FaultingFileContainer(new OutOfMemoryException("no memory")), "page.html"));
        assertion.Run(plainContext, new FaultingFileContainer(new Exception("parser failure")), "page.html");

        // Assert - nothing was reported for the fatal one, and the plain failure is a parse error of the file
        Assert.Equal("no memory", thrown.Message);
        Assert.Empty(memoryContext.Errors);
        Assert.Equal("File 'page.html' could not be parsed as an HTML document: parser failure", Assert.Single(plainContext.Errors));
    }

    /// <summary>
    ///     Verifies that a query that does not select nodes (a number such as <c>count(//p)</c>) fails with a
    ///     message that says what a query must be, and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_NonNodeQuery_FailsWithClearMessage()
    {
        // Arrange - count() evaluates to a number, not a node set
        var query = new FileAssertQueryData { Query = "count(//p)", Min = 0 };

        // Act
        var errors = RunQuery("<html><body><p>x</p></body></html>", query);

        // Assert - the message names the query and says that it must select nodes
        var error = Assert.Single(errors);
        Assert.Contains("query 'count(//p)'", error, StringComparison.Ordinal);
        Assert.Contains("is not a valid XPath expression that selects nodes", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Runs the HTML assertion for one query against the given content under the given limits and returns the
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
            var assertion = FileAssertHtmlAssert.Create([new FileAssertQueryData { Query = "//p", Min = 0 }], limits);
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
    ///     Builds an HTML document whose elements nest the given number of levels, left unclosed as sloppy HTML often is.
    /// </summary>
    /// <param name="levels">The number of nested elements.</param>
    /// <returns>The document text.</returns>
    private static string NestedHtml(int levels) => string.Concat(Enumerable.Repeat("<div>", levels)) + "<p>x</p>";

    /// <summary>
    ///     Verifies that an HTML file larger than the document limit fails with a message that names the limit.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_OverDocumentLimit_FailsFileNamingLimit()
    {
        // Arrange - a document of more than 1,024 bytes
        var content = "<p>" + new string('x', 1100) + "</p>";

        // Act
        var (errors, fileName) = RunWithLimits(content, InputLimits.Small);

        // Assert
        var error = Assert.Single(errors);
        Assert.Equal(
            $"File '{fileName}' could not be parsed as an HTML document: " +
            "The HTML document exceeds the fixed limit of 1,024 bytes",
            error);
    }

    /// <summary>
    ///     Verifies that a document nested deeper than the limit fails, the parser's plain exception being mapped to a
    ///     failure of the file that names the limit value.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_NestingOverLimit_FailsFile()
    {
        // Arrange - ten levels against a limit of five
        var content = NestedHtml(10);

        // Act
        var (errors, fileName) = RunWithLimits(content, InputLimits.Small);

        // Assert - one failure for the file, which names the nesting limit of five
        var error = Assert.Single(errors);
        Assert.StartsWith($"File '{fileName}' could not be parsed as an HTML document: ", error, StringComparison.Ordinal);
        Assert.Contains("5 nested", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document nested within the limit is parsed and queried.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_NestingWithinLimit_IsChecked()
    {
        // Arrange - three levels against a limit of five
        var content = NestedHtml(3);

        // Act
        var (errors, _) = RunWithLimits(content, InputLimits.Small);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    ///     Verifies that a document nested 100,000 levels deep, which takes the parser minutes without the nesting
    ///     option, fails with the default nesting limit.
    /// </summary>
    [Fact]
    public void FileAssertHtmlAssert_Run_VeryDeepDocument_FailsWithDefaultNestingLimit()
    {
        // Arrange - 100,000 unclosed elements
        var content = NestedHtml(100_000);

        // Act
        var (errors, fileName) = RunWithLimits(content, null);

        // Assert
        var error = Assert.Single(errors);
        Assert.StartsWith($"File '{fileName}' could not be parsed as an HTML document: ", error, StringComparison.Ordinal);
        Assert.Contains("1000 nested", error, StringComparison.Ordinal);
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
        public IReadOnlyList<string> GetEntries() => ["page.html"];

        /// <inheritdoc/>
        public Stream OpenEntry(string entryPath) => throw new UnauthorizedAccessException("denied");

        /// <inheritdoc/>
        public long GetEntrySize(string entryPath) => 0;

        /// <inheritdoc/>
        public string GetDisplayPath(string entryPath) => entryPath;
    }

    /// <summary>
    ///     A file container whose entry opens normally but whose stream fails with the given exception on the
    ///     first read, to simulate corrupt archive data or a parser failure.
    /// </summary>
    /// <param name="fault">The exception that every read of the entry stream throws.</param>
    private sealed class FaultingFileContainer(Exception fault) : IFileContainer
    {
        /// <inheritdoc/>
        public IReadOnlyList<string> GetEntries() => ["page.html"];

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
