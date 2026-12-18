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

using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Tests.Utilities;

/// <summary>
///     Tests for the PathHelpers class.
/// </summary>
public class PathHelpersTests
{
    /// <summary>
    ///     Test that SafePathCombine correctly combines valid paths.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_ValidPaths_CombinesCorrectly()
    {
        // Arrange
        var basePath = "/home/user/project";
        var relativePath = "subfolder/file.txt";

        // Act
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert
        Assert.Equal(Path.Combine(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentException for path traversal with double dots.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_PathTraversalWithDoubleDots_ThrowsArgumentException()
    {
        // Arrange
        var basePath = "/home/user/project";
        var relativePath = "../etc/passwd";

        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath));
        Assert.Contains("Invalid path component", exception.Message);
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentException for path with double dots in middle.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_DoubleDotsInMiddle_ThrowsArgumentException()
    {
        // Arrange
        var basePath = "/home/user/project";
        var relativePath = "subfolder/../../../etc/passwd";

        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath));
        Assert.Contains("Invalid path component", exception.Message);
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentException for absolute paths.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_AbsolutePath_ThrowsArgumentException()
    {
        // Test Unix absolute path
        var unixBasePath = "/home/user/project";
        var unixRelativePath = "/etc/passwd";
        var unixException = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(unixBasePath, unixRelativePath));
        Assert.Contains("Invalid path component", unixException.Message);

        // Test Windows absolute path (only on Windows since Windows paths may not be rooted on Unix)
        if (OperatingSystem.IsWindows())
        {
            var windowsBasePath = "C:\\Users\\project";
            var windowsRelativePath = "C:\\Windows\\System32\\file.txt";
            var windowsException = Assert.Throws<ArgumentException>(() =>
                PathHelpers.SafePathCombine(windowsBasePath, windowsRelativePath));
            Assert.Contains("Invalid path component", windowsException.Message);
        }
    }

