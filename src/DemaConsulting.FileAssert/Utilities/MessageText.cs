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
using System.Text;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     Makes text that comes from a file under test (an archive entry name, a parser message, a document field)
///     safe to echo in a one-line message: control characters are escaped and the length is bounded.
/// </summary>
/// <remarks>
///     A message line is the unit of the log. Text that is not under the control of the tool (the name of an entry
///     in a downloaded archive, the message of a third-party parser that quotes the document) can contain a line
///     feed or a carriage return and forge a following log line, contain a bidirectional control that reorders what
///     the reader sees, or simply be very long. Every message that echoes such text passes it through this class.
///     <para>
///         <see cref="Escape"/> never changes the meaning of the text beyond its control and invisible characters
///         and never shortens it; <see cref="Sanitize"/> escapes and then bounds the result, so the output length is
///         bounded by the limit plus the three characters of the ellipsis, whatever the input. Escaping happens before
///         the cut and a cut never falls inside an escape sequence or a surrogate pair.
///     </para>
///     <para>
///         The characters that are escaped are the controls, the line and paragraph separators, the lone surrogates,
///         the noncharacters U+FFFE and U+FFFF, and every character of the Unicode category Format (Cf): the
///         bidirectional controls, the zero-width joiners and spaces, the soft hyphen, the byte order mark, the tag
///         characters, and the like. They either reorder or hide text. Characters that are visible or that only take
///         space (the no-break space, combining marks, variation selectors) are kept. The price is that a
///         legitimate zero-width joiner, as in an emoji sequence or a Persian name, is shown as <c>\u200D</c>; it is
///         never stripped.
///     </para>
///     <para>
///         The backslash is not escaped, so Windows paths stay readable. The output is therefore not a reversible
///         encoding: a literal <c>\n</c> in the text and an escaped line feed look the same. The goal is that no text
///         can forge a line or disguise itself, not that the original can be recovered.
///     </para>
///     All methods are pure functions and safe for concurrent use.
/// </remarks>
internal static class MessageText
{
    /// <summary>
    ///     The length bound for names echoed in a message: a field name, a key, an entry name.
    /// </summary>
    internal const int MaxNameLength = 80;

    /// <summary>
    ///     The length bound for exception or issue text echoed in a message.
    /// </summary>
    internal const int MaxTextLength = 200;

    /// <summary>
    ///     The length bound for a file path echoed in a message: a configuration file, a log file, a directory entry.
    /// </summary>
    internal const int MaxPathLength = 512;

    /// <summary>
    ///     The number of items a message lists before it summarizes the rest as "and N more".
    /// </summary>
    internal const int MaxListedItems = 5;

    /// <summary>
    ///     The text that marks a shortened value.
    /// </summary>
    private const string Ellipsis = "...";

    /// <summary>
    ///     Escapes the characters of a text that could forge or disguise a message line, without shortening it.
    /// </summary>
    /// <param name="text">The text to escape, or null.</param>
    /// <remarks>
    ///     The result is as long as the escaped text: a caller that echoes text of unknown length uses <see cref="Sanitize"/>.
    ///     A backslash is kept as it is, so the result is not a reversible encoding (a literal <c>\n</c> and an
    ///     escaped line feed look the same).
    /// </remarks>
    /// <returns>
    ///     The text with the carriage return, line feed, and tab written as <c>\r</c>, <c>\n</c>, and <c>\t</c>; every
    ///     other control, line or paragraph separator, format character (such as a bidirectional control, a
    ///     zero-width character, or the byte order mark), noncharacter U+FFFE or U+FFFF, and lone surrogate written as
    ///     <c>\uXXXX</c>; every supplementary format character (such as a tag character) written as
    ///     <c>\U</c> followed by eight hex digits; an empty string for null.
    /// </returns>
    internal static string Escape(string? text)
    {
        return Render(text, int.MaxValue);
    }

    /// <summary>
    ///     Escapes a text and bounds its length, so that the result is safe to echo in a one-line message.
    /// </summary>
    /// <param name="text">The text to sanitize, or null.</param>
    /// <param name="maxLength">The length bound of the escaped text; defaults to <see cref="MaxTextLength"/>.</param>
    /// <returns>
    ///     The escaped text when it fits in <paramref name="maxLength"/> characters; otherwise the longest prefix of
    ///     whole units (characters, surrogate pairs, and escape sequences) of the escaped text that fits, followed by
    ///     <c>...</c>, so <c>ab\nc</c> with a limit of 3 gives <c>ab...</c>. An empty string for null.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength"/> is negative.</exception>
    internal static string Sanitize(string? text, int maxLength = MaxTextLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        return Render(text, maxLength);
    }

