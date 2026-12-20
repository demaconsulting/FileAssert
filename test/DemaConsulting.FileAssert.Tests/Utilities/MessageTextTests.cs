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

using System.Globalization;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests.Utilities;

/// <summary>
///     Unit tests for the <see cref="MessageText"/> class that makes text from a file under test safe to echo in a
///     one-line message.
/// </summary>
[Collection("Sequential")]
public sealed class MessageTextTests
{
    /// <summary>
    ///     Verifies that a null or empty text escapes to an empty string.
    /// </summary>
    [Fact]
    public void MessageText_Escape_NullOrEmpty_ReturnsEmpty()
    {
        // Arrange / Act / Assert
        Assert.Equal(string.Empty, MessageText.Escape(null));
        Assert.Equal(string.Empty, MessageText.Escape(string.Empty));
    }

    /// <summary>
    ///     Verifies that text without special characters, including a valid surrogate pair, is returned unchanged.
    /// </summary>
    [Fact]
    public void MessageText_Escape_PlainTextAndSurrogatePair_IsUnchanged()
    {
        // Arrange - ordinary text, a backslash, a non-ASCII letter, and an emoji (a valid surrogate pair)
        const string Text = "name \\ caf\u00E9 \U0001F600 done";

        // Act
        var escaped = MessageText.Escape(Text);

        // Assert
        Assert.Equal(Text, escaped);
    }

    /// <summary>
    ///     Verifies that the carriage return, line feed, and tab use their two-character escapes.
    /// </summary>
    [Fact]
    public void MessageText_Escape_CarriageReturnLineFeedTab_UsesShortEscapes()
    {
        // Arrange / Act
        var escaped = MessageText.Escape("a\r\nb\tc\nd");

        // Assert
        Assert.Equal("a\\r\\nb\\tc\\nd", escaped);
    }

    /// <summary>
    ///     Verifies that the other control characters (C0, DEL, and C1) are written as <c>\uXXXX</c>.
    /// </summary>
    /// <param name="character">The control character.</param>
    /// <param name="expected">The expected escape.</param>
    [Theory]
    [InlineData('\u0000', "\\u0000")]
    [InlineData('\u001B', "\\u001B")]
    [InlineData('\u007F', "\\u007F")]
    [InlineData('\u0085', "\\u0085")]
    [InlineData('\u009F', "\\u009F")]
    public void MessageText_Escape_OtherControlCharacters_UsesUnicodeEscapes(char character, string expected)
    {
        // Arrange / Act
        var escaped = MessageText.Escape("a" + character + "b");

        // Assert
        Assert.Equal("a" + expected + "b", escaped);
    }

    /// <summary>
    ///     Verifies that line and paragraph separators, bidirectional controls, and the byte order mark are written as
    ///     <c>\uXXXX</c>.
    /// </summary>
    /// <param name="code">The code point of the character.</param>
    [Theory]
    [InlineData(0x2028)]
    [InlineData(0x2029)]
    [InlineData(0x061C)]
    [InlineData(0x200E)]
    [InlineData(0x200F)]
    [InlineData(0x202A)]
    [InlineData(0x202E)]
    [InlineData(0x2066)]
    [InlineData(0x2069)]
    [InlineData(0xFEFF)]
    public void MessageText_Escape_SeparatorsAndBidiControls_UsesUnicodeEscapes(int code)
    {
        // Arrange - the character built from its code point
        var character = (char)code;

        // Act
        var escaped = MessageText.Escape($"<{character}>");

        // Assert
        Assert.Equal($"<\\u{code:X4}>", escaped);
    }

    /// <summary>
    ///     Verifies that the characters next to the escaped ranges are not escaped.
    /// </summary>
    [Fact]
    public void MessageText_Escape_CharactersAdjacentToEscapedRanges_AreKept()
    {
        // Arrange - U+0020 (space), U+00A0, U+2027, U+202F, U+2065 are all outside the escaped sets (none is a
        // format character); U+206A is a format character and is escaped, see the invisible format character test
        const string Text = " \u00A0\u2027\u202F\u2065";

        // Act
        var escaped = MessageText.Escape(Text);

        // Assert
        Assert.Equal(Text, escaped);
    }

