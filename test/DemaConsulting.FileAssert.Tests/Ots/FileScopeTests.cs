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
        // Arrange & Act & Assert - ** inside a segment (alone, after text, and before text), an unclosed class
        // (at the start and at the end), .. after a wildcard (directly and after a segment), and no pattern
        Assert.Multiple(
            () => Assert.IsAssignableFrom<ArgumentException>(
                Assert.Throws<PathException>(() => GlobPattern.Parse("**.txt"))),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("s**/z.txt")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("sub/**x/z.txt")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("[a.txt")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("a[")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("**/../a.txt")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse("x/*/../y")),
            () => Assert.Throws<PathException>(() => GlobPattern.Parse(string.Empty)));
    }

    /// <summary>
    ///     Verifies the behavior of FileScope that FileAssert guards against: a pattern or a name with a lone
    ///     surrogate, or with the last character of the basic plane, is refused with an
    ///     <see cref="ArgumentException"/> (not the documented <see cref="PathException"/>, though that is an argument
    ///     exception too and is accepted should FileScope document it).
    /// </summary>
    /// <remarks>
    ///     The exception comes from the Unicode normalization of the runtime that FileScope applies. FileAssert never
    ///     passes such a pattern or name to FileScope (it refuses the pattern itself and matches the name with a
    ///     replacement character), so this test only pins what the guard is for: when a FileScope version accepts these
    ///     texts, it fails and tells that the guard can be reviewed. The values are given as numbers: 55296 is a high
    ///     surrogate, 56320 is a low surrogate, and 65534 ends the basic plane.
    /// </remarks>
    [Fact]
    public void FileScope_GlobPattern_LoneSurrogatePatternOrName_ThrowsArgumentException()
    {
        // Arrange - a lone high surrogate, a lone low surrogate, and the last character of the basic plane
        var invalid = new[] { 55296, 56320, 65534 }.Select(unit => $"a{(char)unit}b").ToArray();
        var pattern = GlobPattern.Parse("a*b");

        // Act & Assert - the exception type is an argument exception for the pattern and for the name
        foreach (var text in invalid)
        {
            Assert.IsAssignableFrom<ArgumentException>(Record.Exception(() => GlobPattern.Parse(text)));
            Assert.IsAssignableFrom<ArgumentException>(Record.Exception(() => pattern.IsMatch(text)));
        }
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
    ///     Verifies that an atomic write writes UTF-8 without a byte-order mark, for text outside ASCII.
    /// </summary>
    [Fact]
    public void FileScope_WriteAllText_NonAsciiText_IsUtf8WithoutByteOrderMark()
    {
        // Arrange - an e with an acute accent (two bytes) and the euro sign (three bytes)
        using var scratch = ScratchDirectory.Create();
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        scope.WriteAllText("out.txt", "\u00E9\u20AC");

        // Assert - exactly the five UTF-8 bytes, so no byte-order mark precedes them
        Assert.Equal(
            new byte[] { 0xC3, 0xA9, 0xE2, 0x82, 0xAC },
            File.ReadAllBytes(Path.Combine(scratch.Path, "out.txt")));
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
    ///     Verifies that an atomic write replaces a symbolic link at the destination as a name, so the target of
    ///     the link keeps its content and the name becomes a regular file. The test is skipped when this machine
    ///     cannot create a symbolic link.
    /// </summary>
    [Fact]
    public void FileScope_WriteAllText_SymbolicLinkAtDestination_IsReplacedNotWrittenThrough()
    {
        // Arrange - results.trx is a symbolic link to original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original");
        var link = CreateLinkOrSkip(scratch, LinkKind.SymbolicLinkFile, "results.trx", "original.txt");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        scope.WriteAllText("results.trx", "new");

        // Assert - the target is untouched and the name is no longer a link
        Assert.Multiple(
            () => Assert.Equal("new", File.ReadAllText(link)),
            () => Assert.Equal("original", File.ReadAllText(original)),
            () => Assert.Null(File.ResolveLinkTarget(link, returnFinalTarget: false)));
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
    ///     Verifies that opening a replace-at-open stream creates the folders of the path that do not exist yet.
    /// </summary>
    [Fact]
    public void FileScope_CreateOrReplace_MissingFolders_AreCreated()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        var destination = Path.Combine(scratch.Path, "logs", "nested", "run.log");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        scope.CreateOrReplace("logs/nested/run.log").Dispose();

        // Assert - the folders exist and the new file is empty
        Assert.Multiple(
            () => Assert.True(Directory.Exists(Path.GetDirectoryName(destination))),
            () => Assert.Equal(0, new FileInfo(destination).Length));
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

    /// <summary>
    ///     Verifies that a replace-at-open stream replaces a symbolic link at the destination as a name, so the
    ///     target of the link keeps its content and the name becomes a regular file. The test is skipped when this
    ///     machine cannot create a symbolic link.
    /// </summary>
    [Fact]
    public void FileScope_CreateOrReplace_SymbolicLinkAtDestination_IsReplacedNotWrittenThrough()
    {
        // Arrange - run.log is a symbolic link to original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original");
        var link = CreateLinkOrSkip(scratch, LinkKind.SymbolicLinkFile, "run.log", "original.txt");
        using var scope = Scope.Trusted(scratch.Path);

        // Act
        using (var writer = new StreamWriter(scope.CreateOrReplace("run.log")))
        {
            writer.Write("log");
        }

        // Assert - the target is untouched and the name is no longer a link
        Assert.Multiple(
            () => Assert.Equal("log", File.ReadAllText(link)),
            () => Assert.Equal("original", File.ReadAllText(original)),
            () => Assert.Null(File.ResolveLinkTarget(link, returnFinalTarget: false)));
    }

    /// <summary>
    ///     Creates a link in the scratch folder, skipping the test cleanly when this machine cannot create that
    ///     kind of link.
    /// </summary>
    /// <remarks>
    ///     No administrator rights are ever required: a missing privilege skips the test, and the
    ///     <c>FILESCOPE_REQUIRE_LINKS</c> environment variable of the fixture turns the skip into a failure for CI.
    /// </remarks>
    /// <param name="scratch">The scratch folder that holds the link and its target.</param>
    /// <param name="kind">The kind of link.</param>
    /// <param name="link">The relative path of the link.</param>
    /// <param name="target">The relative path of the existing target.</param>
    /// <returns>The full path of the link.</returns>
    private static string CreateLinkOrSkip(ScratchDirectory scratch, LinkKind kind, string link, string target)
    {
        // Ask whether the machine can create this kind; unavailable becomes a skip, not a failure
        try
        {
            scratch.RequireLink(kind);
        }
        catch (LinkUnavailableException ex)
        {
            Assert.Skip(ex.Message);
        }

        // Create the link; a refusal at this point is reported with the reason
        var created = scratch.TryCreateLink(kind, link, target, out var fullLink, out var reason);
        Assert.True(created, reason);
        return fullLink;
    }
}
