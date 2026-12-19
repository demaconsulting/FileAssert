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
    public void FileAssertTest_Create_NullFilters_ThrowsArgumentNullException()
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