    /// <summary>
    ///     Verifies that the invisible format characters (Unicode category Cf) of the basic plane, and the
    ///     noncharacters U+FFFE and U+FFFF, are written as <c>\uXXXX</c>, whatever their position in the text.
    /// </summary>
    /// <param name="code">The code point of the character.</param>
    [Theory]
    [InlineData(0x00AD)]
    [InlineData(0x180E)]
    [InlineData(0x200B)]
    [InlineData(0x200C)]
    [InlineData(0x200D)]
    [InlineData(0x2060)]
    [InlineData(0x2064)]
    [InlineData(0x206A)]
    [InlineData(0x206F)]
    [InlineData(0xFEFF)]
    [InlineData(0xFFF9)]
    [InlineData(0xFFFB)]
    [InlineData(0xFFFE)]
    [InlineData(0xFFFF)]
    public void MessageText_Escape_InvisibleFormatCharacters_UsesUnicodeEscapes(int code)
    {
        // Arrange - the character built from its code point, in the middle of a word
        var character = (char)code;

        // Act
        var escaped = MessageText.Escape($"pay{character}load");

        // Assert - the character is visible as its code and no raw character is left
        Assert.Equal($"pay\\u{code:X4}load", escaped);
        Assert.DoesNotContain(character, escaped);
    }

    /// <summary>
    ///     Verifies that the tag characters (supplementary format characters, which can hide text) are written as
    ///     <c>\U</c> followed by eight hex digits, and that the bound counts the ten characters of the escape.
    /// </summary>
    /// <param name="code">The code point of the tag character.</param>
    /// <param name="expected">The expected escape.</param>
    [Theory]
    [InlineData(0xE0001, "\\U000E0001")]
    [InlineData(0xE0041, "\\U000E0041")]
    [InlineData(0xE007F, "\\U000E007F")]
    public void MessageText_Escape_TagCharacters_UsesSupplementaryEscape(int code, string expected)
    {
        // Arrange - the tag character as a surrogate pair between two letters
        var tag = char.ConvertFromUtf32(code);

        // Act
        var escaped = MessageText.Escape($"a{tag}b");

        // Assert
        Assert.Equal($"a{expected}b", escaped);
        Assert.Equal(12, escaped.Length);
    }

    /// <summary>
    ///     Verifies that a plain emoji (a surrogate pair that is not a format character) is kept, while the
    ///     zero-width joiner of an emoji sequence is escaped.
    /// </summary>
    [Fact]
    public void MessageText_Escape_EmojiWithoutFormatCharacters_IsUnchanged()
    {
        // Arrange - two emoji side by side, then the same two joined by a zero-width joiner
        const string Plain = "\U0001F468\U0001F469";
        const string Joined = "\U0001F468\u200D\U0001F469";

        // Act
        var plain = MessageText.Escape(Plain);
        var joined = MessageText.Escape(Joined);

        // Assert - the emoji stay and only the joiner is made visible
        Assert.Equal(Plain, plain);
        Assert.Equal("\U0001F468\\u200D\U0001F469", joined);
    }

    /// <summary>
    ///     Verifies that a lone high surrogate and a lone low surrogate are written as <c>\uXXXX</c>, while a valid
    ///     pair next to them is kept.
    /// </summary>
    [Fact]
    public void MessageText_Escape_LoneSurrogates_UsesUnicodeEscapes()
    {
        // Arrange - a lone high at the end, a lone low at the start, a pair in the middle, a high before a letter
        var text = "\uDC00" + "\U0001F600" + "\uD83D" + "x" + "\uD83D";

        // Act
        var escaped = MessageText.Escape(text);

        // Assert
        Assert.Equal("\\uDC00" + "\U0001F600" + "\\uD83D" + "x" + "\\uD83D", escaped);
    }

    /// <summary>
    ///     Verifies that escaping never shortens a long text.
    /// </summary>
    [Fact]
    public void MessageText_Escape_LongText_IsNotShortened()
    {
        // Arrange
        var text = new string('a', 10_000);

        // Act
        var escaped = MessageText.Escape(text);

        // Assert
        Assert.Equal(text, escaped);
    }

    /// <summary>
    ///     Verifies that a text that tries to forge a further log line stays on one line.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_LineFeedInjection_StaysOneLine()
    {
        // Arrange - a hostile name that tries to start a new, forged message
        const string Hostile = "evil.txt\r\nFile 'safe.txt' passed\u2028and\u0085more";

        // Act
        var sanitized = MessageText.Sanitize(Hostile);

        // Assert
        Assert.Equal("evil.txt\\r\\nFile 'safe.txt' passed\\u2028and\\u0085more", sanitized);
        Assert.DoesNotContain('\r', sanitized);
        Assert.DoesNotContain('\n', sanitized);
        Assert.DoesNotContain('\u2028', sanitized);
        Assert.DoesNotContain('\u0085', sanitized);
    }

