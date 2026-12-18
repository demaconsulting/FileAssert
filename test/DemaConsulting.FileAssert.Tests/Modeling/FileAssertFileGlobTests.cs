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
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Characterization tests that pin the glob matching semantics of <see cref="FileAssertFile"/>
///     as implemented by Microsoft.Extensions.FileSystemGlobbing before the switch to FileScope.
/// </summary>
/// <remarks>
///     These are regression guards, not requirement evidence: they record what the engine does
///     today, including behavior that is surprising, so that a later engine change shows up as an
///     explicit edit of an expectation. The matched set is observed by running
///     <see cref="FileAssertFile.Run(IContext, IFileContainer)"/> with a size limit of zero, which asks
///     the container for the size of every matched entry and nothing else. Pattern-only semantics
///     run against an in-test entry list so that characters that are illegal in Windows file names
///     (<c>?</c>, <c>[</c>, <c>{</c>) can still be exercised on every operating system.
/// </remarks>
[Collection("Sequential")]
public class FileAssertFileGlobTests
{
    /// <summary>
    ///     The entry list shared by most pattern tests: top-level files, a hidden file, nested folders,
    ///     and a dot folder.
    /// </summary>
    private static readonly string[] TreeEntries =
    [
        "a.txt", "b.txt", "ab.txt", "a.md", ".hidden",
        "sub/x.txt", "sub/y.md", "sub/z.txt", "sub/deep/z.txt", "sub/deep/.dot.txt",
        "docs/readme.md", ".git/config"
    ];

    /// <summary>
    ///     An entry list whose names contain characters that are wildcards in other glob dialects.
    /// </summary>
    private static readonly string[] SpecialEntries =
    [
        "a.txt", "b.txt", "ab.txt", "a.tat", "?.txt", "[ab].txt", "{a,b}.txt", "!a.txt", "q.t?t",
        "sub/x.txt", "sub/z.txt", "sub/deep/z.txt"
    ];

    /// <summary>
    ///     An entry list with a space and non-ASCII characters in the names.
    /// </summary>
    private static readonly string[] NamedEntries = ["my file.txt", "ü.txt", "dir name/f.txt"];

    /// <summary>
    ///     The entry names used to build the zip archive for the zip tests, including forms that a
    ///     tool would not normally write.
    /// </summary>
    private static readonly string[] ZipEntryNames =
    [
        "a/b.txt", "./c.txt", "a//b.txt", "/rooted.txt", "x/../y.txt", "dir/", "back\\slash.txt",
        "Lib/Foo.DLL", "top.txt", "a/b/c.dll", "a/ Z.txt"
    ];

    /// <summary>Top-level files of <see cref="TreeEntries"/> that end in <c>.txt</c>.</summary>
    private const string TopTxt = "a.txt|ab.txt|b.txt";

    /// <summary>Every file of <see cref="TreeEntries"/> that ends in <c>.txt</c>, at any depth.</summary>
    private const string AllTxt = TopTxt + "|sub/deep/.dot.txt|sub/deep/z.txt|sub/x.txt|sub/z.txt";

    /// <summary>Every file under <c>sub</c> in <see cref="TreeEntries"/>.</summary>
    private const string SubAll = "sub/deep/.dot.txt|sub/deep/z.txt|sub/x.txt|sub/y.md|sub/z.txt";

    /// <summary>Every file of <see cref="TreeEntries"/> that is inside a folder.</summary>
    private const string Folders = ".git/config|docs/readme.md|" + SubAll;

    /// <summary>Every file of <see cref="TreeEntries"/>.</summary>
    private const string AllEntries =
        ".git/config|.hidden|a.md|a.txt|ab.txt|b.txt|docs/readme.md|" + SubAll;

