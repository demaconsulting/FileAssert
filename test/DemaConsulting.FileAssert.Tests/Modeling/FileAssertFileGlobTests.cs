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
///     Regression tests that pin the glob matching semantics of <see cref="FileAssertFile"/> as implemented
///     by the FileScope in-memory matcher.
/// </summary>
/// <remarks>
///     These tests began as the characterization of the Microsoft.Extensions.FileSystemGlobbing engine
///     that FileAssert used before FileScope. Every expectation that differs from that engine is marked
///     <c>Changed by the FileScope switch</c> in the member that holds it, so the diff of this file is the
///     record of the user-visible glob changes (see the User Guide, Glob patterns). They pin the glob
///     semantics, so they are both regression guards and the evidence for the glob requirements that link
///     them. The matched set is observed by running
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
    ///     Verifies that <c>?</c> matches one character and that <c>[...]</c> is a character class (a set, a
    ///     range, or a negated set), and that a bracket class is the way to write a literal <c>?</c> or <c>[</c>.
    /// </summary>
    /// <remarks>
    ///     Changed by the FileScope switch: the previous engine treated <c>?</c>, <c>[</c>, and <c>]</c> as
    ///     literal characters (see the User Guide, Glob patterns).
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("?.txt", "?.txt|a.txt|b.txt")]
    [InlineData("*.t?t", "!a.txt|?.txt|[ab].txt|a.tat|a.txt|ab.txt|b.txt|q.t?t|{a,b}.txt")]
    [InlineData("a?t.txt", "")]
    [InlineData("a.t?t", "a.tat|a.txt")]
    [InlineData("[ab].txt", "a.txt|b.txt")]
    [InlineData("[a-z].txt", "a.txt|b.txt")]
    [InlineData("[!a].txt", "?.txt|b.txt")]
    [InlineData("[^a].txt", "?.txt|b.txt")]
    [InlineData("[?].txt", "?.txt")]
    [InlineData("[[]ab].txt", "[ab].txt")]
    [InlineData("q.t[?]t", "q.t?t")]
    public void FileAssertFile_Run_GlobQuestionMarkAndClasses_AreWildcards(string pattern, string expected) =>
        AssertSpecialMatches(pattern, expected);

    /// <summary>
    ///     Verifies that braces and a leading <c>!</c> are ordinary characters of a name: there is no brace
    ///     alternation and no exclusion syntax, so each pattern selects only the file with that literal name.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("{a,b}.txt", "{a,b}.txt")]
    [InlineData("{a,b}*", "{a,b}.txt")]
    [InlineData("!a.txt", "!a.txt")]
    [InlineData("!*", "!a.txt")]
    public void FileAssertFile_Run_GlobBracesAndBang_AreLiteral(string pattern, string expected) =>
        AssertSpecialMatches(pattern, expected);

    /// <summary>
    ///     Verifies that <c>**</c> inside a segment, a character class that is never closed, and a
    ///     <c>..</c> after a wildcard are rejected when the entry is created, with a message that names the
    ///     pattern and the test and states the reason.
    /// </summary>
    /// <remarks>
    ///     Changed by the FileScope switch: <c>**.txt</c> and <c>s**/z.txt</c> used to be accepted (like
    ///     <c>*.txt</c> across folders and <c>s*/z.txt</c>), <c>[a.txt</c> was a literal name, and a <c>..</c>
    ///     after the start of a pattern raised an <see cref="ArgumentException"/> from the first run. A
    ///     malformed pattern is now a configuration error raised from <see cref="FileAssertFile.Create"/>.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    [Theory]
    [InlineData("**.txt")]
    [InlineData("s**/z.txt")]
    [InlineData("sub/**x/z.txt")]
    [InlineData("[a.txt")]
    [InlineData("a[")]
    [InlineData("**/../a.txt")]
    [InlineData("x/*/../y")]
    public void FileAssertFile_Create_GlobInvalidPattern_ThrowsInvalidOperationExceptionNamingPatternAndTest(
        string pattern)
    {
        // Arrange - a pattern the matcher cannot compile
        var data = new FileAssertFileData { Pattern = pattern, Min = 0 };

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data, "My Test"));

        // Assert - the pattern as written and the test are named, and the reason is carried through
        Assert.Contains($"Invalid pattern '{pattern}' in test 'My Test':", exception.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<ArgumentException>(exception.InnerException);
    }

    /// <summary>
    ///     Verifies that the message for an invalid pattern omits the test clause when no test name is known.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_GlobInvalidPattern_NoTestName_OmitsTestClause()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = "**.txt" };

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data));

        // Assert
        Assert.StartsWith("Invalid pattern '**.txt': ", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a pattern with a Unicode noncharacter is rejected when the entry is created, with the same
    ///     configuration error as any other invalid pattern, on every runtime.
    /// </summary>
    /// <remarks>
    ///     FileScope normalizes a pattern with the runtime's Unicode normalization, which throws a plain
    ///     <see cref="ArgumentException"/> ("String contains invalid Unicode code points") for a lone surrogate and for
    ///     the last character of the basic plane but accepts the other noncharacters; FileAssert rejects the whole class
    ///     itself. The code points are given as decimal numbers: 65534 and 65535 end the basic plane, 64976 and 65007 are
    ///     the first and last of the block of noncharacters, 131070 ends the second plane, and 1114111 ends the last.
    /// </remarks>
    /// <param name="codePoint">The noncharacter.</param>
    /// <param name="place">Where to put the character: 0 at the start, 1 inside, 2 at the end.</param>
    [Theory]
    [InlineData(65534, 1)]
    [InlineData(65535, 1)]
    [InlineData(65534, 2)]
    [InlineData(64976, 0)]
    [InlineData(65007, 2)]
    [InlineData(131070, 1)]
    [InlineData(1114111, 1)]
    public void FileAssertFile_Create_GlobPatternWithInvalidCodePoint_ThrowsInvalidOperationExceptionNamingPatternAndTest(
        int codePoint, int place) =>
        AssertInvalidCodePointRejected(char.ConvertFromUtf32(codePoint), codePoint, place);

    /// <summary>
    ///     Verifies that a pattern with a lone surrogate is rejected, with the same configuration error as a
    ///     noncharacter.
    /// </summary>
    /// <remarks>
    ///     The surrogate is given as a number and built in the test: a lone surrogate in the data of a theory is
    ///     replaced by the replacement character when the test case is serialized.
    /// </remarks>
    /// <param name="unit">The UTF-16 value of the lone surrogate.</param>
    /// <param name="place">Where to put the surrogate: 0 at the start, 1 inside, 2 at the end.</param>
    [Theory]
    [InlineData(55296, 0)]
    [InlineData(56319, 1)]
    [InlineData(56320, 1)]
    [InlineData(57343, 2)]
    [InlineData(55357, 2)]
    public void FileAssertFile_Create_GlobPatternWithLoneSurrogate_ThrowsInvalidOperationExceptionNamingPatternAndTest(
        int unit, int place) =>
        AssertInvalidCodePointRejected(((char)unit).ToString(), unit, place);

    /// <summary>
    ///     Asserts that creating a file entry with a pattern that holds the given character is refused with the
    ///     configuration error that names the pattern, the test, and the invalid character.
    /// </summary>
    /// <param name="character">The invalid character, as text.</param>
    /// <param name="value">The code point or UTF-16 value of the character.</param>
    /// <param name="place">Where the character is put: 0 at the start, 1 inside, 2 at the end of an otherwise valid pattern.</param>
    private static void AssertInvalidCodePointRejected(string character, int value, int place)
    {
        // Arrange - the character at the start, in the middle, or at the end of an otherwise valid pattern
        var pattern = place switch
        {
            0 => $"{character}.txt",
            1 => $"a{character}b",
            _ => $"a/*{character}"
        };
        var position = place switch { 0 => 0, 1 => 1, _ => 3 };
        var data = new FileAssertFileData { Pattern = pattern, Min = 0 };

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data, "My Test"));

        // Assert - the same message form as every invalid pattern, with the character and its place named
        Assert.Equal(
            $"Invalid pattern '{MessageText.Sanitize(pattern)}' in test 'My Test': a pattern must not contain a lone " +
            $"surrogate or a noncharacter (U+{value:X4} at position {position})",
            exception.Message);
    }

    /// <summary>
    ///     Verifies the regression of the fuzz finding: the 12-byte pattern that made FileScope throw a plain
    ///     <see cref="ArgumentException"/> out of <see cref="FileAssertFile.Create"/> is a configuration error.
    /// </summary>
    /// <remarks>
    ///     The bytes are <c>01 2A EF BF BE BF 2F 07 2A EF BF BF</c>: read as UTF-8 they hold U+FFFE and U+FFFF.
    /// </remarks>
    [Fact]
    public void FileAssertFile_Create_GlobFuzzFindingNoncharacterPattern_ThrowsInvalidOperationException()
    {
        // Arrange - the pattern that the fuzz harness found, decoded as the harness decodes it
        byte[] bytes = [0x01, 0x2A, 0xEF, 0xBF, 0xBE, 0xBF, 0x2F, 0x07, 0x2A, 0xEF, 0xBF, 0xBF];
        var data = new FileAssertFileData { Pattern = System.Text.Encoding.UTF8.GetString(bytes), Min = 0 };

        // Act - exactly InvalidOperationException, never the ArgumentException of the normalization
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data, "Fuzz"));

        // Assert
        Assert.StartsWith("Invalid pattern '", exception.Message, StringComparison.Ordinal);
        Assert.Contains(" in test 'Fuzz': a pattern must not contain a lone surrogate or a noncharacter (U+FFFE at position 2)",
            exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a pattern with a valid supplementary character (outside the basic plane) is accepted and
    ///     matches by that character: the rejection covers lone surrogates, not surrogate pairs.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobPatternWithSurrogatePair_MatchesName()
    {
        // Arrange
        var container = new ListContainer(["a\U0001F600b.txt", "ab.txt"]);

        // Act
        var matched = Match("a\U0001F600*", container);

        // Assert
        Assert.Equal(["a\U0001F600b.txt"], matched);
    }

    /// <summary>
    ///     Verifies that an entry whose name holds a lone surrogate or a noncharacter is still matched, by a
    ///     wildcard, under its own name, and is never skipped or reported as an unexpected failure.
    /// </summary>
    /// <remarks>
    ///     A Windows file name can hold a lone surrogate and an archive can store U+FFFE; the matcher refuses to
    ///     compare such a name, so it is matched with U+FFFD in place of each such character.
    /// </remarks>
    [Fact]
    public void FileAssertFile_Run_GlobEntryNameWithInvalidCodePoint_IsMatchedUnderItsOwnName()
    {
        // Arrange
        string[] names = ["a\uFFFEb.exe", "\uD800.exe", "c\U0001FFFFd.exe", "plain.txt"];
        var container = new ListContainer(names);
        var context = new UnexpectedFailureContext();
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "*.exe", Count = 3 });

        // Act
        file.Run(context, container);
        var matched = Match("a?b.exe", container);

        // Assert - all three are selected (the count is met), none fails, and a single-character wildcard stands for
        // the replaced character
        Assert.Empty(context.Errors);
        Assert.Empty(context.Unexpected);
        Assert.Equal(["a\uFFFEb.exe"], matched);
    }

    /// <summary>
    ///     Verifies that an entry name with an unpaired surrogate in any place (at the start, in the middle, at the end,
    ///     a high surrogate at the end of the name, a high surrogate followed by a character that is not a low
    ///     surrogate, two high surrogates, and a valid pair followed by a lone high surrogate) is matched, with a single
    ///     character wildcard standing for each unpaired surrogate, and that matching ends.
    /// </summary>
    /// <remarks>
    ///     A high surrogate at the end of a name once made the replacement loop stop advancing (the decoder reported that
    ///     it needed more data and consumed nothing), so the listing hung. The test fails by timeout in that case.
    /// </remarks>
    /// <param name="shape">The shape of the name, 0 to 7 (see <see cref="UnpairedSurrogateName"/>).</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public async Task FileAssertFile_Run_GlobEntryNameWithUnpairedSurrogate_IsMatchedAndTerminates(int shape)
    {
        // Arrange - one entry whose name holds the unpaired surrogate(s), and the pattern that the replacement matches
        var (name, pattern) = UnpairedSurrogateName(shape);
        var container = new ListContainer([name]);
        var context = new UnexpectedFailureContext();
        var everything = FileAssertFile.Create(new FileAssertFileData { Pattern = "*", Count = 1 });

        // Act - on a worker, so that a loop that does not end fails the test instead of the run
        var work = Task.Run(() =>
        {
            everything.Run(context, container);
            return Match(pattern, container);
        });
        var first = await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        // Assert
        Assert.Same(work, first);
        Assert.Empty(context.Errors);
        Assert.Equal([name], await work);
    }

    /// <summary>
    ///     Builds an entry name with unpaired surrogates, and the pattern that matches it once each is replaced.
    /// </summary>
    /// <param name="shape">The shape of the name, 0 to 7.</param>
    /// <returns>The name and a pattern with <c>?</c> in place of each unpaired surrogate.</returns>
    private static (string Name, string Pattern) UnpairedSurrogateName(int shape)
    {
        const char high = (char)55296;
        const char low = (char)56320;
        return shape switch
        {
            0 => ($"{low}ab", "?ab"),
            1 => ($"a{low}b", "a?b"),
            2 => ($"ab{low}", "ab?"),
            3 => ($"ab{high}", "ab?"),
            4 => ($"a{high}b", "a?b"),
            5 => ($"a{high}{high}", "a??"),
            6 => ($"a\U0001F600{high}", "a\U0001F600?"),
            _ => ($"{high}", "?")
        };
    }

    /// <summary>
    ///     Verifies that the entries of a zip archive whose names hold a noncharacter are matched by a wildcard under
    ///     their own names, with no failure.
    /// </summary>
    /// <remarks>
    ///     A zip archive stores names as UTF-8, which cannot hold an unpaired surrogate, so a noncharacter is the case
    ///     that it can carry; the unpaired surrogates are covered by a list of names. Independent of the file system.
    /// </remarks>
    [Fact]
    public void FileAssertFile_Run_GlobZipEntriesWithNoncharacter_AreMatchedUnderTheirOwnNames()
    {
        // Arrange - a name with the last character of the basic plane, and one with the last of the second plane
        string[] names = ["a\uFFFEb.txt", "x\U0001FFFFy.txt"];
        using var zip = CreateZipContainer(names);

        // Act
        var all = Match("*.txt", zip);
        var single = Match("a?b.txt", zip);

        // Assert
        Assert.Equal(names.Order(StringComparer.Ordinal), all);
        Assert.Equal(["a\uFFFEb.txt"], single);
    }

    /// <summary>
    ///     Verifies that the files of a directory whose names hold a noncharacter are matched by a wildcard under their
    ///     own names, with no failure, on a file system that can hold such names.
    /// </summary>
    /// <remarks>
    ///     Some file systems refuse such a name (macOS fails the creation with an illegal byte sequence error) or list
    ///     it under another name; the test is skipped there, with the reason. The matching itself is covered without
    ///     a file system by the list and zip tests.
    /// </remarks>
    [Fact]
    public void FileAssertFile_Run_GlobDirectoryFilesWithNoncharacter_AreMatchedUnderTheirOwnNames()
    {
        // Arrange - names with the last character of the basic plane and of the second plane, on disk if possible
        string[] names = ["a\uFFFEb.txt", "x\U0001FFFFy.txt"];
        using var scratch = ScratchDirectory.Create();
        try
        {
            WriteFiles(scratch, names);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
        {
            Assert.Skip($"The file system cannot create a file named with a noncharacter: {ex.Message}");
        }

        using var directory = new DirectoryFileContainer(scratch.Path);
        Assert.SkipUnless(
            names.All(directory.GetEntries().Contains),
            "The file system lists a file named with a noncharacter under another name.");

        // Act
        var all = Match("*.txt", directory);
        var single = Match("a?b.txt", directory);

        // Assert
        Assert.Equal(names.Order(StringComparer.Ordinal), all);
        Assert.Equal(["a\uFFFEb.txt"], single);
    }

    /// <summary>
    ///     Verifies that a trailing slash, a final <c>**</c> segment, and <c>**</c> alone select the files
    ///     beneath a folder, never an entry that has the folder's own name, and that a trailing slash after a
    ///     file name selects nothing.
    /// </summary>
    /// <remarks>
    ///     Not changed in effect, but no longer the matcher's own behavior: the pattern is rewritten to
    ///     <c>sub/**/*</c> before it is compiled (see <c>FileAssertFile.NormalizePattern</c>).
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("sub/", SubAll)]
    [InlineData("sub/**/", SubAll)]
    [InlineData("sub/./", SubAll)]
    [InlineData("*/", Folders)]
    [InlineData("*/**", Folders)]
    [InlineData("**/", AllEntries)]
    [InlineData("./", AllEntries)]
    [InlineData("a.txt/", "")]
    [InlineData("a.txt/**", "")]
    [InlineData("sub/z.txt/", "")]
    public void FileAssertFile_Run_GlobTrailingSlashAndFinalDoubleStar_SelectsFilesBeneath(
        string pattern, string expected) => AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Verifies the forms of a single leading separator, a leading <c>./</c>, and empty or <c>.</c>
    ///     segments: a single leading separator anchors the pattern at the base folder (it is not an
    ///     absolute path), <c>.</c> segments are ignored, and an empty segment in the middle is a single
    ///     separator.
    /// </summary>
    /// <remarks>
    ///     Changed by the FileScope switch: <c>sub//z.txt</c> used to match <c>sub/deep/z.txt</c> (an empty
    ///     segment acted as a folder wildcard) and now matches <c>sub/z.txt</c>. A single leading <c>/</c>
    ///     or <c>\</c> is still dropped by FileAssert before the pattern is compiled, because it means the
    ///     base folder. Changed by the absolute-pattern fix: <c>//a.txt</c> (two leading separators) used
    ///     to be read as <c>a.txt</c> and is now a configuration error (see
    ///     <see cref="FileAssertFile_Create_GlobAbsoluteOrUncPattern_ThrowsInvalidOperationException"/>).
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("./a.txt", "a.txt")]
    [InlineData("./sub/z.txt", "sub/z.txt")]
    [InlineData("sub/./z.txt", "sub/z.txt")]
    [InlineData("/a.txt", "a.txt")]
    [InlineData(@"\a.txt", "a.txt")]
    [InlineData("/sub/z.txt", "sub/z.txt")]
    [InlineData(@"\sub\z.txt", "sub/z.txt")]
    [InlineData("sub//z.txt", "sub/z.txt")]
    [InlineData(".", "")]
    [InlineData("sub/.", "")]
    public void FileAssertFile_Run_GlobLeadingAndEmptySegments_MatchesExpectedEntries(
        string pattern, string expected) => AssertTreeMatches(pattern, expected);

    /// <summary>
    ///     Verifies that a pattern that climbs out of the container matches nothing, because matching
    ///     only ever sees the entries below the container.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    [Theory]
    [InlineData("../a.txt")]
    [InlineData("../*.txt")]
    public void FileAssertFile_Run_GlobParentPattern_MatchesNothing(string pattern)
    {
        // Arrange
        var container = new ListContainer(TreeEntries);

        // Act
        var matched = Match(pattern, container);

        // Assert
        Assert.Empty(matched);
    }

    /// <summary>
    ///     Verifies that two or more leading separators (a UNC path), a drive-absolute path, and a
    ///     drive-relative path are configuration errors on every operating system, with the message that
    ///     says absolute and UNC paths are not supported. A drive behind one leading separator
    ///     (<c>/C:/a.txt</c>, <c>\C:\a.txt</c>, <c>/C:a.txt</c>) is rejected too, so the single leading separator
    ///     that is dropped from a pattern can never leave a drive-relative pattern behind.
    /// </summary>
    /// <remarks>
    ///     Changed by the absolute-pattern fix: these forms used to have every leading separator dropped
    ///     (so <c>//a.txt</c> selected <c>a.txt</c>), or matched nothing (<c>C:/a.txt</c>), or were an error
    ///     on Windows only (<c>C:a.txt</c>). They are now rejected when the pattern is created, on every
    ///     operating system, so a configuration is accepted or rejected the same way everywhere.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    [Theory]
    [InlineData("//a.txt")]
    [InlineData("//server/share/a.txt")]
    [InlineData(@"\\server\share\a.txt")]
    [InlineData("///a.txt")]
    [InlineData(@"/\a.txt")]
    [InlineData(@"C:\a.txt")]
    [InlineData("C:/a.txt")]
    [InlineData("C:a.txt")]
    [InlineData("c:a.txt")]
    [InlineData("/C:/a.txt")]
    [InlineData(@"\C:\a.txt")]
    [InlineData("/C:a.txt")]
    [InlineData("/c:a.txt")]
    public void FileAssertFile_Create_GlobAbsoluteOrUncPattern_ThrowsInvalidOperationException(string pattern)
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = pattern, Min = 0 };

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data, "My Test"));

        // Assert - the exact message, with the pattern and the test named
        Assert.Equal(
            $"Invalid pattern '{pattern}' in test 'My Test': absolute and UNC paths are not supported; " +
            "patterns are relative to the configuration folder",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that a single leading separator before an ordinary name, including a name whose second
    ///     character is not a colon, is accepted and not mistaken for a drive.
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    [Theory]
    [InlineData("/a.txt")]
    [InlineData(@"\a.txt")]
    [InlineData("/sub/a.txt")]
    [InlineData("/ab:c.txt")]
    [InlineData("/1:a.txt")]
    public void FileAssertFile_Create_SingleLeadingSlashBeforeName_IsAccepted(string pattern)
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = pattern, Min = 0 };

        // Act
        var file = FileAssertFile.Create(data, "My Test");

        // Assert
        Assert.NotNull(file);
    }

    /// <summary>
    ///     Verifies that the absolute and UNC message omits the test clause when no test name is known.
    /// </summary>
    [Fact]
    public void FileAssertFile_Create_GlobAbsoluteOrUncPattern_NoTestName_OmitsTestClause()
    {
        // Arrange
        var data = new FileAssertFileData { Pattern = "//server/share/a.txt" };

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertFile.Create(data));

        // Assert
        Assert.Equal(
            "Invalid pattern '//server/share/a.txt': absolute and UNC paths are not supported; " +
            "patterns are relative to the configuration folder",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that a single leading separator followed by a name that looks like a system folder is
    ///     anchored at the base folder (documented anchoring): <c>/tmp/a.txt</c> selects <c>tmp/a.txt</c>
    ///     below the base folder, and nothing outside it or deeper.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobSingleLeadingSlash_AnchorsAtBaseFolder()
    {
        // Arrange - the same relative name exists below the base, beside it, and deeper in the base
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["base/tmp/a.txt", "base/other/tmp/a.txt", "base/a.txt", "tmp/a.txt"]);
        using var container = new DirectoryFileContainer(scratch.PathOf("base"));

        // Act
        var slash = Match("/tmp/a.txt", container);
        var backslash = Match(@"\tmp\a.txt", container);

        // Assert - only the file at <base>/tmp/a.txt; never the sibling folder's tmp/a.txt or the deeper one
        Assert.Multiple(
            () => Assert.Equal(["tmp/a.txt"], slash),
            () => Assert.Equal(["tmp/a.txt"], backslash));
    }

    /// <summary>
    ///     Verifies that a <c>..</c> after a literal segment is collapsed lexically, so the pattern names
    ///     the same entry as the shorter form.
    /// </summary>
    /// <remarks>
    ///     Changed by the FileScope switch: the previous engine raised an <see cref="ArgumentException"/>
    ///     from the first run for any <c>..</c> that is not at the start of the pattern. A <c>..</c> after
    ///     a wildcard segment is now rejected when the entry is created (see the invalid pattern test).
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("sub/../a.txt", "a.txt")]
    [InlineData("sub/deep/../z.txt", "sub/z.txt")]
    [InlineData("sub/../sub/z.txt", "sub/z.txt")]
    [InlineData("sub/..", "")]
    public void FileAssertFile_Run_GlobDotDotAfterLiteral_IsCollapsed(string pattern, string expected) =>
        AssertTreeMatches(pattern, expected);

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
    ///     Verifies that the matched entries are visited in ordinal order whatever order the container lists
    ///     them in, so that the order of per-file messages is the same on every run and operating system.
    /// </summary>
    /// <remarks>
    ///     Changed by the FileScope switch: the order used to be the enumeration order of the container,
    ///     which is not specified.
    /// </remarks>
    [Fact]
    public void FileAssertFile_Run_GlobMatches_AreVisitedInOrdinalOrder()
    {
        // Arrange - entries listed out of order, with upper and lower case and nested names
        var probe = new MatchProbeContainer(new ListContainer(["b.txt", "sub/a.txt", "B.txt", "a.txt", "A.txt"]));
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "**", MaxSize = 0 });

        // Act
        file.Run(new RecordingContext(), probe);

        // Assert - ordinal order puts every upper-case name before every lower-case one
        Assert.Equal(["A.txt", "B.txt", "a.txt", "b.txt", "sub/a.txt"], probe.Matched);
    }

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
    ///     Verifies that a pattern that climbs out of the base folder matches nothing on a real directory,
    ///     even when the file exists there.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobDirectory_ParentPattern_MatchesNothing()
    {
        // Arrange - a file that the parent pattern names exactly
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["a.txt"]);
        using var container = new DirectoryFileContainer(scratch.Path);
        var parent = "../" + Path.GetFileName(scratch.Path) + "/a.txt";

        // Act
        var parentMatch = Match(parent, container);

        // Assert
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
    ///     <c>x/../y.txt</c>) matched by their cleaned form and reported under their stored names.
    /// </summary>
    /// <remarks>
    ///     Changed by the FileScope switch: the previous engine reported the cleaned names <c>c.txt</c> and
    ///     <c>y.txt</c>, which are not names in the archive (so asking for their size failed), and collapsed
    ///     <c>a//b.txt</c> and <c>a/b.txt</c> into one reported name that was matched twice. Entries are now
    ///     reported under the names the archive stores, and <c>a//b.txt</c> is a separate entry that a
    ///     pattern <c>a//b.txt</c> now also matches. A rooted name such as <c>/rooted.txt</c> still never
    ///     matches.
    /// </remarks>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    [Theory]
    [InlineData("*", "./c.txt|top.txt|x/../y.txt")]
    [InlineData("**", "./c.txt|Lib/Foo.DLL|a/ Z.txt|a//b.txt|a/b.txt|a/b/c.dll|back/slash.txt|top.txt|x/../y.txt")]
    [InlineData("a/b.txt", "a//b.txt|a/b.txt")]
    [InlineData("**/b.txt", "a//b.txt|a/b.txt")]
    [InlineData("a/*.txt", "a/ Z.txt|a//b.txt|a/b.txt")]
    [InlineData("*/*.txt", "a/ Z.txt|a//b.txt|a/b.txt|back/slash.txt")]
    [InlineData("c.txt", "./c.txt")]
    [InlineData("./c.txt", "./c.txt")]
    [InlineData("y.txt", "x/../y.txt")]
    [InlineData("x/../y.txt", "x/../y.txt")]
    [InlineData("a//b.txt", "a//b.txt|a/b.txt")]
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
    ///     Verifies that every entry a pattern matches in a zip archive can be sized and opened under the
    ///     name it is reported by, including an entry stored with backslashes or with <c>..</c> in its name.
    /// </summary>
    /// <remarks>
    ///     Changed by the FileScope switch (the same fix as the zip container): the previous engine
    ///     reported the cleaned name <c>y.txt</c> for the stored name <c>x/../y.txt</c>, and the lookup then
    ///     failed with an <see cref="IOException"/>.
    /// </remarks>
    [Fact]
    public void FileAssertFile_Run_GlobZipEntryWithDotDotAndBackslash_IsMatchedUnderStoredName()
    {
        // Arrange - a size limit makes Run ask the zip container for the size of every matched entry
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = "**", MaxSize = 0 });
        var context = new RecordingContext();
        using var container = CreateZipContainer(["x/../y.txt", "back\\slash.txt"]);

        // Act
        file.Run(context, container);

        // Assert - both entries were sized under their reported names and each is one byte, over the limit
        Assert.Equal(
            [
                "File 'test.zip > back/slash.txt' is 1 byte(s), which exceeds the maximum 0 bytes",
                "File 'test.zip > x/../y.txt' is 1 byte(s), which exceeds the maximum 0 bytes"
            ],
            context.Errors);
    }

    /// <summary>
    ///     Verifies that entries stored as <c>a/b.txt</c> and <c>a\b.txt</c> are two matches of the pattern
    ///     <c>a/b.txt</c>: each is sized as itself under its own display name, and the match count includes both.
    /// </summary>
    /// <remarks>
    ///     Changed since the first FileScope commit: the container used to keep only the first of two entries
    ///     whose names collapse to the same forward-slash name, so the second was neither counted nor checked.
    /// </remarks>
    [Fact]
    public void FileAssertFile_Run_GlobZipSlashAndBackslashVariants_BothMatchedAndSized()
    {
        // Arrange - the two entries have different sizes, so a lookup by name alone would show the same size twice
        var file = FileAssertFile.Create(
            new FileAssertFileData { Pattern = "a/b.txt", Count = 2, MaxSize = 0 });
        var context = new RecordingContext();
        using var container = new ZipFileContainer(
            new MemoryStream(BuildZip(("a/b.txt", new byte[] { 1 }), ("a\\b.txt", new byte[] { 1, 2 }))), "test.zip");

        // Act
        file.Run(context, container);

        // Assert - count 2 is met and each entry is measured as itself
        Assert.Equal(
            [
                "File 'test.zip > a/b.txt (occurrence 1 of 2)' is 1 byte(s), which exceeds the maximum 0 bytes",
                "File 'test.zip > a/b.txt (occurrence 2 of 2)' is 2 byte(s), which exceeds the maximum 0 bytes"
            ],
            context.Errors);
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
    ///     Verifies the glob semantics FileAssert documents for wildcards: <c>*</c> stays in one segment,
    ///     <c>**</c> spans folders, case is ignored, and dot-prefixed names are matched by wildcards.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobSemantics_WildcardsCaseAndDotNames_SelectExpectedFiles()
    {
        // Arrange - the shared tree holds a dot file, a dot folder, and nested folders
        var container = new ListContainer(TreeEntries);

        // Act
        var star = Match("*", container);
        var doubleStar = Match("**/*.TXT", container);
        var dotFolder = Match("**/.GIT/**", container);

        // Assert - one segment, any depth, case ignored, dot names matched
        Assert.Multiple(
            () => Assert.Equal(Expected(".hidden|a.md|a.txt|ab.txt|b.txt"), star),
            () => Assert.Equal(Expected(AllTxt), doubleStar),
            () => Assert.Equal(Expected(".git/config"), dotFolder));
    }

    /// <summary>
    ///     Verifies the glob semantics FileAssert documents for <c>?</c> and character classes, including
    ///     the bracket forms that select a literal <c>?</c> or <c>[</c>.
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobSemantics_QuestionMarkAndClasses_SelectExpectedFiles()
    {
        // Arrange
        var container = new ListContainer(SpecialEntries);

        // Act
        var question = Match("?.txt", container);
        var set = Match("[ab].txt", container);
        var negated = Match("[!a].txt", container);
        var literalQuestion = Match("[?].txt", container);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(Expected("?.txt|a.txt|b.txt"), question),
            () => Assert.Equal(Expected("a.txt|b.txt"), set),
            () => Assert.Equal(Expected("?.txt|b.txt"), negated),
            () => Assert.Equal(Expected("?.txt"), literalQuestion));
    }

    /// <summary>
    ///     Verifies that a pattern is relative to the container and cannot lexically leave it: a single
    ///     leading slash anchors the pattern at the container's own top level (it is not an absolute path),
    ///     and a pattern that climbs out of the container selects nothing. (This is about the pattern text
    ///     only; absolute and UNC forms are load errors, see
    ///     <see cref="FileAssertFile_Create_GlobAbsoluteOrUncPattern_ThrowsInvalidOperationException"/>;
    ///     links are followed, see <see cref="FileAssertFile_Run_GlobDirectory_LinkToOutsideTarget_IsFollowedAndRead"/>.)
    /// </summary>
    [Fact]
    public void FileAssertFile_Run_GlobSemantics_ContainerRelative_PatternsCannotLexicallyEscape()
    {
        // Arrange - a real directory with a file that the parent pattern names exactly
        using var scratch = ScratchDirectory.Create();
        WriteFiles(scratch, ["a.txt"]);
        using var container = new DirectoryFileContainer(scratch.Path);

        // Act
        var leadingSlash = Match("/a.txt", container);
        var parent = Match("../" + Path.GetFileName(scratch.Path) + "/a.txt", container);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["a.txt"], leadingSlash),
            () => Assert.Empty(parent));
    }

    /// <summary>
    ///     Verifies that a symbolic link or junction inside the base folder is followed like any other entry,
    ///     so a link to a file or folder outside the base folder makes that file visible: it is matched and
    ///     its content is read. This is by design (the configuration is written by the user, so the tool is
    ///     trusted); the pattern itself still cannot leave the folder.
    /// </summary>
    /// <param name="kind">The kind of link to create.</param>
    /// <param name="link">The link, relative to the base folder.</param>
    /// <param name="target">The target outside the base folder, relative to the scratch folder.</param>
    /// <param name="pattern">The pattern that selects the file through the link.</param>
    [Theory]
    [InlineData(LinkKind.SymbolicLinkFile, "secret-link.txt", "outside/secret.txt", "secret-link.txt")]
    [InlineData(LinkKind.Junction, "out-folder", "outside", "out-folder/secret.txt")]
    [InlineData(LinkKind.SymbolicLinkFolder, "out-folder", "outside", "out-folder/secret.txt")]
    public void FileAssertFile_Run_GlobDirectory_LinkToOutsideTarget_IsFollowedAndRead(
        LinkKind kind, string link, string target, string pattern)
    {
        // Arrange - the base folder holds only the link; the file it reaches lives beside the base folder
        using var scratch = ScratchDirectory.Create();
        scratch.WriteText("base/own.txt", "inside");
        scratch.WriteText("outside/secret.txt", "outside-secret");
        CreateLinkOrSkip(scratch, kind, "base/" + link, target);
        var basePath = scratch.PathOf("base");
        var file = FileAssertFile.Create(
            new FileAssertFileData
            {
                Pattern = pattern,
                Count = 1,
                Text = [new FileAssertRuleData { Contains = "outside-secret" }]
            });
        var context = new RecordingContext();
        using var container = new DirectoryFileContainer(basePath);

        // Act
        file.Run(context, container);

        // Assert - the file reached through the link is matched and read, and it is not under the base folder
        Assert.Empty(context.Errors);
        Assert.StartsWith("..", Path.GetRelativePath(basePath, scratch.PathOf("outside/secret.txt")));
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
    ///     Matches a pattern against the entry list that holds names with wildcard characters and asserts
    ///     the matched set (Arrange: the list; Act: run the pattern; Assert: compare with the expectation).
    /// </summary>
    /// <param name="pattern">The glob pattern.</param>
    /// <param name="expected">The expected matched entries joined with a vertical bar.</param>
    private static void AssertSpecialMatches(string pattern, string expected)
    {
        // Arrange - names that match only when a character is a wildcard, a class, or a literal
        var container = new ListContainer(SpecialEntries);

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
    ///     A context that records error messages, and apart from them the failures that FileAssert reports as
    ///     unexpected.
    /// </summary>
    private sealed class UnexpectedFailureContext : IContext
    {
        /// <summary>
        ///     Gets every error message written, including the unexpected failures.
        /// </summary>
        public List<string> Errors { get; } = [];

        /// <summary>
        ///     Gets the messages written through <see cref="IContext.WriteUnexpectedError"/>.
        /// </summary>
        public List<string> Unexpected { get; } = [];

        /// <inheritdoc/>
        public void WriteLine(string message)
        {
            // Informational output is not part of the check
        }

        /// <inheritdoc/>
        public void WriteError(string message) => Errors.Add(message);

        /// <inheritdoc/>
        public void WriteUnexpectedError(string message)
        {
            Unexpected.Add(message);
            Errors.Add(message);
        }

        /// <inheritdoc/>
        public void WriteWarning(string message)
        {
            // Warnings are not part of the check
        }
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
