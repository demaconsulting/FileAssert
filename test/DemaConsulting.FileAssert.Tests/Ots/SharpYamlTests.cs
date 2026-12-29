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

using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace DemaConsulting.FileAssert.Tests.Ots;

/// <summary>
///     Verification of the SharpYaml behaviors that FileAssert relies on.
/// </summary>
/// <remarks>
///     SharpYaml is a runtime OTS item. FileAssert's own tests show it working through the configuration and the
///     <c>yaml:</c> assertion; these tests pin, directly against the library, the behaviors that those pipelines cannot
///     show on their own (the fixed limits of the bounded deserializer and of the event parser, the event stream that
///     the alias and repeated-key checks read, the lenient places that FileAssert has to guard itself, and the YAML 1.2
///     scalar rules), so that a SharpYaml upgrade that changes one of them fails here first. They use only the public
///     API of the package, with explicit options and never the unbounded model loader. The nesting inputs are modest:
///     they prove that the limit refuses, and are not stress inputs.
/// </remarks>
[Collection("Sequential")]
public class SharpYamlTests
{
    /// <summary>
    ///     The options that FileAssert uses: the Core schema and the fixed limits, written out so that the test does
    ///     not depend on the defaults of the library.
    /// </summary>
    private static readonly YamlSerializerOptions Options = new()
    {
        MaxDepth = 64,
        MaxAliasExpansion = 100_000,
        Schema = YamlSchemaKind.Core
    };

    /// <summary>
    ///     A document with one typed property of each kind that the configuration uses.
    /// </summary>
    private sealed class Sample
    {
        /// <summary>Gets or sets a flag, read from the key <c>is-on</c>.</summary>
        [JsonPropertyName("is-on")]
        public bool? IsOn { get; set; }

        /// <summary>Gets or sets a count, read from the key <c>count-of</c>.</summary>
        [JsonPropertyName("count-of")]
        public int? CountOf { get; set; }

        /// <summary>Gets or sets a text, read from the key <c>label</c>.</summary>
        [JsonPropertyName("label")]
        public string? Label { get; set; }
    }

    /// <summary>
    ///     Builds a document whose aliases expand to far more nodes than the fixed bound.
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
    ///     Reads a text with the event parser at the fixed nesting limit and describes the events that the alias and
    ///     repeated-key checks of FileAssert read.
    /// </summary>
    /// <remarks>
    ///     Each event is described as soon as it is read, because the parser can reuse one event object for the next.
    /// </remarks>
    /// <param name="text">The YAML text.</param>
    /// <param name="withPositions">True to append the zero-based start line and column of the opening events.</param>
    /// <returns>One entry per document start, mapping, sequence, scalar, and alias event, in stream order.</returns>
    private static List<string> ReadEvents(string text, bool withPositions)
    {
        using var reader = new StringReader(text);
        var parser = Parser.CreateParser(reader, 64);
        var events = new List<string>();
        while (parser.MoveNext())
        {
            var described = parser.Current is { } current ? DescribeEvent(current, withPositions) : null;
            if (described != null)
            {
                events.Add(described);
            }
        }

        return events;
    }

    /// <summary>
    ///     Describes one parsing event, or returns null for an event that the tests do not look at.
    /// </summary>
    /// <param name="parsingEvent">The event.</param>
    /// <param name="withPositions">True to append the zero-based start position of an opening event.</param>
    /// <returns>The description, or null.</returns>
    private static string? DescribeEvent(ParsingEvent parsingEvent, bool withPositions)
    {
        var at = withPositions ? $"@{parsingEvent.Start.Line},{parsingEvent.Start.Column}" : string.Empty;
        return parsingEvent switch
        {
            DocumentStart => "DocumentStart" + at,
            MappingStart mapping => "MappingStart" + AnchorOf(mapping) + at,
            SequenceStart sequence => "SequenceStart" + AnchorOf(sequence) + at,
            Scalar scalar => "Scalar:" + scalar.Value + AnchorOf(scalar) + at,
            AnchorAlias alias => "Alias:" + alias.Value + at,
            MappingEnd => "MappingEnd",
            SequenceEnd => "SequenceEnd",
            _ => null
        };
    }

    /// <summary>
    ///     Describes the anchor that a node event defines.
    /// </summary>
    /// <param name="node">The node event.</param>
    /// <returns>An ampersand and the anchor name, or an empty text when the node has no anchor.</returns>
    private static string AnchorOf(NodeEvent node) =>
        string.IsNullOrEmpty(node.Anchor) ? string.Empty : "&" + node.Anchor;