    /// <summary>
    ///     Verifies the wildcard forms that mean the same under both glob engines: <c>*</c> stays inside one
    ///     path segment and <c>**</c> spans zero or more segments.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("*", ".hidden|a.md|a.txt|ab.txt|b.txt")]
    [InlineData("**", AllEntries)]
    [InlineData("**/*", AllEntries)]
    [InlineData("*.txt", TopTxt)]
    [InlineData("**/*.txt", AllTxt)]
    [InlineData("a*.txt", "a.txt|ab.txt")]
    [InlineData("sub/**/z.txt", "sub/deep/z.txt|sub/z.txt")]
    [InlineData("**/z.txt", "sub/deep/z.txt|sub/z.txt")]
    [InlineData("**/**/z.txt", "sub/deep/z.txt|sub/z.txt")]
    [InlineData("*/*.txt", "sub/x.txt|sub/z.txt")]
    [InlineData("*/*/*.txt", "sub/deep/.dot.txt|sub/deep/z.txt")]
    [InlineData("sub/*/z.txt", "sub/deep/z.txt")]
    [InlineData("sub/*", "sub/x.txt|sub/y.md|sub/z.txt")]
    [InlineData("sub/**", SubAll)]
    [InlineData("*/**", Folders)]
    [InlineData("docs/*", "docs/readme.md")]
    [InlineData("**/deep/**", "sub/deep/.dot.txt|sub/deep/z.txt")]
    [InlineData("**/sub/**/*.txt", "sub/deep/.dot.txt|sub/deep/z.txt|sub/x.txt|sub/z.txt")]
    [InlineData("**/a.txt", "a.txt")]
    [InlineData("missing/**", "")]
    public void FileAssertFile_Run_GlobWildcards_MatchesExpectedEntries(string pattern, string expected) =>
        AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Verifies that <c>*</c>, <c>**</c>, and name patterns match dot-prefixed names and the contents
    ///     of dot folders, because nothing treats a leading dot specially.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData(".hidden", ".hidden")]
    [InlineData(".*", ".hidden")]
    [InlineData("**/.*", ".hidden|sub/deep/.dot.txt")]
    [InlineData(".git/*", ".git/config")]
    [InlineData("**/.git/**", ".git/config")]
    [InlineData("**/.dot.txt", "sub/deep/.dot.txt")]
    [InlineData("**/*.txt", AllTxt)]
    public void FileAssertFile_Run_GlobDotEntries_MatchesExpectedEntries(string pattern, string expected) =>
        AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Verifies that matching ignores case on every operating system, for both file names and
    ///     folder names, including non-ASCII letters.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("*.TXT", TopTxt)]
    [InlineData("A.TXT", "a.txt")]
    [InlineData("SUB/*.TXT", "sub/x.txt|sub/z.txt")]
    [InlineData("DOCS/*.MD", "docs/readme.md")]
    [InlineData("**/DEEP/**", "sub/deep/.dot.txt|sub/deep/z.txt")]
    [InlineData(".HIDDEN", ".hidden")]
    [InlineData(".GIT/CONFIG", ".git/config")]
    public void FileAssertFile_Run_GlobCase_IgnoresCaseOnEveryOs(string pattern, string expected) =>
        AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Verifies that names containing a space or non-ASCII characters match literally and that
    ///     case folding covers non-ASCII letters, while leading or trailing spaces in a pattern are
    ///     significant.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("my file.txt", "my file.txt")]
    [InlineData("my*.txt", "my file.txt")]
    [InlineData("ü.txt", "ü.txt")]
    [InlineData("Ü.TXT", "ü.txt")]
    [InlineData("dir name/*", "dir name/f.txt")]
    [InlineData(" my file.txt", "")]
    [InlineData("my file.txt ", "")]
    public void FileAssertFile_Run_GlobNames_SpacesAndUnicode_MatchesExpectedEntries(string pattern, string expected)
    {
        // Arrange
        var container = new ListContainer(NamedEntries);

        // Act
        var matched = Match(pattern, container);

        // Assert
        Assert.Equal(Expected(expected), matched);
    }