    /// <summary>
    ///     Verifies that a null text sanitizes to an empty string.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_Null_ReturnsEmpty()
    {
        // Arrange / Act / Assert
        Assert.Equal(string.Empty, MessageText.Sanitize(null));
        Assert.Equal(string.Empty, MessageText.Sanitize(null, 10));
    }

    /// <summary>
    ///     Verifies that a text exactly as long as the limit is unchanged, and one character more is cut with an ellipsis.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_BoundaryAtMaxLength_CutsOnlyWhenOver()
    {
        // Arrange / Act
        var atLimit = MessageText.Sanitize("0123456789", 10);
        var overLimit = MessageText.Sanitize("0123456789A", 10);

        // Assert
        Assert.Equal("0123456789", atLimit);
        Assert.Equal("0123456789...", overLimit);
    }

    /// <summary>
    ///     Verifies that the four bounds have their documented values.
    /// </summary>
    [Fact]
    public void MessageText_Constants_HaveDocumentedValues()
    {
        // Arrange / Act / Assert
        Assert.Multiple(
            () => Assert.Equal(80, MessageText.MaxNameLength),
            () => Assert.Equal(200, MessageText.MaxTextLength),
            () => Assert.Equal(512, MessageText.MaxPathLength),
            () => Assert.Equal(5, MessageText.MaxListedItems));
    }

    /// <summary>
    ///     Verifies that the default bound is <see cref="MessageText.MaxTextLength"/> characters and that the bounds
    ///     have their documented values.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_DefaultLength_IsMaxTextLength()
    {
        // Arrange
        var text = new string('x', MessageText.MaxTextLength + 1);

        // Act
        var sanitized = MessageText.Sanitize(text);

        // Assert
        Assert.Equal(80, MessageText.MaxNameLength);
        Assert.Equal(200, MessageText.MaxTextLength);
        Assert.Equal(5, MessageText.MaxListedItems);
        Assert.Equal(new string('x', MessageText.MaxTextLength) + "...", sanitized);
    }

    /// <summary>
    ///     Verifies that the limit applies to the escaped text, and that a cut never falls inside an escape sequence.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_EscapeAtBoundary_IsNotSplit()
    {
        // Arrange - "ab" plus a line feed: the escape needs two characters, so with a limit of three it does not fit
        const string Text = "ab\nc";

        // Act
        var cutBefore = MessageText.Sanitize(Text, 3);
        var fits = MessageText.Sanitize(Text, 4);
        var cutAfter = MessageText.Sanitize(Text, 5);

        // Assert
        Assert.Equal("ab...", cutBefore);
        Assert.Equal("ab\\n...", fits);
        Assert.Equal("ab\\nc", cutAfter);
    }

    /// <summary>
    ///     Verifies that a cut never falls inside a surrogate pair.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_SurrogatePairAtBoundary_IsNotSplit()
    {
        // Arrange - "a" plus an emoji (two characters) plus "b"
        const string Text = "a\U0001F600b";

        // Act
        var cutInsidePair = MessageText.Sanitize(Text, 2);
        var keepsPair = MessageText.Sanitize(Text, 3);

        // Assert
        Assert.Equal("a...", cutInsidePair);
        Assert.Equal("a\U0001F600...", keepsPair);
    }

    /// <summary>
    ///     Verifies that a cut never falls inside the ten-character escape of a supplementary format character.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_SupplementaryEscapeAtBoundary_IsNotSplit()
    {
        // Arrange - "a", the tag character U+E0041 (escaped to ten characters), and "b"
        var text = "a" + char.ConvertFromUtf32(0xE0041) + "b";

        // Act
        var tooSmall = MessageText.Sanitize(text, 10);
        var fits = MessageText.Sanitize(text, 11);

        // Assert - the escape is kept whole or left out whole
        Assert.Equal("a...", tooSmall);
        Assert.Equal("a\\U000E0041...", fits);
    }

