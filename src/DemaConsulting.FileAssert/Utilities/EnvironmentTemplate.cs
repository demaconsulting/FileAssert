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

using System.Text;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     A text value that may contain <c>${NAME}</c> environment variable references, parsed once and
///     resolved on demand against a variable lookup.
/// </summary>
/// <remarks>
///     <para>
///         The unit exists so that a secret (such as a PDF password) can be kept out of a configuration file
///         and supplied by the environment, for example from a continuous integration secret. Parsing and
///         resolving are separate steps: the syntax is a static property of the text and is checked when the
///         configuration is loaded, while whether a variable is defined depends on the environment and is
///         checked only when the value is needed.
///     </para>
///     <para>
///         The text is scanned once from left to right. <c>$${</c> is the literal text <c>${</c>;
///         <c>${NAME}</c> is replaced by the value of the variable <c>NAME</c> (letters, digits, and
///         underscores, not starting with a digit); every other <c>$</c> is literal. A substituted value is
///         never scanned again, so a value that itself contains reference syntax cannot trigger further
///         substitution.
///     </para>
///     <para>
///         The text may be a secret, so nothing this type reports (exception messages, <see cref="ToString"/>)
///         contains the text or a resolved value. An instance is immutable and safe for concurrent use.
///     </para>
/// </remarks>
internal sealed class EnvironmentTemplate
{
    /// <summary>
    ///     One piece of a parsed template: either literal text or a reference to a variable.
    /// </summary>
    /// <param name="Text">The literal text when <paramref name="Variable"/> is null; otherwise unused.</param>
    /// <param name="Variable">The name of the referenced variable, or null for a literal piece.</param>
    private readonly record struct Segment(string Text, string? Variable);

    /// <summary>The parsed pieces of the template, in order.</summary>
    private readonly List<Segment> _segments;

    /// <summary>
    ///     Initializes a new instance of the <see cref="EnvironmentTemplate"/> class.
    /// </summary>
    /// <param name="segments">The parsed pieces of the template.</param>
    private EnvironmentTemplate(List<Segment> segments)
    {
        _segments = segments;
    }

    /// <summary>
    ///     Parses text that may contain environment variable references, rejecting a malformed reference.
    /// </summary>
    /// <remarks>
    ///     No variable is read here, so parsing is deterministic and safe to do when the configuration is
    ///     loaded. The exception message names the kind of problem only: it never contains the text, because
    ///     the text may be a secret, nor the offending characters.
    /// </remarks>
    /// <param name="text">The text to parse. May be empty. Must not be null.</param>
    /// <returns>The parsed template.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">
    ///     Thrown when a reference is malformed: <c>${</c> without a closing <c>}</c>, an empty name, or a
    ///     character that is not allowed in a name (including a leading digit).
    /// </exception>
    internal static EnvironmentTemplate Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var segments = new List<Segment>();
        var literal = new StringBuilder();
        var i = 0;
        while (i < text.Length)
        {
            // Anything other than a dollar sign is literal text
            if (text[i] != '$')
            {
                literal.Append(text[i]);
                i++;
                continue;
            }

            // "$${" is the escape for a literal "${"; the braces are not interpreted
            if (string.CompareOrdinal(text, i, "$${", 0, 3) == 0)
            {
                literal.Append("${");
                i += 3;
                continue;
            }

            // A dollar sign not followed by "{" is literal
            if (i + 1 >= text.Length || text[i + 1] != '{')
            {
                literal.Append('$');
                i++;
                continue;
            }

            // "${" opens a reference: read the name, then require the closing brace
            var nameStart = i + 2;
            var end = nameStart;
            while (end < text.Length && IsNameCharacter(text[end], end == nameStart))
            {
                end++;
            }

            if (end >= text.Length)
            {
                throw new FormatException("Environment variable reference is unterminated; '${' has no closing '}'");
            }

            if (text[end] != '}')
            {
                throw new FormatException(
                    end == nameStart
                        ? "Environment variable reference has an invalid variable name"
                        : "Environment variable reference contains an invalid character in a variable name");
            }

            if (end == nameStart)
            {
                throw new FormatException("Environment variable reference has an empty variable name");
            }

            // Close the literal run collected so far and record the reference
            if (literal.Length > 0)
            {
                segments.Add(new Segment(literal.ToString(), null));
                literal.Clear();
            }

            segments.Add(new Segment(string.Empty, text[nameStart..end]));
            i = end + 1;
        }

        if (literal.Length > 0)
        {
            segments.Add(new Segment(literal.ToString(), null));
        }

        return new EnvironmentTemplate(segments);
    }

    /// <summary>
    ///     Resolves the template against a variable lookup.
    /// </summary>
    /// <remarks>
    ///     Variables are looked up in order and resolution stops at the first one that is not defined, so
    ///     the caller can name it. A variable that is defined but empty is substituted as the empty string.
    ///     No exception message or return value other than <paramref name="value"/> carries resolved text.
    /// </remarks>
    /// <param name="lookup">
    ///     Returns the value of the named variable, or null when it is not defined. Must not be null.
    /// </param>
    /// <param name="value">The resolved text, or an empty string when a variable is not defined.</param>
    /// <param name="undefinedName">The name of the first variable that is not defined, or null on success.</param>
    /// <returns>True when every referenced variable is defined; otherwise false.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="lookup"/> is null.</exception>
    internal bool TryResolve(Func<string, string?> lookup, out string value, out string? undefinedName)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        var result = new StringBuilder();
        foreach (var segment in _segments)
        {
            // Literal pieces are copied unchanged
            if (segment.Variable == null)
            {
                result.Append(segment.Text);
                continue;
            }

            // A reference that is not defined stops resolution and reports its name only
            var variableValue = lookup(segment.Variable);
            if (variableValue == null)
            {
                value = string.Empty;
                undefinedName = segment.Variable;
                return false;
            }

            result.Append(variableValue);
        }

        value = result.ToString();
        undefinedName = null;
        return true;
    }

    /// <summary>
    ///     Returns a fixed placeholder, so the template text (which may be a secret) is never exposed by
    ///     logging, string interpolation, or a debugger display.
    /// </summary>
    /// <returns>The fixed placeholder text.</returns>
    public override string ToString() => "[environment template]";

    /// <summary>
    ///     Determines whether a character may appear in a variable name.
    /// </summary>
    /// <param name="c">The character to test.</param>
    /// <param name="isFirst">True when the character is the first of the name, where digits are not allowed.</param>
    /// <returns>True when the character is allowed at that position.</returns>
    private static bool IsNameCharacter(char c, bool isFirst)
    {
        return c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or '_' || (!isFirst && c is >= '0' and <= '9');
    }
}