    /// <summary>
    ///     Documents today's behavior for the characters <c>?</c>, <c>[</c>, <c>]</c>, <c>{</c>, <c>}</c>,
    ///     and a leading <c>!</c>: every one is a literal character, never a wildcard, class, brace
    ///     alternation, or exclusion.
    /// </summary>
    /// <remarks>
    ///     Differs under FileScope (<c>?</c> and <c>[...]</c> become wildcards); rewritten by the
    ///     FileScope switch.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("?.txt", "?.txt")]
    [InlineData("*.t?t", "q.t?t")]
    [InlineData("a?t.txt", "")]
    [InlineData("a.t?t", "")]
    [InlineData("[ab].txt", "[ab].txt")]
    [InlineData("[a-z].txt", "")]
    [InlineData("[!a].txt", "")]
    [InlineData("{a,b}.txt", "{a,b}.txt")]
    [InlineData("!a.txt", "!a.txt")]
    public void FileAssertFile_Run_GlobMetaCharacters_AreLiteral(string pattern, string expected)
    {
        // Arrange - names that would also match if the character were a wildcard or a class
        var container = new ListContainer(SpecialEntries);

        // Act
        var matched = Match(pattern, container);

        // Assert
        Assert.Equal(Expected(expected), matched);
    }

    /// <summary>
    ///     Documents today's behavior for <c>**</c> placed inside a segment: <c>**.txt</c> spans folders
    ///     (like <c>**/*.txt</c>) while <c>s**/z.txt</c> behaves like <c>s*/z.txt</c>, and neither is an error.
    /// </summary>
    /// <remarks>
    ///     Differs under FileScope (<c>PathException</c> InvalidPattern); rewritten by the FileScope switch.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("**.txt", AllTxt)]
    [InlineData("s**/z.txt", "sub/z.txt")]
    public void FileAssertFile_Run_GlobDoubleStarInsideSegment_IsAccepted(string pattern, string expected) =>
        AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Documents today's behavior for patterns that end in a slash: after a folder name or <c>*</c> the
    ///     pattern selects everything beneath (like <c>/**</c>), while after a file name it matches nothing.
    /// </summary>
    /// <remarks>
    ///     Differs under FileScope (no match); rewritten by the FileScope switch.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("sub/", SubAll)]
    [InlineData("sub/**/", SubAll)]
    [InlineData("sub/./", SubAll)]
    [InlineData("*/", Folders)]
    [InlineData("**/", AllEntries)]
    [InlineData("./", AllEntries)]
    [InlineData("a.txt/", "")]
    [InlineData("sub/z.txt/", "")]
    public void FileAssertFile_Run_GlobTrailingSlash_MatchesExpectedEntries(string pattern, string expected) =>
        AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Documents today's behavior for a leading separator, a leading <c>./</c>, and empty or <c>.</c>
    ///     segments: leading separators are dropped, <c>.</c> segments are ignored, and an empty segment in
    ///     the middle behaves like a folder wildcard.
    /// </summary>
    /// <remarks>
    ///     Differs under FileScope for a leading <c>/</c> (error or no match) and <c>//</c> (normalized);
    ///     rewritten by the FileScope switch.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("./a.txt", "a.txt")]
    [InlineData("./sub/z.txt", "sub/z.txt")]
    [InlineData("sub/./z.txt", "sub/z.txt")]
    [InlineData("/a.txt", "a.txt")]
    [InlineData("//a.txt", "a.txt")]
    [InlineData(@"\a.txt", "a.txt")]
    [InlineData("sub//z.txt", "sub/deep/z.txt")]
    [InlineData(".", "")]
    [InlineData("sub/.", "")]
    public void FileAssertFile_Run_GlobLeadingAndEmptySegments_MatchesExpectedEntries(
        string pattern, string expected) => AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Documents today's behavior for patterns that leave the container or are absolute: they
    ///     match nothing, because matching only ever sees the entries below the container.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    [Theory]
    [InlineData("../a.txt")]
    [InlineData("../*.txt")]
    [InlineData("C:/a.txt")]
    [InlineData("/tmp/a.txt")]
    public void FileAssertFile_Run_GlobOutsideOrAbsolutePattern_MatchesNothing(string pattern)
    {
        // Arrange
        var container = new ListContainer(TreeEntries);

        // Act
        var matched = Match(pattern, container);

        // Assert
        Assert.Empty(matched);
    }

