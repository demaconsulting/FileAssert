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

using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Unit tests for <see cref="FileAssertRule"/> and its derived rule classes.
/// </summary>
[Collection("Sequential")]
public class FileAssertRuleTests
{
    /// <summary>
    ///     Verifies that the factory creates a <see cref="FileAssertContainsRule"/> when 'contains' is specified.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_WithContains_ReturnsContainsRule()
    {
        // Arrange
        var data = new FileAssertRuleData { Contains = "expected text" };

        // Act
        var rule = FileAssertRule.Create(data);

        // Assert
        var containsRule = Assert.IsType<FileAssertContainsRule>(rule);
        Assert.Equal("expected text", containsRule.Value);
    }

    /// <summary>
    ///     Verifies that the factory creates a <see cref="FileAssertMatchesRule"/> when 'matches' is specified.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_WithMatches_ReturnsMatchesRule()
    {
        // Arrange
        var data = new FileAssertRuleData { Matches = @"\d+" };

        // Act
        var rule = FileAssertRule.Create(data);

        // Assert
        var matchesRule = Assert.IsType<FileAssertMatchesRule>(rule);
        Assert.Equal(@"\d+", matchesRule.Pattern);
    }

    /// <summary>
    ///     Verifies that the factory rejects an empty string for each of the four rule keys and names the key.
    /// </summary>
    /// <param name="key">The key that is given as an empty string.</param>
    [Theory]
    [InlineData("contains")]
    [InlineData("does-not-contain")]
    [InlineData("matches")]
    [InlineData("does-not-contain-regex")]
    public void FileAssertRule_Create_EmptyValue_ThrowsInvalidOperationException(string key)
    {
        // Arrange - the key under test is an empty string, which would always or never hold
        var data = new FileAssertRuleData
        {
            Contains = key == "contains" ? string.Empty : null,
            DoesNotContain = key == "does-not-contain" ? string.Empty : null,
            Matches = key == "matches" ? string.Empty : null,
            DoesNotContainRegex = key == "does-not-contain-regex" ? string.Empty : null
        };

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertRule.Create(data));

