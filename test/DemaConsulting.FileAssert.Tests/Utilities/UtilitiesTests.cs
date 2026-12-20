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

using System.IO.Compression;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests.Utilities;

/// <summary>
///     Subsystem tests for the Utilities subsystem.
/// </summary>
[Collection("Sequential")]
public class UtilitiesTests
{
    /// <summary>
    ///     Verifies that the Utilities subsystem's safe path combination prevents
    ///     path traversal when used against the real file system.
    /// </summary>
    [Fact]
    public void Utilities_SafePathCombine_PreventsPathTraversalToFileSystem()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Act & Assert - a traversal attempt is rejected with ArgumentException
        Assert.Throws<ArgumentException>(
            () => PathHelpers.SafePathCombine(tempDir.DirectoryPath, "../escape.txt"));

        // Act & Assert - a valid relative path within the base is accepted
        var combined = PathHelpers.SafePathCombine(tempDir.DirectoryPath, "nested/file.txt");
        var relativePath = Path.GetRelativePath(tempDir.DirectoryPath, combined);
        Assert.Equal(Path.Combine("nested", "file.txt"), relativePath);
    }

    /// <summary>
    ///     Verifies that the Utilities subsystem writes an output file into a folder that does not
    ///     exist yet, creating the folder and writing the file in one step.
    /// </summary>
    [Fact]
    public void Utilities_OutputFileWorkflow_MissingFolder_CreatesFolderForFile()
    {
        // Arrange: a safe output path below a folder that does not exist
        using var tempDir = new TemporaryDirectory();
        var outputFile = PathHelpers.SafePathCombine(tempDir.DirectoryPath, "reports/nested/result.txt");

        // Act: write the output file, which creates the folders of its path
        PathHelpers.WriteOutputFile(outputFile, "result");

        // Assert: the file was written into the new folder
        Assert.Equal("result", File.ReadAllText(outputFile));
    }

    /// <summary>
    ///     Verifies that the Utilities subsystem replaces an existing output file in one step, leaving
    ///     no temporary file beside it, and that a log opened for the same path replaces it again.
    /// </summary>
    [Fact]
    public void Utilities_OutputFileWorkflow_ExistingFile_IsReplacedInOneStep()
    {
        // Arrange: an output file from an earlier run that is longer than the new content
        using var tempDir = new TemporaryDirectory();
        var outputFile = tempDir.GetFilePath("result.txt");
        File.WriteAllText(outputFile, "a much longer result from the earlier run");

        // Act: write the output file, then open a log on the same path
        PathHelpers.WriteOutputFile(outputFile, "new");
        var afterWrite = File.ReadAllText(outputFile);
        using (var writer = new StreamWriter(PathHelpers.OpenLogStream(outputFile)))
        {
            writer.Write("log");
        }

        // Assert: each step replaced the whole file, and the output file is the only file in the folder
        Assert.Equal("new", afterWrite);
        Assert.Equal("log", File.ReadAllText(outputFile));
        Assert.Equal([outputFile], Directory.GetFiles(tempDir.DirectoryPath));
    }

    /// <summary>
    ///     Verifies that the Utilities subsystem's temporary directory provides an isolated
    ///     scratch space that is created on construction, accessible during the lifetime,
    ///     and fully removed on disposal.
    /// </summary>
    [Fact]
    public void Utilities_TemporaryDirectory_IsolatesAndCleansUpScratchSpace()
    {
        // Arrange & Act: create a temp directory, write a file inside it, then dispose
        string filePath;
        using (var tempDir = new TemporaryDirectory())
        {
            filePath = tempDir.GetFilePath("scratch.txt");
            File.WriteAllText(filePath, "scratch content");

            // Assert: file is accessible within the temporary directory lifetime
            Assert.True(File.Exists(filePath),
                "Scratch file should be accessible within the temporary directory lifetime.");
        }

        // Assert: directory and its contents are removed after disposal
        Assert.False(File.Exists(filePath),
            "Scratch file should be removed after the temporary directory is disposed.");
    }

    /// <summary>
    ///     Verifies the file-container abstraction end-to-end by building a real zip archive with
    ///     multiple entries and exercising the full <see cref="ZipFileContainer"/> surface:
    ///     <c>GetEntries</c>, <c>OpenEntry</c>, <c>GetEntrySize</c>, and <c>GetDisplayPath</c>.
    /// </summary>
    [Fact]
    public void Utilities_FileContainerAbstraction_ZipFileContainer_EndToEnd()
    {
        // Arrange: build a zip archive in memory with multiple entries
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var readme = zip.CreateEntry("docs/readme.txt");
            using (var w = new StreamWriter(readme.Open()))
            {
                w.Write("hello");
            }

            var data = zip.CreateEntry("lib/data.bin");
            using (var w = new StreamWriter(data.Open()))
            {
                w.Write("12345678");
            }
        }

        var bytes = ms.ToArray();
        using var stream = new MemoryStream(bytes);
        using var container = new ZipFileContainer(stream, "package.zip");

        // Act & Assert: GetEntries returns both file entries
        var entries = container.GetEntries().ToList();
        Assert.Equal(2, entries.Count);
        Assert.Contains("docs/readme.txt", entries);
        Assert.Contains("lib/data.bin", entries);

        // Act & Assert: OpenEntry returns the entry content
        using (var entryStream = container.OpenEntry("docs/readme.txt"))
        using (var reader = new StreamReader(entryStream))
        {
            Assert.Equal("hello", reader.ReadToEnd());
        }

        // Act & Assert: GetEntrySize returns the uncompressed length
        Assert.Equal(5L, container.GetEntrySize("docs/readme.txt"));
        Assert.Equal(8L, container.GetEntrySize("lib/data.bin"));

        // Act & Assert: GetDisplayPath includes the archive breadcrumb prefix
        Assert.Equal("package.zip > lib/data.bin", container.GetDisplayPath("lib/data.bin"));
    }

    /// <summary>
    ///     Verifies that the Utilities subsystem substitutes an environment variable reference using the
    ///     process environment.
    /// </summary>
    [Fact]
    public void Utilities_EnvironmentSubstitution_ProcessEnvironmentVariable_ReplacesReference()
    {
        // Arrange: a unique process environment variable and a template that references it
        const string variable = "FILEASSERT_TEST_UTILITIES_SUBSTITUTION";
        var template = EnvironmentTemplate.Parse("pre-${" + variable + "}-post");
        Environment.SetEnvironmentVariable(variable, "value");

        try
        {
            // Act: resolve against the process environment
            var resolved = template.TryResolve(
                name => Environment.GetEnvironmentVariable(name),
                out var value,
                out var undefinedName);

            // Assert: the reference is replaced
            Assert.True(resolved);
            Assert.Equal("pre-value-post", value);
            Assert.Null(undefinedName);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        // Act & Assert: once the variable is removed the same template reports it as undefined
        Assert.False(template.TryResolve(name => Environment.GetEnvironmentVariable(name), out _, out var missing));
        Assert.Equal(variable, missing);
    }

    /// <summary>
    ///     Verifies that the Utilities subsystem enforces its fixed limits on archives and content read from a real
    ///     file system: an archive with too many entries, an archive that expands past its byte budget, a nested
    ///     archive too large to buffer, and oversize content each fail with a limit exception that names the limit.
    /// </summary>
    [Fact]
    public void Utilities_ResourceLimits_ZipBombAndOversizeContent_FailCleanly()
    {
        // Arrange: a real directory with three archives - many entries, one highly compressible entry (a bomb), and an
        // archive that holds an incompressible archive inside
        using var tempDir = new TemporaryDirectory();
        var limits = InputLimits.Small;
        using (var zip = ZipFile.Open(tempDir.GetFilePath("many.zip"), ZipArchiveMode.Create))
        {
            foreach (var i in Enumerable.Range(1, limits.MaxArchiveEntries + 1))
            {
                zip.CreateEntry($"f{i}.txt");
            }
        }

        using (var zip = ZipFile.Open(tempDir.GetFilePath("bomb.zip"), ZipArchiveMode.Create))
        {
            using var stream = zip.CreateEntry("bomb.txt").Open();
            stream.Write(new byte[(int)(limits.MaxArchiveExpandedBytes * 4)]);
        }

        var noise = new byte[8 * 1024];
        new Random(7).NextBytes(noise);
        using (var inner = new MemoryStream())
        {
            using (var innerZip = new ZipArchive(inner, ZipArchiveMode.Create, leaveOpen: true))
            {
                using var entry = innerZip.CreateEntry("noise.bin").Open();
                entry.Write(noise);
            }

            using var outer = ZipFile.Open(tempDir.GetFilePath("nested.zip"), ZipArchiveMode.Create);
            using var nested = outer.CreateEntry("inner.zip").Open();
            nested.Write(inner.ToArray());
        }

        using var directory = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act & Assert: too many entries is refused when the archive opens
        var tooMany = Assert.Throws<InputLimitException>(
            () => new ZipFileContainer(directory.OpenEntry("many.zip"), "many.zip", limits));
        Assert.Contains("fixed limit of 8 entries", tooMany.Message, StringComparison.Ordinal);

        // Act & Assert: the bomb entry fails during the read that passes the byte budget of the archive
        using (var bomb = new ZipFileContainer(directory.OpenEntry("bomb.zip"), "bomb.zip", limits))
        {
            using var entry = bomb.OpenEntry("bomb.txt");
            var failure = Assert.Throws<InputLimitException>(() => entry.CopyTo(Stream.Null));
            Assert.Contains("fixed limit of 16,384 bytes", failure.Message, StringComparison.Ordinal);
        }

        // Act & Assert: the nested archive is refused when buffering it would pass the nested-archive limit
        using (var outer = new ZipFileContainer(directory.OpenEntry("nested.zip"), "nested.zip", limits))
        {
            var nested = Assert.Throws<InputLimitException>(
                () => new ZipFileContainer(outer.OpenEntry("inner.zip"), "nested.zip > inner.zip", limits));
            Assert.Contains("fixed limit of 4,096 bytes", nested.Message, StringComparison.Ordinal);
        }

        // Act & Assert: content beyond a limit is refused by the bounded read
        using var oversize = directory.OpenEntry("bomb.zip");
        var tooLarge = Assert.Throws<InputLimitException>(
            () => InputLimits.ReadAllBytes(oversize, 50, "The test content"));
        Assert.Contains("fixed limit of 50 bytes", tooLarge.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Utilities subsystem loads YAML read from a real file so that a mapping key that is an alias
    ///     of an anchor that is not defined (before it) is refused as a YAML error, and a document that uses an alias
    ///     in a safe place loads.
    /// </summary>
    [Fact]
    public void Utilities_YamlLoading_ForwardAliasKey_ThrowsYamlException()
    {
        // Arrange: a real directory with a hostile and a healthy YAML file
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("loop.yaml"), "a: 1\n*b : &b 1\n");
        File.WriteAllText(tempDir.GetFilePath("good.yaml"), "a: &b 1\nc: *b\n*b : 2\n");
        using var directory = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act & Assert: the hostile file is refused with the alias named
        using (var stream = directory.OpenEntry("loop.yaml"))
        using (var reader = new StreamReader(stream))
        {
            var failure = Assert.ThrowsAny<SharpYaml.YamlException>(
                () => YamlLoader.Load(reader.ReadToEnd(), singleDocument: false));
            Assert.Contains("'*b'", failure.Message, StringComparison.Ordinal);
        }

        // Act & Assert: the healthy file loads
        using var goodStream = directory.OpenEntry("good.yaml");
        using var goodReader = new StreamReader(goodStream);
        var loaded = YamlLoader.Load(goodReader.ReadToEnd(), singleDocument: false);
        Assert.NotNull(loaded);
    }

    /// <summary>
    ///     Verifies that the Utilities subsystem makes hostile text safe to echo in a message: a name with line
    ///     breaks and a forged message, once escaped and written to a real file, stays on one line.
    /// </summary>
    [Fact]
    public void Utilities_MessageSafety_HostileText_CannotForgeALogLine()
    {
        // Arrange: a hostile entry name that tries to start a forged line, and a real folder for the messages
        const string Hostile = "evil.txt\r\nFile 'safe.txt' passed\u2028";
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("messages.log");

        // Act: build two messages from the escaped name and write them, one per line, to a real file
        var escaped = MessageText.Escape(Hostile);
        var sanitized = MessageText.Sanitize(Hostile, MessageText.MaxNameLength);
        var content = $"File '{escaped}' failed\nFile '{sanitized}' failed\n";
        PathHelpers.WriteOutputFile(logFile, content);

        // Assert: both results are one line with the line breaks escaped, and the file holds exactly two lines
        Assert.Equal("evil.txt\\r\\nFile 'safe.txt' passed\\u2028", escaped);
        Assert.Equal(escaped, sanitized);
        var lines = File.ReadAllLines(logFile);
        Assert.Equal(2, lines.Length);
        Assert.All(lines, line => Assert.StartsWith("File 'evil.txt", line, StringComparison.Ordinal));
    }
}
