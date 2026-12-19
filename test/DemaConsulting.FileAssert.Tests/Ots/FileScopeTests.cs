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

using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Tests.Ots;

/// <summary>
///     Verification of the FileScope behaviors that FileAssert relies on.
/// </summary>
/// <remarks>
///     FileScope is a runtime OTS item. FileAssert's own tests show it working through the assertion
///     pipeline; these tests pin, directly against the library, the behaviors that pipeline cannot show
///     on its own (the exact syntax accepted and refused, and the file-system guarantees of an atomic
///     write and of a replace-at-open log stream), so that a FileScope upgrade that changes one of them
///     fails here first. They use only the documented public API of the package.
/// </remarks>
[Collection("Sequential")]
public class FileScopeTests
{
    /// <summary>
    ///     Verifies the pattern syntax FileAssert documents: <c>*</c> stays in one segment, <c>**</c> as a
    ///     whole segment spans folders, <c>?</c> matches one character, a bracket class matches one character
    ///     of a set, a range, or not of a set, case is ignored, and dot-prefixed names are matched.
    /// </summary>
    [Fact]
    public void FileScope_GlobPattern_WildcardsClassesCaseAndDotNames_MatchPaths()
    {
        // Arrange - the default options are the ones FileAssert depends on
        var options = GlobOptions.Default;

        // Act
        var star = GlobPattern.Parse("*.txt", options);
        var doubleStar = GlobPattern.Parse("**/*.txt", options);
        var question = GlobPattern.Parse("?.txt", options);
        var set = GlobPattern.Parse("[ab].txt", options);
        var range = GlobPattern.Parse("[a-c].txt", options);
        var negated = GlobPattern.Parse("[!a].txt", options);
        var dotNames = GlobPattern.Parse("**", options);

        // Assert
        Assert.Multiple(
            () => Assert.True(star.IsMatch("A.TXT")),
            () => Assert.False(star.IsMatch("sub/a.txt")),
            () => Assert.True(doubleStar.IsMatch("a.txt")),
            () => Assert.True(doubleStar.IsMatch("sub/deep/a.txt")),
            () => Assert.True(question.IsMatch("a.txt")),
            () => Assert.False(question.IsMatch("ab.txt")),
            () => Assert.True(set.IsMatch("b.txt")),
            () => Assert.False(set.IsMatch("c.txt")),
            () => Assert.True(range.IsMatch("c.txt")),
            () => Assert.True(negated.IsMatch("b.txt")),
            () => Assert.False(negated.IsMatch("a.txt")),
            () => Assert.True(dotNames.IsMatch(".hidden")),
            () => Assert.True(dotNames.IsMatch(".git/config")));
    }

    /// <summary>
    ///     Verifies that braces and a leading <c>!</c> are ordinary characters of a name when a single
    ///     <see cref="GlobPattern"/> is used, and that a bracket class is the way to match a literal <c>?</c>.
    /// </summary>
    [Fact]
    public void FileScope_GlobPattern_BracesAndLeadingBang_AreLiteral()
    {
        // Arrange
        var options = GlobOptions.Default;

        // Act
        var braces = GlobPattern.Parse("{a,b}.txt", options);
        var bang = GlobPattern.Parse("!a.txt", options);
        var literalQuestion = GlobPattern.Parse("[?].txt", options);

        // Assert
        Assert.Multiple(
            () => Assert.True(braces.IsMatch("{a,b}.txt")),
            () => Assert.False(braces.IsMatch("a.txt")),
            () => Assert.True(bang.IsMatch("!a.txt")),
            () => Assert.False(bang.IsMatch("b.txt")),
            () => Assert.True(literalQuestion.IsMatch("?.txt")),
            () => Assert.False(literalQuestion.IsMatch("a.txt")));
    }