        // Assert
        Assert.Equal($"Rule '{key}' must not be empty", exception.Message);
    }

    /// <summary>
    ///     Verifies that the factory accepts a value made only of white space, which is a real (if odd) value.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_WhiteSpaceValue_ReturnsContainsRule()
    {
        // Arrange - only the empty string is rejected
        var data = new FileAssertRuleData { Contains = " " };

        // Act
        var rule = FileAssertRule.Create(data);

        // Assert
        Assert.IsType<FileAssertContainsRule>(rule);
    }

    /// <summary>
    ///     Verifies that the factory throws <see cref="InvalidOperationException"/> when no rule type is specified.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_WithNoType_ThrowsInvalidOperationException()
    {
        // Arrange
        var data = new FileAssertRuleData();

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertRule.Create(data));
        Assert.Contains("contains", exception.Message);
        Assert.Contains("does-not-contain", exception.Message);
        Assert.Contains("matches", exception.Message);
        Assert.Contains("does-not-contain-regex", exception.Message);
    }

    /// <summary>
    ///     Verifies that the factory rejects every pair of rule keys and names both keys, in declaration order.
    /// </summary>
    [Theory]
    [InlineData("contains", "does-not-contain")]
    [InlineData("contains", "matches")]
    [InlineData("contains", "does-not-contain-regex")]
    [InlineData("does-not-contain", "matches")]
    [InlineData("does-not-contain", "does-not-contain-regex")]
    [InlineData("matches", "does-not-contain-regex")]
    public void FileAssertRule_Create_TwoKeys_ThrowsNamingKeys(string firstKey, string secondKey)
    {
        // Arrange - rule data with exactly the two keys set
        var data = new FileAssertRuleData();
        SetKey(data, firstKey);
        SetKey(data, secondKey);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertRule.Create(data));
        Assert.Equal(
            $"Rule must specify only one key, but specifies '{firstKey}' and '{secondKey}'",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that the factory names all three keys when three are set.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_ThreeKeys_ThrowsNamingAllKeys()
    {
        // Arrange
        var data = new FileAssertRuleData { Contains = "a", Matches = "b", DoesNotContainRegex = "c" };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertRule.Create(data));
        Assert.Equal(
            "Rule must specify only one key, but specifies 'contains', 'matches' and 'does-not-contain-regex'",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that the factory names all four keys when all four are set.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_AllFourKeys_ThrowsNamingAllKeys()
    {
        // Arrange
        var data = new FileAssertRuleData
        {
            Contains = "a",
            DoesNotContain = "b",
            Matches = "c",
            DoesNotContainRegex = "d"
        };

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertRule.Create(data));
        Assert.Equal(
            "Rule must specify only one key, but specifies 'contains', 'does-not-contain', 'matches' and "
            + "'does-not-contain-regex'",
            exception.Message);
    }

    /// <summary>
    ///     Sets one rule key on the rule data by its YAML name.
    /// </summary>
    /// <param name="data">The rule data to modify.</param>
    /// <param name="key">The YAML name of the key to set.</param>
    private static void SetKey(FileAssertRuleData data, string key)
    {
        // Set the property that the key names, with a value that is valid for every rule type
        switch (key)
        {
            case "contains":
                data.Contains = "x";
                break;
            case "does-not-contain":
                data.DoesNotContain = "x";
                break;
            case "matches":
                data.Matches = "x";
                break;
            default:
                data.DoesNotContainRegex = "x";
                break;
        }
    }

    /// <summary>
    ///     Verifies that the factory throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_WithNullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertRule.Create(null!));
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertContainsRule.Apply"/> produces no error when content contains the value.
    /// </summary>
    [Fact]
    public void FileAssertContainsRule_Apply_ContentContainsValue_NoError()
    {
        // Arrange
        var rule = new FileAssertContainsRule("hello");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "say hello world");

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertContainsRule.Apply"/> reports an error when content is missing the value.
    /// </summary>
    [Fact]
    public void FileAssertContainsRule_Apply_ContentMissingValue_WritesError()
    {
        // Arrange
        var rule = new FileAssertContainsRule("hello");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "nothing relevant here");

        // Assert
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertMatchesRule.Apply"/> produces no error when content matches the pattern.
    /// </summary>
    [Fact]
    public void FileAssertMatchesRule_Apply_ContentMatchesPattern_NoError()
    {
        // Arrange
        var rule = new FileAssertMatchesRule(@"\d+");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "version 42 is here");

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertMatchesRule.Apply"/> reports an error when content does not match.
    /// </summary>
    [Fact]
    public void FileAssertMatchesRule_Apply_ContentDoesNotMatchPattern_WritesError()
    {
        // Arrange
        var rule = new FileAssertMatchesRule(@"\d+");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "no numbers here at all");

        // Assert
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the factory creates a <see cref="FileAssertDoesNotContainRule"/> when 'does-not-contain' is specified.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_WithDoesNotContain_ReturnsDoesNotContainRule()
    {
        // Arrange
        var data = new FileAssertRuleData { DoesNotContain = "forbidden text" };

        // Act
        var rule = FileAssertRule.Create(data);

        // Assert
        var doesNotContainRule = Assert.IsType<FileAssertDoesNotContainRule>(rule);
        Assert.Equal("forbidden text", doesNotContainRule.Value);
    }

    /// <summary>
    ///     Verifies that the factory creates a <see cref="FileAssertDoesNotMatchRule"/> when 'does-not-contain-regex' is specified.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_WithDoesNotContainRegex_ReturnsDoesNotMatchRule()
    {
        // Arrange
        var data = new FileAssertRuleData { DoesNotContainRegex = @"FATAL|ERROR" };

        // Act
        var rule = FileAssertRule.Create(data);

        // Assert
        var doesNotMatchRule = Assert.IsType<FileAssertDoesNotMatchRule>(rule);
        Assert.Equal(@"FATAL|ERROR", doesNotMatchRule.Pattern);
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertDoesNotContainRule.Apply"/> reports an error when content contains the forbidden value.
    /// </summary>
    [Fact]
    public void FileAssertDoesNotContainRule_Apply_ContentContainsValue_WritesError()
    {
        // Arrange
        var rule = new FileAssertDoesNotContainRule("password123");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "the password123 is here");

        // Assert
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertDoesNotContainRule.Apply"/> produces no error when content does not contain the forbidden value.
    /// </summary>
    [Fact]
    public void FileAssertDoesNotContainRule_Apply_ContentMissingValue_NoError()
    {
        // Arrange
        var rule = new FileAssertDoesNotContainRule("password123");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "no secrets here");

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertDoesNotMatchRule.Apply"/> reports an error when content matches the forbidden pattern.
    /// </summary>
    [Fact]
    public void FileAssertDoesNotMatchRule_Apply_ContentMatchesPattern_WritesError()
    {
        // Arrange
        var rule = new FileAssertDoesNotMatchRule(@"FATAL|ERROR");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "FATAL: something went wrong");

        // Assert
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that <see cref="FileAssertDoesNotMatchRule.Apply"/> produces no error when content does not match the forbidden pattern.
    /// </summary>
    [Fact]
    public void FileAssertDoesNotMatchRule_Apply_ContentDoesNotMatchPattern_NoError()
    {
        // Arrange
        var rule = new FileAssertDoesNotMatchRule(@"FATAL|ERROR");
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", "everything is fine");

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     A pattern with nested quantifiers and an input that forces catastrophic backtracking, so that the
    ///     expression cannot finish before any timeout of a few milliseconds.
    /// </summary>
    private const string CatastrophicPattern = "(a+)+$";

    /// <summary>
    ///     The content that makes <see cref="CatastrophicPattern"/> backtrack without end: many letters
    ///     and a final character that can never match the anchor.
    /// </summary>
    private static readonly string CatastrophicContent = new string('a', 64) + "!";

    /// <summary>
    ///     Verifies that a <c>matches</c> rule whose regular expression times out writes a failure that names
    ///     the file and the pattern, and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertRule_Apply_MatchesRegexTimesOut_ReportsFailure()
    {
        // Arrange - a matches rule with a tiny timeout so the test does not wait for the 10 second default
        var rule = FileAssertRule.Create(
            new FileAssertRuleData { Matches = CatastrophicPattern }, TimeSpan.FromMilliseconds(50));
        using var context = Context.Create(["--silent"]);

        // Act - the timeout must be contained as a failure, not thrown to the caller
        rule.Apply(context, "big.txt", CatastrophicContent);

        // Assert - one failure that names the file, the pattern, and the timeout
        Assert.Equal(1, context.ExitCode);
        var message = Assert.Single(context.ErrorMessages);
        Assert.Contains("File 'big.txt' rule '(a+)+$' could not be evaluated", message, StringComparison.Ordinal);
        Assert.Contains("timed out after 0.05 s", message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a <c>does-not-contain-regex</c> rule whose regular expression times out writes a failure
    ///     that names the file and the pattern, and does not throw.
    /// </summary>
    [Fact]
    public void FileAssertRule_Apply_DoesNotMatchRegexTimesOut_ReportsFailure()
    {
        // Arrange - a does-not-contain-regex rule with a tiny timeout
        var rule = FileAssertRule.Create(
            new FileAssertRuleData { DoesNotContainRegex = CatastrophicPattern }, TimeSpan.FromMilliseconds(50));
        using var context = Context.Create(["--silent"]);

        // Act - the timeout must be contained as a failure, not thrown to the caller
        rule.Apply(context, "big.txt", CatastrophicContent);

        // Assert - a timeout cannot prove the absence of a match, so it fails the rule
        Assert.Equal(1, context.ExitCode);
        var message = Assert.Single(context.ErrorMessages);
        Assert.Contains("File 'big.txt' rule '(a+)+$' could not be evaluated", message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a rule created without a timeout keeps working: the injected timeout is optional and
    ///     the default applies.
    /// </summary>
    [Fact]
    public void FileAssertRule_Create_NoTimeout_UsesDefaultAndStillMatches()
    {
        // Arrange - a matches rule created the way the configuration loader creates it
        var rule = FileAssertRule.Create(new FileAssertRuleData { Matches = @"\d+" });
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "a.txt", "build 42");

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that every rule kind escapes and bounds the configured value that its failure message echoes,
    ///     and so does the message of a regular expression that times out.
    /// </summary>
    /// <param name="key">The rule key under test.</param>
    [Theory]
    [InlineData("contains")]
    [InlineData("does-not-contain")]
    [InlineData("matches")]
    [InlineData("does-not-contain-regex")]
    public void FileAssertRule_Run_OversizedAndControlValue_MessageIsEscapedAndBounded(string key)
    {
        // Arrange - a value with a control character, a bidirectional control, and far more characters than the
        // text bound allows; the content makes the rule fail (it holds the value for the "does not" rules)
        var value = "\u0001\u202E" + new string('v', 300);
        var data = new FileAssertRuleData
        {
            Contains = key == "contains" ? value : null,
            DoesNotContain = key == "does-not-contain" ? value : null,
            Matches = key == "matches" ? value : null,
            DoesNotContainRegex = key == "does-not-contain-regex" ? value : null
        };
        var content = key is "does-not-contain" or "does-not-contain-regex" ? value : "x";
        var rule = FileAssertRule.Create(data);
        using var context = Context.Create(["--silent"]);

        // Act
        rule.Apply(context, "test.txt", content);

        // Assert - one failure that shows the value escaped and cut at the text bound
        var message = Assert.Single(context.ErrorMessages);
        Assert.Contains("'\\u0001\\u202E" + new string('v', 100), message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('v', 200), message, StringComparison.Ordinal);
        Assert.Contains("...'", message, StringComparison.Ordinal);
        Assert.DoesNotContain('\u0001', message);
        Assert.DoesNotContain('\u202E', message);
    }

    /// <summary>
    ///     Verifies that the message of a regular expression that times out escapes and bounds the pattern.
    /// </summary>
    [Fact]
    public void FileAssertRule_Run_OversizedAndControlPatternTimesOut_MessageIsEscapedAndBounded()
    {
        // Arrange - the timeout message is built from the pattern alone
        var pattern = "\u0001\u202E" + new string('p', 300);

        // Act
        var message = RegexTimeout.DescribeTimeout("test.txt", pattern, TimeSpan.FromSeconds(1));

        // Assert
        Assert.Contains("rule '\\u0001\\u202E" + new string('p', 100), message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('p', 200), message, StringComparison.Ordinal);
        Assert.DoesNotContain('\u0001', message);
        Assert.DoesNotContain('\u202E', message);
    }
}
