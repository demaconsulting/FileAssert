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
    ///     Test that CreateParentDirectory creates every missing folder of an output file path.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_MissingFolder_CreatesFolder()
    {
        // Arrange: a file path two folder levels below a folder that does not exist
        var rootDir = Path.Combine(Path.GetTempPath(), $"path_helpers_test_{Guid.NewGuid()}");
        var filePath = Path.Combine(rootDir, "sub", "output.log");
        try
        {
            // Act: create the folder of the file
            PathHelpers.CreateParentDirectory(filePath);

            // Assert: the folder exists and the file itself was not created
            Assert.True(Directory.Exists(Path.Combine(rootDir, "sub")));
            Assert.False(File.Exists(filePath));
        }
        finally
        {
            if (Directory.Exists(rootDir))
            {
                Directory.Delete(rootDir, true);
            }
        }
    }

    /// <summary>
    ///     Test that CreateParentDirectory leaves an existing folder and its files as they are.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_ExistingFolder_KeepsContents()
    {
        // Arrange: an existing folder that already holds a file
        var rootDir = Path.Combine(Path.GetTempPath(), $"path_helpers_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(rootDir);
        var existingFile = Path.Combine(rootDir, "existing.txt");
        File.WriteAllText(existingFile, "keep");
        try
        {
            // Act: ask for the folder of a new file in the same folder
            PathHelpers.CreateParentDirectory(Path.Combine(rootDir, "output.log"));

            // Assert: the existing file is unchanged
            Assert.Equal("keep", File.ReadAllText(existingFile));
        }
        finally
        {
            Directory.Delete(rootDir, true);
        }
    }

    /// <summary>
    ///     Test that CreateParentDirectory accepts a bare file name, whose folder is the current folder.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_BareFileName_DoesNotThrow()
    {
        // Arrange: a file name with no folder part
        var fileName = $"path_helpers_test_{Guid.NewGuid()}.log";

        // Act: ask for the folder of the file
        var exception = Record.Exception(() => PathHelpers.CreateParentDirectory(fileName));

        // Assert: no exception (the current folder already exists) and the file itself was not created
        Assert.Null(exception);
        Assert.False(File.Exists(fileName));
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws IOException when a file has the name of the folder.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_FolderIsFile_ThrowsIOException()
    {
        // Arrange: a file that stands where the folder of the output file must be
        var blockingFile = Path.Combine(Path.GetTempPath(), $"path_helpers_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            // Act & Assert: the folder cannot be created
            Assert.ThrowsAny<IOException>(() =>
                PathHelpers.CreateParentDirectory(Path.Combine(blockingFile, "output.log")));
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws ArgumentNullException when filePath is null.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_NullPath_ThrowsArgumentNullException()
    {
        // Arrange & Act & Assert: null filePath throws ArgumentNullException
        Assert.Throws<ArgumentNullException>(() => PathHelpers.CreateParentDirectory(null!));
    }

    /// <summary>
    ///     Test that CreateParentDirectory throws ArgumentException when filePath is empty or blank.
    /// </summary>
    [Fact]
    public void PathHelpers_CreateParentDirectory_EmptyPath_ThrowsArgumentException()
    {
        // Arrange & Act & Assert: an empty or blank path names no file and is rejected
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory(""));
        Assert.Throws<ArgumentException>(() => PathHelpers.CreateParentDirectory("   "));
    }
}
