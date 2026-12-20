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
///     Unit tests for the <see cref="FileAssertFile"/> class.
/// </summary>
[Collection("Sequential")]
public class FileAssertFileTests
{
    /// <summary>
    ///     Verifies that Create succeeds given valid data.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_ValidData_CreatesFile()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = "**/*.txt", Min = 1, Max = 10 };

        // Act
        var file = FileAssertFile.Create(data);

        // Assert
        Assert.Equal("**/*.txt", file.Pattern);
        Assert.Equal(1, file.Min);
        Assert.Equal(10, file.Max);
        Assert.Null(file.TextAssert);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertFile.Create(null!));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when Pattern is null.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_NullPattern_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = null };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data));
        Assert.Contains("pattern", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when Pattern is blank.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_BlankPattern_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = "   " };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data));
        Assert.Contains("pattern", exception.Message);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> naming the pattern and the test
    ///     when the pattern is not a valid glob pattern.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_InvalidPattern_ThrowsInvalidOperationException()
    {
        // Arrange - ** is valid only as a whole path segment
        var data = new FileAssertFileData { Pattern = "src/**.cs" };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data, "Sources"));
        Assert.StartsWith("Invalid pattern 'src/**.cs' in test 'Sources': ", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run reports an error when there are no matching files and no constraints.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_NoConstraints_WritesError()
    {
        // Arrange - an empty directory so the pattern matches nothing, and no min, max, or count
        var data = new FileAssertFileData { Pattern = "*.txt" };

        // Act
        var (exitCode, log) = RunAgainstEmptyDirectory(data);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: pattern '*.txt' matched no files", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run names the owning test when the file was created with a test name.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_WithTestName_NamesTest()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = "*.txt" };

        // Act
        var (exitCode, log) = RunAgainstEmptyDirectory(data, "My Test");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: pattern '*.txt' in test 'My Test' matched no files", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a pattern and a test name that hold control or bidirectional characters are echoed escaped in
    ///     the message of a pattern that matches nothing, so the message is one line without them.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_PatternAndTestNameWithControlCharacters_MessageEscapesThem()
    {
        // Arrange - a pattern with an escape character and a test name with a right-to-left override
        var data = new FileAssertFileData { Pattern = "a\u001B-*.txt" };

        // Act
        var (exitCode, log) = RunAgainstEmptyDirectory(data, "Do\u202Ecs");

        // Assert - the escape sequences are written as text and no raw character reaches the log
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: pattern 'a\\u001B-*.txt' in test 'Do\\u202Ecs' matched no files", log, StringComparison.Ordinal);
        Assert.DoesNotContain('\u001B', log);
        Assert.DoesNotContain('\u202E', log);
    }

    /// <summary>
    ///     Verifies that a rejected pattern is echoed escaped in the message that names it and its test.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_RejectedPatternWithControlCharacter_MessageEscapesIt()
    {
        // Arrange - a drive-qualified pattern, which is refused, with an escape character, and a test name with an override
        var data = new FileAssertFileData { Pattern = "C:/x\u001B" };

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data, "Do\u202Ecs"));

        // Assert
        Assert.StartsWith("Invalid pattern 'C:/x\\u001B' in test 'Do\\u202Ecs': ", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(exception.Message, character => char.IsControl(character));
    }

    /// <summary>
    ///     Verifies that an oversized pattern and test name are cut with the ellipsis in the message of a pattern that
    ///     matches nothing, and in the message that rejects a pattern.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_OversizedPatternAndTestName_MessagesAreBounded()
    {
        // Arrange - a pattern and a test name of 300 characters; the pattern matches nothing
        var shownPattern = new string('?', MessageText.MaxTextLength) + "...";
        var shownName = new string('n', MessageText.MaxTextLength) + "...";
        var data = new FileAssertFileData { Pattern = new string('?', 296) + ".none" };

        // Act
        var (exitCode, log) = RunAgainstEmptyDirectory(data, new string('n', 300));
        var rejected = Assert.Throws<InvalidOperationException>(
            () => FileAssertFile.Create(new FileAssertFileData { Pattern = "C:/" + new string('x', 300) }, new string('n', 300)));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains($"Error: pattern '{shownPattern}' in test '{shownName}' matched no files", log, StringComparison.Ordinal);
        Assert.StartsWith(
            $"Invalid pattern 'C:/{new string('x', MessageText.MaxTextLength - 3)}...' in test '{shownName}': ",
            rejected.Message,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a pattern longer than the display bound still selects the file it names, because only the
    ///     displayed text is bounded.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_OversizedPattern_StillMatchesByFullValue()
    {
        // Arrange - a file whose name has 250 characters and a pattern of 250 '?' wildcards that matches it
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath(new string('a', 246) + ".txt"), "x");
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = new string('?', 246) + ".txt", Count = 1 });
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        using var context = Context.Create(["--silent"]);

        // Act
        file.Run(context, container);

        // Assert - the entry is matched by its full pattern: exactly one file, no error
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that Run omits the test name from the message when the file was created without one.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_WithoutTestName_OmitsTest()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = "*.txt" };

        // Act
        var (_, log) = RunAgainstEmptyDirectory(data);

        // Assert
        Assert.DoesNotContain(" in test ", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run produces no error when an explicit minimum of zero is declared.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_ExplicitMinZero_NoError()
    {
        // Arrange - an explicit min: 0 replaces the default minimum of one
        var data = new FileAssertFileData { Pattern = "*.txt", Min = 0 };

        // Act
        var (exitCode, _) = RunAgainstEmptyDirectory(data);

        // Assert
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Verifies that Run produces no error when a count of zero is declared.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_CountZero_NoError()
    {
        // Arrange - count: 0 states that the pattern is expected to match nothing
        var data = new FileAssertFileData { Pattern = "*.txt", Count = 0 };

        // Act
        var (exitCode, _) = RunAgainstEmptyDirectory(data);

        // Assert
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Verifies that Run produces no error when a maximum of zero is declared.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_MaxZero_NoError()
    {
        // Arrange - max: 0 states that the pattern is expected to match nothing
        var data = new FileAssertFileData { Pattern = "*.txt", Max = 0 };

        // Act
        var (exitCode, _) = RunAgainstEmptyDirectory(data);

        // Assert
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Verifies that Run produces no error when only a positive maximum is declared and nothing matches.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_MaxOnly_NoError()
    {
        // Arrange - an explicit "at most" bound replaces the default minimum, and zero files satisfy it
        var data = new FileAssertFileData { Pattern = "*.txt", Max = 5 };

        // Act
        var (exitCode, _) = RunAgainstEmptyDirectory(data);

        // Assert
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Verifies that an explicit minimum keeps its own message when nothing matches.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_ExplicitMin_KeepsCountMessage()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = "*.txt", Min = 2 };

        // Act
        var (exitCode, log) = RunAgainstEmptyDirectory(data);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Pattern '*.txt' matched 0 file(s), but expected at least 2", log, StringComparison.Ordinal);
        Assert.DoesNotContain("matched no files", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run names the archive when the container is given with an archive path.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_NoMatchingFiles_WithArchive_NamesArchive()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.txt" }, "My Test");
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act - the context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            file.Run(context, container, "outer.zip");
            exitCode = context.ExitCode;
        }

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: pattern '*.txt' in test 'My Test' matched no files in 'outer.zip'",
            File.ReadAllText(logPath),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the minimum, maximum, and exact count errors end with the archive when the container is given
    ///     with an archive path, and carry no suffix when it is not.
    /// </summary>
    /// <param name="constraint">The count constraint to violate: min, max, or count.</param>
    /// <param name="expected">The text of the error up to the archive.</param>
    [Theory]
    [InlineData("min", "Pattern '*.txt' matched 1 file(s), but expected at least 2")]
    [InlineData("max", "Pattern '*.txt' matched 1 file(s), but expected at most 0")]
    [InlineData("count", "Pattern '*.txt' matched 1 file(s), but expected exactly 3")]
    public void FileAssertFile_Run_CountConstraintInArchive_NamesArchive(string constraint, string expected)
    {
        // Arrange - one matching file against a constraint that it violates
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "content");
        var data = new FileAssertFileData
        {
            Pattern = "*.txt",
            Min = constraint == "min" ? 2 : null,
            Max = constraint == "max" ? 0 : null,
            Count = constraint == "count" ? 3 : null
        };
        var file = FileAssertFile.Create(data, "My Test");
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        var inArchive = new TypedContext();
        var noArchive = new TypedContext();

        // Act
        file.Run(inArchive, container, "outer.zip > inner.zip");
        file.Run(noArchive, container);

        // Assert - the archive is named at the end of the message, and only when there is one
        Assert.Equal($"{expected} in 'outer.zip > inner.zip'", Assert.Single(inArchive.Errors));
        Assert.Equal(expected, Assert.Single(noArchive.Errors));
    }

    /// <summary>
    ///     Runs a file assertion against an empty directory and returns its exit code and error log.
    /// </summary>
    /// <param name="data">The file data to create the assertion from.</param>
    /// <param name="testName">The owning test name, or null.</param>
    /// <returns>The exit code and the text written to the log.</returns>
    private static (int ExitCode, string Log) RunAgainstEmptyDirectory(FileAssertFileData data, string? testName = null)
    {
        // The context is disposed before the log is read so that the log writer is flushed
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var file = FileAssertFile.Create(data, testName);
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            file.Run(context, container);
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty);
    }

    /// <summary>
    ///     Verifies that Run produces no error when files are found and no constraints are set.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_WithMatchingFiles_NoConstraints_NoError()
    {
        // Arrange - create a temp file for the pattern to match
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "content");
        var data = new FileAssertFileData { Pattern = "*.txt" };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run reports an error when fewer files are found than the minimum.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_TooFewFiles_WritesError()
    {
        // Arrange - empty directory so zero files match, but min requires at least 1
        using var tempDir = new TemporaryDirectory();
        var data = new FileAssertFileData { Pattern = "*.txt", Min = 1 };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run reports an error when more files are found than the maximum.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_TooManyFiles_WritesError()
    {
        // Arrange - create two files but constrain max to 1
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "content a");
        File.WriteAllText(tempDir.GetFilePath("b.txt"), "content b");
        var data = new FileAssertFileData { Pattern = "*.txt", Max = 1 };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run produces no error when a content rule is satisfied by the matching file.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_WithContentRule_ContentContainsValue_NoError()
    {
        // Arrange - create a file that satisfies the contains rule
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("check.txt"), "expected content here");
        var data = new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "expected content" }]
        };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run reports an error when a content rule is not satisfied by the matching file.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_WithContentRule_ContentMissingValue_WritesError()
    {
        // Arrange - create a file that does NOT satisfy the contains rule
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("check.txt"), "unrelated content");
        var data = new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "expected content" }]
        };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run hands the matched file to the assert unit of every file-type block that is declared:
    ///     each block is given a check that the file fails, so an error shows that the block was evaluated.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_EachFileTypeBlock_IsEvaluatedForTheMatchedFile()
    {
        // Arrange - one small file of each kind, and an archive that holds one markdown file
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a.xml"), "<root/>");
        File.WriteAllText(tempDir.GetFilePath("a.html"), "<p>text</p>");
        File.WriteAllText(tempDir.GetFilePath("a.yaml"), "key: value");
        File.WriteAllText(tempDir.GetFilePath("a.json"), "{\"key\": 1}");
        using (var archive = System.IO.Compression.ZipFile.Open(
                   tempDir.GetFilePath("a.zip"), System.IO.Compression.ZipArchiveMode.Create))
        {
            archive.CreateEntry("readme.md");
        }

        var failing = new[] { new FileAssertQueryData { Query = "missing" } };
        FileAssertFileData[] entries =
        [
            new() { Pattern = "a.xml", Xml = [new FileAssertQueryData { Query = "//missing" }] },
            new() { Pattern = "a.html", Html = [new FileAssertQueryData { Query = "//missing" }] },
            new() { Pattern = "a.yaml", Yaml = [.. failing] },
            new() { Pattern = "a.json", Json = [.. failing] },
            new()
            {
                Pattern = "a.zip",
                Zip = new FileAssertZipData { Files = [new FileAssertFileData { Pattern = "*.txt" }] }
            }
        ];

        // Act & Assert - every declared block was evaluated, so every entry reports its own failure
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        foreach (var entry in entries)
        {
            using var context = Context.Create(["--silent"]);
            FileAssertFile.Create(entry).Run(context, container);
            Assert.True(context.ErrorCount > 0, $"the block of '{entry.Pattern}' was not evaluated");
        }
    }

    /// <summary>
    ///     Verifies that Run reports an error when the file count does not match the exact count constraint.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_WrongCount_WritesError()
    {
        // Arrange - create two files but constrain count to exactly 1
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "content a");
        File.WriteAllText(tempDir.GetFilePath("b.txt"), "content b");
        var data = new FileAssertFileData { Pattern = "*.txt", Count = 1 };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run reports an error when a file is smaller than the minimum size.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_TooSmall_WritesError()
    {
        // Arrange - create an empty file and require at least 10 bytes
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("small.txt"), string.Empty);
        var data = new FileAssertFileData { Pattern = "*.txt", MinSize = 10 };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run reports an error when a file exceeds the maximum size.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_TooLarge_WritesError()
    {
        // Arrange - create a file with content larger than 5 bytes
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("large.txt"), "this content is more than five bytes");
        var data = new FileAssertFileData { Pattern = "*.txt", MaxSize = 5 };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert
        Assert.Equal(1, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run checks size constraints against every matched file, not just the first,
    ///     by confirming one error is reported per violating file regardless of enumeration order.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_MultipleFiles_MultipleViolateSizeConstraints_WritesErrorForEachViolation()
    {
        // Arrange - three files: one within bounds, one too small, one too large
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("ok.txt"), "valid");
        File.WriteAllText(tempDir.GetFilePath("small.txt"), string.Empty);
        File.WriteAllText(tempDir.GetFilePath("large.txt"), "this file is too large");
        var data = new FileAssertFileData { Pattern = "*.txt", MinSize = 2, MaxSize = 10 };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert - both invalid files should trigger errors regardless of enumeration order
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(2, context.ErrorCount);

    }

    /// <summary>
    ///     Verifies that Run applies content rules to every matched file, not just the first,
    ///     by confirming one error is reported per violating file regardless of enumeration order.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_MultipleFiles_MultipleFailContentRule_WritesErrorForEachViolation()
    {
        // Arrange - three files: one with the required content, two without
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("good.txt"), "expected content here");
        File.WriteAllText(tempDir.GetFilePath("bad1.txt"), "unrelated content");
        File.WriteAllText(tempDir.GetFilePath("bad2.txt"), "also unrelated");
        var data = new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "expected content" }]
        };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert - both bad files should trigger errors regardless of enumeration order
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(2, context.ErrorCount);
    }

    /// <summary>
    ///     Verifies that a glob pattern containing backslash separators (common on Windows) still
    ///     matches container entries whose paths are normalized to forward slashes.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_BackslashPattern_MatchesForwardSlashEntries_NoError()
    {
        // Arrange - a file in a subdirectory; the pattern uses backslash separators
        using var tempDir = new TemporaryDirectory();
        var subDir = Path.Combine(tempDir.DirectoryPath, "sub");
        Directory.CreateDirectory(subDir);
        File.WriteAllText(Path.Combine(subDir, "file.txt"), "content");
        var data = new FileAssertFileData { Pattern = @"sub\file.txt", Count = 1 };
        var file = FileAssertFile.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);
        file.Run(context, container);

        // Assert - backslash pattern must match the forward-slash normalized entry
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that an exception that no assert unit expected, thrown while one entry is checked, fails that
    ///     entry with the unexpected-failure marker and that the next entry is still checked.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_AsserterThrows_FailsFileAndContinues()
    {
        // Arrange - the first entry cannot be opened (an exception type the text assert does not handle); the
        // second opens, and does not hold the text the rule requires
        var file = FileAssertFile.Create(new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "absent-text" }]
        });
        var container = new ScriptedContainer(["a.txt", "b.txt"], openFault: new InvalidCastException("boom"), faultingName: "a.txt");
        using var context = Context.Create(["--silent"]);

        // Act - nothing may be thrown to the caller
        file.Run(context, container);

        // Assert - a.txt failed with the marker and the cause, and b.txt was checked after it
        Assert.Equal(2, context.ErrorMessages.Count);
        Assert.Equal(
            "File 'a.txt' text checks failed unexpectedly: InvalidCastException: boom", context.ErrorMessages[0]);
        Assert.Equal("File 'b.txt' does not contain expected text 'absent-text'", context.ErrorMessages[1]);
    }

    /// <summary>
    ///     Verifies that an unexpected exception from the size check fails the size checks of that entry with the
    ///     marker, and that the type checks of the entry and the other entries still run.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_SizeCheckThrows_FailsFileAndContinues()
    {
        // Arrange - every size query throws; each entry also has a text rule that it fails
        var file = FileAssertFile.Create(new FileAssertFileData
        {
            Pattern = "*.txt",
            MinSize = 1,
            Text = [new FileAssertRuleData { Contains = "absent-text" }]
        });
        var container = new ScriptedContainer(["a.txt", "b.txt"], sizeFault: new InvalidOperationException("no size"));
        using var context = Context.Create(["--silent"]);

        // Act
        file.Run(context, container);

        // Assert - per entry: the size failure, then the text failure; both entries were reached
        Assert.Equal(4, context.ErrorMessages.Count);
        Assert.Equal(
            "File 'a.txt' size checks failed unexpectedly: InvalidOperationException: no size",
            context.ErrorMessages[0]);
        Assert.Equal("File 'a.txt' does not contain expected text 'absent-text'", context.ErrorMessages[1]);
        Assert.Contains("File 'b.txt' size checks failed unexpectedly", context.ErrorMessages[2], StringComparison.Ordinal);
        Assert.Equal("File 'b.txt' does not contain expected text 'absent-text'", context.ErrorMessages[3]);
    }

    /// <summary>
    ///     Verifies that an I/O failure while an entry is checked (the file vanished, access was denied) is reported
    ///     as a failure to complete the checks, without the unexpected-failure marker.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_SizeCheckIoFailure_ReportsWithoutMarker()
    {
        // Arrange - the size query fails with an I/O error
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.txt", MaxSize = 10 });
        var container = new ScriptedContainer(["a.txt"], sizeFault: new IOException("file vanished"));
        using var context = Context.Create(["--silent"]);

        // Act
        file.Run(context, container);

        // Assert - the failure is expected, so it carries no marker
        var message = Assert.Single(context.ErrorMessages);
        Assert.Equal("File 'a.txt' size checks could not be completed: file vanished", message);
        Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a container that cannot be listed fails that pattern with the reason, without a marker,
    ///     and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_ListingThrows_ReportsPatternFailure()
    {
        // Arrange - listing fails with an I/O error (an inaccessible sub-folder)
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.txt" }, "Docs");
        var container = new ScriptedContainer(["a.txt"], listFault: new UnauthorizedAccessException("denied"));
        using var context = Context.Create(["--silent"]);

        // Act
        file.Run(context, container);

        // Assert - one failure that names the pattern, the test, and the reason
        var message = Assert.Single(context.ErrorMessages);
        Assert.Equal("Pattern '*.txt' in test 'Docs' could not list files: denied", message);
    }

    /// <summary>
    ///     Verifies that an unexpected exception from listing fails that pattern with the marker and does not
    ///     throw.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_ListingThrowsUnexpected_MessageCarriesMarker()
    {
        // Arrange - listing fails with an exception type that nothing expects
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.txt" }, "Docs");
        var container = new ScriptedContainer(["a.txt"], listFault: new NotSupportedException("odd"));
        using var context = Context.Create(["--silent"]);

        // Act
        file.Run(context, container);

        // Assert
        var message = Assert.Single(context.ErrorMessages);
        Assert.Equal("Pattern '*.txt' in test 'Docs' failed unexpectedly: NotSupportedException: odd", message);
    }

    /// <summary>
    ///     Verifies the text of the marker that the safety net writes, which the fuzz harness and the user guide
    ///     rely on.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_UnexpectedFailure_MessageCarriesMarker()
    {
        // Arrange - an entry that fails with an unexpected exception type
        var file = FileAssertFile.Create(new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "x" }]
        });
        var container = new ScriptedContainer(["a.txt"], openFault: new ArithmeticException("odd"), faultingName: "a.txt");
        using var context = Context.Create(["--silent"]);

        // Act
        file.Run(context, container);

        // Assert - the marker constant is the documented text and appears in the message
        Assert.Equal("failed unexpectedly", FileAssertFile.UnexpectedFailureMarker);
        Assert.Contains(
            FileAssertFile.UnexpectedFailureMarker, Assert.Single(context.ErrorMessages), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the safety net reports an unexpected failure through the typed
    ///     <see cref="IContext.WriteUnexpectedError"/> call, and that an expected failure (an I/O error) is an
    ///     ordinary error, so the fuzz harness need not search the text of messages.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_UnexpectedAndExpectedFailures_UseTypedSignalOnlyForUnexpected()
    {
        // Arrange - one file whose open fails unexpectedly, and one whose size query fails with an I/O error
        var unexpectedFile = FileAssertFile.Create(new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "x" }]
        });
        var unexpectedContainer = new ScriptedContainer(["a.txt"], openFault: new ArithmeticException("odd"), faultingName: "a.txt");
        var expectedFile = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.txt", MaxSize = 10 });
        var expectedContainer = new ScriptedContainer(["a.txt"], sizeFault: new IOException("file vanished"));
        var unexpectedContext = new TypedContext();
        var expectedContext = new TypedContext();

        // Act
        unexpectedFile.Run(unexpectedContext, unexpectedContainer);
        expectedFile.Run(expectedContext, expectedContainer);

        // Assert - the surprise is signaled, the expected failure is not, and both are errors
        Assert.Single(unexpectedContext.Unexpected);
        Assert.Equal(unexpectedContext.Errors, unexpectedContext.Unexpected);
        Assert.Single(expectedContext.Errors);
        Assert.Empty(expectedContext.Unexpected);
    }

    /// <summary>
    ///     Verifies that a failure whose message only happens to contain the marker text (a file named so) is an
    ///     ordinary error and not an unexpected one.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_FileNamedLikeMarker_IsOrdinaryError()
    {
        // Arrange - an entry named with the marker text whose content fails a rule
        var file = FileAssertFile.Create(new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "absent-text" }]
        });
        var container = new ScriptedContainer([$"{FileAssertFile.UnexpectedFailureMarker}.txt"]);
        var context = new TypedContext();

        // Act
        file.Run(context, container);

        // Assert - the message holds the marker text, yet it is an ordinary error
        var error = Assert.Single(context.Errors);
        Assert.Contains(FileAssertFile.UnexpectedFailureMarker, error, StringComparison.Ordinal);
        Assert.Empty(context.Unexpected);
    }

    /// <summary>
    ///     Verifies that resource exhaustion while a file is opened by a file-type assert that has a broad parser catch
    ///     (HTML, PDF) reaches the safety net and is reported as an unexpected failure, not as a parse error.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_OutOfMemoryInBroadParserCatch_IsReportedAsUnexpected()
    {
        // Arrange - an HTML file and a PDF file whose entries run out of memory when opened
        var htmlFile = FileAssertFile.Create(new FileAssertFileData
        {
            Pattern = "*.html",
            Html = [new FileAssertQueryData { Query = "//p" }]
        });
        var pdfFile = FileAssertFile.Create(new FileAssertFileData
        {
            Pattern = "*.pdf",
            Pdf = new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } }
        });
        var htmlContext = new TypedContext();
        var pdfContext = new TypedContext();

        // Act
        htmlFile.Run(htmlContext, new ScriptedContainer(["a.html"], openFault: new OutOfMemoryException("no memory"), faultingName: "a.html"));
        pdfFile.Run(pdfContext, new ScriptedContainer(["a.pdf"], openFault: new OutOfMemoryException("no memory"), faultingName: "a.pdf"));

        // Assert - each is one unexpected failure that names the exception, never a parse error
        foreach (var context in new[] { htmlContext, pdfContext })
        {
            AssertSingleUnexpectedOutOfMemory(context);
        }
    }

    /// <summary>
    ///     Asserts that a context recorded exactly one unexpected failure, caused by an out-of-memory exception, and no
    ///     parse error.
    /// </summary>
    /// <param name="context">The context that recorded the errors.</param>
    private static void AssertSingleUnexpectedOutOfMemory(TypedContext context)
    {
        var message = Assert.Single(context.Unexpected);
        Assert.Contains("failed unexpectedly: OutOfMemoryException: no memory", message, StringComparison.Ordinal);
        Assert.DoesNotContain("could not be parsed", message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     An <see cref="IContext"/> that records ordinary and unexpected errors apart.
    /// </summary>
    private sealed class TypedContext : IContext
    {
        /// <summary>Gets every error written, including the unexpected ones.</summary>
        public List<string> Errors { get; } = [];

        /// <summary>Gets the errors written through <see cref="WriteUnexpectedError"/>.</summary>
        public List<string> Unexpected { get; } = [];

        /// <inheritdoc />
        public void WriteLine(string message)
        {
            // Not recorded
        }

        /// <inheritdoc />
        public void WriteError(string message) => Errors.Add(message);

        /// <inheritdoc />
        public void WriteUnexpectedError(string message)
        {
            Unexpected.Add(message);
            WriteError(message);
        }

        /// <inheritdoc />
        public void WriteWarning(string message)
        {
            // Not recorded
        }
    }

    /// <summary>
    ///     A file container over a fixed list of names whose size, listing, or one entry can be made to fail with
    ///     a chosen exception; every other entry holds the text <c>hello</c>.
    /// </summary>
    /// <param name="names">The names of the entries.</param>
    /// <param name="listFault">The exception that listing throws, or null.</param>
    /// <param name="sizeFault">The exception that the size query throws, or null.</param>
    /// <param name="openFault">The exception that opening <paramref name="faultingName"/> throws, or null.</param>
    /// <param name="faultingName">The name of the entry whose opening throws, or null.</param>
    private sealed class ScriptedContainer(
        string[] names,
        Exception? listFault = null,
        Exception? sizeFault = null,
        Exception? openFault = null,
        string? faultingName = null) : IFileContainer
    {
        /// <inheritdoc/>
        public IReadOnlyList<string> GetEntries() => names;

        /// <inheritdoc/>
        public IReadOnlyList<(string Name, string Key)> GetFileEntries() =>
            listFault != null ? throw listFault : [.. names.Select(name => (name, name))];

        /// <inheritdoc/>
        public Stream OpenEntry(string entryPath) =>
            openFault != null && entryPath == faultingName
                ? throw openFault
                : new MemoryStream("hello"u8.ToArray());

        /// <inheritdoc/>
        public long GetEntrySize(string entryPath) => sizeFault != null ? throw sizeFault : 5;

        /// <inheritdoc/>
        public string GetDisplayPath(string entryPath) => entryPath;
    }
}
