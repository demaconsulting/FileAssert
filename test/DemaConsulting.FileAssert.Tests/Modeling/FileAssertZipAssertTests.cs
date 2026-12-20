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
using System.IO.Compression;
using System.Linq;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Tests.Utilities;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Unit tests for the <see cref="FileAssertZipAssert"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertZipAssertTests
{
    /// <summary>
    ///     Sample XML content used across multiple XML assertion tests.
    /// </summary>
    private const string SampleXmlContent = """
        <?xml version="1.0" encoding="utf-8"?>
        <root>
          <item>one</item>
          <item>two</item>
        </root>
        """;

    /// <summary>
    ///     Sample YAML content used across multiple YAML assertion tests.
    /// </summary>
    private const string SampleYamlContent = """
        server:
          host: localhost
          port: 8080
        """;

    /// <summary>
    ///     Sample JSON content used across multiple JSON assertion tests.
    /// </summary>
    private const string SampleJsonContent = """
        {
          "server": {
            "host": "localhost",
            "port": 8080
          }
        }
        """;

    /// <summary>
    ///     Creates a zip file at <paramref name="path"/> containing the specified entry names,
    ///     each with a single placeholder byte of content.
    /// </summary>
    /// <param name="path">Destination path for the zip file. Any existing file is removed first.</param>
    /// <param name="entries">Entry names to add to the zip archive.</param>
    private static void CreateZipFile(string path, IEnumerable<string> entries)
    {
        // Remove the file first because ZipFile.Open in Create mode requires a non-existent path,
        // but Path.GetTempFileName() creates a zero-byte placeholder that must be deleted first.
        File.Delete(path);

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var stream in entries.Select(entry => archive.CreateEntry(entry).Open()))
        {
            using (stream)
            {
                // Write a single placeholder byte so the entry is not an empty-stream edge case
                stream.WriteByte(0x00);
            }
        }
    }

    /// <summary>
    ///     Creates a zip file at <paramref name="path"/> containing entries with the specified
    ///     names and text content. Content is written as UTF-8 without BOM so that
    ///     <see cref="System.IO.Compression.ZipArchiveEntry.Length"/> reflects the exact byte count.
    /// </summary>
    /// <param name="path">Destination path for the zip file. Any existing file is removed first.</param>
    /// <param name="entries">Entry names and text content to add to the zip archive.</param>
    private static void CreateZipFileWithContent(string path, IEnumerable<(string name, string content)> entries)
    {
        // Remove the file first because ZipFile.Open in Create mode requires a non-existent path
        File.Delete(path);

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            var archiveEntry = archive.CreateEntry(name);

            // StreamWriter takes ownership of the stream and closes it on disposal;
            // UTF-8 without BOM ensures the uncompressed size equals the exact character count
            using var writer = new StreamWriter(archiveEntry.Open(), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(content);
        }
    }

    /// <summary>
    ///     Creates an outer zip file at <paramref name="outerPath"/> containing a single inner
    ///     zip entry named <paramref name="innerEntryName"/>. The inner zip is built in memory
    ///     and contains the specified text entries.
    /// </summary>
    /// <param name="outerPath">Destination path for the outer zip. Any existing file is removed first.</param>
    /// <param name="innerEntryName">Name of the inner zip entry within the outer archive.</param>
    /// <param name="innerEntries">Entry names and text content within the inner zip archive.</param>
    private static void CreateNestedZipFile(
        string outerPath,
        string innerEntryName,
        IEnumerable<(string name, string content)> innerEntries)
    {
        // Build the inner zip entirely in memory before writing it to the outer archive
        using var innerZipStream = new MemoryStream();
        using (var innerArchive = new ZipArchive(innerZipStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in innerEntries)
            {
                var innerEntry = innerArchive.CreateEntry(name);

                // StreamWriter takes ownership of the stream (leaveOpen: false default)
                using var writer = new StreamWriter(innerEntry.Open(), new System.Text.UTF8Encoding(false));
                writer.Write(content);
            }
        }

        var innerZipBytes = innerZipStream.ToArray();

        // Write the outer zip with the in-memory inner zip as a single binary entry
        File.Delete(outerPath);
        using var outerArchive = ZipFile.Open(outerPath, ZipArchiveMode.Create);
        var outerEntry = outerArchive.CreateEntry(innerEntryName);
        using var outerEntryStream = outerEntry.Open();
        outerEntryStream.Write(innerZipBytes, 0, innerZipBytes.Length);
    }

    /// <summary>
    ///     Creates a zip file at <paramref name="path"/> containing a single entry named
    ///     <paramref name="entryName"/> whose content is the supplied raw bytes. Used for
    ///     binary entries such as PDF documents that cannot be written as text.
    /// </summary>
    /// <param name="path">Destination path for the zip file. Any existing file is removed first.</param>
    /// <param name="entryName">Name of the entry to add to the archive.</param>
    /// <param name="content">The raw bytes to write as the entry content.</param>
    private static void CreateZipFileWithBinaryEntry(string path, string entryName, byte[] content)
    {
        // Remove the file first because ZipFile.Open in Create mode requires a non-existent path
        File.Delete(path);

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        var archiveEntry = archive.CreateEntry(entryName);
        using var stream = archiveEntry.Open();
        stream.Write(content, 0, content.Length);
    }

    /// <summary>
    ///     A test-only <see cref="IContext"/> implementation that captures all error and warning messages
    ///     for inspection in breadcrumb and duplicate-entry tests.
    /// </summary>
    private sealed class CapturingContext : IContext
    {
        private readonly List<string> _errors = [];
        private readonly List<string> _warnings = [];
        private readonly List<string> _unexpected = [];

        /// <summary>Gets all error messages captured since this context was created.</summary>
        public ReadOnlyCollection<string> Errors => _errors.AsReadOnly();

        /// <summary>Gets all warning messages captured since this context was created.</summary>
        public ReadOnlyCollection<string> Warnings => _warnings.AsReadOnly();

        /// <summary>Gets the errors that were reported as unexpected failures (also listed in <see cref="Errors"/>).</summary>
        public ReadOnlyCollection<string> Unexpected => _unexpected.AsReadOnly();

        /// <inheritdoc/>
        public void WriteLine(string message) { }

        /// <inheritdoc/>
        public void WriteError(string message) => _errors.Add(message);

        /// <inheritdoc/>
        public void WriteUnexpectedError(string message)
        {
            _unexpected.Add(message);
            WriteError(message);
        }

        /// <inheritdoc/>
        public void WriteWarning(string message) => _warnings.Add(message);
    }

    /// <summary>
    ///     Runs a zip assertion whose single file entry requires the text <c>good</c> against an archive
    ///     built from the given entries, and returns what the run reported.
    /// </summary>
    /// <param name="pattern">The pattern of the file entry inside the archive.</param>
    /// <param name="count">The exact number of entries the pattern must match, or null for no constraint.</param>
    /// <param name="entries">The entry names and text content to store, in order.</param>
    /// <returns>The context that captured the errors and warnings, and the name of the archive file.</returns>
    private static (CapturingContext Context, string ArchiveName) RunRequiringGood(
        string pattern, int? count, (string name, string content)[] entries)
    {
        // Arrange - an archive on disk (the zip assertion opens it from a directory container)
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, entries);
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = pattern,
                        Count = count,
                        Text = [new FileAssertRuleData { Contains = "good" }]
                    }
                ]
            });
            var context = new CapturingContext();
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            // Act
            zipAssert.Run(context, container, fileName);
            return (context, fileName);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that an archive that stores one name twice has both entries counted and asserted: the
    ///     text rule fails on the second one, the failure names that entry, and a warning names the
    ///     archive and the duplicated name.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_DuplicateIdenticalNames_BothCountedAndAsserted()
    {
        // Arrange / Act - a.txt is stored twice; only the first copy holds the required text
        var (context, archive) = RunRequiringGood("a.txt", 2, [("a.txt", "good"), ("a.txt", "bad")]);

        // Assert - count 2 is met (both are counted), the second copy fails the rule, and the user is warned
        var error = Assert.Single(context.Errors);
        var warning = Assert.Single(context.Warnings);
        Assert.Contains($"{archive} > a.txt (occurrence 2 of 2)", error);
        Assert.Contains(archive, warning);
        Assert.Contains("2 entries named 'a.txt'", warning);
    }

    /// <summary>
    ///     Verifies that an exact count of one fails when the archive stores the name twice, so a duplicate
    ///     can never hide behind the first copy.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_DuplicateIdenticalNames_CountOneFails()
    {
        // Arrange / Act
        var (context, _) = RunRequiringGood("a.txt", 1, [("a.txt", "good"), ("a.txt", "good")]);

        // Assert - the pattern matched two files, not one
        var error = Assert.Single(context.Errors);
        Assert.Contains("matched 2 file(s), but expected exactly 1", error);
    }

    /// <summary>
    ///     Verifies that entries stored as <c>a/b.txt</c> and <c>a\b.txt</c> are both counted and asserted
    ///     (the earlier behavior collapsed them and checked only the first), and that the warning names the
    ///     forward-slash name.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_SlashAndBackslashVariants_BothCountedAndAsserted()
    {
        // Arrange / Act - only the backslash variant lacks the required text
        var (context, archive) = RunRequiringGood("a/b.txt", 2, [("a/b.txt", "good"), ("a\\b.txt", "bad")]);

        // Assert
        var error = Assert.Single(context.Errors);
        var warning = Assert.Single(context.Warnings);
        Assert.Contains($"{archive} > a/b.txt (occurrence 2 of 2)", error);
        Assert.Contains("2 entries named 'a/b.txt'", warning);
    }

    /// <summary>
    ///     Verifies that an archive whose names are all distinct is not warned about and keeps the plain
    ///     entry name in its messages.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_DistinctNames_NoWarning()
    {
        // Arrange / Act
        var (context, archive) = RunRequiringGood("*.txt", 2, [("a.txt", "good"), ("b.txt", "bad")]);

        // Assert
        var error = Assert.Single(context.Errors);
        Assert.Contains($"{archive} > b.txt", error);
        Assert.DoesNotContain("occurrence", error);
        Assert.Empty(context.Warnings);
    }

    /// <summary>
    ///     Verifies that an entry name with a control character, a bidirectional control, and far more characters than
    ///     the text bound allows is escaped and bounded in the duplicate-name warning and in the error about an entry.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_UnsafeEntryName_MessageIsEscapedAndBounded()
    {
        // Arrange / Act - one unsafe, oversized name stored twice; only the first copy holds the required text
        var unsafeName = "\u0001\u202E" + new string('n', 300);
        var (context, archive) = RunRequiringGood("*", 2, [(unsafeName, "good"), (unsafeName, "bad")]);

        // Assert - the warning names the entry escaped and cut at the text bound
        var warning = Assert.Single(context.Warnings);
        Assert.Contains("2 entries named '\\u0001\\u202E" + new string('n', 100), warning);
        Assert.DoesNotContain(new string('n', 200), warning);
        Assert.Contains("...", warning);
        Assert.DoesNotContain('\u0001', warning);
        Assert.DoesNotContain('\u202E', warning);

        // Assert - the error names the entry the same way, with its occurrence kept, within the path bound
        var error = Assert.Single(context.Errors);
        Assert.Contains($"{archive} > \\u0001\\u202E", error);
        Assert.Contains("... (occurrence 2 of 2)", error);
        Assert.DoesNotContain(new string('n', 200), error);
        Assert.DoesNotContain('\u0001', error);
        Assert.DoesNotContain('\u202E', error);
    }

    /// <summary>
    ///     Verifies that Create succeeds given valid data.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Create_ValidData_CreatesZipAssert()
    {
        // Arrange
        var data = new FileAssertZipData
        {
            Files =
            [
                new FileAssertFileData { Pattern = "lib/**/*.dll", Min = 1 }
            ]
        };

        // Act
        var zipAssert = FileAssertZipAssert.Create(data);

        // Assert
        Assert.NotNull(zipAssert);
        var file = Assert.Single(zipAssert.Files);
        Assert.Equal("lib/**/*.dll", file.Pattern);
        Assert.Equal(1, file.Min);
        Assert.Null(file.Max);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when Files is null,
    ///     preventing a silent pass on a zip block with no file assertions.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Create_NullFiles_ThrowsInvalidOperationException()
    {
        // Arrange - a zip data block with no files list (would silently pass everything if allowed)
        var data = new FileAssertZipData { Files = null };

        // Act / Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertZipAssert.Create(data));
        Assert.Equal("Zip assertion must specify at least one entry under 'files:'", ex.Message);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when Files is empty,
    ///     preventing a silent pass on a zip block with an empty file assertion list.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Create_EmptyFiles_ThrowsInvalidOperationException()
    {
        // Arrange - a zip data block with an empty files list
        var data = new FileAssertZipData { Files = [] };

        // Act / Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertZipAssert.Create(data));
        Assert.Equal("Zip assertion must specify at least one entry under 'files:'", ex.Message);
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Create_NullData_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertZipAssert.Create(null!));
    }

    /// <summary>
    ///     Verifies that Create throws <see cref="InvalidOperationException"/> when an entry has
    ///     no pattern.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Create_EntryMissingPattern_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new FileAssertZipData
        {
            Files = [new FileAssertFileData { Min = 1 }]
        };

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => FileAssertZipAssert.Create(data));
    }

    /// <summary>
    ///     Verifies that a zip entry pattern follows the same rules as a file pattern: a UNC, drive-absolute,
    ///     or drive-relative pattern is a configuration error that names the pattern and the test, while a
    ///     single leading separator is the base-anchored form and is accepted.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Create_AbsoluteOrUncEntryPattern_ThrowsInvalidOperationException()
    {
        // Arrange - one data block per rejected form, and one with the accepted single leading slash
        var accepted = new FileAssertZipData { Files = [new FileAssertFileData { Pattern = "/a.txt", Min = 0 }] };
        var unc = new FileAssertZipData { Files = [new FileAssertFileData { Pattern = "//a.txt", Min = 0 }] };
        var drive = new FileAssertZipData { Files = [new FileAssertFileData { Pattern = @"C:\a.txt", Min = 0 }] };

        // Act
        var uncException = Assert.Throws<InvalidOperationException>(() => FileAssertZipAssert.Create(unc, "My Test"));
        var driveException = Assert.Throws<InvalidOperationException>(() => FileAssertZipAssert.Create(drive, "My Test"));

        // Assert
        Assert.NotNull(FileAssertZipAssert.Create(accepted, "My Test"));
        Assert.Equal(
            "Invalid pattern '//a.txt' in test 'My Test': absolute and UNC paths are not supported; " +
            "patterns are relative to the configuration folder",
            uncException.Message);
        Assert.Contains(
            @"Invalid pattern 'C:\a.txt' in test 'My Test': absolute and UNC",
            driveException.Message,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run produces no error when the zip archive contains entries that match
    ///     the pattern and satisfy the count constraints.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_MatchingEntriesMeetConstraints_NoError()
    {
        // Arrange - create a zip archive containing a matching entry
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFile(tempFile, ["lib/net8.0/MyLib.dll"]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData { Pattern = "lib/net8.0/MyLib.dll", Min = 1, Max = 1 }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a glob pattern matches multiple entries within
    ///     the zip archive and the count is within the declared bounds.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_GlobPatternMatchesMultipleEntries_NoError()
    {
        // Arrange - create a zip archive containing multiple dll entries under lib/
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFile(tempFile, ["lib/net8.0/MyLib.dll", "lib/net8.0/MyOther.dll"]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData { Pattern = "lib/**/*.dll", Min = 1 }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when the number of matching entries is below
    ///     the declared minimum count.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_TooFewMatchingEntries_WritesError()
    {
        // Arrange - create an empty zip archive; the min constraint will be violated
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFile(tempFile, []);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData { Pattern = "lib/**/*.dll", Min = 1 }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when the number of matching entries exceeds
    ///     the declared maximum count.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_TooManyMatchingEntries_WritesError()
    {
        // Arrange - create a zip archive with two dll entries; max is set to 1
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFile(tempFile, ["lib/net8.0/MyLib.dll", "lib/net8.0/MyOther.dll"]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData { Pattern = "lib/**/*.dll", Max = 1 }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run names the test and the archive when an entry pattern with no count
    ///     constraint matches nothing inside the archive.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryPatternMatchesNothing_WritesErrorNamingArchive()
    {
        // Arrange - an archive that holds a different entry than the pattern asks for
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFile(tempFile, ["readme.txt"]);
            var data = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "missing.txt" }]
            };
            var zipAssert = FileAssertZipAssert.Create(data, "Package");
            var context = new CapturingContext();

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert - one error that names the pattern, the test, and the archive
            var error = Assert.Single(context.Errors);
            Assert.StartsWith("Error: pattern 'missing.txt' in test 'Package' matched no files in '", error);
            Assert.Contains(fileName, error);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when an entry pattern declares a count of zero and
    ///     matches nothing inside the archive.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryCountZero_NoError()
    {
        // Arrange - count: 0 states that the entry is expected to be absent
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFile(tempFile, ["readme.txt"]);
            var data = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "missing.txt", Count = 0 }]
            };
            var zipAssert = FileAssertZipAssert.Create(data, "Package");
            var context = new CapturingContext();

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Empty(context.Errors);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that an archive that holds two valid end records (a fake that announces no entries at the end of
    ///     the comment, after the real one) is refused as ambiguous, so that <c>count: 0</c> over its entries does not
    ///     pass on an archive that really has entries.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_TwoValidEndRecords_RefusedAndZeroCountDoesNotPass()
    {
        // Arrange - a two-entry archive whose comment is exactly a fake, zero-entry end record
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("a.txt", "one"), ("b.txt", "two")]);
            var bytes = File.ReadAllBytes(tempFile);
            var end = bytes.AsSpan().LastIndexOf<byte>([0x50, 0x4B, 0x05, 0x06]);
            var fake = new byte[22];
            fake[0] = 0x50;
            fake[1] = 0x4B;
            fake[2] = 0x05;
            fake[3] = 0x06;
            bytes[end + 20] = (byte)fake.Length;
            File.WriteAllBytes(tempFile, [.. bytes, .. fake]);
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "*", Count = 0 }]
            });
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            // Act
            zipAssert.Run(context, container, Path.GetFileName(tempFile));

            // Assert - one failure that names the ambiguity; the zero count was never evaluated against no entries
            var error = Assert.Single(context.Errors);
            Assert.Contains("could not be read as a zip archive: The zip archive is ambiguous", error, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that a whole zero-entry end record appended after a real archive is refused as ambiguous, so that
    ///     <c>count: 0</c> does not pass on an archive that really has entries.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_AppendedZeroEntryEndRecord_RefusedAndZeroCountDoesNotPass()
    {
        // Arrange - a two-entry archive with a whole zero-entry end record appended
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("a.txt", "one"), ("b.txt", "two")]);
            var fake = new byte[22];
            fake[0] = 0x50;
            fake[1] = 0x4B;
            fake[2] = 0x05;
            fake[3] = 0x06;
            File.WriteAllBytes(tempFile, [.. File.ReadAllBytes(tempFile), .. fake]);
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "*", Count = 0 }]
            });
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            // Act
            zipAssert.Run(context, container, Path.GetFileName(tempFile));

            // Assert - one failure that names the ambiguity; the archive does not pass as an empty one
            var error = Assert.Single(context.Errors);
            Assert.Contains("could not be read as a zip archive: The zip archive is ambiguous", error, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when the file is not a valid zip archive.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_InvalidZipFile_WritesError()
    {
        // Arrange - write arbitrary bytes that are not a valid zip archive
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(tempFile, [0x00, 0x01, 0x02, 0x03]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData { Pattern = "**/*.dll", Min = 1 }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert - a single parse error should be reported
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when the zip file path does not exist.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_NonExistentFile_WritesError()
    {
        // Arrange - use a filename guaranteed not to exist in the temp directory
        var missingFileName = $"does_not_exist_{Guid.NewGuid():N}.zip";
        var data = new FileAssertZipData
        {
            Files =
            [
                new FileAssertFileData { Pattern = "**/*.dll", Min = 1 }
            ]
        };
        var zipAssert = FileAssertZipAssert.Create(data);
        using var context = Context.Create(["--silent"]);
        using var dirContainer = new DirectoryFileContainer(Path.GetTempPath());

        // Act
        zipAssert.Run(context, dirContainer, missingFileName);

        // Assert - a single I/O error should be reported
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(1, context.ErrorCount);
    }

    // -----------------------------------------------------------------------
    // Content assertion tests — text, XML, YAML, JSON, size, nested zip, breadcrumbs
    // -----------------------------------------------------------------------

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry contains the required text.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryContainsRequiredText_NoError()
    {
        // Arrange - create a zip archive whose text entry satisfies the contains rule
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("readme.txt", "hello world")]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "readme.txt",
                        Text = [new FileAssertRuleData { Contains = "hello" }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when a zip entry does not contain the required text.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryMissingRequiredText_WritesError()
    {
        // Arrange - create a zip archive whose text entry does NOT satisfy the contains rule
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("readme.txt", "goodbye world")]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "readme.txt",
                        Text = [new FileAssertRuleData { Contains = "not-present" }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry contains XML that satisfies
    ///     the XPath count constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryXmlMatchesXPath_NoError()
    {
        // Arrange - create a zip with an XML entry containing exactly 2 item elements
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("config.xml", SampleXmlContent)]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "config.xml",
                        Xml = [new FileAssertQueryData { Query = "//item", Count = 2 }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when a zip entry contains XML that does not satisfy
    ///     the XPath count constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryXmlFailsXPath_WritesError()
    {
        // Arrange - XML has 2 items but we assert count = 5
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("config.xml", SampleXmlContent)]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "config.xml",
                        Xml = [new FileAssertQueryData { Query = "//item", Count = 5 }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry contains HTML that satisfies
    ///     the XPath count constraint of the <c>html:</c> asserter.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryHtmlMatchesXPath_NoError()
    {
        // Arrange - create a zip with an HTML entry containing exactly one <title> element
        const string sampleHtml = """
            <!DOCTYPE html>
            <html>
            <head><title>Report</title></head>
            <body><p>one</p><p>two</p></body>
            </html>
            """;
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("report.html", sampleHtml)]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "report.html",
                        Html = [new FileAssertQueryData { Query = "//p", Count = 2 }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry contains a PDF that satisfies
    ///     the page-count constraint of the <c>pdf:</c> asserter.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryPdfMatchesConstraint_NoError()
    {
        // Arrange - build a single-page PDF with body text and store it as a zip entry
        byte[] pdfBytes;
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.A4)
                .BeginContent()
                    .BeginText()
                    .SetFont(PdfStandardFont.Helvetica, 12)
                    .MoveText(50, 700)
                    .ShowText("Hello World")
                    .EndText()
                    .Finish();
            pdfBytes = document.ToArray();
        }

        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithBinaryEntry(tempFile, "report.pdf", pdfBytes);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "report.pdf",
                        Pdf = new FileAssertPdfData
                        {
                            Pages = new FileAssertPdfPagesData { Min = 1, Max = 1 },
                            Text = [new FileAssertRuleData { Contains = "Hello" }]
                        }
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run verifies the signatures of a PDF zip entry, which is read a second time for the
    ///     verification.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryPdfSignature_ReReadsEntry_NoError()
    {
        // Arrange - a signed PDF stored as a zip entry
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithBinaryEntry(tempFile, "signed.pdf", FileAssertPdfSignatureChecksTests.BuildSignedPdf());
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "signed.pdf",
                        Pdf = new FileAssertPdfData
                        {
                            Signatures = new FileAssertPdfSignaturesData
                            {
                                Count = new FileAssertPdfCountData { Min = 1, Max = 1 },
                                Valid = true,
                                CoversWholeFile = true
                            }
                        }
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            // Act
            zipAssert.Run(context, container, Path.GetFileName(tempFile));

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run opens a password-protected PDF zip entry using the password of the
    ///     <c>pdf:</c> asserter, resolved from the process environment.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryPasswordProtectedPdf_PasswordApplied_NoError()
    {
        // Arrange - an AES-256 encrypted PDF stored as a zip entry, and a password in a unique variable
        const string variable = "FILEASSERT_TEST_ZIP_ENTRY_PDF_PASSWORD";
        byte[] pdfBytes;
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.A4)
                .BeginContent()
                    .BeginText()
                    .SetFont(PdfStandardFont.Helvetica, 12)
                    .MoveText(50, 700)
                    .ShowText("Hello World")
                    .EndText()
                    .Finish();
            pdfBytes = document.ToArray(
                new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("zip-entry-secret") });
        }

        var tempFile = Path.GetTempFileName();
        Environment.SetEnvironmentVariable(variable, "zip-entry-secret");
        try
        {
            CreateZipFileWithBinaryEntry(tempFile, "report.pdf", pdfBytes);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "report.pdf",
                        Pdf = new FileAssertPdfData
                        {
                            Password = "${" + variable + "}",
                            Text = [new FileAssertRuleData { Contains = "Hello" }]
                        }
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry contains YAML that satisfies
    ///     the dot-notation query count constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryYamlMatchesQuery_NoError()
    {
        // Arrange - create a zip with a YAML entry whose server.host key matches count = 1
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("config.yaml", SampleYamlContent)]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "config.yaml",
                        Yaml = [new FileAssertQueryData { Query = "server.host", Count = 1 }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when a zip entry contains YAML that does not satisfy
    ///     the dot-notation query count constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryYamlFailsQuery_WritesError()
    {
        // Arrange - YAML has one server.host value but we assert count = 5
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("config.yaml", SampleYamlContent)]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "config.yaml",
                        Yaml = [new FileAssertQueryData { Query = "server.host", Count = 5 }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry contains JSON that satisfies
    ///     the dot-notation query count constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryJsonMatchesQuery_NoError()
    {
        // Arrange - create a zip with a JSON entry whose "server" key matches count = 1
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("config.json", SampleJsonContent)]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "config.json",
                        Json = [new FileAssertQueryData { Query = "server", Count = 1 }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when a zip entry contains JSON that does not satisfy
    ///     the dot-notation query count constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryJsonFailsQuery_WritesError()
    {
        // Arrange - JSON has no "missing" key but we assert count = 1
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("config.json", SampleJsonContent)]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "config.json",
                        Json = [new FileAssertQueryData { Query = "missing", Count = 1 }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry's uncompressed size meets
    ///     the minimum-size constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryMeetsMinSizeConstraint_NoError()
    {
        // Arrange - entry content is "hello world" (11 bytes UTF-8 without BOM)
        // and min-size is 5, which is satisfied by 11 bytes
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("data.bin", "hello world")]);
            var data = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "data.bin", MinSize = 5 }]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when a zip entry's uncompressed size is below
    ///     the minimum-size constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryBelowMinSizeConstraint_WritesError()
    {
        // Arrange - entry content is "hello world" (11 bytes UTF-8 without BOM)
        // and min-size is 20, which is NOT satisfied by 11 bytes
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("data.bin", "hello world")]);
            var data = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "data.bin", MinSize = 20 }]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run produces no error when a zip entry's uncompressed size is within
    ///     the maximum-size constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryMeetsMaxSizeConstraint_NoError()
    {
        // Arrange - entry content is "hello world" (11 bytes UTF-8 without BOM)
        // and max-size is 20, which is satisfied by 11 bytes
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("data.bin", "hello world")]);
            var data = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "data.bin", MaxSize = 20 }]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run writes an error when a zip entry's uncompressed size exceeds
    ///     the maximum-size constraint.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EntryExceedsMaxSizeConstraint_WritesError()
    {
        // Arrange - entry content is "hello world" (11 bytes UTF-8 without BOM)
        // and max-size is 5, which is NOT satisfied by 11 bytes
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("data.bin", "hello world")]);
            var data = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "data.bin", MaxSize = 5 }]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(1, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that Run recursively evaluates a text-content assertion on an entry inside
    ///     a zip that is itself an entry in another zip (nested zip-in-zip).
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_NestedZipTextContent_InnerEntryContentMatches_NoError()
    {
        // Arrange - outer zip contains inner.zip which contains readme.txt with "hello world"
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateNestedZipFile(tempFile, "inner.zip", [("readme.txt", "hello world")]);

            // The inner zip assert checks the text entry and the outer zip assert locates inner.zip
            var innerZipData = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "readme.txt",
                        Min = 1,
                        Text = [new FileAssertRuleData { Contains = "hello" }]
                    }
                ]
            };
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "inner.zip",
                        Min = 1,
                        Zip = innerZipData
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            using var context = Context.Create(["--silent"]);

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(context, container, fileName);

            // Assert
            Assert.Equal(0, context.ExitCode);
            Assert.Equal(0, context.ErrorCount);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that when a content assertion fails inside a zip entry the error message
    ///     carries breadcrumbs that identify both the zip file and the failing entry path.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_ContentAssertionFails_ErrorContainsBreadcrumbs()
    {
        // Arrange - create a zip with a text entry whose content will NOT satisfy the rule
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("readme.txt", "goodbye world")]);
            var data = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "readme.txt",
                        Text = [new FileAssertRuleData { Contains = "not-present" }]
                    }
                ]
            };
            var zipAssert = FileAssertZipAssert.Create(data);
            var capturingContext = new CapturingContext();

            var dir = Path.GetDirectoryName(tempFile)!;
            var fileName = Path.GetFileName(tempFile);
            using var container = new DirectoryFileContainer(dir);

            // Act
            zipAssert.Run(capturingContext, container, fileName);

            // Assert - the error contains the full breadcrumb path and the zip name is not doubled
            Assert.NotEmpty(capturingContext.Errors);
            var error = capturingContext.Errors[0];
            Assert.Contains($"{fileName} > readme.txt", error);
            Assert.Equal(1, error.Split(fileName).Length - 1);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that a file that is not a zip archive fails that file with the reason, and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_NotAZipArchive_FailsFileWithReason()
    {
        // Arrange - a file that holds text, not an archive
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "this is not a zip archive");
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "*.txt", Count = 0 }]
            });
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            // Act
            zipAssert.Run(context, container, Path.GetFileName(tempFile));

            // Assert - one failure that names the file and carries the reason
            var error = Assert.Single(context.Errors);
            Assert.Contains("could not be read as a zip archive: ", error, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that an archive entry whose data is corrupt fails only that entry, with the reason, and that
    ///     the next entry of the archive is still checked (regression found by fuzzing).
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_CorruptEntryData_FailsThatEntryOnly()
    {
        // Arrange - two entries; the first local file header is damaged while the central directory stays valid
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(tempFile, [("a.txt", "good"), ("b.txt", "bad")]);
            var bytes = File.ReadAllBytes(tempFile);
            bytes[0] = 0x00;
            File.WriteAllBytes(tempFile, bytes);
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "*.txt",
                        Text = [new FileAssertRuleData { Contains = "good" }]
                    }
                ]
            });
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            // Act
            zipAssert.Run(context, container, Path.GetFileName(tempFile));

            // Assert - a.txt fails as unreadable with the reason, and b.txt was still read and checked
            Assert.Equal(2, context.Errors.Count);
            Assert.Contains("a.txt' could not be read as text: ", context.Errors[0], StringComparison.Ordinal);
            Assert.Contains("b.txt' does not contain expected text 'good'", context.Errors[1], StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Runs a zip assertion with one file entry against an archive that the given action creates, under the
    ///     given limits, and returns what the run reported.
    /// </summary>
    /// <param name="createArchive">Creates the archive at the path it is given.</param>
    /// <param name="entry">The file entry to apply inside the archive.</param>
    /// <param name="limits">The fixed limits to apply.</param>
    /// <returns>The context that captured the errors, and the display path of the archive.</returns>
    private static (CapturingContext Context, string DisplayPath) RunLimited(
        Action<string> createArchive, FileAssertFileData entry, InputLimits limits)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            createArchive(tempFile);
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData { Files = [entry] }, null, limits);
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            zipAssert.Run(context, container, Path.GetFileName(tempFile));
            return (context, container.GetDisplayPath(Path.GetFileName(tempFile)));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that an archive with more entries than the limit fails as an archive, naming the limit, and that
    ///     none of its entries is checked.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_TooManyEntries_FailsArchiveNamingLimit()
    {
        // Arrange - nine entries against a limit of eight
        var entries = Enumerable.Range(1, 9).Select(i => ($"f{i}.txt", "good")).ToArray();
        var entry = new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "absent" }]
        };

        // Act
        var (context, path) = RunLimited(file => CreateZipFileWithContent(file, entries), entry, InputLimits.Small);

        // Assert - one failure for the archive, and no entry was read (no rule failure)
        var error = Assert.Single(context.Errors);
        Assert.Equal(
            $"File '{path}' could not be read as a zip archive: " +
            "The zip archive holds 9 entries, more than the fixed limit of 8 entries",
            error);
    }

    /// <summary>
    ///     Verifies that the expanded-bytes budget of an archive fails the entries read after it is spent, with the
    ///     limit named, without throwing, while the entries read before it are checked normally.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_ZipBomb_FailsEntriesAfterBudgetAndContinues()
    {
        // Arrange - three entries of 10 KiB that compress to almost nothing, against a 16 KiB budget
        var limits = InputLimits.Small with { MaxContentBytes = 1024 * 1024 };
        var text = "good" + new string('a', 10 * 1024);
        var entry = new FileAssertFileData
        {
            Pattern = "*.txt",
            Text = [new FileAssertRuleData { Contains = "good" }]
        };

        // Act
        var (context, path) = RunLimited(
            file => CreateZipFileWithContent(file, [("a.txt", text), ("b.txt", text), ("c.txt", text)]),
            entry,
            limits);

        // Assert - the first entry passed; the second and third failed on the budget, and each names its entry
        Assert.Equal(2, context.Errors.Count);
        Assert.Contains(
            $"{path} > b.txt' could not be read as text: " +
            "The expanded content of one zip archive exceeds the fixed limit of 16,384 bytes",
            context.Errors[0],
            StringComparison.Ordinal);
        Assert.Contains($"{path} > c.txt' could not be read as text: ", context.Errors[1], StringComparison.Ordinal);
        Assert.All(
            context.Errors,
            message => Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that a nested archive that is too large to buffer in memory fails as an archive, naming the
    ///     limit, instead of being buffered.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_NestedArchiveTooLarge_FailsArchiveNamingLimit()
    {
        // Arrange - an inner archive of about 5 KiB of incompressible data inside an outer archive, against a 4 KiB
        // nested-archive limit; the outer entry is compressed, so its stream cannot seek and must be buffered
        var random = new Random(4242);
        var noise = string.Create(8 * 1024, random, static (span, rng) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = (char)('a' + rng.Next(26));
            }
        });
        var entry = new FileAssertFileData
        {
            Pattern = "inner.zip",
            Zip = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "*.txt", Text = [new FileAssertRuleData { Contains = "a" }] }]
            }
        };

        // Act
        var (context, path) = RunLimited(
            file => CreateNestedZipFile(file, "inner.zip", [("noise.txt", noise)]), entry, InputLimits.Small);

        // Assert - one failure naming the nested archive and the limit
        var error = Assert.Single(context.Errors);
        Assert.Equal(
            $"File '{path} > inner.zip' could not be read as a zip archive: " +
            "A nested zip archive exceeds the fixed limit of 4,096 bytes",
            error);
    }

    /// <summary>
    ///     Verifies that a nested archive within the limits is read and its entries are checked.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_NestedArchiveWithinLimits_IsChecked()
    {
        // Arrange - a small inner archive inside an outer archive
        var entry = new FileAssertFileData
        {
            Pattern = "inner.zip",
            Zip = new FileAssertZipData
            {
                Files = [new FileAssertFileData { Pattern = "*.txt", Text = [new FileAssertRuleData { Contains = "good" }] }]
            }
        };

        // Act
        var (context, _) = RunLimited(
            file => CreateNestedZipFile(file, "inner.zip", [("a.txt", "good")]), entry, InputLimits.Small);

        // Assert
        Assert.Empty(context.Errors);
    }

    /// <summary>
    ///     Verifies that a PDF entry read after the byte budget of its archive is spent fails with the limit named,
    ///     not as a malformed PDF.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_PdfEntryOverBudget_FailsNamingLimit()
    {
        // Arrange - a 20 KiB entry (not a PDF) against a 16 KiB archive budget, with the PDF limit raised above the
        // entry so that the budget is the limit that is reached: the read fails before any parse
        var entry = new FileAssertFileData
        {
            Pattern = "doc.pdf",
            Pdf = new FileAssertPdfData { Pages = new FileAssertPdfPagesData { Min = 1 } }
        };

        // Act
        var (context, path) = RunLimited(
            file => CreateZipFileWithBinaryEntry(file, "doc.pdf", new byte[20 * 1024]),
            entry,
            InputLimits.Small with { MaxPdfBytes = 64 * 1024 });

        // Assert
        var error = Assert.Single(context.Errors);
        Assert.Contains($"{path} > doc.pdf' could not be read: ", error, StringComparison.Ordinal);
        Assert.Contains("The expanded content of one zip archive exceeds the fixed limit of 16,384 bytes", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds an archive in memory from entries of raw bytes.
    /// </summary>
    /// <param name="entries">The entry names and contents, in order.</param>
    /// <returns>The archive bytes.</returns>
    private static byte[] BuildArchive(params (string Name, byte[] Content)[] entries)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var stream = archive.CreateEntry(name).Open();
                stream.Write(content, 0, content.Length);
            }
        }

        return memory.ToArray();
    }

    /// <summary>
    ///     Builds an archive in memory from entries of raw bytes, storing every entry without compression.
    /// </summary>
    /// <param name="entries">The entry names and contents, in order.</param>
    /// <returns>The archive bytes.</returns>
    private static byte[] BuildStoredArchive(params (string Name, byte[] Content)[] entries)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var stream = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
                stream.Write(content, 0, content.Length);
            }
        }

        return memory.ToArray();
    }

    /// <summary>
    ///     Runs a zip assertion with the given file entries against archive bytes, as the only file of a directory.
    /// </summary>
    /// <param name="archive">The bytes of the archive.</param>
    /// <param name="entries">The file entries to apply inside the archive.</param>
    /// <returns>The context that captured the errors and warnings, and the display path of the archive.</returns>
    private static (CapturingContext Context, string DisplayPath) RunArchive(
        byte[] archive, params FileAssertFileData[] entries) =>
        RunEntries(path => File.WriteAllBytes(path, archive), entries, InputLimits.Default);

    /// <summary>
    ///     Runs a zip assertion with several file entries against an archive that the given action creates, under the
    ///     given limits, and returns what the run reported.
    /// </summary>
    /// <param name="createArchive">Creates the archive at the path it is given.</param>
    /// <param name="entries">The file entries to apply inside the archive.</param>
    /// <param name="limits">The fixed limits to apply.</param>
    /// <returns>The context that captured the errors and warnings, and the display path of the archive.</returns>
    private static (CapturingContext Context, string DisplayPath) RunEntries(
        Action<string> createArchive, FileAssertFileData[] entries, InputLimits limits)
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            createArchive(tempFile);
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData { Files = [.. entries] }, null, limits);
            var context = new CapturingContext();
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);

            zipAssert.Run(context, container, Path.GetFileName(tempFile));
            return (context, container.GetDisplayPath(Path.GetFileName(tempFile)));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Creates the file entry that requires the text <c>good</c> in every text entry of an archive.
    /// </summary>
    /// <param name="pattern">The pattern of the entries.</param>
    /// <returns>The file entry.</returns>
    private static FileAssertFileData RequireGood(string pattern) => new()
    {
        Pattern = pattern,
        Text = [new FileAssertRuleData { Contains = "good" }]
    };

    /// <summary>
    ///     Verifies that an encrypted text entry fails with the reason instead of ending in the unexpected-failure
    ///     safety net, and that the other entry of the archive is still checked.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EncryptedTextEntry_FailsWithReason()
    {
        // Arrange - secret.txt is flagged as encrypted; plain.txt does not hold the required text
        var archive = BuildArchive(("secret.txt", "good"u8.ToArray()), ("plain.txt", "bad"u8.ToArray()));
        IFileContainerTests.PatchEntryHeaders(archive, "secret.txt", flags => (ushort)(flags | 1), null);

        // Act
        var (context, path) = RunArchive(archive, RequireGood("*.txt"));

        // Assert - the entry listed first (plain.txt) fails its rule, the encrypted entry fails with the reason, and
        // nothing was reported as an unexpected failure
        Assert.Equal(2, context.Errors.Count);
        Assert.Contains($"{path} > plain.txt' does not contain expected text 'good'", context.Errors[0], StringComparison.Ordinal);
        Assert.Equal(
            $"File '{path} > secret.txt' could not be read as text: Zip entry 'secret.txt' is encrypted, which is not supported",
            context.Errors[1]);
        Assert.Empty(context.Unexpected);
    }

    /// <summary>
    ///     Verifies the shape that fuzzing found: an encrypted entry that is itself an archive fails that entry with
    ///     the reason, the other entry of the archive is still checked, and the failure is an ordinary error.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EncryptedEntryThatIsAnArchive_FailsEntryNamingReason()
    {
        // Arrange - inner.zip is flagged as encrypted; top.txt does not hold the required text
        var inner = BuildArchive(("a.txt", "good"u8.ToArray()));
        var archive = BuildArchive(("inner.zip", inner), ("top.txt", "bad"u8.ToArray()));
        IFileContainerTests.PatchEntryHeaders(archive, "inner.zip", flags => (ushort)(flags | 1), null);
        var innerEntry = new FileAssertFileData
        {
            Pattern = "inner.zip",
            Zip = new FileAssertZipData { Files = [RequireGood("*.txt")] }
        };

        // Act
        var (context, path) = RunArchive(archive, innerEntry, RequireGood("top.txt"));

        // Assert - one ordinary error for the archive entry, naming it and the reason, and top.txt was checked
        Assert.Equal(2, context.Errors.Count);
        Assert.Equal(
            $"File '{path} > inner.zip' could not be read as a zip archive: " +
            "Zip entry 'inner.zip' is encrypted, which is not supported",
            context.Errors[0]);
        Assert.Contains($"{path} > top.txt' does not contain expected text 'good'", context.Errors[1], StringComparison.Ordinal);
        Assert.Empty(context.Unexpected);
    }

    /// <summary>
    ///     Verifies that an encrypted entry inside a nested archive fails only that entry, naming the whole breadcrumb,
    ///     and that the other entries of the nested archive are still checked.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_EncryptedEntryInsideNestedArchive_FailsThatEntryOnly()
    {
        // Arrange - the nested archive holds an encrypted entry, a good entry, and a bad entry
        var inner = BuildArchive(
            ("a-secret.txt", "good"u8.ToArray()), ("b-good.txt", "good"u8.ToArray()), ("c-bad.txt", "bad"u8.ToArray()));
        IFileContainerTests.PatchEntryHeaders(inner, "a-secret.txt", flags => (ushort)(flags | 1), null);
        var archive = BuildArchive(("inner.zip", inner));
        var innerEntry = new FileAssertFileData
        {
            Pattern = "inner.zip",
            Zip = new FileAssertZipData { Files = [RequireGood("*.txt")] }
        };

        // Act
        var (context, path) = RunArchive(archive, innerEntry);

        // Assert - only the encrypted and the bad entry fail, each under the full breadcrumb
        Assert.Equal(2, context.Errors.Count);
        Assert.Equal(
            $"File '{path} > inner.zip > a-secret.txt' could not be read as text: " +
            "Zip entry 'a-secret.txt' is encrypted, which is not supported",
            context.Errors[0]);
        Assert.Contains($"{path} > inner.zip > c-bad.txt' does not contain expected text 'good'", context.Errors[1], StringComparison.Ordinal);
        Assert.Empty(context.Unexpected);
    }

    /// <summary>
    ///     Verifies that the input that the fuzzer found to crash (an encrypted entry that is an archive), replayed
    ///     from the committed seed through the file loop, fails the entry as an ordinary error and never reaches
    ///     the unexpected-failure safety net.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_FuzzRegressionEncryptedEntry_FailsCleanly()
    {
        // Arrange - the committed seed, presented as fuzz.zip with the entries of the fuzz target's configuration
        var seed = Path.Combine(AppContext.BaseDirectory, "Fuzz", "Corpus", "zip", "regression-encrypted-entry.seed");
        using var tempDir = new TemporaryDirectory();
        File.Copy(seed, tempDir.GetFilePath("fuzz.zip"));
        var file = FileAssertFile.Create(
            new FileAssertFileData
            {
                Pattern = "fuzz.zip",
                Zip = new FileAssertZipData
                {
                    Files =
                    [
                        new FileAssertFileData { Pattern = "**/*", Min = 0, MinSize = 0, MaxSize = 1024 * 1024 },
                        RequireGood("**/*.txt"),
                        new FileAssertFileData
                        {
                            Pattern = "**/*.zip",
                            Min = 0,
                            Zip = new FileAssertZipData { Files = [RequireGood("**/*.txt")] }
                        }
                    ]
                }
            },
            "fuzz-zip",
            InputLimits.Fuzz);
        var context = new CapturingContext();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        file.Run(context, container);

        // Assert - the encrypted entry failed with its reason, as an ordinary error
        Assert.Contains(
            context.Errors,
            error => error.Contains("is encrypted, which is not supported", StringComparison.Ordinal));
        Assert.Empty(context.Unexpected);
        Assert.All(
            context.Errors,
            error => Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, error, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that the input that the fuzzer found to crash (a stored entry whose header claims a length of about
    ///     4 GiB, that is itself an archive), replayed from the committed seed through the file loop, fails the entry
    ///     as an invalid archive and never reaches the unexpected-failure safety net.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_FuzzRegressionStoredEntryClaimedLength_FailsCleanly()
    {
        // Arrange - the committed seed, presented as fuzz.zip with the entries of the fuzz target's configuration
        var seed = Path.Combine(AppContext.BaseDirectory, "Fuzz", "Corpus", "zip", "regression-stored-entry-claimed-length.seed");
        using var tempDir = new TemporaryDirectory();
        File.Copy(seed, tempDir.GetFilePath("fuzz.zip"));
        var file = FileAssertFile.Create(
            new FileAssertFileData
            {
                Pattern = "fuzz.zip",
                Zip = new FileAssertZipData
                {
                    Files =
                    [
                        new FileAssertFileData { Pattern = "**/*", Min = 0, MinSize = 0, MaxSize = 1024 * 1024 },
                        RequireGood("**/*.txt"),
                        new FileAssertFileData
                        {
                            Pattern = "**/*.zip",
                            Min = 0,
                            Zip = new FileAssertZipData { Files = [RequireGood("**/*.txt")] }
                        }
                    ]
                }
            },
            "fuzz-zip",
            InputLimits.Fuzz);
        var context = new CapturingContext();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        file.Run(context, container);

        // Assert - the entry that claims the length failed as an invalid archive, and nothing was unexpected
        Assert.Contains(
            context.Errors,
            error => error.Contains("fuzz.zip > inner.zip' could not be read as a zip archive: ", StringComparison.Ordinal));
        Assert.Empty(context.Unexpected);
        Assert.All(
            context.Errors,
            error => Assert.DoesNotContain(FileAssertFile.UnexpectedFailureMarker, error, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that a nested archive stored in an entry whose header claims a length of about 4 GiB is read by
    ///     the bytes it holds when it is a real archive, and fails as an invalid archive (naming the entry) when it is
    ///     not.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_NestedStoredArchiveClaimingHugeLength_IsReadByBytes()
    {
        // Arrange - a good nested archive stored in an entry that claims 0xFF000112 bytes, next to one that is not an archive
        var good = BuildArchive(("a.txt", "good"u8.ToArray()));
        var archive = BuildStoredArchive(("good.zip", good), ("bad.zip", new byte[167]));
        IFileContainerTests.PatchEntryClaimedSize(archive, "good.zip", 0xFF000112);
        IFileContainerTests.PatchEntryClaimedSize(archive, "bad.zip", 0xFF000112);
        var nested = new Func<string, FileAssertFileData>(pattern => new FileAssertFileData
        {
            Pattern = pattern,
            Zip = new FileAssertZipData { Files = [RequireGood("*.txt")] }
        });

        // Act
        var (context, path) = RunArchive(archive, nested("good.zip"), nested("bad.zip"));

        // Assert - the bad archive fails as an invalid archive; the good one is checked or, on a runtime that checks the
        // claim, fails as an invalid archive too; nothing is unexpected
        Assert.Contains(
            context.Errors,
            error => error.StartsWith($"File '{path} > bad.zip' could not be read as a zip archive: ", StringComparison.Ordinal));
        Assert.Empty(context.Unexpected);
    }

    /// <summary>
    ///     Verifies that a failing rule inside an archive that is nested in another archive reports the full
    ///     breadcrumb: the outer archive, the nested archive, and the entry.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_NestedArchiveContentFails_ErrorNamesFullBreadcrumb()
    {
        // Arrange - readme.txt of inner.zip does not hold the required text
        var inner = BuildArchive(("readme.txt", "bad"u8.ToArray()));
        var archive = BuildArchive(("inner.zip", inner));
        var innerEntry = new FileAssertFileData
        {
            Pattern = "inner.zip",
            Zip = new FileAssertZipData { Files = [RequireGood("readme.txt")] }
        };

        // Act
        var (context, path) = RunArchive(archive, innerEntry);

        // Assert
        var error = Assert.Single(context.Errors);
        Assert.Equal($"File '{path} > inner.zip > readme.txt' does not contain expected text 'good'", error);
    }

    /// <summary>
    ///     Verifies that a count constraint that fails inside a nested archive names the whole breadcrumb of archives.
    /// </summary>
    /// <param name="constraint">The count constraint to violate: min, max, or count.</param>
    /// <param name="expected">The text of the error up to the archive.</param>
    [Theory]
    [InlineData("min", "Pattern '*.txt' matched 1 file(s), but expected at least 2")]
    [InlineData("max", "Pattern '*.txt' matched 1 file(s), but expected at most 0")]
    [InlineData("count", "Pattern '*.txt' matched 1 file(s), but expected exactly 3")]
    public void FileAssertZipAssert_Run_NestedArchiveCountConstraintFails_ErrorNamesFullBreadcrumb(
        string constraint, string expected)
    {
        // Arrange - the nested archive holds one text entry, which violates the constraint
        var inner = BuildArchive(("a.txt", "good"u8.ToArray()));
        var archive = BuildArchive(("inner.zip", inner));
        var innerEntry = new FileAssertFileData
        {
            Pattern = "inner.zip",
            Zip = new FileAssertZipData
            {
                Files =
                [
                    new FileAssertFileData
                    {
                        Pattern = "*.txt",
                        Min = constraint == "min" ? 2 : null,
                        Max = constraint == "max" ? 0 : null,
                        Count = constraint == "count" ? 3 : null
                    }
                ]
            }
        };

        // Act
        var (context, path) = RunArchive(archive, innerEntry);

        // Assert - the error ends with the outer archive, the nested archive, in breadcrumb form
        var error = Assert.Single(context.Errors);
        Assert.Equal($"{expected} in '{path} > inner.zip'", error);
    }

    /// <summary>
    ///     Verifies that the warnings for several shared names come in ordinal name order, whatever the order of the
    ///     entries in the archive, and that they are not failures.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_SeveralDuplicateNames_WarnsInOrdinalOrderWithoutFailing()
    {
        // Arrange - z.txt twice, then a.txt three times, in that order; every copy holds the required text
        var tempFile = Path.GetTempFileName();
        try
        {
            CreateZipFileWithContent(
                tempFile,
                [("z.txt", "good"), ("a.txt", "good"), ("z.txt", "good"), ("a.txt", "good"), ("a.txt", "good")]);
            var zipAssert = FileAssertZipAssert.Create(new FileAssertZipData { Files = [RequireGood("*.txt")] });
            var captured = new CapturingContext();
            using var counted = Context.Create(["--silent"]);
            using var container = new DirectoryFileContainer(Path.GetDirectoryName(tempFile)!);
            var fileName = Path.GetFileName(tempFile);

            // Act
            zipAssert.Run(captured, container, fileName);
            zipAssert.Run(counted, container, fileName);

            // Assert - two warnings, a.txt (3) before z.txt (2), no error, and the exit code stays 0
            Assert.Empty(captured.Errors);
            Assert.Equal(2, captured.Warnings.Count);
            Assert.Contains("holds 3 entries named 'a.txt'", captured.Warnings[0], StringComparison.Ordinal);
            Assert.Contains("holds 2 entries named 'z.txt'", captured.Warnings[1], StringComparison.Ordinal);
            Assert.Equal(0, counted.ExitCode);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    ///     Verifies that a shared name with control characters is shown escaped in the warning, so it stays one line.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_DuplicateNameWithControlCharacters_WarningIsEscaped()
    {
        // Arrange / Act - a name with a line feed stored twice
        var (context, archive) = RunRequiringGood("*", null, [("a\nb.txt", "good"), ("a\nb.txt", "good")]);

        // Assert - one warning on one line, with the line feed written as \n
        var warning = Assert.Single(context.Warnings);
        Assert.StartsWith("Zip archive '", warning, StringComparison.Ordinal);
        Assert.Contains(archive, warning, StringComparison.Ordinal);
        Assert.EndsWith("' holds 2 entries named 'a\\nb.txt'; every one is counted and checked", warning, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', warning);
    }

    /// <summary>
    ///     Verifies that an archive that fails a fixed limit fails only itself: the other archive that the same pattern
    ///     matches is still checked.
    /// </summary>
    [Fact]
    public void FileAssertZipAssert_Run_ArchiveLimitFailure_OtherFilesStillChecked()
    {
        // Arrange - a.zip holds nine entries against a limit of eight; b.zip holds one entry that fails a rule
        using var tempDir = new TemporaryDirectory();
        CreateZipFileWithContent(
            tempDir.GetFilePath("a.zip"), Enumerable.Range(1, 9).Select(i => ($"f{i}.txt", "good")));
        CreateZipFileWithContent(tempDir.GetFilePath("b.zip"), [("x.txt", "bad")]);
        var file = FileAssertFile.Create(
            new FileAssertFileData
            {
                Pattern = "*.zip",
                Zip = new FileAssertZipData { Files = [RequireGood("*.txt")] }
            },
            null,
            InputLimits.Small);
        var context = new CapturingContext();
        using var container = new DirectoryFileContainer(tempDir.DirectoryPath);

        // Act
        file.Run(context, container);

        // Assert - a.zip fails with the limit named, and b.zip was still read and checked
        Assert.Equal(2, context.Errors.Count);
        Assert.Equal(
            $"File '{tempDir.GetFilePath("a.zip")}' could not be read as a zip archive: " +
            "The zip archive holds 9 entries, more than the fixed limit of 8 entries",
            context.Errors[0]);
        Assert.Equal(
            $"File '{tempDir.GetFilePath("b.zip")} > x.txt' does not contain expected text 'good'",
            context.Errors[1]);
    }
}
