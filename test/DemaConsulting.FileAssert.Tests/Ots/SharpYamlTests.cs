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
using SharpYaml.Model;

namespace DemaConsulting.FileAssert.Tests.Ots;

/// <summary>
///     Verification of the SharpYaml behaviors that FileAssert relies on.
/// </summary>
/// <remarks>
///     SharpYaml is a runtime OTS item. FileAssert's own tests show it working through the configuration and the
///     <c>yaml:</c> assertion; these tests pin, directly against the library, the behaviors that those pipelines cannot
///     show on their own (the fixed limits, the lenient places that FileAssert has to guard itself, and the YAML 1.2
///     scalar rules), so that a SharpYaml upgrade that changes one of them fails here first. They use only the public
///     API of the package, with explicit options and never the unbounded model loader.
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
    ///     Verifies that the assembly is the version that was reviewed. A different version fails here first, so that
    ///     an upgrade re-runs the tests below, the documentation, and the fuzz campaigns on purpose.
    /// </summary>
    [Fact]
    public void SharpYaml_Assembly_IsTheReviewedVersion()
    {
        // Arrange
        var assembly = typeof(YamlSerializer).Assembly;

        // Act
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        // Assert
        Assert.NotNull(version);
        Assert.StartsWith("3.19.1", version, StringComparison.Ordinal);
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
    ///     Verifies that a mapping that holds a key twice loads, and that a keyed lookup of such a mapping throws
    ///     <see cref="ArgumentException"/>, which is why FileAssert detects a repeated key itself and reads a mapping
    ///     only by enumeration.
    /// </summary>
    [Fact]
    public void SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException()
    {
        // Act
        var root = Assert.IsType<YamlMapping>(YamlSerializer.Deserialize<YamlElement>("a: 1\nb: 2\na: 3\n", Options));

        // Assert - three entries, and a lookup of any key (even a missing one) throws
        Assert.Equal(3, root.Count);
        Assert.Throws<ArgumentException>(() => root.ContainsKey("missing"));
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