    /// <summary>
    ///     Verifies that a malformed pattern is refused at parse time with a <see cref="PathException"/>
    ///     (an <see cref="ArgumentException"/>), which is what lets FileAssert report it when the
    ///     configuration is loaded.
    /// </summary>
    [Fact]
    public void FileScope_GlobPattern_MalformedPattern_ThrowsPathException()
    {
        // Arrange & Act & Assert - ** inside a segment, an unclosed class, .. after a wildcard, and no pattern
        Assert.Multiple(
            () => Assert.IsAssignableFrom<ArgumentException>(
                Assert.Throws<PathException>(() => GlobPattern.Parse("**.txt"))),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("[a.txt")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("**/../a.txt")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse(string.Empty)));
    }

    /// <summary>
    ///     Verifies that matching decides from the path text alone: names that exist nowhere on disk,
    ///     including a name that is the entry of an archive, are matched without any file-system access.
    /// </summary>
    [Fact]
    public void FileScope_GlobPattern_NamesThatDoNotExist_AreMatchedFromTextAlone()
    {
        // Arrange - a pattern whose literal base is a folder that does not exist on this machine
        var pattern = GlobPattern.Parse("no-such-folder-a41f6c9d/**/*.dll");

        // Act
        var matched = pattern.IsMatch("no-such-folder-a41f6c9d/lib/net10.0/a.dll");
        var other = pattern.IsMatch("other/lib/a.dll");

        // Assert
        Assert.True(matched);
        Assert.False(other);
    }

    /// <summary>
    ///     Verifies how a candidate name that an archive may store in an odd form is treated: <c>./</c>,
    ///     <c>..</c>, and repeated separators are cleaned lexically before matching, while a rooted name
    ///     or a name that climbs out of the folder never matches a relative pattern.
    /// </summary>
    [Fact]
    public void FileScope_GlobPattern_OddAndRootedNames_AreCleanedOrNeverMatch()
    {
        // Arrange
        var any = GlobPattern.Parse("**");
        var plain = GlobPattern.Parse("a/b.txt");

        // Act & Assert
        Assert.Multiple(
            () => Assert.True(plain.IsMatch("./a/b.txt")),
            () => Assert.True(plain.IsMatch("a//b.txt")),
            () => Assert.True(plain.IsMatch("x/../a/b.txt")),
            () => Assert.False(any.IsMatch("/rooted.txt")),
            () => Assert.False(any.IsMatch("../outside.txt")),
            () => Assert.False(any.IsMatch(string.Empty)));
    }

    /// <summary>
    ///     Verifies that an atomic write creates the folders that do not exist yet.
    /// </summary>
    [Fact]
    public void FileScope_WriteAllText_MissingFolders_AreCreated()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        scope.WriteAllText("reports/nested/results.trx", "content");

        // Assert
        Assert.Equal("content", File.ReadAllText(Path.Combine(scratch.Path, "reports", "nested", "results.trx")));
    }

    /// <summary>
    ///     Verifies that an atomic write replaces an existing file completely, writes UTF-8 without a
    ///     byte-order mark, and leaves no temporary file beside the destination.
    /// </summary>
    [Fact]
    public void FileScope_WriteAllText_ExistingFile_IsReplacedWithoutTemporaryFile()
    {
        // Arrange - an existing file that is longer than the new text
        using var scratch = ScratchDirectory.Create();
        var destination = scratch.WriteText("results.xml", "a much longer previous content");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        scope.WriteAllText("results.xml", "é");

        // Assert - exactly the UTF-8 bytes of the new text, and the destination is the only file
        Assert.Equal(new byte[] { 0xC3, 0xA9 }, File.ReadAllBytes(destination));
        Assert.Equal([destination], Directory.GetFiles(scratch.Path));
    }

    /// <summary>
    ///     Verifies that an atomic write replaces a hard link at the destination as a name, so the other
    ///     name of the linked file keeps its content.
    /// </summary>
    [Fact]
    public void FileScope_WriteAllText_HardLinkAtDestination_IsReplacedNotWrittenThrough()
    {
        // Arrange - results.trx is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "results.trx", "original.txt", out var link, out var reason);
        Assert.True(created, reason);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        scope.WriteAllText("results.trx", "new");

        // Assert
        Assert.Equal("new", File.ReadAllText(link));
        Assert.Equal("original", File.ReadAllText(original));
    }

    /// <summary>
    ///     Verifies that an atomic write reports a file that stands where a folder of the path is expected
    ///     as a <see cref="FileNotFoundException"/>, which FileAssert reports as a failure to write the file.
    /// </summary>
    [Fact]
    public void FileScope_WriteAllText_FileWhereFolderExpected_ThrowsFileNotFoundException()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        scratch.WriteText("blocker", "not a folder");
        using var scope = Scope.Trusted(scratch.Path);

        // Act & Assert
        Assert.Throws<FileNotFoundException>(() => scope.WriteAllText("blocker/results.trx", "content"));
    }

    /// <summary>
    ///     Verifies that opening a replace-at-open stream replaces the previous file with an empty one
    ///     immediately, before anything is written.
    /// </summary>
    [Fact]
    public void FileScope_CreateOrReplace_ExistingFile_IsReplacedAtOpen()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        var destination = scratch.WriteText("run.log", "previous run");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using var stream = scope.CreateOrReplace("run.log");

        // Assert
        Assert.Equal(0, new FileInfo(destination).Length);
    }

    /// <summary>
    ///     Verifies that a flushed entry is readable by another reader while the stream is still open,
    ///     which is what lets a log survive a crash, and that the stream keeps working after the trusted
    ///     scope that opened it is disposed.
    /// </summary>
    [Fact]
    public void FileScope_CreateOrReplace_FlushedEntry_IsReadableWhileOpenAndAfterScopeDisposed()
    {
        // Arrange - open the stream from a scope that is disposed straight away
        using var scratch = ScratchDirectory.Create();
        var destination = Path.Combine(scratch.Path, "logs", "run.log");
        Stream stream;
        using (var scope = Scope.Trusted(scratch.Path))
        {
            stream = scope.CreateOrReplace("logs/run.log");
        }

        using var writer = new StreamWriter(stream) { AutoFlush = true };

        // Act - write one entry, then read the file with a reader that shares read, write, and delete access
        writer.WriteLine("first entry");
        using var file = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file);
        var content = reader.ReadToEnd();

        // Assert
        Assert.Contains("first entry", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a replace-at-open stream replaces a hard link at the destination as a name, so the
    ///     other name of the linked file keeps its content.
    /// </summary>
    [Fact]
    public void FileScope_CreateOrReplace_HardLinkAtDestination_IsReplacedNotWrittenThrough()
    {
        // Arrange - run.log is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "run.log", "original.txt", out var link, out var reason);
        Assert.True(created, reason);
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using (var writer = new StreamWriter(scope.CreateOrReplace("run.log")))
        {
            writer.Write("log");
        }

        // Assert
        Assert.Equal("log", File.ReadAllText(link));
        Assert.Equal("original", File.ReadAllText(original));
    }
}