    /// <summary>
    ///     Test that SafePathCombine correctly handles current directory reference.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_CurrentDirectoryReference_CombinesCorrectly()
    {
        // Arrange
        var basePath = "/home/user/project";
        var relativePath = "./subfolder/file.txt";

        // Act
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert
        Assert.Equal(Path.Combine(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine correctly handles nested paths.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_NestedPaths_CombinesCorrectly()
    {
        // Arrange
        var basePath = "/home/user/project";
        var relativePath = "level1/level2/level3/file.txt";

        // Act
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert
        Assert.Equal(Path.Combine(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine correctly handles empty relative path.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_EmptyRelativePath_ReturnsBasePath()
    {
        // Arrange
        var basePath = "/home/user/project";
        var relativePath = "";

        // Act
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert
        Assert.Equal(Path.Combine(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine allows filenames that contain ".." as a substring but not as a path component.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_DoubleDotInFilename_CombinesCorrectly()
    {
        // Arrange - filename starting with ".." but it is a directory name, not a traversal component.
        // This exercises the design requirement that "..data" (dot-dot followed by a non-separator
        // character) must not be misidentified as an escaping "../" sequence.
        var basePath = "/home/user/project";
        var relativePath = "..data/file.txt";

        // Act
        var result = PathHelpers.SafePathCombine(basePath, relativePath);

        // Assert
        Assert.Equal(Path.Combine(basePath, relativePath), result);
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentNullException when base path is null.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_NullBasePath_ThrowsArgumentNullException()
    {
        // Arrange
        string? basePath = null;
        var relativePath = "subfolder/file.txt";

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            PathHelpers.SafePathCombine(basePath!, relativePath));
    }

    /// <summary>
    ///     Test that SafePathCombine throws ArgumentNullException when relative path is null.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_NullRelativePath_ThrowsArgumentNullException()
    {
        // Arrange
        var basePath = "/home/user/project";
        string? relativePath = null;

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath!));
    }

    /// <summary>
    ///     Test that SafePathCombine rejects a rooted relative path even when its resolved
    ///     form would lie within the base directory. A rooted second argument to
    ///     <see cref="Path.Combine(string, string)"/> replaces the base entirely, so any
    ///     such input is treated as invalid by the helper.
    /// </summary>
    [Fact]
    public void PathHelpers_SafePathCombine_RootedPathInsideBase_RejectsIt()
    {
        // Arrange - use the platform's temp directory as a base and an absolute path
        // that lives inside that base. Both expressions are rooted on either OS.
        var basePath = Path.GetFullPath(Path.GetTempPath());
        var relativePath = Path.Combine(basePath, "child", "file.txt");

        // Pre-condition: the resolved combined location IS inside basePath.
        Assert.True(Path.IsPathRooted(relativePath));

        // Act & Assert - rooted relative paths are rejected unconditionally
        var exception = Assert.Throws<ArgumentException>(() =>
            PathHelpers.SafePathCombine(basePath, relativePath));
        Assert.Contains("Invalid path component", exception.Message);
    }

    /// <summary>
    ///     Test that WriteOutputFile writes the text and creates every missing folder of the file path.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_MissingFolder_CreatesFolderAndFile()
    {
        // Arrange: a file path two folder levels below a folder that does not exist
        using var scratch = ScratchDirectory.Create();
        var filePath = Path.Combine(scratch.Path, "reports", "sub", "results.trx");

        // Act: write the output file
        PathHelpers.WriteOutputFile(filePath, "<results/>");

        // Assert: the folders were created and the file holds exactly the text
        Assert.Equal("<results/>", File.ReadAllText(filePath));
    }

    /// <summary>
    ///     Test that WriteOutputFile replaces an existing file and leaves its neighbors as they are.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_ExistingFile_ReplacesContentAndKeepsNeighbors()
    {
        // Arrange: an existing results file and an unrelated file in the same folder
        using var scratch = ScratchDirectory.Create();
        var filePath = scratch.WriteText("results.trx", "old content that is longer than the new one");
        var neighbor = scratch.WriteText("neighbor.txt", "keep");

        // Act: write new content to the same path
        PathHelpers.WriteOutputFile(filePath, "new");

        // Assert: the file holds only the new text and the neighbor is unchanged
        Assert.Equal("new", File.ReadAllText(filePath));
        Assert.Equal("keep", File.ReadAllText(neighbor));
    }

    /// <summary>
    ///     Test that WriteOutputFile writes UTF-8 without a byte-order mark.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_NonAsciiText_WritesUtf8WithoutByteOrderMark()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        var filePath = Path.Combine(scratch.Path, "results.xml");

        // Act
        PathHelpers.WriteOutputFile(filePath, "é");

        // Assert: the two bytes of the UTF-8 letter and nothing before them
        Assert.Equal(new byte[] { 0xC3, 0xA9 }, File.ReadAllBytes(filePath));
    }

    /// <summary>
    ///     Test that WriteOutputFile leaves no temporary file beside the destination after it succeeds.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_Success_LeavesNoTemporaryFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        var filePath = Path.Combine(scratch.Path, "results.trx");

        // Act
        PathHelpers.WriteOutputFile(filePath, "content");

        // Assert: the destination is the only file in the folder
        Assert.Equal([filePath], Directory.GetFiles(scratch.Path));
    }

    /// <summary>
    ///     Test that WriteOutputFile replaces a hard link at the destination as a name, so the other
    ///     name of the linked file keeps its content.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_HardLinkAtPath_ReplacesLinkNotTarget()
    {
        // Arrange: results.trx is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "results.trx", "original.txt", out var link, out var reason);
        Assert.True(created, reason);

        // Act: write the results through the link's name
        PathHelpers.WriteOutputFile(link, "new");

        // Assert: the link name holds the new text; the linked file was not written through
        Assert.Equal("new", File.ReadAllText(link));
        Assert.Equal("original", File.ReadAllText(original));
    }

    /// <summary>
    ///     Test that WriteOutputFile throws when a file stands where a folder of the path is expected.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_FolderIsFile_ThrowsIOException()
    {
        // Arrange: a file that stands where the folder of the output file must be
        using var scratch = ScratchDirectory.Create();
        var blockingFile = scratch.WriteText("blocker", "not a folder");

        // Act & Assert: the folder cannot be created, and the failure is an I/O error the caller reports
        Assert.ThrowsAny<IOException>(() =>
            PathHelpers.WriteOutputFile(Path.Combine(blockingFile, "results.trx"), "content"));
    }

    /// <summary>
    ///     Test that WriteOutputFile throws when a folder stands at the destination, and leaves it alone.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_FolderAtDestination_Throws()
    {
        // Arrange: a folder with the name of the output file
        using var scratch = ScratchDirectory.Create();
        var folder = scratch.CreateFolder("results.trx");

        // Act & Assert: the folder is not replaced by a file
        Assert.ThrowsAny<Exception>(() => PathHelpers.WriteOutputFile(folder, "content"));
        Assert.True(Directory.Exists(folder));
    }

    /// <summary>
    ///     Test that WriteOutputFile throws ArgumentNullException when the path or the content is null.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange & Act & Assert: null arguments are rejected before any file system access
        Assert.Throws<ArgumentNullException>(() => PathHelpers.WriteOutputFile(null!, "content"));
        Assert.Throws<ArgumentNullException>(() => PathHelpers.WriteOutputFile("results.trx", null!));
    }

    /// <summary>
    ///     Test that WriteOutputFile throws ArgumentException when the path is empty or blank.
    /// </summary>
    [Fact]
    public void PathHelpers_WriteOutputFile_EmptyPath_ThrowsArgumentException()
    {
        // Arrange & Act & Assert: an empty or blank path names no file and is rejected
        Assert.Throws<ArgumentException>(() => PathHelpers.WriteOutputFile("", "content"));
        Assert.Throws<ArgumentException>(() => PathHelpers.WriteOutputFile("   ", "content"));
    }

    /// <summary>
    ///     Test that OpenLogStream creates the missing folders and returns a stream that writes the file.
    /// </summary>
    [Fact]
    public void PathHelpers_OpenLogStream_MissingFolder_CreatesFolderAndFile()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        var logPath = Path.Combine(scratch.Path, "logs", "nested", "run.log");

        // Act: open the log and write one line
        using (var writer = new StreamWriter(PathHelpers.OpenLogStream(logPath)))
        {
            writer.Write("line");
        }

        // Assert: the file holds the line
        Assert.Equal("line", File.ReadAllText(logPath));
    }

    /// <summary>
    ///     Test that OpenLogStream replaces the previous log when the file is opened, before anything
    ///     is written.
    /// </summary>
    [Fact]
    public void PathHelpers_OpenLogStream_ExistingLog_IsReplacedAtOpen()
    {
        // Arrange: a log from an earlier run
        using var scratch = ScratchDirectory.Create();
        var logPath = scratch.WriteText("run.log", "previous run");

        // Act: open the log and write nothing
        using var stream = PathHelpers.OpenLogStream(logPath);
        var length = new FileInfo(logPath).Length;

        // Assert: the previous content is already gone
        Assert.Equal(0, length);
    }

    /// <summary>
    ///     Test that what a log writer has flushed is readable by another process while the log is
    ///     still open, which is what makes the log survive a crash.
    /// </summary>
    [Fact]
    public void PathHelpers_OpenLogStream_FlushedEntry_IsReadableWhileOpen()
    {
        // Arrange: an open log whose writer flushes after every write
        using var scratch = ScratchDirectory.Create();
        var logPath = Path.Combine(scratch.Path, "run.log");
        using var writer = new StreamWriter(PathHelpers.OpenLogStream(logPath)) { AutoFlush = true };

        // Act: write an entry and read the file with a reader that shares read, write, and delete access
        writer.WriteLine("first entry");
        using var reader = new FileStream(
            logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var text = new StreamReader(reader);
        var content = text.ReadToEnd();

        // Assert: the entry is already in the file
        Assert.Contains("first entry", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that OpenLogStream replaces a hard link at the destination as a name, so the other name
    ///     of the linked file keeps its content.
    /// </summary>
    [Fact]
    public void PathHelpers_OpenLogStream_HardLinkAtPath_ReplacesLinkNotTarget()
    {
        // Arrange: run.log is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "run.log", "original.txt", out var link, out var reason);
        Assert.True(created, reason);

        // Act: open the log through the link's name and write
        using (var writer = new StreamWriter(PathHelpers.OpenLogStream(link)))
        {
            writer.Write("log");
        }

        // Assert: the log name holds the log; the linked file was not written through
        Assert.Equal("log", File.ReadAllText(link));
        Assert.Equal("original", File.ReadAllText(original));
    }

    /// <summary>
    ///     Test that OpenLogStream throws when a file stands where a folder of the path is expected.
    /// </summary>
    [Fact]
    public void PathHelpers_OpenLogStream_FolderIsFile_ThrowsIOException()
    {
        // Arrange: a file that stands where the folder of the log must be
        using var scratch = ScratchDirectory.Create();
        var blockingFile = scratch.WriteText("blocker", "not a folder");

        // Act & Assert: the log cannot be opened, and the failure is an I/O error the caller reports
        Assert.ThrowsAny<IOException>(() => PathHelpers.OpenLogStream(Path.Combine(blockingFile, "run.log")));
    }

    /// <summary>
    ///     Test that OpenLogStream throws when the path is null, empty, or blank.
    /// </summary>
    [Fact]
    public void PathHelpers_OpenLogStream_NullOrEmptyPath_Throws()
    {
        // Arrange & Act & Assert: a missing path names no file and is rejected
        Assert.Throws<ArgumentNullException>(() => PathHelpers.OpenLogStream(null!));
        Assert.Throws<ArgumentException>(() => PathHelpers.OpenLogStream(""));
        Assert.Throws<ArgumentException>(() => PathHelpers.OpenLogStream("   "));
    }
}
