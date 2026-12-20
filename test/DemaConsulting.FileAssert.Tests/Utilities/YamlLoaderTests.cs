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
using System.Text.Json.Serialization;
using DemaConsulting.FileAssert.Utilities;
using SharpYaml;
using SharpYaml.Model;

namespace DemaConsulting.FileAssert.Tests.Utilities;

/// <summary>
///     Unit tests for the <see cref="YamlLoader"/> class. SharpYaml is used directly; nothing is mocked.
/// </summary>
[Collection("Sequential")]
public class YamlLoaderTests
{
    /// <summary>
    ///     Builds a document whose aliases expand to far more nodes than the fixed bound: six levels, each a flow
    ///     sequence of nine aliases of the level below.
    /// </summary>
    /// <returns>The text of the document.</returns>
    private static string AliasFanOut()
    {
        var text = new StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            text.Append($"l{level}: &l{level} [{items}]\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Verifies that the fixed limits are 64 levels of nesting and 100,000 nodes of alias expansion, and that the
    ///     options carry them and the Core schema.
    /// </summary>
    [Fact]
    public void YamlLoader_CreateOptions_FixedLimits_AreSixtyFourAndOneHundredThousand()
    {
        // Act
        var options = YamlLoader.CreateOptions();
        var strict = YamlLoader.CreateOptions(JsonUnmappedMemberHandling.Disallow);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(64, YamlLoader.MaxNestingDepth),
            () => Assert.Equal(100_000, YamlLoader.MaxAliasExpansion),
            () => Assert.Equal(64, options.MaxDepth),
            () => Assert.Equal(100_000, options.MaxAliasExpansion),
            () => Assert.Equal(YamlSchemaKind.Core, options.Schema),
            () => Assert.Equal(JsonUnmappedMemberHandling.Skip, options.UnmappedMemberHandling),
            () => Assert.Equal(JsonUnmappedMemberHandling.Disallow, strict.UnmappedMemberHandling));
    }

    /// <summary>
    ///     Verifies that Load throws <see cref="ArgumentNullException"/> when the text is null.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_NullText_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => YamlLoader.Load(null!, singleDocument: false));
    }

    /// <summary>
    ///     Verifies that Load returns the node tree of an ordinary document.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_OrdinaryDocument_ReturnsNodeTree()
    {
        // Act
        var root = YamlLoader.Load("name: value\nitems:\n  - a\n  - b\n", singleDocument: false);

        // Assert - a mapping of two keys whose second value is a sequence of two items
        var mapping = Assert.IsType<YamlMapping>(root);
        Assert.Equal(2, mapping.Count);
        var items = Assert.IsType<YamlSequence>(mapping[mapping.Count - 1].Value);
        Assert.Equal(2, items.Count);
    }

    /// <summary>
    ///     Verifies that a document nested exactly to the limit loads, as flow sequences and as block mappings.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_NestingAtLimit_Loads()
    {
        // Arrange - 64 levels of flow sequences, and 64 levels of block mappings
        var flow = new string('[', 64) + new string(']', 64);
        var block = string.Concat(Enumerable.Range(0, 63).Select(level => $"{new string(' ', level)}k:\n")) +
                    $"{new string(' ', 63)}k: v\n";

        // Act
        var flowRoot = YamlLoader.Load(flow, singleDocument: false);
        var blockRoot = YamlLoader.Load(block, singleDocument: false);

        // Assert
        Assert.NotNull(flowRoot);
        Assert.NotNull(blockRoot);
    }