    /// <summary>
    ///     Verifies that the assembly that the tests (and FileAssert) bind to is the SharpYaml package, with a version
    ///     stamp. It does not name a version: the behaviors that FileAssert depends on are verified by the tests below,
    ///     so a SharpYaml update that keeps them passes, and one that changes one fails there. It is not evidence for a
    ///     behavior of the library.
    /// </summary>
    [Fact]
    public void SharpYaml_Assembly_IsTheSharpYamlPackage()
    {
        // Arrange
        var assembly = typeof(YamlSerializer).Assembly;

        // Act
        var name = assembly.GetName().Name;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        // Assert
        Assert.Equal("SharpYaml", name);
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Verifies that a document is read into a node tree of mappings, sequences, and scalars, whose positions
    ///     count from zero.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NodeTree_HasScalarSequenceMappingAndZeroBasedMarks()
    {
        // Act
        var root = YamlSerializer.Deserialize<YamlElement>("tests:\n  files: [x]\n", Options);

        // Assert - the key is at line 0 and column 0, the inner sequence at line 1 and column 9
        var mapping = Assert.IsType<YamlMapping>(root);
        var (key, value) = mapping[0];
        var inner = Assert.IsType<YamlMapping>(value);
        var files = Assert.IsType<YamlSequence>(inner[0].Value);
        var keyMark = Assert.IsType<YamlValue>(key).Scalar.Start;
        Assert.Multiple(
            () => Assert.Equal("tests", ((YamlValue)key).Value),
            () => Assert.Equal((0, 0), (keyMark.Line, keyMark.Column)),
            () => Assert.Equal((1, 9), (files.SequenceStart.Start.Line, files.SequenceStart.Start.Column)),
            () => Assert.Single(files));
    }

    /// <summary>
    ///     Verifies that the YAML 1.2 Core schema does not read <c>yes</c>, <c>no</c>, <c>on</c>, and <c>off</c> as
    ///     booleans, in the node tree (they are text) and in a typed property (they are an error with a position).
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_YesNoOnOff_AreTextAndNotBooleans()
    {
        // Act
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a: yes\nb: off\n", Options));
        var typed = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<Sample>("label: x\nis-on: yes\n", Options));

        // Assert - text in the tree; a typed boolean refuses it and says which scalar and where (line 1, column 7)
        Assert.Multiple(
            () => Assert.Equal("yes", Assert.IsType<YamlValue>(root[0].Value).Value),
            () => Assert.Equal("off", Assert.IsType<YamlValue>(root[1].Value).Value),
            () => Assert.Equal("Invalid boolean scalar 'yes'.", typed.Reason),
            () => Assert.Equal((1, 7), (typed.Start.Line, typed.Start.Column)));
    }

    /// <summary>
    ///     Verifies the typed mapping that the configuration relies on: keys are mapped by
    ///     <see cref="JsonPropertyNameAttribute"/>, <c>true</c> in three spellings is a boolean, and a number with a
    ///     leading zero is decimal.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_TypedProperties_MapByNameAndReadCoreScalars()
    {
        // Act
        var upper = YamlSerializer.Deserialize<Sample>("is-on: TRUE\ncount-of: 010\nlabel: 'x'\n", Options);
        var lower = YamlSerializer.Deserialize<Sample>("is-on: true\n", Options);
        var title = YamlSerializer.Deserialize<Sample>("is-on: True\n", Options);

        // Assert
        Assert.Multiple(
            () => Assert.True(upper!.IsOn),
            () => Assert.Equal(10, upper!.CountOf),
            () => Assert.Equal("x", upper!.Label),
            () => Assert.True(lower!.IsOn),
            () => Assert.True(title!.IsOn));
    }