    /// <summary>
    ///     Verifies that a zero limit leaves only the ellipsis for a non-empty text.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_ZeroLength_ReturnsEllipsisOnly()
    {
        // Arrange / Act / Assert
        Assert.Equal("...", MessageText.Sanitize("abc", 0));
        Assert.Equal(string.Empty, MessageText.Sanitize(string.Empty, 0));
    }

    /// <summary>
    ///     Verifies that the output for a very large hostile text is bounded by the limit and the ellipsis.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_HugeHostileText_OutputIsBounded()
    {
        // Arrange - one million line feeds, each of which escapes to two characters
        var text = new string('\n', 1_000_000);

        // Act
        var sanitized = MessageText.Sanitize(text, 50);

        // Assert - 25 escapes fit exactly, then the ellipsis
        Assert.Equal(50 + 3, sanitized.Length);
        Assert.EndsWith("...", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', sanitized);
    }

    /// <summary>
    ///     Verifies that a negative limit is rejected.
    /// </summary>
    [Fact]
    public void MessageText_Sanitize_NegativeLength_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => MessageText.Sanitize("abc", -1));
    }

    /// <summary>
    ///     Verifies that an empty list describes as an empty string and a list of one item as that item.
    /// </summary>
    [Fact]
    public void MessageText_DescribeList_EmptyAndSingleItem_ListsWithoutSeparator()
    {
        // Arrange / Act / Assert
        Assert.Equal(string.Empty, MessageText.DescribeList([]));
        Assert.Equal("only", MessageText.DescribeList(["only"]));
    }

    /// <summary>
    ///     Verifies that a list of exactly the maximum number of items lists them all without a count.
    /// </summary>
    [Fact]
    public void MessageText_DescribeList_ExactlyMaxItems_ListsAllWithoutCount()
    {
        // Arrange
        string[] items = ["a", "b", "c", "d", "e"];

        // Act
        var described = MessageText.DescribeList(items);

        // Assert
        Assert.Equal("a; b; c; d; e", described);
    }

    /// <summary>
    ///     Verifies that a list of one item more than the maximum counts the remaining item.
    /// </summary>
    [Fact]
    public void MessageText_DescribeList_OneMoreThanMax_CountsTheRest()
    {
        // Arrange
        string[] items = ["a", "b", "c", "d", "e", "f"];

        // Act
        var described = MessageText.DescribeList(items);

        // Assert
        Assert.Equal("a; b; c; d; e; and 1 more", described);
    }

    /// <summary>
    ///     Verifies that a maximum of zero lists nothing and gives only the count, without a leading separator.
    /// </summary>
    [Fact]
    public void MessageText_DescribeList_ZeroMaxItems_ReturnsOnlyCount()
    {
        // Arrange / Act
        var described = MessageText.DescribeList(["a", "b", "c"], 0);
        var empty = MessageText.DescribeList([], 0);

        // Assert
        Assert.Equal("and 3 more", described);
        Assert.Equal(string.Empty, empty);
    }

    /// <summary>
    ///     Verifies that the count of a long list is written as plain decimal digits without grouping, whatever the
    ///     current culture.
    /// </summary>
    [Fact]
    public void MessageText_DescribeList_ManyItems_CountIsPlainDigitsInEveryCulture()
    {
        // Arrange - a culture other than the invariant one as the current culture
        var original = CultureInfo.CurrentCulture;
        var items = Enumerable.Range(0, 12_345).Select(i => "i" + i).ToArray();

        // Act
        string described;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            described = MessageText.DescribeList(items);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        // Assert
        Assert.Equal("i0; i1; i2; i3; i4; and 12340 more", described);
    }

    /// <summary>
    ///     Verifies that every listed item is sanitized and bounded, and that the limits can be changed.
    /// </summary>
    [Fact]
    public void MessageText_DescribeList_HostileItemsAndCustomLimits_AreSanitizedAndBounded()
    {
        // Arrange
        string[] items = ["one\nforged", "second-item", "three"];

        // Act
        var described = MessageText.DescribeList(items, 2, 6);

        // Assert - two items listed, each escaped and cut at six characters, and one counted
        Assert.Equal("one\\nf...; second...; and 1 more", described);
    }

    /// <summary>
    ///     Verifies that a null list is rejected and that negative limits are rejected.
    /// </summary>
    [Fact]
    public void MessageText_DescribeList_InvalidArguments_Throw()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentNullException>(() => MessageText.DescribeList(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => MessageText.DescribeList(["a"], -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MessageText.DescribeList(["a"], 1, -1));
    }
}