    /// <summary>
    ///     Describes a list of texts in one line: the first few, each sanitized, and a count of the rest.
    /// </summary>
    /// <param name="items">The texts to list.</param>
    /// <param name="maxItems">The number of items listed before the rest is counted; defaults to <see cref="MaxListedItems"/>.</param>
    /// <param name="maxLength">The length bound of each listed item; defaults to <see cref="MaxTextLength"/>.</param>
    /// <returns>
    ///     The listed items joined by <c>; </c>, followed by <c>; and N more</c> when the list holds more items than
    ///     <paramref name="maxItems"/>, with N written as plain decimal digits without grouping, whatever the culture;
    ///     an empty string for an empty list. With <paramref name="maxItems"/> of zero nothing is listed and the
    ///     result is <c>and N more</c> alone, without a leading <c>; </c>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxItems"/> or <paramref name="maxLength"/> is negative.</exception>
    internal static string DescribeList(
        IReadOnlyList<string> items,
        int maxItems = MaxListedItems,
        int maxLength = MaxTextLength)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(maxItems);
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);

        // List the first items, each bounded
        var listed = Math.Min(items.Count, maxItems);
        var parts = new List<string>(listed + 1);
        for (var i = 0; i < listed; i++)
        {
            parts.Add(Render(items[i], maxLength));
        }

        // Count the items that are not listed
        var remaining = items.Count - listed;
        if (remaining > 0)
        {
            parts.Add("and " + remaining.ToString(CultureInfo.InvariantCulture) + " more");
        }

        return string.Join("; ", parts);
    }

    /// <summary>
    ///     Escapes a text and cuts the escaped result at a length bound, never inside an escape sequence or a pair.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <param name="maxLength">The length bound of the escaped text.</param>
    /// <returns>The escaped text, followed by an ellipsis when it was cut.</returns>
    private static string Render(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        // Append one unit at a time (a character, a surrogate pair, or an escape sequence) and stop at the first
        // unit that does not fit, so the work is bounded by the limit and never splits a unit
        var builder = new StringBuilder(Math.Min(text.Length, maxLength) + Ellipsis.Length);
        var index = 0;
        while (index < text.Length)
        {
            var before = builder.Length;
            var consumed = AppendUnit(builder, text, index);
            if (builder.Length > maxLength)
            {
                builder.Length = before;
                builder.Append(Ellipsis);
                break;
            }

            index += consumed;
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Appends the escaped form of the unit that starts at an index.
    /// </summary>
    /// <param name="builder">The builder to append to.</param>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the unit; must be inside the text.</param>
    /// <returns>The number of characters of the text that the unit consumed (one or two).</returns>
    private static int AppendUnit(StringBuilder builder, string text, int index)
    {
        var c = text[index];

        // A valid surrogate pair is kept as it is, unless it is an invisible format character (a tag character)
        if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            AppendPair(builder, c, text[index + 1]);
            return 2;
        }

        // The three common controls get their familiar escapes
        switch (c)
        {
            case '\r':
                builder.Append("\\r");
                return 1;
            case '\n':
                builder.Append("\\n");
                return 1;
            case '\t':
                builder.Append("\\t");
                return 1;
        }

        // Every other control, invisible formatting character, or lone surrogate is written as its code
        if (NeedsCodeEscape(c))
        {
            builder.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            return 1;
        }

        builder.Append(c);
        return 1;
    }

    /// <summary>
    ///     Appends a valid surrogate pair as it is, or as <c>\U</c> followed by eight hex digits when it is a format character.
    /// </summary>
    /// <param name="builder">The builder to append to.</param>
    /// <param name="high">The high surrogate.</param>
    /// <param name="low">The low surrogate that follows it.</param>
    private static void AppendPair(StringBuilder builder, char high, char low)
    {
        var rune = new Rune(high, low);
        if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format)
        {
            builder.Append("\\U").Append(rune.Value.ToString("X8", CultureInfo.InvariantCulture));
            return;
        }

        builder.Append(high).Append(low);
    }

    /// <summary>
    ///     Tells whether a character must be written as a <c>\uXXXX</c> code.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for controls, separators, format characters, noncharacters, and lone surrogates.</returns>
    private static bool NeedsCodeEscape(char c)
    {
        // Controls (C0, DEL, C1) and surrogates (a valid pair was consumed before this point)
        if (char.IsControl(c) || char.IsSurrogate(c))
        {
            return true;
        }

        return IsInvisibleFormatting(c);
    }

    /// <summary>
    ///     Tells whether a character is a line or paragraph separator, one of the noncharacters U+FFFE and U+FFFF, or a
    ///     format character (Unicode category Cf).
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>
    ///     True for U+2028, U+2029, U+FFFE, U+FFFF, and every character of the category Format, which includes the
    ///     bidirectional controls, the zero-width characters, the soft hyphen, and the byte order mark.
    /// </returns>
    private static bool IsInvisibleFormatting(char c)
    {
        return c switch
        {
            '\u2028' or '\u2029' or (char)65534 or (char)65535 => true,
            _ => CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format
        };
    }
}
