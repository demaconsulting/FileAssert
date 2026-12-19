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
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace DemaConsulting.FileAssert.Tests.Utilities;

/// <summary>
///     Unit tests for the <see cref="SafeYamlLoader"/> class.
/// </summary>
public sealed class SafeYamlLoaderTests
{
    /// <summary>
    ///     Loads the text through the loader and returns the stream.
    /// </summary>
    /// <param name="yaml">The YAML text.</param>
    /// <returns>The loaded stream.</returns>
    private static YamlStream LoadText(string yaml)
    {
        var stream = new YamlStream();
        using var reader = new StringReader(yaml);
        SafeYamlLoader.Load(stream, reader);
        return stream;
    }

    /// <summary>
    ///     Verifies that a mapping key that is an alias of an anchor defined later is refused as a parse error
    ///     (YamlDotNet overflows the stack on it), and that the message names the alias.
    /// </summary>
    [Theory]
    [InlineData("a: 1\n*b: &b 1\n")]
    [InlineData("{a: 1, *b : &b 1}")]
    [InlineData("a: 1\n? *b\n: &b 1\n")]
    [InlineData("a: 1\n*b: &b\n  z: 1\n")]
    public void SafeYamlLoader_Load_ForwardAliasKey_ThrowsYamlException(string yaml)
    {
        // Act
        var exception = Assert.Throws<YamlException>(() => LoadText(yaml));

        // Assert - the message names the alias
        Assert.Contains("'*b'", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an alias key of an anchor defined earlier loads and resolves.
    /// </summary>
    [Fact]
    public void SafeYamlLoader_Load_BackwardAliasKey_Loads()
    {
        // Act
        var stream = LoadText("x: &a 1\ny: 2\n*a: z\n");

        // Assert - the three entries are there
        var root = Assert.IsType<YamlMappingNode>(stream.Documents[0].RootNode);
        Assert.Equal(3, root.Children.Count);
    }

    /// <summary>
    ///     Verifies that an alias that is a value or a sequence item loads even when its anchor is defined later.
    /// </summary>
    [Theory]
    [InlineData("a: *b\nb: &b 1\n")]
    [InlineData("[a, *b, &b 1]")]
    [InlineData("- &b 1\n- *b\n")]
    public void SafeYamlLoader_Load_AliasValue_Loads(string yaml)
    {
        // Act
        var stream = LoadText(yaml);

        // Assert
        Assert.Single(stream.Documents);
    }

    /// <summary>
    ///     Verifies that anchors do not carry over from one document of a stream to the next.
    /// </summary>
    [Fact]
    public void SafeYamlLoader_Load_AnchorFromPreviousDocument_IsNotDefined()
    {
        // Act & Assert - the second document uses an alias key whose anchor is only in the first document
        Assert.Throws<YamlException>(() => LoadText("--- &a x\n--- {*a : 1, b: 2}\n"));
    }

    /// <summary>
    ///     Verifies that an alias inside a mapping key is refused when it refers to a collection (the hash code of a
    ///     key that holds a collection that contains itself recurses without end, found by fuzzing), also when the
    ///     alias is nested in a key that is a collection and when the collection is the enclosing mapping.
    /// </summary>
    [Theory]
    [InlineData("x: &a [1]\n*a: 1\n")]
    [InlineData("x: &a {b: 1}\ny: 2\n*a: 1\n")]
    [InlineData("&a {b: *a, *a : 1}")]
    [InlineData("&a {*a : x}\n")]
    [InlineData("x: &a [1]\n? [*a]\n: 2\n")]
    [InlineData("&base\n  : *x *base\n  : *base\n  :")]
    public void SafeYamlLoader_Load_CollectionAliasInKey_ThrowsYamlException(string yaml)
    {
        // Act & Assert
        Assert.Throws<YamlException>(() => LoadText(yaml));
    }

    /// <summary>
    ///     Verifies that an alias of an earlier scalar is accepted inside a key, also inside a key that is a collection.
    /// </summary>
    [Fact]
    public void SafeYamlLoader_Load_ScalarAliasInCollectionKey_Loads()
    {
        // Act
        var stream = LoadText("x: &a 1\n? [*a]\n: 2\n");

        // Assert
        Assert.Single(stream.Documents);
    }

    /// <summary>
    ///     Verifies that an anchor that is redefined on a collection no longer counts as a scalar.
    /// </summary>
    [Fact]
    public void SafeYamlLoader_Load_AnchorRedefinedOnCollection_IsNotAScalar()
    {
        // Act & Assert
        Assert.Throws<YamlException>(() => LoadText("x: &a 1\ny: &a [2]\n*a: 3\n"));
    }

    /// <summary>
    ///     Verifies that malformed YAML still reports the parser's own error.
    /// </summary>
    [Fact]
    public void SafeYamlLoader_Load_InvalidYaml_ThrowsYamlException()
    {
        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => LoadText("tests: ["));
    }

    /// <summary>
    ///     Verifies that a null argument is rejected.
    /// </summary>
    [Fact]
    public void SafeYamlLoader_Load_NullArguments_ThrowsArgumentNullException()
    {
        // Act & Assert
        using var reader = new StringReader("a: 1");
        Assert.Throws<ArgumentNullException>(() => SafeYamlLoader.Load(null!, reader));
        Assert.Throws<ArgumentNullException>(() => SafeYamlLoader.Load(new YamlStream(), null!));
    }
}
