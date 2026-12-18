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
///     Unit tests for the <see cref="EnvironmentTemplate"/> class.
/// </summary>
[Collection("Sequential")]
public sealed class EnvironmentTemplateTests
{
    /// <summary>
    ///     Creates a lookup over a fixed set of variables.
    /// </summary>
    /// <param name="variables">The defined variables as name/value pairs.</param>
    /// <returns>A lookup that returns null for a name that is not defined.</returns>
    private static Func<string, string?> LookupOf(params (string Name, string Value)[] variables)
    {
        var map = variables.ToDictionary(v => v.Name, v => v.Value);
        return name => map.GetValueOrDefault(name);
    }

    /// <summary>
    ///     Verifies that text without any reference is returned unchanged and the lookup is not used.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_LiteralText_ReturnsTextUnchanged()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("plain text with spaces & symbols !#%");

        // Act
        var resolved = template.TryResolve(_ => throw new InvalidOperationException("Unexpected lookup"),
            out var value, out var undefinedName);

        // Assert
        Assert.True(resolved);
        Assert.Equal("plain text with spaces & symbols !#%", value);
        Assert.Null(undefinedName);
    }

    /// <summary>
    ///     Verifies that a reference that is the whole text is replaced by the value.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_SingleReference_ReturnsValue()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("${MY_VAR}");

        // Act
        var resolved = template.TryResolve(LookupOf(("MY_VAR", "value-1")), out var value, out var undefinedName);

        // Assert
        Assert.True(resolved);
        Assert.Equal("value-1", value);
        Assert.Null(undefinedName);
    }

    /// <summary>
    ///     Verifies that text around a reference is kept.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_ReferenceInsideText_ReturnsSubstitutedText()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("before-${MY_VAR}-after");

        // Act
        var resolved = template.TryResolve(LookupOf(("MY_VAR", "mid")), out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal("before-mid-after", value);
    }

    /// <summary>
    ///     Verifies that every reference in the text is substituted, including a repeated one.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_MultipleReferences_ReturnsAllSubstituted()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("${A}:${B}:${A}");

        // Act
        var resolved = template.TryResolve(LookupOf(("A", "1"), ("B", "2")), out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal("1:2:1", value);
    }

    /// <summary>
    ///     Verifies that a value containing reference syntax is not scanned again.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_ValueContainsReferenceSyntax_NotScannedAgain()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("${A}");

        // Act - the value looks like a reference to B, which must not be resolved
        var resolved = template.TryResolve(
            LookupOf(("A", "${B}"), ("B", "should-not-appear")),
            out var value,
            out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal("${B}", value);
    }

    /// <summary>
    ///     Verifies that a variable defined as empty is substituted as the empty string.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_EmptyValue_ReturnsEmpty()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("a${E}b");

        // Act
        var resolved = template.TryResolve(LookupOf(("E", string.Empty)), out var value, out var undefinedName);

        // Assert
        Assert.True(resolved);
        Assert.Equal("ab", value);
        Assert.Null(undefinedName);
    }

    /// <summary>
    ///     Verifies that an empty text resolves to an empty value.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_EmptyText_ReturnsEmpty()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse(string.Empty);

        // Act
        var resolved = template.TryResolve(_ => null, out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal(string.Empty, value);
    }

    /// <summary>
    ///     Verifies that a dollar sign that does not start a reference is literal text.
    /// </summary>
    [Theory]
    [InlineData("$")]
    [InlineData("cost $5")]
    [InlineData("$$")]
    [InlineData("a$")]
    [InlineData("$VAR")]
    [InlineData("}{")]
    public void EnvironmentTemplate_TryResolve_LoneDollarSigns_AreLiteral(string text)
    {
        // Arrange
        var template = EnvironmentTemplate.Parse(text);

        // Act
        var resolved = template.TryResolve(_ => null, out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal(text, value);
    }

    /// <summary>
    ///     Verifies that the escape sequence is the literal text of a dollar and brace, and the lookup is not used.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_EscapedReference_ReturnsLiteralDollarBrace()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("a$${NOT_A_VAR}b");

        // Act
        var resolved = template.TryResolve(_ => throw new InvalidOperationException("Unexpected lookup"),
            out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal("a${NOT_A_VAR}b", value);
    }

    /// <summary>
    ///     Verifies that an escape followed by a real reference resolves only the reference.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_EscapedThenReference_ResolvesOnlyTheReference()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("$${A}${B}");

        // Act
        var resolved = template.TryResolve(LookupOf(("B", "bee")), out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal("${A}bee", value);
    }

    /// <summary>
    ///     Verifies that the scan is left to right: in three dollar signs and a brace, the first is literal and
    ///     the last two with the brace are the escape, so no variable is referenced.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_TripleDollarBrace_FirstDollarLiteralThenEscape()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("$$${A}");

        // Act
        var resolved = template.TryResolve(_ => throw new InvalidOperationException("Unexpected lookup"),
            out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal("$${A}", value);
    }

    /// <summary>
    ///     Verifies that names made of letters, digits, and underscores, not starting with a digit, are accepted.
    /// </summary>
    /// <param name="name">The variable name.</param>
    [Theory]
    [InlineData("A")]
    [InlineData("a")]
    [InlineData("_")]
    [InlineData("_private")]
    [InlineData("PDF_PASSWORD")]
    [InlineData("Mixed_Case_9")]
    [InlineData("x1")]
    public void EnvironmentTemplate_Parse_ValidNames_AreAccepted(string name)
    {
        // Act
        var template = EnvironmentTemplate.Parse("${" + name + "}");
        var resolved = template.TryResolve(LookupOf((name, "ok")), out var value, out _);

        // Assert
        Assert.True(resolved);
        Assert.Equal("ok", value);
    }

    /// <summary>
    ///     Verifies that a malformed reference is rejected with a <see cref="FormatException"/>.
    /// </summary>
    /// <param name="text">The malformed text.</param>
    [Theory]
    [InlineData("${")]
    [InlineData("${NAME")]
    [InlineData("text ${NAME and more")]
    [InlineData("${}")]
    [InlineData("${1ABC}")]
    [InlineData("${A B}")]
    [InlineData("${A-B}")]
    [InlineData("${A.B}")]
    [InlineData("${ A}")]
    [InlineData("${É}")]
    public void EnvironmentTemplate_Parse_MalformedReference_ThrowsFormatException(string text)
    {
        // Act & Assert
        Assert.Throws<FormatException>(() => EnvironmentTemplate.Parse(text));
    }

    /// <summary>
    ///     Verifies that the message for a malformed reference does not contain the text being parsed.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_Parse_MalformedReference_MessageOmitsText()
    {
        // Act
        var ex = Assert.Throws<FormatException>(() => EnvironmentTemplate.Parse("hunter2-${bad name}-tail"));

        // Assert
        Assert.DoesNotContain("hunter2", ex.Message);
        Assert.DoesNotContain("bad name", ex.Message);
        Assert.DoesNotContain("tail", ex.Message);
    }

    /// <summary>
    ///     Verifies that resolution reports an undefined variable by name and produces no value.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_UndefinedVariable_ReturnsFalseNamingVariable()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("secret-${MISSING_VAR}");

        // Act
        var resolved = template.TryResolve(_ => null, out var value, out var undefinedName);

        // Assert
        Assert.False(resolved);
        Assert.Equal("MISSING_VAR", undefinedName);
        Assert.Equal(string.Empty, value);
    }

    /// <summary>
    ///     Verifies that, when two variables are undefined, the first one is named.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_FirstOfTwoUndefined_NamesFirst()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("${DEFINED}${FIRST_GONE}${SECOND_GONE}");

        // Act
        var resolved = template.TryResolve(LookupOf(("DEFINED", "x")), out _, out var undefinedName);

        // Assert
        Assert.False(resolved);
        Assert.Equal("FIRST_GONE", undefinedName);
    }

    /// <summary>
    ///     Verifies that Parse rejects null text.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_Parse_NullText_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => EnvironmentTemplate.Parse(null!));
    }

    /// <summary>
    ///     Verifies that TryResolve rejects a null lookup.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_TryResolve_NullLookup_ThrowsArgumentNullException()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("text");

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => template.TryResolve(null!, out _, out _));
    }

    /// <summary>
    ///     Verifies that ToString does not reveal the template text.
    /// </summary>
    [Fact]
    public void EnvironmentTemplate_ToString_DoesNotRevealText()
    {
        // Arrange
        var template = EnvironmentTemplate.Parse("hunter2-${SECRET_VAR}");

        // Act
        var text = template.ToString();

        // Assert
        Assert.DoesNotContain("hunter2", text);
        Assert.DoesNotContain("SECRET_VAR", text);
    }
}
