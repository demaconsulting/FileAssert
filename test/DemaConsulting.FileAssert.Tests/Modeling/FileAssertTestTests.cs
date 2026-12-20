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
///     Unit tests for the <see cref="FileAssertTest"/> class.
/// </summary>
[Collection("Sequential")]
public class FileAssertTestTests
{
    /// <summary>
    ///     Verifies that Create succeeds given valid data.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_ValidData_CreatesTest()
    {
        // Arrange
        var data = new FileAssertTestData
        {
            Name = "My Test",
            Tags = ["tag1", "tag2"],
            Files = AnyFiles()
        };

        // Act
        var test = FileAssertTest.Create(data);

        // Assert
        Assert.Equal("My Test", test.Name);
        Assert.Equal(2, test.Tags.Count);
        Assert.Single(test.Files);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when no files are declared.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_NoFiles_ThrowsInvalidOperationException()
    {
        // Arrange - a named test whose files list was never given
        var data = new FileAssertTestData { Name = "Alpha", Files = null };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Equal("Test 'Alpha' must specify at least one entry under 'files:'", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when the files list is empty.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_EmptyFiles_ThrowsInvalidOperationException()
    {
        // Arrange - a named test with an empty files list
        var data = new FileAssertTestData { Name = "Alpha", Files = [] };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Equal("Test 'Alpha' must specify at least one entry under 'files:'", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create passes the test name to its file assertions so that their messages name it.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_ValidData_PassesTestNameToFiles()
    {
        // Arrange
        var data = new FileAssertTestData { Name = "Named", Files = AnyFiles() };

        // Act
        var test = FileAssertTest.Create(data);

        // Assert
        Assert.Equal("Named", test.Files[0].TestName);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertTest.Create(null!));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when Name is null.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_NullName_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new FileAssertTestData { Name = null, Files = AnyFiles() };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Contains("name", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when Name is whitespace.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_WhitespaceName_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new FileAssertTestData { Name = "   " };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Contains("name", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create rejects a null or blank tag, which no filter can select and which a filtered
    ///     run would otherwise have to dereference.
    /// </summary>
    /// <param name="tag">The tag text, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FileAssertTest_Create_NullOrBlankTag_ThrowsInvalidOperationException(string? tag)
    {
        // Arrange - a valid first tag followed by the empty one at index 1
        var data = new FileAssertTestData { Name = "Alpha", Tags = ["smoke", tag!], Files = AnyFiles() };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Equal(
            "Test 'Alpha' has an empty tag at index 1 of 'tags:' - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Create rejects a null entry under <c>files:</c> with a clear message.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_NullFileEntry_ThrowsInvalidOperationException()
    {
        // Arrange - a files list that holds a null entry
        var data = new FileAssertTestData { Name = "Alpha", Files = [null!] };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Equal("Test 'Alpha' has an empty entry under 'files:' - add a pattern or remove it", exception.Message);
    }

    /// <summary>
    ///     Verifies that MatchesFilter does not dereference a null filter entry.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_NullFilterEntry_ReturnsFalse()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Alpha",
            Tags = ["smoke"],
            Files = AnyFiles()
        });

        // Act
        var matches = test.MatchesFilter([null!]);

        // Assert - a null filter selects nothing and does not throw
        Assert.False(matches);
    }

    /// <summary>
    ///     Verifies that MatchesFilter returns true when the filter list is empty.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_EmptyFilters_ReturnsTrue()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData { Name = "Alpha", Files = AnyFiles() });

        // Act
        var result = test.MatchesFilter([]);

        // Assert
        Assert.True(result);
    }

    /// <summary>
    ///     Verifies that MatchesFilter returns true when a filter matches the test name.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_MatchingName_ReturnsTrue()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData { Name = "Alpha", Files = AnyFiles() });

        // Act
        var result = test.MatchesFilter(["Alpha"]);

        // Assert
        Assert.True(result);
    }

    /// <summary>
    ///     Verifies that MatchesFilter returns true when a filter matches one of the test's tags.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_MatchingTag_ReturnsTrue()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Alpha",
            Tags = ["smoke", "regression"],
            Files = AnyFiles()
        });

        // Act
        var result = test.MatchesFilter(["smoke"]);

        // Assert
        Assert.True(result);
    }

    /// <summary>
    ///     Verifies that MatchesFilter returns false when no filter matches the name or tags.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_NonMatchingFilter_ReturnsFalse()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Alpha",
            Tags = ["smoke"],
            Files = AnyFiles()
        });

        // Act
        var result = test.MatchesFilter(["Beta"]);

        // Assert
        Assert.False(result);
    }

    /// <summary>
    ///     Verifies that MatchesFilter name comparison is case-insensitive.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_CaseInsensitiveName_ReturnsTrue()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData { Name = "Alpha Test", Files = AnyFiles() });

        // Act
        var result = test.MatchesFilter(["ALPHA TEST"]);

        // Assert
        Assert.True(result);
    }

    /// <summary>
    ///     Verifies that MatchesFilter tag comparison is case-insensitive.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_CaseInsensitiveTag_ReturnsTrue()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Alpha",
            Tags = ["smoke"],
            Files = AnyFiles()
        });

        // Act
        var result = test.MatchesFilter(["SMOKE"]);

        // Assert
        Assert.True(result);
    }

    /// <summary>
    ///     Verifies that Run executes all file assertions in the test.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_RunsAllFiles()
    {
        // Arrange - create a temp directory with files matching two patterns
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "content");
        File.WriteAllText(tempDir.GetFilePath("sample.log"), "log content");
        var data = new FileAssertTestData
        {
            Name = "Run Test",
            Files =
            [
                new FileAssertFileData { Pattern = "*.txt", Min = 1 },
                new FileAssertFileData { Pattern = "*.log", Min = 1 }
            ]
        };
        var test = FileAssertTest.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - min=1 on each file assertion would have produced an error if not found
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that MatchesFilter throws <see cref="ArgumentNullException"/> when filters is null.
    /// </summary>
    [Fact]
    public void FileAssertTest_MatchesFilter_NullFilters_ThrowsArgumentNullException()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData { Name = "Test", Files = AnyFiles() });

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => test.MatchesFilter(null!));
    }

    /// <summary>
    ///     Verifies that Run throws <see cref="ArgumentNullException"/> when context is null.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData { Name = "Test", Files = AnyFiles() });
        var basePath = Directory.GetCurrentDirectory();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => test.Run(null!, basePath));
    }

    /// <summary>
    ///     Verifies that Run throws <see cref="ArgumentNullException"/> when basePath is null.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_NullBasePath_ThrowsArgumentNullException()
    {
        // Arrange
        var test = FileAssertTest.Create(new FileAssertTestData { Name = "Test", Files = AnyFiles() });
        using var context = Context.Create(["--silent"]);

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => test.Run(context, null!));
    }

    /// <summary>
    ///     Verifies that an exception that escapes the checks of one file entry fails the test with the
    ///     unexpected-failure marker and that the next file entry still runs.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_FileEntryThrows_FailsAndRunsNextEntry()
    {
        // Arrange - two entries that match nothing, so each writes a "matched no files" error; the context
        // fails the first such write, which no inner handler of the entry expects
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Files =
            [
                new FileAssertFileData { Pattern = "a-*.none" },
                new FileAssertFileData { Pattern = "b-*.none" }
            ]
        });
        var context = new FailingOnceContext();

        // Act - nothing may be thrown to the caller
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the first entry failed with the marker and the cause, and the second entry still ran
        Assert.Equal(2, context.Errors.Count);
        Assert.Equal(
            "Test 'Docs' pattern 'a-*.none' failed unexpectedly: InvalidOperationException: context broke",
            context.Errors[0]);
        Assert.Contains("pattern 'b-*.none' in test 'Docs' matched no files", context.Errors[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Create keeps the description, trimmed at both ends.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_Description_IsKeptTrimmed()
    {
        // Arrange
        var data = new FileAssertTestData { Name = "Alpha", Description = "  Why it matters  ", Files = AnyFiles() };

        // Act
        var test = FileAssertTest.Create(data);

        // Assert
        Assert.Equal("Why it matters", test.Description);
    }

    /// <summary>
    ///     Verifies that a test without a description has a null description.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_NoDescription_IsNull()
    {
        // Arrange
        var data = new FileAssertTestData { Name = "Alpha", Files = AnyFiles() };

        // Act
        var test = FileAssertTest.Create(data);

        // Assert
        Assert.Null(test.Description);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> for an empty or blank description.
    /// </summary>
    /// <param name="description">The blank description.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void FileAssertTest_Create_BlankDescription_ThrowsInvalidOperationException(string description)
    {
        // Arrange
        var data = new FileAssertTestData { Name = "Alpha", Description = description, Files = AnyFiles() };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Equal("Test 'Alpha' has an empty description - give it a value or remove it", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create rejects a name that holds a line break or another control character, which would
    ///     break the single-line failure header, and accepts a name on one line.
    /// </summary>
    /// <param name="name">The name to try.</param>
    [Theory]
    [InlineData("Alpha\nBeta")]
    [InlineData("Alpha\r\nBeta")]
    [InlineData("Alpha\rBeta")]
    [InlineData("Alpha\tBeta")]
    [InlineData("Alpha\u0000Beta")]
    [InlineData("Alpha\u001bBeta")]
    [InlineData("Alpha\u0085Beta")]
    [InlineData("Alpha\u2028Beta")]
    [InlineData("Alpha\u2029Beta")]
    public void FileAssertTest_Create_NameWithLineBreakOrControl_ThrowsInvalidOperationException(string name)
    {
        // Arrange
        var data = new FileAssertTestData { Name = name, Files = AnyFiles() };

        // Act & Assert - the message does not echo the name
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(data));
        Assert.Equal("Test name must be a single line without control characters", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create keeps a name on one line, with spaces and punctuation, as it is written.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_SingleLineName_IsKept()
    {
        // Arrange
        var data = new FileAssertTestData { Name = "Alpha: the 'first' test \u2013 \u00e9", Files = AnyFiles() };

        // Act
        var test = FileAssertTest.Create(data);

        // Assert
        Assert.Equal("Alpha: the 'first' test \u2013 \u00e9", test.Name);
    }

    /// <summary>
    ///     Verifies that a failing test with a description reports its header once, before its first error, however
    ///     many errors it has.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_DescribedTestFails_WritesHeaderOnceBeforeFirstError()
    {
        // Arrange - two entries that match nothing, so each writes an error
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Description = "The docs are generated",
            Files =
            [
                new FileAssertFileData { Pattern = "a-*.none" },
                new FileAssertFileData { Pattern = "b-*.none" }
            ]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - one note first, then the two errors unchanged
        Assert.Equal(3, context.Events.Count);
        Assert.Equal(("note", "Test 'Docs' failed - description: The docs are generated"), context.Events[0]);
        Assert.Equal("error", context.Events[1].Kind);
        Assert.Contains("pattern 'a-*.none' in test 'Docs' matched no files", context.Events[1].Message, StringComparison.Ordinal);
        Assert.Equal("error", context.Events[2].Kind);
        Assert.Contains("pattern 'b-*.none' in test 'Docs' matched no files", context.Events[2].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a failing test without a description reports a header that names only the test, with no
    ///     separator, placeholder, or extra line.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_TestWithoutDescriptionFails_WritesNameOnlyHeader()
    {
        // Arrange - one entry that matches nothing
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header is exactly the name-only text, followed directly by the error
        Assert.Equal(2, context.Events.Count);
        Assert.Equal(("note", "Test 'Docs' failed"), context.Events[0]);
        Assert.Equal("error", context.Events[1].Kind);
        Assert.DoesNotContain(context.Events, e => e.Message.Contains("description", StringComparison.Ordinal));
        Assert.DoesNotContain(context.Events, e => string.IsNullOrWhiteSpace(e.Message));
    }

    /// <summary>
    ///     Verifies that a passing test writes no header, with or without a description.
    /// </summary>
    /// <param name="description">The description of the test, or null for none.</param>
    [Theory]
    [InlineData("The sample is absent")]
    [InlineData(null)]
    public void FileAssertTest_Run_PassingTest_WritesNoHeader(string? description)
    {
        // Arrange - an entry that passes when nothing matches
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Description = description,
            Files = AnyFiles()
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Empty(context.Events);
    }

    /// <summary>
    ///     Verifies that an oversized description is cut in the header on the folded one-line text and marked with the
    ///     ellipsis, while the test keeps the full description.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_OversizedDescription_HeaderIsBoundedOnFoldedText()
    {
        // Arrange - a description of 100 nine-letter words on separate lines, which fold to 999 characters
        using var tempDir = new TemporaryDirectory();
        var description = string.Join("\n", Enumerable.Repeat("abcdefghi", 100));
        var folded = string.Join(' ', Enumerable.Repeat("abcdefghi", 100));
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Description = description,
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the bound counts the folded text (a fold from the raw text would end elsewhere), and the full value is kept
        Assert.Equal(
            ("note", $"Test 'Docs' failed - description: {folded[..MessageText.MaxTextLength]}..."),
            context.Events[0]);
        Assert.Equal(description, test.Description);
    }

    /// <summary>
    ///     Verifies that an oversized test name is cut in the header and in the error lines that name the test, while
    ///     filtering still matches the full name.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_OversizedName_MessagesAreBoundedAndFilterUsesFullName()
    {
        // Arrange - a name of 300 characters and an entry that matches nothing
        using var tempDir = new TemporaryDirectory();
        var name = new string('n', 300);
        var shown = new string('n', MessageText.MaxTextLength) + "...";
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = name,
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header and the error line show the bounded name; the full name still matches a filter
        Assert.Equal(("note", $"Test '{shown}' failed"), context.Events[0]);
        Assert.Contains($"in test '{shown}' matched no files", context.Events[1].Message, StringComparison.Ordinal);
        Assert.Equal(name, test.Name);
        Assert.True(test.MatchesFilter([name]));
        Assert.False(test.MatchesFilter([shown]));
    }

    /// <summary>
    ///     Verifies that the name of a test is cut in the message that rejects the test.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_OversizedName_MessageIsBounded()
    {
        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(new FileAssertTestData
        {
            Name = new string('n', 300),
            Description = " ",
            Files = [new FileAssertFileData { Pattern = "a" }]
        }));

        // Assert
        Assert.Equal(
            $"Test '{new string('n', MessageText.MaxTextLength)}...' has an empty description - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that the whitespace of a multi-line description, including its line breaks, is collapsed so the
    ///     header is a single line.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_MultiLineDescription_HeaderIsOneLine()
    {
        // Arrange - a block-scalar style description with line breaks, indentation, and repeated spaces
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Description = "First line\n  second   line\r\nthird\tline\n",
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert
        Assert.Equal(("note", "Test 'Docs' failed - description: First line second line third line"), context.Events[0]);
    }

    /// <summary>
    ///     Verifies that a control character or a bidirectional control in a description is escaped in the header, while
    ///     the whitespace (including the line breaks) still folds to single spaces, so the header is one line that is
    ///     safe for a terminal or a log.
    /// </summary>
    /// <param name="description">The description as configured.</param>
    /// <param name="expectedText">The description as the header must show it.</param>
    [Theory]
    [InlineData("Looks \u001B[31m red\u001B[0m", "Looks \\u001B[31m red\\u001B[0m")]
    [InlineData("bidi \u202E evil", "bidi \\u202E evil")]
    [InlineData("a\u001Bb\nc\r\nd\te\u0085f", "a\\u001Bb c d e f")]
    [InlineData("nul\0byte", "nul\\u0000byte")]
    public void FileAssertTest_Run_DescriptionWithControlCharacters_HeaderEscapesThem(
        string description, string expectedText)
    {
        // Arrange - a failing test with the description
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Description = description,
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header is one line, shows the description escaped, and holds no control character
        var (kind, header) = context.Events[0];
        Assert.Equal("note", kind);
        Assert.Equal($"Test 'Docs' failed - description: {expectedText}", header);
        Assert.DoesNotContain(header, character => char.IsControl(character));
    }

    /// <summary>
    ///     Verifies that a bidirectional control in the name of a test (which the name check allows) is escaped in the
    ///     header and in the messages that name the test.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_NameWithBidirectionalControl_HeaderEscapesIt()
    {
        // Arrange - a failing test whose name holds a right-to-left override
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Do\u202Ecs",
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header and the error line both show the name escaped
        Assert.Equal(("note", "Test 'Do\\u202Ecs' failed"), context.Events[0]);
        Assert.Contains("in test 'Do\\u202Ecs'", context.Events[1].Item2, StringComparison.Ordinal);
        Assert.DoesNotContain('\u202E', context.Events[1].Item2);
    }

    /// <summary>
    ///     Verifies that the name of a test is escaped in the message that rejects the test.
    /// </summary>
    [Fact]
    public void FileAssertTest_Create_NameWithBidirectionalControl_MessageEscapesIt()
    {
        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Do\u202Ecs",
            Description = " ",
            Files = [new FileAssertFileData { Pattern = "a" }]
        }));

        // Assert
        Assert.Equal("Test 'Do\\u202Ecs' has an empty description - give it a value or remove it", exception.Message);
    }

    /// <summary>
    ///     Verifies that the header is not an error: the error count equals the number of real errors, the header is
    ///     the first recorded message, and it is not output.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_FailingTest_HeaderIsNotAnError()
    {
        // Arrange - two failing entries on a real context
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Description = "The docs are generated",
            Files =
            [
                new FileAssertFileData { Pattern = "a-*.none" },
                new FileAssertFileData { Pattern = "b-*.none" }
            ]
        });
        using var context = Context.Create(["--silent"]);

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - two errors counted, three messages recorded, the header first, and no output lines
        Assert.Equal(2, context.ErrorCount);
        Assert.Equal(3, context.ErrorMessages.Count);
        Assert.Equal("Test 'Docs' failed - description: The docs are generated", context.ErrorMessages[0]);
        Assert.Empty(context.OutputLines);
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that an unexpected failure of a file entry is reported through the unexpected-error member after
    ///     the header, so the header does not hide it from a context that treats it as a defect.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_UnexpectedFailure_HeaderThenUnexpectedError()
    {
        // Arrange - a context whose first ordinary error write throws, as in the file-entry guard test
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext { ThrowOnFirstError = true };

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the header came first, and the failure arrived as an unexpected error
        Assert.Equal(("note", "Test 'Docs' failed"), context.Events[0]);
        Assert.Equal("unexpected", context.Events[1].Kind);
        Assert.StartsWith("Test 'Docs' pattern 'a-*.none' failed unexpectedly", context.Events[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Gets descriptions that exercise the fold of the failure header around the bound: whitespace runs of every
    ///     kind, a text just below, at, and just above the bound, and surrogate pairs and format characters at the
    ///     place where the text is cut.
    /// </summary>
    /// <returns>The descriptions, one per theory case.</returns>
    public static TheoryData<string> HeaderDescriptions() =>
    [
        string.Join("\n\n  \t", Enumerable.Repeat("word", 400)),
        new string('a', MessageText.MaxTextLength - 1),
        new string('a', MessageText.MaxTextLength),
        new string('a', MessageText.MaxTextLength + 1),
        new string('a', MessageText.MaxTextLength - 1) + " b",
        new string('a', MessageText.MaxTextLength - 1) + " \U0001F600 tail",
        new string('a', MessageText.MaxTextLength - 2) + "\U0001F600 tail",
        new string('a', MessageText.MaxTextLength - 1) + "\U0001F600 tail",
        new string('a', MessageText.MaxTextLength) + "\U0001F600 tail",
        new string('a', MessageText.MaxTextLength + 1) + "\U0001F600 tail",
        new string('a', MessageText.MaxTextLength - 3) + "\u202E\u202E\u202E tail",
        new string('a', MessageText.MaxTextLength - 7) + "\u0001\u0001\u0001 tail",
        "first\u2028second\u2029third\u00A0fourth\u3000fifth",
        "one" + new string(' ', 50_000) + "two" + new string('\n', 50_000) + new string('x', 400),
        "single"
    ];

    /// <summary>
    ///     Verifies that the header of a failing test is the same one bounded line as the fold of the full
    ///     description would give, for descriptions around the bound, with whitespace runs, and with characters that
    ///     are cut or escaped at the bound. Only a bounded prefix of the description is folded, so this proves that the
    ///     shortcut changes nothing that can be seen.
    /// </summary>
    /// <param name="description">The description of the test.</param>
    [Theory]
    [MemberData(nameof(HeaderDescriptions))]
    public void FileAssertTest_Run_LongMultiLineDescription_HeaderIsBoundedFoldedLine(string description)
    {
        // Arrange - the header that folding the whole description and then bounding it gives
        var expectedFold = string.Join(' ', description.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var expectedHeader = $"Test 'Docs' failed - description: {MessageText.Sanitize(expectedFold)}";
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Description = description,
            Files = [new FileAssertFileData { Pattern = "a-*.none" }]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - one note equal to the expected header, on one line, within the bound
        var note = Assert.Single(context.Events, e => e.Kind == "note");
        Assert.Equal(expectedHeader, note.Message);
        Assert.DoesNotContain('\n', note.Message);
        Assert.True(
            note.Message.Length <= "Test 'Docs' failed - description: ".Length + MessageText.MaxTextLength + 3,
            $"header length {note.Message.Length}");
    }

    /// <summary>
    ///     Verifies that a test with several failing entries of different kinds writes the failure header once, before
    ///     the first error only.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_SeveralFailures_WriteOneHeader()
    {
        // Arrange - three entries that match nothing and one that does not fail
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "Docs",
            Files =
            [
                new FileAssertFileData { Pattern = "a-*.none" },
                new FileAssertFileData { Pattern = "*.txt", Count = 0 },
                new FileAssertFileData { Pattern = "b-*.none" },
                new FileAssertFileData { Pattern = "c-*.none", Min = 1 }
            ]
        });
        var context = new RecordingContext();

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the first event is the header, there is exactly one, and the three errors follow it
        Assert.Equal(("note", "Test 'Docs' failed"), context.Events[0]);
        Assert.Single(context.Events, e => e.Kind == "note");
        Assert.Equal(3, context.Events.Count(e => e.Kind == "error"));
    }

    /// <summary>
    ///     Verifies that the line about an unexpected failure escapes and bounds the test name and the pattern, which
    ///     are configuration text: a bidirectional control in the name is shown as an escape and neither text can
    ///     make the line very long.
    /// </summary>
    [Fact]
    public void FileAssertTest_Run_UnexpectedFailureWithUnsafeAndOversizedNameAndPattern_MessageIsEscapedAndBounded()
    {
        // Arrange - a name with a bidirectional control (accepted by Create) and 300 characters, a pattern of 300
        // characters, and a context whose first error write throws so the guard reports the failure
        using var tempDir = new TemporaryDirectory();
        var test = FileAssertTest.Create(new FileAssertTestData
        {
            Name = "\u202E" + new string('n', 300),
            Files = [new FileAssertFileData { Pattern = new string('p', 300) + "*.none" }]
        });
        var context = new RecordingContext { ThrowOnFirstError = true };

        // Act
        test.Run(context, tempDir.DirectoryPath);

        // Assert - the failure arrived as one unexpected error with both texts escaped and cut at the text bound
        var unexpected = Assert.Single(context.Events, e => e.Kind == "unexpected").Message;
        Assert.Contains("failed unexpectedly", unexpected, StringComparison.Ordinal);
        Assert.StartsWith("Test '\\u202E" + new string('n', 100), unexpected, StringComparison.Ordinal);
        Assert.Contains("pattern '" + new string('p', 100), unexpected, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('n', 200), unexpected, StringComparison.Ordinal);
        Assert.Contains("pattern '" + new string('p', MessageText.MaxTextLength) + "...'", unexpected, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('p', MessageText.MaxTextLength + 1), unexpected, StringComparison.Ordinal);
        Assert.DoesNotContain('\u202E', unexpected);
    }
    /// <summary>
    ///     A context that records, in order, every error, unexpected error, and error note written to it.
    /// </summary>
    private sealed class RecordingContext : IContext
    {
        /// <summary>Gets the recorded writes as (kind, message) pairs.</summary>
        public List<(string Kind, string Message)> Events { get; } = [];

        /// <summary>Gets or sets a value indicating whether the first ordinary error write throws.</summary>
        public bool ThrowOnFirstError { get; init; }

        private bool _thrown;

        /// <inheritdoc/>
        public void WriteLine(string message) { }

        /// <inheritdoc/>
        public void WriteError(string message)
        {
            if (ThrowOnFirstError && !_thrown)
            {
                _thrown = true;
                throw new InvalidOperationException("context broke");
            }

            Events.Add(("error", message));
        }

        /// <inheritdoc/>
        public void WriteUnexpectedError(string message) => Events.Add(("unexpected", message));

        /// <inheritdoc/>
        public void WriteErrorNote(string message) => Events.Add(("note", message));

        /// <inheritdoc/>
        public void WriteWarning(string message) { }
    }

    /// <summary>
    ///     A context whose first error write throws, to simulate an unexpected failure inside a file entry; later
    ///     writes are recorded.
    /// </summary>
    private sealed class FailingOnceContext : IContext
    {
        private bool _failed;

        /// <summary>Gets the error messages recorded after the first, failing write.</summary>
        public List<string> Errors { get; } = [];

        /// <inheritdoc/>
        public void WriteLine(string message) { }

        /// <inheritdoc/>
        public void WriteError(string message)
        {
            if (!_failed)
            {
                _failed = true;
                throw new InvalidOperationException("context broke");
            }

            Errors.Add(message);
        }

        /// <inheritdoc/>
        public void WriteWarning(string message) { }
    }

    /// <summary>
    ///     Creates a files list with one entry that passes when nothing matches, for tests that need a
    ///     valid test but are not about its files.
    /// </summary>
    /// <returns>A list with a single file entry that declares <c>count: 0</c>.</returns>
    private static List<FileAssertFileData> AnyFiles() =>
        [new FileAssertFileData { Pattern = "*.txt", Count = 0 }];
}