    /// <summary>
    ///     Verifies that a document nested one level beyond the limit, and one nested a hundred thousand levels,
    ///     fail as an ordinary YAML error that names the limit and carries the position.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_NestingBeyondLimit_ThrowsYamlException()
    {
        // Arrange - 65 levels of flow sequences, 65 levels of block mappings, and 100,000 levels of flow sequences
        var flow = new string('[', 65) + new string(']', 65);
        var block = string.Concat(Enumerable.Range(0, 64).Select(level => $"{new string(' ', level)}k:\n")) +
                    $"{new string(' ', 64)}k: v\n";
        var huge = new string('[', 100_000);

        // Act
        var flowFailure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(flow, singleDocument: false));
        var blockFailure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(block, singleDocument: false));
        var hugeFailure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(huge, singleDocument: false));

        // Assert - each names the limit; the flow failure is at the 65th bracket
        Assert.Multiple(
            () => Assert.Contains("maximum nesting depth of 64", flowFailure.Reason, StringComparison.Ordinal),
            () => Assert.Contains("maximum nesting depth of 64", blockFailure.Reason, StringComparison.Ordinal),
            () => Assert.Contains("maximum nesting depth of 64", hugeFailure.Reason, StringComparison.Ordinal),
            () => Assert.Equal((1, 65), (flowFailure.Start.Line + 1, flowFailure.Start.Column + 1)));
    }

    /// <summary>
    ///     Verifies that aliases that expand beyond the fixed bound fail as an ordinary YAML error instead of
    ///     expanding without end.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasExpansionBomb_ThrowsYamlException()
    {
        // Act
        var failure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(AliasFanOut(), singleDocument: false));

        // Assert - the reason names the bound
        Assert.Contains("100,000", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the alias expansion failure is worded for FileAssert and never advises changing the options
    ///     of the YAML library, and that it keeps the position of the problem.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasExpansionBeyondLimit_ReasonDoesNotNameSerializerOptions()
    {
        // Act
        var failure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(AliasFanOut(), singleDocument: false));

        // Assert
        Assert.Equal("The aliases of the document expand to more than 100,000 nodes", failure.Reason);
        Assert.DoesNotContain("YamlSerializerOptions", failure.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("MaxAliasExpansion", failure.Reason, StringComparison.Ordinal);
        Assert.StartsWith("The aliases of the document expand to more than 100,000 nodes (line ", YamlLoader.Describe(failure), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that aliases that expand to less than the bound load.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasExpansionBelowBound_Loads()
    {
        // Arrange - two levels of nine aliases expand to 81 nodes
        const string Text = "l0: &l0 [x]\nl1: &l1 [*l0, *l0, *l0, *l0, *l0, *l0, *l0, *l0, *l0]\n" +
                            "l2: &l2 [*l1, *l1, *l1, *l1, *l1, *l1, *l1, *l1, *l1]\n";

        // Act
        var root = YamlLoader.Load(Text, singleDocument: false);

        // Assert
        Assert.Equal(3, Assert.IsType<YamlMapping>(root).Count);
    }

    /// <summary>
    ///     Verifies that a collection that is an alias of itself fails as an ordinary YAML error.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_SelfReferencingAlias_ThrowsYamlException()
    {
        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => YamlLoader.Load("&a [*a]", singleDocument: false));
        Assert.ThrowsAny<YamlException>(() => YamlLoader.Load("&a {b: *a}", singleDocument: false));
    }

    /// <summary>
    ///     Verifies that a collection that is an alias of itself fails the load whichever document holds it, with
    ///     the position of the alias; here the first document is valid and the self-reference is in a later one.
    /// </summary>
    /// <param name="text">A stream whose second document holds a self-referencing alias.</param>
    /// <param name="line">The expected line of the alias, counting from one.</param>
    /// <param name="column">The expected column of the alias, counting from one.</param>
    [Theory]
    [InlineData("a: 1\n---\n&a [*a]\n", 3, 5)]
    [InlineData("a: 1\n---\n&a {b: *a}\n", 3, 8)]
    [InlineData("a: 1\n---\nx:\n  &m\n  k: [1, *m]\n", 5, 10)]
    public void YamlLoader_Load_SelfReferencingAliasInLaterDocument_ThrowsYamlException(
        string text, int line, int column)
    {
        // Act
        var failure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(text, singleDocument: false));

        // Assert - our wording and the position of the alias
        Assert.StartsWith("Alias '*", failure.Reason, StringComparison.Ordinal);
        Assert.EndsWith("refers to the collection that contains it", failure.Reason, StringComparison.Ordinal);
        Assert.EndsWith($"(line {line}, column {column})", YamlLoader.Describe(failure), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an anchor name that is defined again by an inner scalar is not a self-reference: the alias
    ///     names the scalar, the latest definition, not the collection that contains it.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AnchorShadowedByInnerScalar_IsNotSelfReference()
    {
        // Act
        var root = YamlLoader.Load("&a [&a x, *a]", singleDocument: false);

        // Assert
        Assert.Equal(2, Assert.IsType<YamlSequence>(root).Count);
    }

    /// <summary>
    ///     Verifies that an alias of a collection that has ended is not a self-reference, even when the alias
    ///     follows it inside another collection.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasOfClosedCollection_IsNotSelfReference()
    {
        // Act
        var root = YamlLoader.Load("[&a [1], [*a], {k: *a}]", singleDocument: false);

        // Assert
        Assert.Equal(3, Assert.IsType<YamlSequence>(root).Count);
    }

    /// <summary>
    ///     Verifies that an alias of an anchor that is undefined or defined later fails as an ordinary YAML error,
    ///     whether it is a key, a value, or an item.
    /// </summary>
    /// <param name="text">A document with an alias that has no earlier anchor.</param>
    [Theory]
    [InlineData("a: 1\n*b : &b 1\n")]
    [InlineData("{a: 1, *b : &b 1}")]
    [InlineData("a: 1\n? *b\n: &b 1\n")]
    [InlineData("a: *b\nb: &b 1\n")]
    [InlineData("[a, *b, &b 1]")]
    [InlineData("a: *missing\n")]
    public void YamlLoader_Load_UnknownAndForwardAlias_ThrowsYamlException(string text)
    {
        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(text, singleDocument: false));
    }

    /// <summary>
    ///     Verifies that an alias name that ends with a colon (the YAML 1.2 reading of <c>*a:</c>) is a syntax error
    ///     where a space-less key was expected.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasNameEndingInColon_IsSyntaxError()
    {
        // Act & Assert - 'b:' is the whole alias name, so the mapping has no colon
        Assert.ThrowsAny<YamlException>(() => YamlLoader.Load("a: 1\n*b: &b 1\n", singleDocument: false));
    }

    /// <summary>
    ///     Verifies that a key that is a collection reached through an alias loads, because no query can use it.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_CollectionAliasKey_Loads()
    {
        // Act
        var root = YamlLoader.Load("x: &a [1]\n*a : 1\n", singleDocument: false);

        // Assert
        Assert.Equal(2, Assert.IsType<YamlMapping>(root).Count);
    }

    /// <summary>
    ///     Verifies that a key written twice in one mapping fails at the second key, at the top level, nested, in a
    ///     flow mapping, in a mapping inside a sequence, and when one key is quoted.
    /// </summary>
    /// <param name="text">A document that repeats a key.</param>
    /// <param name="line">The one-based line of the second key.</param>
    /// <param name="column">The one-based column of the second key.</param>
    [Theory]
    [InlineData("a: 1\nb: 2\na: 3\n", 3, 1)]
    [InlineData("x:\n  a: 1\n  a: 2\n", 3, 3)]
    [InlineData("{a: 1, a: 2}", 1, 8)]
    [InlineData("- a: 1\n  a: 2\n", 2, 3)]
    [InlineData("a: 1\n'a': 2\n", 2, 1)]
    public void YamlLoader_Load_DuplicateKey_ThrowsYamlExceptionAtSecondKey(string text, int line, int column)
    {
        // Act
        var failure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(text, singleDocument: false));

        // Assert - the reason names the key and the position is that of the second key, counted from one
        Assert.Equal("Duplicate key a", failure.Reason);
        Assert.EndsWith($"(line {line}, column {column})", YamlLoader.Describe(failure), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that keys that differ in their text are not duplicates, and that a non-scalar key is never
    ///     compared.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_DistinctKeys_AreNotDuplicates()
    {
        // Act - 1 and 01 differ in text; the two sequence keys are never compared
        var root = YamlLoader.Load("1: a\n01: b\n? [x]\n: c\n? [x]\n: d\n", singleDocument: false);

        // Assert
        Assert.Equal(4, Assert.IsType<YamlMapping>(root).Count);
    }

    /// <summary>
    ///     Verifies that the key text in a duplicate key message is cut to the name bound, so a huge key cannot flood
    ///     a message.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_LongDuplicateKey_MessageIsTruncated()
    {
        // Arrange - a key of 100,000 characters, written twice
        var key = new string('k', 100_000);

        // Act
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlLoader.Load($"? {key}\n: 1\n? {key}\n: 2\n", singleDocument: false));

        // Assert
        Assert.Equal($"Duplicate key {new string('k', MessageText.MaxNameLength)}...", failure.Reason);
    }

    /// <summary>
    ///     Verifies that a key repeated in a later document fails the load at the second occurrence, although only the
    ///     first document is returned.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_DuplicateKeyInLaterDocument_ThrowsYamlException()
    {
        // Act - the second document starts on line 3 and repeats 'b' on line 5
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlLoader.Load("a: 1\n---\nb: 1\nc: 2\nb: 3\n", singleDocument: false));

        // Assert
        Assert.Equal("Duplicate key b", failure.Reason);
        Assert.EndsWith("(line 5, column 1)", YamlLoader.Describe(failure), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a key repeated in a nested mapping (an item of a sequence) of a later document fails the load
    ///     at the second occurrence.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_DuplicateKeyInNestedMappingOfLaterDocument_ThrowsYamlException()
    {
        // Act - the nested mapping starts on line 4 and repeats 'x' on line 5
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlLoader.Load("a: 1\n---\nitems:\n  - x: 1\n    x: 2\n", singleDocument: false));

        // Assert
        Assert.Equal("Duplicate key x", failure.Reason);
        Assert.EndsWith("(line 5, column 5)", YamlLoader.Describe(failure), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the same key in two documents is not a repeat, and that the first document is returned.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_SameKeyInDifferentDocuments_Loads()
    {
        // Act
        var root = YamlLoader.Load("a: 1\n---\na: 2\n", singleDocument: false);

        // Assert - the first document, whose only key is 'a' with the value 1
        var pair = Assert.Single(Assert.IsType<YamlMapping>(root));
        Assert.Equal("a", Assert.IsType<YamlValue>(pair.Key).Value);
        Assert.Equal("1", Assert.IsType<YamlValue>(pair.Value).Value);
    }

    /// <summary>
    ///     Verifies that the same key in several different mappings (nested, and items of a sequence) is not a repeat.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_SameKeyInDifferentMappings_Loads()
    {
        // Arrange - 'a' once in the root, once in a nested mapping, and once in each of two sequence items
        const string Text = "a: 1\nn:\n  a: 2\nitems:\n  - a: 3\n  - a: 4\n";

        // Act
        var root = YamlLoader.Load(Text, singleDocument: false);

        // Assert
        Assert.Equal(3, Assert.IsType<YamlMapping>(root).Count);
    }

    /// <summary>
    ///     Verifies that a scalar key written as an alias of an anchored scalar is compared by its text.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_AliasOfScalarAsKey_IsComparedByText()
    {
        // Act - the alias on line 2 stands for the scalar 'k', which line 3 repeats
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlLoader.Load("x: &a k\n*a : 1\nk: 2\n", singleDocument: false));

        // Assert
        Assert.Equal("Duplicate key k", failure.Reason);
        Assert.EndsWith("(line 3, column 1)", YamlLoader.Describe(failure), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a key written twice in one of the null spellings (<c>~</c>, <c>null</c>, or no text) is a
    ///     repeat like any other key, and that two different spellings of null are not.
    /// </summary>
    /// <param name="text">A document that repeats a null key.</param>
    [Theory]
    [InlineData("~: 1\n~: 2\n")]
    [InlineData("null: 1\nnull: 2\n")]
    [InlineData(": 1\n: 2\n")]
    public void YamlLoader_Load_RepeatedNullKey_ThrowsYamlException(string text)
    {
        // Act & Assert
        var failure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(text, singleDocument: false));
        Assert.StartsWith("Duplicate key", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that two different spellings of null (<c>~</c> and <c>null</c>) are different keys.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_DifferentNullSpellingsAsKeys_AreNotDuplicates()
    {
        // Act
        var root = YamlLoader.Load("~: 1\nnull: 2\n", singleDocument: false);

        // Assert
        Assert.Equal(2, Assert.IsType<YamlMapping>(root).Count);
    }

    /// <summary>
    ///     Verifies that a duplicate key whose text holds an escaped line feed is reported on one line, so a key
    ///     cannot forge a second line of a message.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_DuplicateKeyWithEscapedLineFeed_MessageIsEscaped()
    {
        // Arrange - a quoted key whose text is 'k', a line feed, and 'forged: line', written twice
        const string Text = "\"k\\nforged: line\": 1\n\"k\\nforged: line\": 2\n";

        // Act
        var failure = Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(Text, singleDocument: false));
        var description = YamlLoader.Describe(failure);

        // Assert - the line feed is shown as the two characters backslash and n
        Assert.Multiple(
            () => Assert.Equal("Duplicate key k\\nforged: line", failure.Reason),
            () => Assert.DoesNotContain('\n', description),
            () => Assert.DoesNotContain('\r', description));
    }

    /// <summary>
    ///     Verifies that the name of an unknown alias is cut to the name bound in the message.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_UnknownAliasWithLongName_MessageIsBounded()
    {
        // Arrange - an alias of an anchor that is not defined, with a name of 100,000 characters
        var name = new string('n', 100_000);

        // Act
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlLoader.Load($"a: *{name}\n", singleDocument: false));

        // Assert
        Assert.Equal(
            $"Alias '*{new string('n', MessageText.MaxNameLength)}...' references an unknown anchor",
            failure.Reason);
    }

    /// <summary>
    ///     Verifies that a stream of several documents loads the first one when more are allowed.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_MultipleDocuments_ReturnsFirst()
    {
        // Act
        var root = YamlLoader.Load("a: 1\n---\nb: 2\n", singleDocument: false);

        // Assert - the first document only
        var mapping = Assert.IsType<YamlMapping>(root);
        var key = Assert.IsType<YamlValue>(Assert.Single(mapping).Key);
        Assert.Equal("a", key.Value);
    }

    /// <summary>
    ///     Verifies that a second document is refused at its start when only one is allowed.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_SingleDocumentRequired_ThrowsAtSecondDocumentStart()
    {
        // Act
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlLoader.Load("a: 1\nb: 2\n---\nc: 3\n", singleDocument: true));

        // Assert - the document marker is on line 3
        Assert.Equal("The configuration holds more than one YAML document (line 3, column 1)", YamlLoader.Describe(failure));
    }

    /// <summary>
    ///     Verifies that a syntax error in a later document fails the load, even though only the first is returned.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_MalformedLaterDocument_ThrowsYamlException()
    {
        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => YamlLoader.Load("a: 1\n---\nb: [unclosed\n", singleDocument: false));
    }

    /// <summary>
    ///     Verifies that an alias without an anchor in a later document fails the load (anchors are per document).
    /// </summary>
    [Fact]
    public void YamlLoader_Load_UndefinedAliasInLaterDocument_ThrowsYamlException()
    {
        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => YamlLoader.Load("a: &x 1\n---\nb: *x\n", singleDocument: false));
    }

    /// <summary>
    ///     Verifies that an empty stream and a stream of only comments have no root.
    /// </summary>
    /// <param name="text">A stream with no document.</param>
    [Theory]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    [InlineData("   \n\n")]
    public void YamlLoader_Load_EmptyAndCommentOnly_ReturnNull(string text)
    {
        // Act & Assert
        Assert.Null(YamlLoader.Load(text, singleDocument: true));
    }

    /// <summary>
    ///     Verifies that a document that holds only the document marker is an empty scalar.
    /// </summary>
    [Fact]
    public void YamlLoader_Load_DocumentMarkerOnly_ReturnsEmptyScalar()
    {
        // Act
        var root = YamlLoader.Load("---\n", singleDocument: true);

        // Assert
        Assert.Equal(string.Empty, Assert.IsType<YamlValue>(root).Value);
    }

    /// <summary>
    ///     Verifies that the characters that YAML 1.2 does not allow in a stream (NUL and other control characters)
    ///     fail the load as an ordinary YAML error.
    /// </summary>
    /// <param name="text">A document with a control character.</param>
    [Theory]
    [InlineData("a: b\0c\n")]
    [InlineData("a: b\u0001c\n")]
    [InlineData(": a\0*b")]
    public void YamlLoader_Load_ControlCharacters_ThrowsYamlException(string text)
    {
        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => YamlLoader.Load(text, singleDocument: false));
    }

    /// <summary>
    ///     Verifies that the position of a node is counted from one, where SharpYaml counts from zero.
    /// </summary>
    [Fact]
    public void YamlLoader_PositionOf_ScalarMappingSequence_IsOneBased()
    {
        // Arrange - a mapping at (1, 1), a key at (1, 1), a scalar value at (1, 7), a sequence at (3, 3)
        var root = Assert.IsType<YamlMapping>(YamlLoader.Load("name: value\nitems:\n  - a\n", singleDocument: false));
        var (key, value) = root[0];
        var sequence = Assert.IsType<YamlSequence>(root[root.Count - 1].Value);

        // Act
        var mappingPosition = YamlLoader.PositionOf(root);
        var keyPosition = YamlLoader.PositionOf(key);
        var valuePosition = YamlLoader.PositionOf(value!);
        var sequencePosition = YamlLoader.PositionOf(sequence);

        // Assert
        Assert.Multiple(
            () => Assert.Equal((1, 1), mappingPosition),
            () => Assert.Equal((1, 1), keyPosition),
            () => Assert.Equal((1, 7), valuePosition),
            () => Assert.Equal((3, 3), sequencePosition));
    }

    /// <summary>
    ///     Verifies that PositionOf throws <see cref="ArgumentNullException"/> when the node is null.
    /// </summary>
    [Fact]
    public void YamlLoader_PositionOf_NullNode_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => YamlLoader.PositionOf(null!));
    }

    /// <summary>
    ///     Verifies that Describe gives the reason and the one-based position, and the message alone when the failure
    ///     has no reason.
    /// </summary>
    [Fact]
    public void YamlLoader_Describe_ReasonAndPosition_FormatsLineAndColumn()
    {
        // Arrange - a failure at the zero-based mark (line 2, column 4), and one built with a message only, whose
        // reason is its message and whose position is the default mark
        var positioned = new YamlException(new Mark(10, 2, 4), new Mark(11, 2, 5), "Something is wrong");
        var bare = new YamlException("Only a message");

        // Act & Assert
        Assert.Equal("Something is wrong (line 3, column 5)", YamlLoader.Describe(positioned));
        Assert.Equal("Only a message (line 1, column 1)", YamlLoader.Describe(bare));
        Assert.Throws<ArgumentNullException>(() => YamlLoader.Describe(null!));
    }

    /// <summary>
    ///     Verifies that Describe escapes the control characters of the reason, so the description is one line.
    /// </summary>
    [Fact]
    public void YamlLoader_Describe_ReasonWithControlCharacters_IsEscaped()
    {
        // Arrange - a reason that holds a line feed and a NUL character, at the zero-based mark (line 0, column 0)
        var failure = new YamlException(new Mark(0, 0, 0), new Mark(1, 0, 1), "first\nsecond\0third");

        // Act
        var description = YamlLoader.Describe(failure);

        // Assert
        Assert.Equal("first\\nsecond\\u0000third (line 1, column 1)", description);
    }
}