    /// <summary>
    ///     Verifies that a value of the wrong type is a <see cref="YamlException"/> with a position, and that a key
    ///     that maps to no property is refused when the handling is set to <c>Disallow</c>.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_WrongTypeAndUnmappedKey_ThrowYamlException()
    {
        // Arrange
        var strict = new YamlSerializerOptions
        {
            MaxDepth = 64,
            MaxAliasExpansion = 100_000,
            Schema = YamlSchemaKind.Core,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

        // Act
        var wrongType = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<Sample>("count-of: abc\n", Options));
        var unmapped = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<Sample>("label: x\nother: 1\n", strict));
        var skipped = YamlSerializer.Deserialize<Sample>("label: x\nother: 1\n", Options);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("Invalid integer scalar 'abc'.", wrongType.Reason),
            () => Assert.NotNull(unmapped.Reason),
            () => Assert.Equal("x", skipped!.Label));
    }

    /// <summary>
    ///     Verifies that the alias expansion limit bounds a document whose aliases fan out, so that it fails as a
    ///     <see cref="YamlException"/> instead of expanding without end.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_AliasFanOut_IsBoundedByMaxAliasExpansion()
    {
        // Act
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(AliasFanOut(), Options));

        // Assert
        Assert.Contains("100000", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document nested beyond 64 levels fails as a <see cref="YamlException"/> that names the
    ///     limit, and that 64 levels still load.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NestingBeyondSixtyFour_ThrowsYamlException()
    {
        // Act
        var loaded = YamlSerializer.Deserialize<YamlElement>(new string('[', 64) + new string(']', 64), Options);
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(new string('[', 65) + new string(']', 65), Options));

        // Assert
        Assert.NotNull(loaded);
        Assert.Contains("maximum nesting depth of 64", failure.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document nested a hundred thousand levels fails as a <see cref="YamlException"/> and does
    ///     not overflow the stack, so that the nesting limit is the protection of the process.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_NestingOneHundredThousand_FailsWithoutStackOverflow()
    {
        // Act & Assert - a stack overflow would end the test process, not fail this test
        Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(new string('[', 100_000), Options));
        Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>(string.Concat(Enumerable.Repeat("- ", 100_000)) + "x", Options));
    }

    /// <summary>
    ///     Verifies that the stream overload decodes strictly and throws for a byte that is not UTF-8, which is why
    ///     FileAssert decodes the bytes itself (an invalid byte becomes U+FFFD) and passes text.
    /// </summary>
    [Fact]
    public void SharpYaml_DeserializeStream_InvalidUtf8_ThrowsDecoderFallbackException()
    {
        // Arrange - the bytes of "a: " followed by 0xFF and a line feed
        byte[] bytes = [0x61, 0x3A, 0x20, 0xFF, 0x0A];
        using var stream = new MemoryStream(bytes);

        // Act & Assert - the stream is refused, and the same bytes decoded by FileAssert's route load
        Assert.Throws<DecoderFallbackException>(() => YamlSerializer.Deserialize<YamlElement>(stream, Options));
        var decoded = YamlSerializer.Deserialize<YamlElement>(Encoding.UTF8.GetString(bytes), Options);
        var value = Assert.IsType<YamlValue>(Assert.IsType<YamlMapping>(decoded)[0].Value);
        Assert.Equal(char.ConvertFromUtf32(0xFFFD), value.Value);
    }

    /// <summary>
    ///     Verifies that a mapping that holds a key twice loads with every entry, and that every keyed lookup of such
    ///     a mapping (<c>ContainsKey</c>, <c>TryGetValue</c>, and the indexer)
    ///     throws <see cref="ArgumentException"/>, even for a key that is not in it, which is why FileAssert detects a
    ///     repeated key itself and reads a mapping only by enumeration.
    /// </summary>
    [Fact]
    public void SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException()
    {
        // Act
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a: 1\nb: 2\na: 3\n", Options));

        // Assert - three entries, and every kind of keyed lookup of any key (even a missing one) throws
        Assert.Multiple(
            () => Assert.Equal(3, root.Count),
            () => Assert.Throws<ArgumentException>(() => root.ContainsKey("missing")),
            () => Assert.Throws<ArgumentException>(() => root.TryGetValue("missing", out _)),
            () => Assert.Throws<ArgumentException>(() => root["missing"]),
            () => Assert.Throws<ArgumentException>(() => root["a"]));
    }

    /// <summary>
    ///     Verifies that malformed text is a <see cref="YamlException"/> that carries the reason and the zero-based
    ///     start position of the problem, which FileAssert converts to the one-based position of its messages.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MalformedText_ThrowsYamlExceptionWithReasonAndPosition()
    {
        // Act - an unclosed flow sequence on the second line; the problem is found at the start of line 2 (zero-based)
        var failure = Assert.ThrowsAny<YamlException>(
            () => YamlSerializer.Deserialize<YamlElement>("a: 1\nb: [x\n", Options));

        // Assert
        Assert.Multiple(
            () => Assert.Contains("flow sequence", failure.Reason, StringComparison.Ordinal),
            () => Assert.Equal((2, 0), (failure.Start.Line, failure.Start.Column)));
    }

    /// <summary>
    ///     Verifies where a node starts: a tagged node starts at its tag and a node produced from an alias keeps the
    ///     start of its anchor, both counted from zero, which is why FileAssert reports an alias at the anchor's
    ///     position.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_TaggedNodeAndAliasNode_StartAtTagAndAtAnchor()
    {
        // Act - line 0 holds a tagged scalar, line 1 an anchor, line 2 its alias, line 3 a tagged mapping
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>(
            "a: !custom x\nb: &anc y\nc: *anc\nm: !!map {k: 1}\n", Options));
        var tagged = Assert.IsType<YamlValue>(root[0].Value).Scalar.Start;
        var anchored = Assert.IsType<YamlValue>(root[1].Value).Scalar.Start;
        var aliased = Assert.IsType<YamlValue>(root[2].Value).Scalar.Start;
        var taggedMapping = Assert.IsType<YamlMapping>(root[3].Value).MappingStart.Start;

        // Assert - the tag starts at column 3 of line 0; the alias node reports line 1, column 3, not its own line 2
        Assert.Multiple(
            () => Assert.Equal((0, 3), (tagged.Line, tagged.Column)),
            () => Assert.Equal((1, 3), (anchored.Line, anchored.Column)),
            () => Assert.Equal((1, 3), (aliased.Line, aliased.Column)),
            () => Assert.Equal((3, 3), (taggedMapping.Line, taggedMapping.Column)));
    }

    /// <summary>
    ///     Verifies that the event parser, created with the fixed depth limit, refuses a document nested beyond 64
    ///     levels with a <see cref="YamlException"/> that names the limit, in flow and in block form, and that 64
    ///     levels are still parsed. The inputs are modest: they prove that the limit refuses.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_NestingBeyondLimit_ThrowsYamlException()
    {
        // Arrange - 64 and 65 levels in flow form, and 65 levels in block form
        var flow64 = new string('[', 64) + new string(']', 64);
        var flow65 = new string('[', 65) + new string(']', 65);
        var block65 = string.Concat(Enumerable.Repeat("- ", 65)) + "x\n";

        // Act
        var loaded = ReadEvents(flow64, withPositions: false);
        var flowFailure = Assert.ThrowsAny<YamlException>(() => ReadEvents(flow65, withPositions: false));
        var blockFailure = Assert.ThrowsAny<YamlException>(() => ReadEvents(block65, withPositions: false));

        // Assert - 64 levels give 64 sequence events; 65 are refused, in either form, with the reason
        Assert.Multiple(
            () => Assert.Equal(64, loaded.Count(item => item.StartsWith("SequenceStart", StringComparison.Ordinal))),
            () => Assert.Contains("maximum nesting depth of 64", flowFailure.Reason, StringComparison.Ordinal),
            () => Assert.Contains("maximum nesting depth of 64", blockFailure.Reason, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies the events that the alias and document checks of FileAssert read: a document start for each
    ///     document (also an implicit first one), the anchor of a mapping, a sequence, and a scalar, the name of each
    ///     alias, and the start and end of each collection, without a tree being built.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_EventStream_ReportsDocumentsAnchorsAndAliases()
    {
        // Act - an implicit first document with three anchors and an alias, and a second document with an alias
        var events = ReadEvents("m: &mm {d: 1}\ns: &ss [*mm]\nk: &sc v\n---\nz: *mm\n", withPositions: false);

        // Assert
        Assert.Equal(
            [
                "DocumentStart", "MappingStart", "Scalar:m", "MappingStart&mm", "Scalar:d", "Scalar:1", "MappingEnd",
                "Scalar:s", "SequenceStart&ss", "Alias:mm", "SequenceEnd", "Scalar:k", "Scalar:v&sc", "MappingEnd",
                "DocumentStart", "MappingStart", "Scalar:z", "Alias:mm", "MappingEnd"
            ],
            events);
    }

    /// <summary>
    ///     Verifies that the events of a mapping arrive as a key and then its value, in the order of the text, and
    ///     that each scalar and each opening event carries its zero-based start position, which is what lets
    ///     FileAssert tell a key from a value and report a repeated key where it is written.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_MappingKeysAndValues_AreDistinguishableByPosition()
    {
        // Act - the key a is written twice; the value of b is a sequence, which is one node of the mapping
        var events = ReadEvents("a: 1\nb: [x, y]\na: 2\n", withPositions: true);

        // Assert - key, value, key, (sequence start, two scalars, sequence end), key, value; line and column from zero
        Assert.Equal(
            [
                "DocumentStart@0,0", "MappingStart@0,0", "Scalar:a@0,0", "Scalar:1@0,3", "Scalar:b@1,0",
                "SequenceStart@1,3", "Scalar:x@1,4", "Scalar:y@1,7", "SequenceEnd", "Scalar:a@2,0", "Scalar:2@2,3",
                "MappingEnd"
            ],
            events);
    }

    /// <summary>
    ///     Verifies that the event parser does not refuse an alias of an unknown anchor or a repeated key: both are
    ///     only events, which is why FileAssert checks aliases and repeated keys itself on the event stream.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_UnknownAliasAndRepeatedKey_AreReportedAsEventsNotRefused()
    {
        // Act
        var unknownAlias = ReadEvents("a: *x\n", withPositions: false);
        var repeatedKey = ReadEvents("a: 1\na: 2\n", withPositions: false);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["DocumentStart", "MappingStart", "Scalar:a", "Alias:x", "MappingEnd"], unknownAlias),
            () => Assert.Equal(
                ["DocumentStart", "MappingStart", "Scalar:a", "Scalar:1", "Scalar:a", "Scalar:2", "MappingEnd"],
                repeatedKey));
    }

    /// <summary>
    ///     Verifies that the event parser reads every document, so that malformed text in a later document is a
    ///     <see cref="YamlException"/> with the position of the problem, although the deserializer never looks at it.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_MalformedLaterDocument_ThrowsYamlException()
    {
        // Act - the first document is valid, the second has an unclosed flow sequence (found at line 3, zero-based)
        var failure = Assert.ThrowsAny<YamlException>(
            () => ReadEvents("a: 1\n---\nb: [unclosed\n", withPositions: false));

        // Assert
        Assert.Multiple(
            () => Assert.Contains("flow sequence", failure.Reason, StringComparison.Ordinal),
            () => Assert.Equal((3, 0), (failure.Start.Line, failure.Start.Column)));
    }

    /// <summary>
    ///     Verifies that the deserializer reads the first document only and ignores a later one even when it is
    ///     malformed, which is why FileAssert parses the whole stream to events first.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MalformedSecondDocument_IsIgnored()
    {
        // Act
        var root = YamlSerializer.Deserialize<YamlElement>("a: 1\n---\nb: [unclosed\n", Options);

        // Assert - the first document is returned and no error is raised
        Assert.Single(Assert.IsType<YamlMapping>(root));
    }

    /// <summary>
    ///     Verifies that a tag that FileAssert does not know is accepted by the parser and exposed on the node, which
    ///     is why the configuration walk has to reject it itself.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_CustomTag_IsAcceptedAndExposedOnTheNode()
    {
        // Act
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>(
            "a: !custom x\nb: !!str 5\nc: !<tag:example.com,2000:t> {y: 1}\nd: plain\n", Options));

        // Assert - the tags as the parser resolved them; an untagged node has no tag text
        Assert.Multiple(
            () => Assert.Equal("!custom", root[0].Value!.Tag),
            () => Assert.Equal("tag:yaml.org,2002:str", root[1].Value!.Tag),
            () => Assert.Equal("tag:example.com,2000:t", root[2].Value!.Tag),
            () => Assert.True(string.IsNullOrEmpty(root[3].Value!.Tag)));
    }

    /// <summary>
    ///     Verifies that a key with no value loads as an empty plain scalar, which is how FileAssert tells a key that
    ///     is written with nothing from an empty quoted string.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_KeyWithNoValue_IsEmptyPlainScalar()
    {
        // Act
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a:\nb: ''\nc: ~\n", Options));
        var bare = Assert.IsType<YamlValue>(root[0].Value);
        var quoted = Assert.IsType<YamlValue>(root[1].Value);
        var tilde = Assert.IsType<YamlValue>(root[2].Value);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(string.Empty, bare.Value),
            () => Assert.Equal(ScalarStyle.Plain, bare.Scalar.Style),
            () => Assert.Equal(string.Empty, quoted.Value),
            () => Assert.NotEqual(ScalarStyle.Plain, quoted.Scalar.Style),
            () => Assert.Equal("~", tilde.Value));
    }

    /// <summary>
    ///     Verifies that a merge key is an ordinary key and is not expanded.
    /// </summary>
    [Fact]
    public void SharpYaml_Deserialize_MergeKey_IsAnOrdinaryKey()
    {
        // Act
        var root = Assert.IsType<YamlMapping>(
            YamlSerializer.Deserialize<YamlElement>("base: &b {x: 1}\nd:\n  <<: *b\n", Options));
        var d = Assert.IsType<YamlMapping>(root[1].Value);

        // Assert - one key named <<, whose value is the aliased mapping
        Assert.Single(d);
        Assert.Equal("<<", Assert.IsType<YamlValue>(d[0].Key).Value);
    }
}