    /// <summary>
    ///     Documents today's behavior for <c>..</c> after the start of a pattern: the engine rejects it
    ///     with an <see cref="ArgumentException"/> raised from Run (not from Create).
    /// </summary>
    /// <remarks>
    ///     Differs under FileScope (normalized after a literal, a <c>PathException</c> after a wildcard);
    ///     rewritten by the FileScope switch.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    [Theory]
    [InlineData("sub/../a.txt")]
    [InlineData("sub/deep/../z.txt")]
    [InlineData("**/../a.txt")]
    [InlineData("x/*/../y")]
    [InlineData("sub/..")]
    public void FileAssertFile_Run_GlobDotDotAfterStart_ThrowsArgumentException(string pattern)
    {
        // Arrange - Create accepts the pattern; the engine only sees it at the first Run
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = pattern, Min = 0 });
        var container = new ListContainer(TreeEntries);

        // Act / Assert
        var exception = Assert.Throws<ArgumentException>(() => file.Run(new RecordingContext(), container));
        Assert.Contains("..", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that backslashes in a pattern are replaced by forward slashes everywhere, so a
    ///     Windows-style pattern selects the same entries on every operating system.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData(@"sub\*.txt", "sub/x.txt|sub/z.txt")]
    [InlineData(@"sub\deep\z.txt", "sub/deep/z.txt")]
    [InlineData(@"**\*.txt", AllTxt)]
    [InlineData(@"sub\**", SubAll)]
    [InlineData(@"*\*.txt", "sub/x.txt|sub/z.txt")]
    public void FileAssertFile_Run_GlobBackslashes_ReplacedByForwardSlashes(string pattern, string expected) =>
        AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Verifies that a pattern matching nothing reports the unchanged default-minimum error, and that
    ///     an explicit <c>count: 0</c> accepts the empty match.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobNoMatch_ImplicitMinimum_ReportsError()
    {
        // Arrange - a pattern that matches nothing and declares no count constraint
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.none" }, "My Test");
        var context = new RecordingContext();

        // Act
        file.Run(context, new ListContainer(TreeEntries));

        // Assert
        var error = Assert.Single(context.Errors);
        Assert.Equal("Error: pattern '*.none' in test 'My Test' matched no files", error);
    }

    /// <summary>
    ///     Verifies that an explicit <c>count: 0</c> turns an empty match into a pass.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobNoMatch_CountZero_NoError()
    {
        // Arrange
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.none", Count = 0 });
        var context = new RecordingContext();

        // Act
        file.Run(context, new ListContainer(TreeEntries));

        // Assert
        Assert.Empty(context.Errors);
    }

    /// <summary>
    ///     Verifies that the same case-insensitive, dot-aware semantics apply to a real directory:
    ///     a pattern in a different case still matches on every operating system, because matching is
    ///     done on the entry names and not by the file system.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("*", ".hidden|a.md|a.txt|ab.txt|b.txt")]
    [InlineData("**", AllEntries)]
    [InlineData("**/*.txt", AllTxt)]
    [InlineData("*.TXT", TopTxt)]
    [InlineData("SUB/*.TXT", "sub/x.txt|sub/z.txt")]
    [InlineData("DOCS/*.MD", "docs/readme.md")]
    [InlineData("sub/**/z.txt", "sub/deep/z.txt|sub/z.txt")]
    [InlineData(".*", ".hidden")]
    [InlineData("**/.git/**", ".git/config")]
    [InlineData("./a.txt", "a.txt")]
    [InlineData("/a.txt", "a.txt")]
    [InlineData(@"sub\*.txt", "sub/x.txt|sub/z.txt")]
    [InlineData("sub/", SubAll)]
    public void FileAssertFile_Run_GlobDirectory_MatchesExpectedEntries(string pattern, string expected)
    {
        // Arrange - write the shared tree to a real directory
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, TreeEntries);
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var matched = Match(pattern, container);

        // Assert
        Assert.Equal(Expected(expected), matched);
    }

    /// <summary>
    ///     Verifies that on a case-sensitive file system, two files whose names differ only in case
    ///     both match a pattern written in either case.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_CaseSensitiveFileSystem_BothCasesMatch()
    {
        // Arrange - create both names; skip where the file system folds case and keeps only one
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["A.txt", "a.txt"]);
        Assert.SkipUnless(
            Directory.GetFiles(scratch.Path).Length == 2,
            "The file system folds case, so two names that differ only in case cannot coexist.");
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var upper = Match("*.TXT", container);
        var lower = Match("a.txt", container);

        // Assert - both files match whichever case the pattern uses
        Assert.Equal(["A.txt", "a.txt"], upper);
        Assert.Equal(["A.txt", "a.txt"], lower);
    }

    /// <summary>
    ///     Verifies that the Windows hidden attribute does not hide a file or the contents of a hidden
    ///     folder from matching.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_WindowsHiddenAttribute_StillMatches()
    {
        // Arrange - a hidden file and a file inside a hidden folder (Windows only)
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The hidden attribute is a Windows file-system feature.");
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["hidden.txt", "hidden-folder/inner.txt", "visible.txt"]);
        File.SetAttributes(scratch.PathOf("hidden.txt"), FileAttributes.Hidden);
        File.SetAttributes(scratch.PathOf("hidden-folder"), FileAttributes.Hidden | FileAttributes.Directory);
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var matched = Match("**/*.txt", container);

        // Assert
        Assert.Equal(["hidden-folder/inner.txt", "hidden.txt", "visible.txt"], matched);
    }

    /// <summary>
    ///     Verifies that only files are matches: a folder named like a file is never matched, an empty
    ///     folder is invisible, and the files inside a folder are reached only through the folder name.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_FoldersAreNotMatches()
    {
        // Arrange - a folder named dir.txt holding a file, and an empty folder
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["dir.txt/inner.md", "top.txt"]);
        scratch.CreateFolder("empty");
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var byExtension = Match("*.txt", container);
        var byFolderName = Match("dir.txt", container);
        var emptyFolder = Match("empty", container);
        var everything = Match("**", container);

        // Assert
        Assert.Equal(["top.txt"], byExtension);
        Assert.Empty(byFolderName);
        Assert.Empty(emptyFolder);
        Assert.Equal(["dir.txt/inner.md", "top.txt"], everything);
    }

    /// <summary>
    ///     Verifies that a zero-length file is a match, and that a space or a non-ASCII letter in a file
    ///     name matches literally on disk.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_ZeroLengthSpaceAndUnicodeNames_Match()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        scratch.Write("empty.txt", []);
        WriteFiles(scratch, ["my file.txt", "ü.txt"]);
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var matched = Match("**", container);
        var upper = Match("Ü.TXT", container);

        // Assert
        Assert.Equal(["empty.txt", "my file.txt", "ü.txt"], matched);
        Assert.Equal(["ü.txt"], upper);
    }

    /// <summary>
    ///     Verifies that a container over a folder that does not exist yields no matches and no error
    ///     when an explicit minimum of zero is declared.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_MissingBaseFolder_MatchesNothing()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        using var container = new DirectoryFileContainer(Path.Combine(scratch.Path, "missing"));

        // Act
        var matched = Match("**", container);

        // Assert
        Assert.Empty(matched);
    }

    /// <summary>
    ///     Verifies that an absolute pattern, in native or forward-slash form, and a pattern that climbs
    ///     out of the base folder match nothing on a real directory, even when the file exists there.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_AbsoluteAndParentPatterns_MatchNothing()
    {
        // Arrange - a file that the absolute and parent patterns name exactly
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["a.txt"]);
        using var container = new DirectoryFileContainer(scratch.Path);
        var native = Path.Combine(scratch.Path, "a.txt");
        var forward = native.Replace('\\', '/');
        var parent = "../" + Path.GetFileName(scratch.Path) + "/a.txt";

        // Act
        var nativeMatch = Match(native, container);
        var forwardMatch = Match(forward, container);
        var parentMatch = Match(parent, container);

        // Assert
        Assert.Empty(nativeMatch);
        Assert.Empty(forwardMatch);
        Assert.Empty(parentMatch);
    }

    /// <summary>
    ///     Verifies that a link to a folder is followed when listing, so a file reachable through the real
    ///     folder and through the link is matched under both names.
    /// </summary>
    /// <param name="kind">The kind of folder link to create.</param>
    [Theory]
    [InlineData(LinkKind.Junction)]
    [InlineData(LinkKind.SymbolicLinkFolder)]
    public void FileAssertFile_Run_GlobDirectory_FolderLink_IsFollowedAndCountedTwice(LinkKind kind)
    {
        // Arrange - real/f.txt reached again as link-folder/f.txt (no cycle)
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["real/f.txt"]);
        CreateLinkOrSkip(scratch, kind, "link-folder", "real");
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var all = Match("**/*.txt", container);
        var throughLink = Match("link-folder/*.txt", container);

        // Assert
        Assert.Equal(["link-folder/f.txt", "real/f.txt"], all);
        Assert.Equal(["link-folder/f.txt"], throughLink);
    }

    /// <summary>
    ///     Verifies that a symbolic link to a file counts by the link's own name, in addition to the file.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_FileSymbolicLink_CountsByLinkName()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["real.txt"]);
        CreateLinkOrSkip(scratch, LinkKind.SymbolicLinkFile, "alias.txt", "real.txt");
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var matched = Match("*.txt", container);

        // Assert
        Assert.Equal(["alias.txt", "real.txt"], matched);
    }

    /// <summary>
    ///     Verifies that a hard link is an ordinary file name: both names of the same file are matches.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_HardLink_CountsAsTwoFiles()
    {
        // Arrange
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["real.txt"]);
        CreateLinkOrSkip(scratch, LinkKind.HardLink, "second.txt", "real.txt");
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var matched = Match("*.txt", container);

        // Assert
        Assert.Equal(["real.txt", "second.txt"], matched);
    }

    /// <summary>
    ///     Verifies the matches for zip entry names: folders in names, backslashes replaced, directory
    ///     markers excluded, case ignored, and odd name forms (<c>./c.txt</c>, <c>a//b.txt</c>,
    ///     <c>x/../y.txt</c>) reported under their normalized names.
    /// </summary>
    /// <remarks>
    ///     The expected values record that normalization produces the names <c>c.txt</c> and
    ///     <c>y.txt</c>, which are not names in the archive, and that <c>a//b.txt</c> and <c>a/b.txt</c>
    ///     collapse into one name matched twice. A rooted name such as <c>/rooted.txt</c> never matches.
    ///     Differs under FileScope in part; rewritten by the FileScope switch.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("*", "c.txt|top.txt|y.txt")]
    [InlineData("**", "Lib/Foo.DLL|a/ Z.txt|a/b.txt|a/b.txt|a/b/c.dll|back/slash.txt|c.txt|top.txt|y.txt")]
    [InlineData("a/b.txt", "a/b.txt|a/b.txt")]
    [InlineData("**/b.txt", "a/b.txt|a/b.txt")]
    [InlineData("a/*.txt", "a/ Z.txt|a/b.txt|a/b.txt")]
    [InlineData("*/*.txt", "a/ Z.txt|a/b.txt|a/b.txt|back/slash.txt")]
    [InlineData("c.txt", "c.txt")]
    [InlineData("./c.txt", "c.txt")]
    [InlineData("y.txt", "y.txt")]
    [InlineData("a//b.txt", "")]
    [InlineData("rooted.txt", "")]
    [InlineData("/rooted.txt", "")]
    [InlineData("**/*.dll", "Lib/Foo.DLL|a/b/c.dll")]
    [InlineData("**/*.DLL", "Lib/Foo.DLL|a/b/c.dll")]
    [InlineData("lib/*.dll", "Lib/Foo.DLL")]
    [InlineData("back/slash.txt", "back/slash.txt")]
    [InlineData(@"back\slash.txt", "back/slash.txt")]
    [InlineData("dir", "")]
    [InlineData("dir/", "")]
    [InlineData("dir/**", "")]
    public void FileAssertFile_Run_GlobZipEntryNames_MatchesExpectedEntries(string pattern, string expected)
    {
        // Arrange - an archive whose entry names include folders, a backslash, and odd forms
        using var container = CreateZipContainer(ZipEntryNames);

        // Act
        var matched = Match(pattern, container);

        // Assert
        Assert.Equal(Expected(expected), matched);
    }

    /// <summary>
    ///     Verifies that a <c>..</c> after the start of a pattern throws for a zip container exactly as
    ///     it does for a directory.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobZip_DotDotPattern_ThrowsArgumentException()
    {
        // Arrange
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "x/../y.txt", Min = 0 });
        using var container = CreateZipContainer(ZipEntryNames);

        // Act / Assert
        Assert.Throws<ArgumentException>(() => file.Run(new RecordingContext(), container));
    }

    /// <summary>
    ///     Documents that a zip entry named <c>x/../y.txt</c> is matched as <c>y.txt</c>, a name that the
    ///     archive does not contain, so asking the container for its size then fails.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobZipEntryWithDotDot_NormalizedNameNotFound_ThrowsIOException()
    {
        // Arrange - a size limit makes Run ask the zip container for the size of the matched name
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "y.txt", MaxSize = 100 });
        using var container = CreateZipContainer(ZipEntryNames);

        // Act / Assert
        Assert.Throws<IOException>(() => file.Run(new RecordingContext(), container));
    }

    /// <summary>
    ///     Verifies that patterns inside a zip archive nested in another archive follow the same
    ///     case-insensitive rules at every level.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobNestedZip_PatternsMatchAtEveryLevel()
    {
        // Arrange - outer.zip holds Inner/Pack.ZIP, which holds LIB/Foo.DLL; patterns use other case
        using var scratch = ScratchDirectory.Create();
        var inner = BuildZip(("LIB/Foo.DLL", new byte[] { 1, 2, 3 }));
        scratch.Write("outer.zip", BuildZip(("Inner/Pack.ZIP", inner)));
        var file = FileAssertFile.Create(
            new FileAssertFileData
            {
                Pattern = "*.zip",
                Count = 1,
                Zip = new FileAssertZipData
                {
                    Files =
                    [
                        new FileAssertFileData
                        {
                            Pattern = "inner/*.zip",
                            Count = 1,
                            Zip = new FileAssertZipData
                            {
                                Files = [new FileAssertFileData { Pattern = "lib/*.dll", Count = 1 }]
                            }
                        }
                    ]
                }
            },
            "Nested");
        var context = new RecordingContext();
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        file.Run(context, container);

        // Assert
        Assert.Empty(context.Errors);
    }

    /// <summary>
    ///     Runs a glob pattern against a container and returns the matched entry names, sorted in ordinal order.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="container">The container to match against.</param>
    /// <returns>The matched entry names exactly as the engine reported them.</returns>
    private static string[] Match(string pattern, IFileContainer container)
    {
        // Wrap the container so that every matched entry is recorded when Run asks for its size
        var probe = new MatchProbeContainer(container);
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = pattern, Min = 0, MaxSize = 0 });
        file.Run(new RecordingContext(), probe);
        return [.. probe.Matched.Order(StringComparer.Ordinal)];
    }

    /// <summary>
    ///     Matches a pattern against the shared tree entries and asserts the matched set
    ///     (Arrange: the tree list; Act: run the pattern; Assert: compare with the expectation).
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    private static void AssertTreeMatches(string pattern, string expected)
    {
        // Arrange
        var container = new ListContainer(TreeEntries);

        // Act
        var matched = Match(pattern, container);

        // Assert
        Assert.Equal(Expected(expected), matched);
    }

    /// <summary>
    ///     Parses an expected-result string into a sorted array.
    /// </summary>
    /// <param name="joined">The expected entries joined with a vertical bar; empty for no entries.</param>
    /// <returns>The entries in ordinal order.</returns>
    private static string[] Expected(string joined) =>
        [.. joined.Split('|', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Writes one small file for each relative path, creating missing folders.
    /// </summary>
    /// <param name="scratch">The scratch folder to write into.</param>
    /// <param name="paths">The forward-slash relative paths of the files.</param>
    private static void WriteFiles(ScratchDirectory scratch, string[] paths) =>
        Array.ForEach(paths, path => scratch.WriteText(path, "content"));

    /// <summary>
    ///     Creates a link in the scratch folder, skipping the test cleanly when this machine cannot.
    /// </summary>
    /// <remarks>
    ///     No administrator rights are ever required: a missing privilege skips the test, and the fixture's
    ///     require-links environment variable turns the skip into a failure for CI.
    /// </remarks>
    /// <param name="scratch">The scratch folder that holds the link and its target.</param>
    /// <param name="kind">The kind of link.</param>
    /// <param name="link">The relative path of the link.</param>
    /// <param name="target">The relative path of the existing target.</param>
    private static void CreateLinkOrSkip(ScratchDirectory scratch, LinkKind kind, string link, string target)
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
        var created = scratch.TryCreateLink(kind, link, target, out _, out var reason);
        Assert.True(created, reason);
    }

    /// <summary>
    ///     Builds a zip archive in memory.
    /// </summary>
    /// <param name="entries">The entry names and contents to store.</param>
    /// <returns>The bytes of the archive.</returns>
    private static byte[] BuildZip(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Array.ForEach(entries, entry => AddEntry(archive, entry.Name, entry.Content));
        }

        return stream.ToArray();
    }

    /// <summary>
    ///     Adds one entry to an archive that is being created.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="name">The exact entry name to record.</param>
    /// <param name="content">The entry content.</param>
    private static void AddEntry(ZipArchive archive, string name, byte[] content)
    {
        var entry = archive.CreateEntry(name);
        using var stream = entry.Open();
        stream.Write(content, 0, content.Length);
    }

    /// <summary>
    ///     Creates a zip container over an in-memory archive holding the named one-byte entries.
    /// </summary>
    /// <param name="names">The exact entry names to record.</param>
    /// <returns>A container that owns the archive and must be disposed.</returns>
    private static ZipFileContainer CreateZipContainer(string[] names) =>
        new(new MemoryStream(BuildZip([.. names.Select(name => (name, new byte[] { 1 }))])), "test.zip");

    /// <summary>
    ///     A container decorator that records the entries a glob matched by observing which entries
    ///     <see cref="FileAssertFile"/> asks the size of.
    /// </summary>
    /// <param name="inner">The container to delegate listing to.</param>
    private sealed class MatchProbeContainer(IFileContainer inner) : IFileContainer
    {
        /// <summary>
        ///     Gets the entry names the engine reported as matches, in the order they were asked for.
        /// </summary>
        public List<string> Matched { get; } = [];

        /// <inheritdoc/>
        public IReadOnlyList<string> GetEntries() => inner.GetEntries();

        /// <inheritdoc/>
        public Stream OpenEntry(string entryPath) => inner.OpenEntry(entryPath);

        /// <inheritdoc/>
        public long GetEntrySize(string entryPath)
        {
            // Record the match and report an empty entry so the size limit is never exceeded
            Matched.Add(entryPath);
            return 0;
        }

        /// <inheritdoc/>
        public string GetDisplayPath(string entryPath) => inner.GetDisplayPath(entryPath);
    }

    /// <summary>
    ///     A container over a fixed list of entry names, with no content.
    /// </summary>
    /// <param name="entries">The entry names to expose.</param>
    private sealed class ListContainer(string[] entries) : IFileContainer
    {
        /// <inheritdoc/>
        public IReadOnlyList<string> GetEntries() => entries;

        /// <inheritdoc/>
        public Stream OpenEntry(string entryPath) => throw new NotSupportedException();

        /// <inheritdoc/>
        public long GetEntrySize(string entryPath) => 0;

        /// <inheritdoc/>
        public string GetDisplayPath(string entryPath) => entryPath;
    }

    /// <summary>
    ///     A context that records error messages for inspection.
    /// </summary>
    private sealed class RecordingContext : IContext
    {
        /// <summary>
        ///     Gets the error messages written since the context was created.
        /// </summary>
        public List<string> Errors { get; } = [];

        /// <inheritdoc/>
        public void WriteLine(string message)
        {
            // Informational output is not part of the characterization
        }

        /// <inheritdoc/>
        public void WriteError(string message) => Errors.Add(message);

        /// <inheritdoc/>
        public void WriteWarning(string message)
        {
            // Warnings are not part of the characterization
        }
    }
}
