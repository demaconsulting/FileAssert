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
using DemaConsulting.FileAssert.Configuration;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace DemaConsulting.FileAssert.Tests.Configuration;

/// <summary>
///     Unit tests for the <see cref="FileAssertConfigSchema"/> class.
/// </summary>
[Collection("Sequential")]
public class FileAssertConfigSchemaTests
{
    /// <summary>
    ///     The keys of a file entry, in declaration order, as <see cref="FileAssertConfigSchema.Suggest"/> sees them.
    /// </summary>
    private static readonly string[] FileKeys =
    [
        "pattern", "min", "max", "count", "min-size", "max-size", "text", "pdf", "xml", "html", "yaml", "json", "zip"
    ];

    /// <summary>
    ///     Builds a configuration document with one test whose single file entry holds the given body.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    /// <returns>The YAML text of the whole configuration.</returns>
    private static string ConfigWithFileEntry(string fileEntryBody)
    {
        // Indent the body so that it sits at the same level as the 'pattern' key (8 spaces)
        var indented = string.Join(
            Environment.NewLine,
            fileEntryBody.Split('\n').Select(line => "        " + line.TrimEnd('\r')));
        return $"tests:\n  - name: t\n    files:\n      - pattern: a\n{indented}\n";
    }

    /// <summary>
    ///     Verifies that Validate reports an unknown key with its full path and its line and column.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKey_ThrowsWithPathLineAndColumn()
    {
        // Arrange - 'szie' sits at line 5, column 9 (eight spaces of indent)
        const string Yaml = """
            tests:
              - name: t
                files:
                  - pattern: a
                    szie: 1
            """;

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal(
            "Unknown key 'szie' in tests[0].files[0] (line 5, column 9) - did you mean 'min-size'?",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports an unknown key without a suggestion when no known key is close.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKeyWithoutCloseMatch_ThrowsWithoutSuggestion()
    {
        // Arrange
        const string Yaml = """
            tests:
              - name: t
                files:
                  - pattern: a
                    mincount: 1
            """;

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal("Unknown key 'mincount' in tests[0].files[0] (line 5, column 9)", exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports an unknown top-level key as such.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TopLevelUnknownKey_ThrowsAtTheTopLevel()
    {
        // Arrange - the valid 'tests' key comes first, so the unknown key is on line 4
        const string Yaml = """
            tests:
              - name: t
                files: []
            teests: 1
            """;

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal(
            "Unknown key 'teests' at the top level (line 4, column 1) - did you mean 'tests'?",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate finds an unknown key in every block of the schema and reports its path.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    /// <param name="expectedPath">The path that the error must name.</param>
    [Theory]
    [InlineData("bogus: 1", "tests[0].files[0]")]
    [InlineData("text:\n  - contains: x\n    bogus: 1", "tests[0].files[0].text[0]")]
    [InlineData("pdf:\n  bogus: 1", "tests[0].files[0].pdf")]
    [InlineData("pdf:\n  metadata:\n    - field: Title\n      bogus: 1", "tests[0].files[0].pdf.metadata[0]")]
    [InlineData("pdf:\n  pages:\n    bogus: 1", "tests[0].files[0].pdf.pages")]
    [InlineData("pdf:\n  text:\n    - contains: x\n      bogus: 1", "tests[0].files[0].pdf.text[0]")]
    [InlineData("pdf:\n  version:\n    bogus: 1", "tests[0].files[0].pdf.version")]
    [InlineData("pdf:\n  conformance:\n    bogus: 1", "tests[0].files[0].pdf.conformance")]
    [InlineData("pdf:\n  signatures:\n    bogus: 1", "tests[0].files[0].pdf.signatures")]
    [InlineData("pdf:\n  signatures:\n    count:\n      bogus: 1", "tests[0].files[0].pdf.signatures.count")]
    [InlineData("pdf:\n  attachments:\n    bogus: 1", "tests[0].files[0].pdf.attachments")]
    [InlineData("pdf:\n  bookmarks:\n    bogus: 1", "tests[0].files[0].pdf.bookmarks")]
    [InlineData("pdf:\n  form-fields:\n    bogus: 1", "tests[0].files[0].pdf.form-fields")]
    [InlineData("xml:\n  - query: /a\n    bogus: 1", "tests[0].files[0].xml[0]")]
    [InlineData("html:\n  - query: //a\n    bogus: 1", "tests[0].files[0].html[0]")]
    [InlineData("yaml:\n  - query: a\n    bogus: 1", "tests[0].files[0].yaml[0]")]
    [InlineData("json:\n  - query: $.a\n    bogus: 1", "tests[0].files[0].json[0]")]
    [InlineData("zip:\n  bogus: 1", "tests[0].files[0].zip")]
    [InlineData("zip:\n  files:\n    - pattern: b\n    - pattern: c\n      bogus: 1", "tests[0].files[0].zip.files[1]")]
    [InlineData(
        "zip:\n  files:\n    - pattern: b\n      zip:\n        files:\n          - pattern: c\n            bogus: 1",
        "tests[0].files[0].zip.files[0].zip.files[0]")]
    public void FileAssertConfigSchema_Validate_UnknownKeyInEveryBlock_ReportsPath(
        string fileEntryBody, string expectedPath)
    {
        // Arrange
        var yaml = ConfigWithFileEntry(fileEntryBody);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.StartsWith($"Unknown key 'bogus' in {expectedPath} (line ", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate reports an unknown key in a test entry (the level above the file entries).
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKeyInTest_ReportsTestPath()
    {
        // Arrange - 'tag' is a misspelling of 'tags'
        const string Yaml = """
            tests:
              - name: t
                tag: [a]
                files:
                  - pattern: a
            """;

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal("Unknown key 'tag' in tests[0] (line 3, column 5) - did you mean 'tags'?", exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports the first unknown key in document order, not a later one.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_FirstUnknownKeyInDocumentOrder_Reported()
    {
        // Arrange - an unknown key deep in the first test comes before the one in the second test
        const string Yaml = """
            tests:
              - name: a
                files:
                  - pattern: a
                    first: 1
                    second: 2
              - name: b
                third: 3
            """;

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.StartsWith("Unknown key 'first' in tests[0].files[0] (line 5", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate reports a section written with no value, as <c>[]</c>, or as <c>{}</c>,
    ///     naming the section, its path, and its line and column.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    /// <param name="key">The key of the empty section.</param>
    /// <param name="path">The path of the mapping that holds the key.</param>
    /// <param name="line">The line of the key (1-based).</param>
    /// <param name="column">The column of the key (1-based).</param>
    [Theory]
    [InlineData("text:", "text", "tests[0].files[0]", 5, 9)]
    [InlineData("text: []", "text", "tests[0].files[0]", 5, 9)]
    [InlineData("text: ~", "text", "tests[0].files[0]", 5, 9)]
    [InlineData("xml: []", "xml", "tests[0].files[0]", 5, 9)]
    [InlineData("html: []", "html", "tests[0].files[0]", 5, 9)]
    [InlineData("yaml: []", "yaml", "tests[0].files[0]", 5, 9)]
    [InlineData("json: []", "json", "tests[0].files[0]", 5, 9)]
    [InlineData("json:", "json", "tests[0].files[0]", 5, 9)]
    [InlineData("pdf:", "pdf", "tests[0].files[0]", 5, 9)]
    [InlineData("pdf: {}", "pdf", "tests[0].files[0]", 5, 9)]
    [InlineData("pdf:\n  metadata: []", "metadata", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  text: []", "text", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  pages: {}", "pages", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  version: {}", "version", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  conformance: {}", "conformance", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  signatures: {}", "signatures", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  signatures:\n    count: {}", "count", "tests[0].files[0].pdf.signatures", 7, 13)]
    [InlineData("pdf:\n  attachments: {}", "attachments", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  bookmarks:", "bookmarks", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  form-fields: {}", "form-fields", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("zip:", "zip", "tests[0].files[0]", 5, 9)]
    [InlineData("zip: {}", "zip", "tests[0].files[0]", 5, 9)]
    [InlineData(
        "zip:\n  files:\n    - pattern: b\n      zip: {}",
        "zip",
        "tests[0].files[0].zip.files[0]",
        8,
        15)]
    public void FileAssertConfigSchema_Validate_EmptySection_ThrowsWithPathLineAndColumn(
        string fileEntryBody, string key, string path, int line, int column)
    {
        // Arrange
        var yaml = ConfigWithFileEntry(fileEntryBody);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.Equal(
            $"Empty section '{key}' in {path} (line {line}, column {column})" +
            " - it would check nothing; add a check or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports a scalar key written with no value, naming the key, its path, and
    ///     its line and column.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    /// <param name="key">The key that has no value.</param>
    /// <param name="path">The path of the mapping that holds the key.</param>
    /// <param name="line">The line of the key (1-based).</param>
    /// <param name="column">The column of the key (1-based).</param>
    [Theory]
    [InlineData("min-size:", "min-size", "tests[0].files[0]", 5, 9)]
    [InlineData("max-size: ~", "max-size", "tests[0].files[0]", 5, 9)]
    [InlineData("count: null", "count", "tests[0].files[0]", 5, 9)]
    [InlineData("min: Null", "min", "tests[0].files[0]", 5, 9)]
    [InlineData("max: NULL", "max", "tests[0].files[0]", 5, 9)]
    [InlineData("min-size: !!null x", "min-size", "tests[0].files[0]", 5, 9)]
    [InlineData("pdf:\n  tagged:", "tagged", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  password: ~", "password", "tests[0].files[0].pdf", 6, 11)]
    [InlineData("pdf:\n  pages:\n    min:", "min", "tests[0].files[0].pdf.pages", 7, 13)]
    [InlineData("pdf:\n  version:\n    max:", "max", "tests[0].files[0].pdf.version", 7, 13)]
    [InlineData("pdf:\n  signatures:\n    valid:", "valid", "tests[0].files[0].pdf.signatures", 7, 13)]
    [InlineData("pdf:\n  metadata:\n    - field:", "field", "tests[0].files[0].pdf.metadata[0]", 7, 15)]
    [InlineData("text:\n  - contains:", "contains", "tests[0].files[0].text[0]", 6, 13)]
    [InlineData("xml:\n  - query:", "query", "tests[0].files[0].xml[0]", 6, 13)]
    [InlineData("xml:\n  - query: //a\n    min:", "min", "tests[0].files[0].xml[0]", 7, 13)]
    public void FileAssertConfigSchema_Validate_EmptyKey_ThrowsNoValue(
        string fileEntryBody, string key, string path, int line, int column)
    {
        // Arrange
        var yaml = ConfigWithFileEntry(fileEntryBody);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.Equal(
            $"Key '{key}' in {path} has no value (line {line}, column {column})" +
            " - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports a test entry written with no name value.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TestNameWithoutValue_ThrowsNoValue()
    {
        // Arrange - 'name:' has no value, which the deserializer would read as an absent name
        const string Yaml = "tests:\n  - name:\n    files:\n      - pattern: a\n";

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal(
            "Key 'name' in tests[0] has no value (line 2, column 5) - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports a list item that is null or <c>{}</c>, naming the item's path and line.
    /// </summary>
    /// <param name="yaml">The configuration document.</param>
    /// <param name="path">The path of the empty item, ending in its index.</param>
    /// <param name="line">The line of the item (1-based).</param>
    [Theory]
    [InlineData("tests:\n  -\n", "tests[0]", 2)]
    [InlineData("tests:\n  - {}\n", "tests[0]", 2)]
    [InlineData("tests:\n  - name: t\n    files:\n      -\n", "tests[0].files[0]", 4)]
    [InlineData("tests:\n  - name: t\n    files:\n      - {}\n", "tests[0].files[0]", 4)]
    [InlineData(
        "tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - contains: x\n          -\n",
        "tests[0].files[0].text[1]",
        7)]
    [InlineData(
        "tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - {}\n",
        "tests[0].files[0].text[0]",
        6)]
    [InlineData(
        "tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          metadata:\n            -\n",
        "tests[0].files[0].pdf.metadata[0]",
        7)]
    [InlineData(
        "tests:\n  - name: t\n    files:\n      - pattern: a\n        xml:\n          - ~\n",
        "tests[0].files[0].xml[0]",
        6)]
    [InlineData(
        "tests:\n  - name: t\n    files:\n      - pattern: a\n        zip:\n          files:\n            -\n",
        "tests[0].files[0].zip.files[0]",
        7)]
    public void FileAssertConfigSchema_Validate_EmptyItem_ThrowsWithPathAndLine(string yaml, string path, int line)
    {
        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.StartsWith($"Empty item in {path} (line {line}, column ", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(" - add a check or remove it", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate leaves the <c>tests</c> and <c>files</c> lists, and a list of tags, to the
    ///     messages that the loader and the modeling classes already give for them.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ContainerAndTagLists_NotReported()
    {
        // Arrange - documents with an absent or empty container list or tag list
        string[] documents =
        [
            "tests:",
            "tests: []",
            "tests:\n  - name: t\n    files:",
            "tests:\n  - name: t\n    files: []",
            "tests:\n  - name: t\n    tags:\n    files:\n      - pattern: a",
            "tests:\n  - name: t\n    tags: []\n    files:\n      - pattern: a",
            "tests:\n  - name: t\n    files:\n      - pattern: a\n        zip:\n          files:",
            "tests:\n  - name: t\n    files:\n      - pattern: a\n        zip:\n          files: []"
        ];

        // Act - collect the documents that the walk reports
        var reported = documents
            .Where(yaml => Record.Exception(() => FileAssertConfigSchema.Validate(yaml)) != null)
            .ToList();

        // Assert - none is reported by the walk
        Assert.Empty(reported);
    }

    /// <summary>
    ///     Verifies that Validate treats a quoted empty string, and a quoted spelling of null, as a value
    ///     rather than as a missing value, because only a plain scalar resolves to null.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    [Theory]
    [InlineData("text:\n  - contains: \"\"")]
    [InlineData("text:\n  - contains: ''")]
    [InlineData("text:\n  - contains: \"null\"")]
    [InlineData("text:\n  - contains: '~'")]
    [InlineData("pdf:\n  password: \"\"")]
    public void FileAssertConfigSchema_Validate_QuotedEmptyString_IsAValue(string fileEntryBody)
    {
        // Act
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(ConfigWithFileEntry(fileEntryBody)));

        // Assert - the walk raises none of its errors; the modeling classes judge the value itself
        Assert.IsNotType<InvalidOperationException>(exception);
    }

    /// <summary>
    ///     Verifies that Validate reports the first problem in document order when an unknown key and an
    ///     empty section are both present.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    /// <param name="expectedStart">The start of the message that must be reported.</param>
    [Theory]
    [InlineData("bogus: 1\ntext:", "Unknown key 'bogus' in tests[0].files[0] (line 5")]
    [InlineData("text:\nbogus: 1", "Empty section 'text' in tests[0].files[0] (line 5")]
    [InlineData("min-size:\ntext:", "Key 'min-size' in tests[0].files[0] has no value (line 5")]
    public void FileAssertConfigSchema_Validate_FirstProblemInDocumentOrder_Reported(
        string fileEntryBody, string expectedStart)
    {
        // Arrange
        var yaml = ConfigWithFileEntry(fileEntryBody);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.StartsWith(expectedStart, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate accepts every key of the schema in its place.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_AllKnownKeys_NoError()
    {
        // Arrange - a document that uses every key of the schema (only the keys are checked, not the values)
        const string Yaml = """
            tests:
              - name: all
                tags: [a, b]
                files:
                  - pattern: "*.x"
                    min: 1
                    max: 2
                    count: 1
                    min-size: 1
                    max-size: 2
                    text:
                      - contains: a
                      - does-not-contain: a
                      - matches: a
                      - does-not-contain-regex: a
                    pdf:
                      metadata:
                        - field: Title
                          contains: a
                          matches: a
                      pages:
                        min: 1
                        max: 2
                      text:
                        - contains: a
                      password: p
                      version:
                        min: "1.4"
                        max: "2.0"
                      tagged: true
                      encrypted: false
                      conformance:
                        pdfa: 2b
                        pdfua: 1
                      pdfa-clean: true
                      pdfua-clean: true
                      signatures:
                        count:
                          min: 1
                          max: 2
                        valid: true
                        trusted: true
                        covers-whole-file: true
                      attachments:
                        min: 0
                        max: 1
                      bookmarks:
                        min: 0
                        max: 1
                      form-fields:
                        min: 0
                        max: 1
                      well-formed: true
                      text-complete: true
                      hidden-text: false
                    xml:
                      - query: /a
                        count: 1
                        min: 1
                        max: 1
                    html:
                      - query: //a
                        count: 1
                    yaml:
                      - query: a
                        min: 1
                    json:
                      - query: $.a
                        max: 1
                    zip:
                      files:
                        - pattern: inner
                          zip:
                            files:
                              - pattern: innermost
            """;

        // Act & Assert - nothing is thrown
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Null(exception);
    }

    /// <summary>
    ///     Verifies that every property of the schema classes has a YAML alias, so that the reflection-derived
    ///     schema cannot silently miss a key that a property is meant to read.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_EveryDtoPropertyHasAlias()
    {
        // Arrange - the data classes of the configuration namespace
        var dataTypes = typeof(FileAssertConfigData).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(FileAssertConfigData).Namespace && type.Name.EndsWith("Data"))
            .ToList();

        // Act - collect the properties that have no alias
        var withoutAlias = dataTypes
            .SelectMany(type => type.GetProperties().Select(property => (type, property)))
            .Where(item => item.property.GetCustomAttribute<YamlMemberAttribute>()?.Alias == null)
            .Select(item => $"{item.type.Name}.{item.property.Name}")
            .ToList();

        // Assert
        Assert.NotEmpty(dataTypes);
        Assert.Empty(withoutAlias);
    }

    /// <summary>
    ///     Verifies that Validate leaves a value of the wrong shape, and a document with no mapping to check
    ///     (empty, comment-only, or with a root that is not a mapping), to the deserializer.
    /// </summary>
    /// <param name="yaml">A document with a value of the wrong shape or with no mapping at its root.</param>
    [Theory]
    [InlineData("tests: foo")]
    [InlineData("tests:")]
    [InlineData("tests:\n  - foo")]
    [InlineData("tests:\n  - name: t\n    files: foo")]
    [InlineData("tests:\n  - name: t\n    files: [a, b]")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf: [1, 2]")]
    [InlineData("tests:\n  - name: t\n    tags:\n      - a")]
    [InlineData("")]
    [InlineData("# only a comment")]
    [InlineData("- a\n- b")]
    [InlineData("just a scalar")]
    public void FileAssertConfigSchema_Validate_ShapeMismatch_DoesNotThrow(string yaml)
    {
        // Act
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(yaml));

        // Assert
        Assert.Null(exception);
    }

    /// <summary>
    ///     Verifies that Validate lets a YAML syntax error through as the parser's exception.
    /// </summary>
    /// <param name="yaml">An invalid document.</param>
    [Theory]
    [InlineData("tests: [")]
    [InlineData("tests: []\ntests: []")]
    public void FileAssertConfigSchema_Validate_InvalidYaml_ThrowsYamlException(string yaml)
    {
        // Act & Assert - the second row repeats a key
        Assert.ThrowsAny<YamlException>(() => FileAssertConfigSchema.Validate(yaml));
    }

    /// <summary>
    ///     Verifies that Validate reports a key that is not a plain scalar as an unknown key.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_NonScalarKey_ThrowsUnknownKey()
    {
        // Arrange - a sequence used as a mapping key
        const string Yaml = "? [a, b]\n: c\n";

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.StartsWith("Unknown key '<non-scalar key>' at the top level", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate throws <see cref="ArgumentNullException"/> when the text is null.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_NullText_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertConfigSchema.Validate(null!));
    }

    /// <summary>
    ///     Verifies that Suggest finds the key that a typing slip stands for.
    /// </summary>
    /// <param name="key">The unknown key as written.</param>
    /// <param name="expected">The key that must be suggested.</param>
    [Theory]
    [InlineData("szie", "min-size")]
    [InlineData("size", "min-size")]
    [InlineData("txt", "text")]
    [InlineData("counts", "count")]
    [InlineData("patern", "pattern")]
    [InlineData("min-sise", "min-size")]
    [InlineData("PATTERN", "pattern")]
    [InlineData("Pattern", "pattern")]
    [InlineData("min_size", "min-size")]
    public void FileAssertConfigSchema_Suggest_CloseFileKey_ReturnsKnownKey(string key, string expected)
    {
        // Act
        var suggestion = FileAssertConfigSchema.Suggest(key, FileKeys);

        // Assert
        Assert.Equal(expected, suggestion);
    }

    /// <summary>
    ///     Verifies that Suggest finds a close key among the keys of other levels of the schema.
    /// </summary>
    /// <param name="key">The unknown key as written.</param>
    /// <param name="knownKeys">The known keys of the level, comma separated.</param>
    /// <param name="expected">The key that must be suggested.</param>
    [Theory]
    [InlineData("tag", "name,tags,files", "tags")]
    [InlineData("teests", "tests", "tests")]
    [InlineData("contain", "contains,does-not-contain,matches,does-not-contain-regex", "contains")]
    [InlineData("match", "contains,does-not-contain,matches,does-not-contain-regex", "matches")]
    public void FileAssertConfigSchema_Suggest_CloseKeyOfOtherLevel_ReturnsKnownKey(
        string key, string knownKeys, string expected)
    {
        // Act
        var suggestion = FileAssertConfigSchema.Suggest(key, knownKeys.Split(','));

        // Assert
        Assert.Equal(expected, suggestion);
    }

    /// <summary>
    ///     Verifies that Suggest returns nothing when no known key is close.
    /// </summary>
    /// <param name="key">The unknown key as written.</param>
    [Theory]
    [InlineData("mincount")]
    [InlineData("tag")]
    [InlineData("bogus")]
    [InlineData("ab")]
    [InlineData("")]
    public void FileAssertConfigSchema_Suggest_NoCloseKey_ReturnsNull(string key)
    {
        // Act - 'tag' is three edits from nothing in a file entry
        var suggestion = FileAssertConfigSchema.Suggest(key, FileKeys);

        // Assert
        Assert.Null(suggestion);
    }

    /// <summary>
    ///     Verifies that Suggest prefers a whole-key match over a hyphen-segment match.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Suggest_WholeKeyAndSegmentMatch_PrefersWholeKey()
    {
        // Arrange - 'max' is a whole key and also a segment of 'max-size'; 'min-size' comes first
        string[] known = ["min-size", "max-size", "max"];

        // Act
        var suggestion = FileAssertConfigSchema.Suggest("max", known);

        // Assert
        Assert.Equal("max", suggestion);
    }

    /// <summary>
    ///     Verifies that Suggest sends a tie to the key declared first.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Suggest_Tie_ReturnsFirstDeclaredKey()
    {
        // Arrange - 'cat' is one edit from both 'bat' and 'hat'
        string[] known = ["bat", "hat"];

        // Act
        var suggestion = FileAssertConfigSchema.Suggest("cat", known);

        // Assert
        Assert.Equal("bat", suggestion);
    }

    /// <summary>
    ///     Verifies that Suggest throws <see cref="ArgumentNullException"/> for a null argument.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Suggest_NullArguments_ThrowArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertConfigSchema.Suggest(null!, FileKeys));
        Assert.Throws<ArgumentNullException>(() => FileAssertConfigSchema.Suggest("a", null!));
    }

    /// <summary>
    ///     Verifies that EditDistance counts insertions, deletions, substitutions, and transpositions.
    /// </summary>
    /// <param name="left">The first string.</param>
    /// <param name="right">The second string.</param>
    /// <param name="expected">The expected distance.</param>
    [Theory]
    [InlineData("", "", 0)]
    [InlineData("abc", "abc", 0)]
    [InlineData("abc", "", 3)]
    [InlineData("", "abc", 3)]
    [InlineData("a", "b", 1)]
    [InlineData("ab", "ba", 1)]
    [InlineData("size", "szie", 1)]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("ca", "abc", 3)]
    public void FileAssertConfigSchema_EditDistance_Pair_ReturnsDistance(string left, string right, int expected)
    {
        // Act & Assert - the distance is symmetric
        Assert.Equal(expected, FileAssertConfigSchema.EditDistance(left, right));
        Assert.Equal(expected, FileAssertConfigSchema.EditDistance(right, left));
    }

    /// <summary>
    ///     Verifies that EditDistance throws <see cref="ArgumentNullException"/> for a null argument.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_EditDistance_NullArguments_ThrowArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertConfigSchema.EditDistance(null!, "a"));
        Assert.Throws<ArgumentNullException>(() => FileAssertConfigSchema.EditDistance("a", null!));
    }
}
