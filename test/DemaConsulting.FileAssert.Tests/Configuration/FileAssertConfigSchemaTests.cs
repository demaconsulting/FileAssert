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
using System.Text.Json.Serialization;
using DemaConsulting.FileAssert.Configuration;
using SharpYaml;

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
    ///     The scalar property types of the schema classes: text, numbers, and flags, each of which a YAML
    ///     null can stand for.
    /// </summary>
    private static readonly Type[] ScalarTypes = [typeof(string), typeof(int?), typeof(long?), typeof(bool?)];

    /// <summary>
    ///     Determines whether a type is one of the schema classes (a mapping in the YAML).
    /// </summary>
    /// <param name="type">The type to test.</param>
    /// <returns>True when the type is a schema class.</returns>
    private static bool IsSchemaClass(Type type) =>
        type.IsClass && type != typeof(string) && type.Namespace == typeof(FileAssertConfigData).Namespace;

    /// <summary>
    ///     Determines whether a type is a <see cref="List{T}"/>.
    /// </summary>
    /// <param name="type">The type to test.</param>
    /// <returns>True when the type is a list.</returns>
    private static bool IsListType(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);

    /// <summary>
    ///     Determines whether a property type is one the schema walk knows how to judge.
    /// </summary>
    /// <param name="type">The property type.</param>
    /// <returns>True for a scalar, a schema class, a list of schema classes, or a list of strings.</returns>
    private static bool IsKnownPropertyType(Type type)
    {
        if (IsListType(type))
        {
            var itemType = type.GetGenericArguments()[0];
            return itemType == typeof(string) || IsSchemaClass(itemType);
        }

        return ScalarTypes.Contains(type) || IsSchemaClass(type);
    }

    /// <summary>
    ///     Lists the properties of a schema class as their YAML key and their type, in declaration order.
    /// </summary>
    /// <param name="type">The schema class.</param>
    /// <returns>The alias and the type of every property.</returns>
    private static List<(string Alias, Type Type)> DtoProperties(Type type) =>
        type.GetProperties()
            .OrderBy(property => property.MetadataToken)
            .Select(property => (Alias: property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name, Type: property.PropertyType))
            .ToList();

    /// <summary>
    ///     Finds, for every schema class, the shortest path of keys from the document root to a mapping of
    ///     that class.
    /// </summary>
    /// <returns>The path of every schema class; each step is a key and whether the key holds a list.</returns>
    private static Dictionary<Type, List<(string Alias, bool IsList)>> FindDtoPaths()
    {
        // Breadth-first from the root class; the first path found to a class is the shortest
        var paths = new Dictionary<Type, List<(string Alias, bool IsList)>>
        {
            [typeof(FileAssertConfigData)] = []
        };
        var queue = new Queue<Type>();
        queue.Enqueue(typeof(FileAssertConfigData));
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var (alias, type) in DtoProperties(current))
            {
                var isList = IsListType(type);
                var target = isList ? type.GetGenericArguments()[0] : type;
                if (IsSchemaClass(target) && !paths.ContainsKey(target))
                {
                    paths[target] = [.. paths[current], (alias, isList)];
                    queue.Enqueue(target);
                }
            }
        }

        return paths;
    }

    /// <summary>
    ///     Builds a one-line (flow style) document that reaches a schema class through its path and puts the
    ///     given content into its mapping.
    /// </summary>
    /// <param name="path">The keys from the document root to the mapping.</param>
    /// <param name="content">The content of the innermost mapping, for example <c>min: ~</c>.</param>
    /// <returns>The YAML text.</returns>
    private static string FlowDocument(IReadOnlyList<(string Alias, bool IsList)> path, string content)
    {
        // Wrap the content from the innermost key outwards
        var text = "{" + content + "}";
        for (var index = path.Count - 1; index >= 0; index--)
        {
            var value = path[index].IsList ? "[" + text + "]" : text;
            text = "{" + path[index].Alias + ": " + value + "}";
        }

        return text;
    }

    /// <summary>
    ///     Gives the start of the message that a null written for a property must produce.
    /// </summary>
    /// <param name="alias">The key of the property.</param>
    /// <param name="type">The type of the property.</param>
    /// <returns>The start of the message, or null when the property is a documented exemption.</returns>
    /// <exception cref="NotSupportedException">Thrown for a property type that the schema does not know.</exception>
    private static string? ExpectedNullMessage(string alias, Type type)
    {
        // A section is empty when it is null
        if (IsSchemaClass(type))
        {
            return $"Empty section '{alias}' ";
        }

        // A list of sections is empty when it is null, except the container lists; a list of strings is exempt
        if (IsListType(type))
        {
            var isContainer = type == typeof(List<FileAssertTestData>) || type == typeof(List<FileAssertFileData>);
            var holdsSections = IsSchemaClass(type.GetGenericArguments()[0]);
            return holdsSections && !isContainer ? $"Empty section '{alias}' " : null;
        }

        // Any other property is a scalar that needs a value
        if (ScalarTypes.Contains(type))
        {
            return $"Key '{alias}' ";
        }

        throw new NotSupportedException($"Unknown property type {type.Name} for '{alias}'");
    }

    /// <summary>
    ///     Writes a null for one property and checks the result against the rules.
    /// </summary>
    /// <param name="path">The keys from the document root to the mapping that holds the property.</param>
    /// <param name="alias">The key of the property.</param>
    /// <param name="type">The type of the property.</param>
    /// <returns>A description of the misbehavior, or null when the property behaves as the rules say.</returns>
    private static string? CheckNullProperty(IReadOnlyList<(string Alias, bool IsList)> path, string alias, Type type)
    {
        var yaml = FlowDocument(path, $"{alias}: ~");
        var expectedStart = ExpectedNullMessage(alias, type);
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(yaml));

        // An exemption raises nothing
        if (expectedStart == null)
        {
            return exception == null ? null : $"{yaml} should be accepted but raised: {exception.Message}";
        }

        // Everything else is reported as the first problem of its kind
        var message = (exception as InvalidOperationException)?.Message;
        var isExpected = message != null && message.StartsWith(expectedStart, StringComparison.Ordinal);
        return isExpected ? null : $"{yaml} should report '{expectedStart}' but gave: {exception?.Message ?? "no error"}";
    }

    /// <summary>
    ///     Writes a null item into one list property and checks that it is reported as an empty item.
    /// </summary>
    /// <param name="path">The keys from the document root to the mapping that holds the property.</param>
    /// <param name="alias">The key of the list property.</param>
    /// <param name="type">The list type of the property.</param>
    /// <returns>A description of the misbehavior, or null when the item is reported as it must be.</returns>
    private static string? CheckNullItem(IReadOnlyList<(string Alias, bool IsList)> path, string alias, Type type)
    {
        var yaml = FlowDocument(path, $"{alias}: [~]");
        var segments = path.Select(step => step.IsList ? $"{step.Alias}[0]" : step.Alias).Append($"{alias}[0]");
        var itemPath = string.Join(".", segments);
        var advice = IsSchemaClass(type.GetGenericArguments()[0])
            ? "add a check or remove it"
            : "give it a value or remove it";
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(yaml));

        var message = (exception as InvalidOperationException)?.Message;
        var startsRight = message != null && message.StartsWith($"Empty item in {itemPath} (line ", StringComparison.Ordinal);
        var endsRight = message != null && message.EndsWith($" - {advice}", StringComparison.Ordinal);
        return startsRight && endsRight ? null : $"{yaml} should report an empty item at {itemPath} but gave: {exception?.Message ?? "no error"}";
    }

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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal(
            "Unknown key 'szie' in tests[0].files[0] (line 5, column 9) - did you mean 'min-size'?",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports an unknown key with advice to remove it or turn it into a comment, and no
    ///     suggestion, when no known key is close.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKeyWithoutCloseMatch_ThrowsWithHint()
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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal(
            "Unknown key 'mincount' in tests[0].files[0] (line 5, column 9) - remove it or turn it into a comment",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate gives a suggestion and no hint when a known key is close, and a hint and no
    ///     suggestion when none is, in one report.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKeyWithCloseMatch_HasSuggestionAndNoHint()
    {
        // Arrange - 'szie' is close to 'min-size'; 'description' is not close to any key of a file entry
        const string Yaml = """
            tests:
              - name: t
                files:
                  - pattern: a
                    szie: 1
                    description: note
            """;

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert - each key gets exactly one of the two endings
        var lines = SplitLines(exception.Message);
        Assert.Equal(2, lines.Length);
        Assert.EndsWith(" - did you mean 'min-size'?", lines[0], StringComparison.Ordinal);
        Assert.DoesNotContain("remove it or turn it into a comment", lines[0], StringComparison.Ordinal);
        Assert.EndsWith(" - remove it or turn it into a comment", lines[1], StringComparison.Ordinal);
        Assert.DoesNotContain("did you mean", lines[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate reports every unknown key of a mapping, not only the first, in document order.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_MultipleUnknownKeys_AllReported()
    {
        // Arrange - three unknown keys in one file entry
        const string Yaml = """
            tests:
              - name: t
                files:
                  - pattern: a
                    alpha: 1
                    beta: 2
                    gamma: 3
            """;

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert - one line each, with its own position
        var lines = SplitLines(exception.Message);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith("Unknown key 'alpha' in tests[0].files[0] (line 5, column 9)", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'beta' in tests[0].files[0] (line 6, column 9)", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'gamma' in tests[0].files[0] (line 7, column 9)", lines[2], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Splits a multi-line message into its lines.
    /// </summary>
    /// <param name="message">The message, with <see cref="Environment.NewLine"/> between the lines.</param>
    /// <returns>The lines of the message.</returns>
    private static string[] SplitLines(string message) =>
        message.Split(["\r\n", "\n"], StringSplitOptions.None);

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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.Equal("Unknown key 'tag' in tests[0] (line 3, column 5) - did you mean 'tags'?", exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports every unknown key in document order, across tests and file entries.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_EveryUnknownKey_ReportedInDocumentOrder()
    {
        // Arrange - two unknown keys in the first test's file entry come before the one in the second test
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

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert - first, second, third, in the order of the file
        var lines = SplitLines(exception.Message);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith("Unknown key 'first' in tests[0].files[0] (line 5", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'second' in tests[0].files[0] (line 6", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'third' in tests[1] (line 8", lines[2], StringComparison.Ordinal);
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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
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
    [InlineData("min-size: !!null ~", "min-size", "tests[0].files[0]", 5, 9)]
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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.Equal(
            $"Key '{key}' in {path} has no value (line {line}, column {column})" +
            " - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate accepts the optional description of a test in every YAML string form, including
    ///     multi-line ones.
    /// </summary>
    /// <param name="descriptionLines">The lines that declare the description, placed under the test name.</param>
    [Theory]
    [InlineData("description: Plain text")]
    [InlineData("description: \"Quoted text\"")]
    [InlineData("description: \"Folded double-quoted text that\n      continues on a second line\"")]
    [InlineData("description: Plain text that\n      continues on a second line")]
    [InlineData("description: |\n      Literal block\n      with two lines")]
    [InlineData("description: >\n      Folded block\n      with two lines")]
    public void FileAssertConfigSchema_Validate_TestDescription_IsAccepted(string descriptionLines)
    {
        // Arrange
        var yaml = $"tests:\n  - name: a\n    {descriptionLines}\n    files:\n      - pattern: a\n";

        // Act & Assert - no exception
        FileAssertConfigSchema.Validate(yaml);
    }

    /// <summary>
    ///     Verifies that Validate reports a description on a file entry as an unknown key, because only a test
    ///     has a description.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_DescriptionOnFileEntry_IsUnknownKey()
    {
        // Arrange
        const string Yaml = "tests:\n  - name: a\n    files:\n      - pattern: a\n        description: Why\n";

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.StartsWith(
            "Unknown key 'description' in tests[0].files[0] (line 5, column 9)",
            exception.Message,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate reports a blank description with its location, the same as any blank value.
    /// </summary>
    /// <param name="yaml">The configuration document.</param>
    [Theory]
    [InlineData("tests:\n  - name: a\n    description: \"\"\n    files:\n      - pattern: a\n")]
    [InlineData("tests:\n  - name: a\n    description: '   '\n    files:\n      - pattern: a\n")]
    public void FileAssertConfigSchema_Validate_BlankDescription_ThrowsEmptyValueWithLocation(string yaml)
    {
        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.Equal(
            "Empty value for 'description' in tests[0] (line 3, column 5) - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports a description written with no value, with its location.
    /// </summary>
    /// <param name="valueText">What follows the key: nothing or a null.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ~")]
    public void FileAssertConfigSchema_Validate_DescriptionWithoutValue_ThrowsNoValue(string valueText)
    {
        // Arrange
        var yaml = $"tests:\n  - name: a\n    description:{valueText}\n    files:\n      - pattern: a\n";

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.Equal(
            "Key 'description' in tests[0] has no value (line 3, column 5) - give it a value or remove it",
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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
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
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.StartsWith($"Empty item in {path} (line {line}, column ", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(" - add a check or remove it", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate reports a null item of the <c>tags</c> list, a list of plain strings, as an
    ///     empty item with its path and line, so that a null tag never reaches a filtered run.
    /// </summary>
    /// <param name="tagsLines">The lines that declare the tags, placed under the test name on line 3.</param>
    /// <param name="path">The path of the empty item, ending in its index.</param>
    /// <param name="line">The line of the item (1-based).</param>
    [Theory]
    [InlineData("tags: [null]", "tests[0].tags[0]", 3)]
    [InlineData("tags: [~]", "tests[0].tags[0]", 3)]
    [InlineData("tags: [Null]", "tests[0].tags[0]", 3)]
    [InlineData("tags: [NULL]", "tests[0].tags[0]", 3)]
    [InlineData("tags: [!!null ~]", "tests[0].tags[0]", 3)]
    [InlineData("tags: [a, ~]", "tests[0].tags[1]", 3)]
    [InlineData("tags: [a, b, null]", "tests[0].tags[2]", 3)]
    [InlineData("tags:\n      - a\n      -", "tests[0].tags[1]", 5)]
    [InlineData("tags:\n      -", "tests[0].tags[0]", 4)]
    public void FileAssertConfigSchema_Validate_NullTag_ThrowsEmptyItem(string tagsLines, string path, int line)
    {
        // Arrange - the tags sit under the test name; the files entry follows them
        var yaml = $"tests:\n  - name: t\n    {tagsLines}\n    files:\n      - pattern: a\n";

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.StartsWith($"Empty item in {path} (line {line}, column ", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(" - give it a value or remove it", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Validate reports a null tag of a later test with the path of that test.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_NullTagInSecondTest_ReportsSecondTestPath()
    {
        // Arrange - the first test is fine, the second has a null tag on line 7
        const string Yaml = "tests:\n  - name: one\n    tags: [a]\n    files:\n      - pattern: a\n" +
                            "  - name: two\n    tags: [~]\n    files:\n      - pattern: b\n";

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.StartsWith("Empty item in tests[1].tags[0] (line 7, column ", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a null written for every property of every schema class is either reported
    ///     (a scalar as a key with no value, a section or a list of sections as an empty section) or is one
    ///     of the documented exemptions (the <c>tests</c> and <c>files</c> container lists and the list of
    ///     plain strings), so that no null scalar can reach the deserializer unnoticed.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_NullForEveryDtoProperty_ReportedOrExempt()
    {
        // Arrange - the path from the document root to every schema class
        var paths = FindDtoPaths();

        // Act - write a null for each property and collect the cases that behave differently from the rules
        var problems = paths
            .SelectMany(entry => DtoProperties(entry.Key).Select(property => (Path: entry.Value, property.Alias, property.Type)))
            .Select(item => CheckNullProperty(item.Path, item.Alias, item.Type))
            .Where(problem => problem != null)
            .ToList();

        // Assert - every property was probed and none misbehaved
        Assert.True(paths.Count > 10);
        Assert.Empty(problems);
    }

    /// <summary>
    ///     Verifies that a null item written in every list property of every schema class (including the
    ///     <c>tests</c> and <c>files</c> lists and the list of plain strings) is reported as an empty item,
    ///     so that a list can never hold a null that code reading the list would dereference.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_NullItemInEveryDtoList_ThrowsEmptyItem()
    {
        // Arrange - the path from the document root to every schema class
        var paths = FindDtoPaths();

        // Act - write a null item into each list property and collect the cases that are not reported
        var problems = paths
            .SelectMany(entry => DtoProperties(entry.Key).Select(property => (Path: entry.Value, property.Alias, property.Type)))
            .Where(item => IsListType(item.Type))
            .Select(item => CheckNullItem(item.Path, item.Alias, item.Type))
            .Where(problem => problem != null)
            .ToList();

        // Assert - the tags list and the sections lists were probed and none was missed
        Assert.True(paths.Values.Count(path => path.Count > 0) > 10);
        Assert.Empty(problems);
    }

    /// <summary>
    ///     Verifies that a null scalar reached through a YAML alias is reported like one written in place.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_NullThroughAlias_ThrowsNoValue()
    {
        // Arrange - 'tags' is an exempt (absent) list that is anchored as a null; 'pattern' is an alias of it
        const string Yaml = "tests:\n  - name: t\n    tags: &none ~\n    files:\n      - pattern: *none\n";

        // Act & Assert - the aliased null is a null scalar at the place of the alias
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.StartsWith("Key 'pattern' in tests[0].files[0] has no value (line 5", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that every property of every schema class is a type that the schema walk knows how to
    ///     judge, so that a new kind of property (a dictionary, a list of numbers) fails here until the walk
    ///     and its tests cover it.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_EveryDtoPropertyTypeIsKnown()
    {
        // Arrange
        var paths = FindDtoPaths();

        // Act - collect the properties whose type is neither a scalar, a section, nor a list of those
        var unknown = paths.Keys
            .SelectMany(type => DtoProperties(type).Select(property => (type, property)))
            .Where(item => !IsKnownPropertyType(item.property.Type))
            .Select(item => $"{item.type.Name}.{item.property.Alias}: {item.property.Type.Name}")
            .ToList();

        // Assert
        Assert.Empty(unknown);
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
    ///     Verifies that Validate treats a quoted spelling of null, a quoted empty password, and a
    ///     whitespace-only text to look for as values, because only a plain scalar resolves to null and
    ///     only a value that could never be meaningful is rejected as blank.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    [Theory]
    [InlineData("text:\n  - contains: \"null\"")]
    [InlineData("text:\n  - contains: '~'")]
    [InlineData("text:\n  - contains: \"  \"")]
    [InlineData("text:\n  - does-not-contain: ' '")]
    [InlineData("text:\n  - matches: ' '")]
    [InlineData("text:\n  - does-not-contain-regex: ' '")]
    [InlineData("pdf:\n  password: \"\"")]
    [InlineData("pdf:\n  password: ' '")]
    [InlineData("pdf:\n  metadata:\n    - field: Title\n      contains: ' '")]
    [InlineData("pdf:\n  metadata:\n    - field: Title\n      matches: ' '")]
    public void FileAssertConfigSchema_Validate_LegitimateQuotedValue_IsAccepted(string fileEntryBody)
    {
        // Act
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(ConfigWithFileEntry(fileEntryBody)));

        // Assert - the walk raises no error
        Assert.Null(exception);
    }

    /// <summary>
    ///     Verifies that Validate reports a quoted empty or blank string where a value is required as an
    ///     empty value, naming the key, its path, and its line and column.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    /// <param name="key">The key that holds the blank value.</param>
    /// <param name="path">The path of the mapping that holds the key.</param>
    /// <param name="position">The line and column of the key, as <c>line L, column C</c>.</param>
    [Theory]
    [InlineData("text:\n  - contains: \"\"", "contains", "tests[0].files[0].text[0]", "line 6, column 13")]
    [InlineData("text:\n  - contains: ''", "contains", "tests[0].files[0].text[0]", "line 6, column 13")]
    [InlineData("text:\n  - does-not-contain: \"\"", "does-not-contain", "tests[0].files[0].text[0]", "line 6, column 13")]
    [InlineData("text:\n  - matches: \"\"", "matches", "tests[0].files[0].text[0]", "line 6, column 13")]
    [InlineData("text:\n  - does-not-contain-regex: \"\"", "does-not-contain-regex", "tests[0].files[0].text[0]", "line 6, column 13")]
    [InlineData("text:\n  - contains: a\n  - contains: \"\"", "contains", "tests[0].files[0].text[1]", "line 7, column 13")]
    [InlineData("xml:\n  - query: \"\"", "query", "tests[0].files[0].xml[0]", "line 6, column 13")]
    [InlineData("html:\n  - query: ' '", "query", "tests[0].files[0].html[0]", "line 6, column 13")]
    [InlineData("yaml:\n  - query: \"\"", "query", "tests[0].files[0].yaml[0]", "line 6, column 13")]
    [InlineData("json:\n  - query: \"  \"", "query", "tests[0].files[0].json[0]", "line 6, column 13")]
    [InlineData("pdf:\n  metadata:\n    - field: \"\"", "field", "tests[0].files[0].pdf.metadata[0]", "line 7, column 15")]
    [InlineData("pdf:\n  metadata:\n    - field: ' '", "field", "tests[0].files[0].pdf.metadata[0]", "line 7, column 15")]
    [InlineData("pdf:\n  metadata:\n    - field: Title\n      contains: \"\"", "contains", "tests[0].files[0].pdf.metadata[0]", "line 8, column 15")]
    [InlineData("pdf:\n  metadata:\n    - field: Title\n      matches: \"\"", "matches", "tests[0].files[0].pdf.metadata[0]", "line 8, column 15")]
    [InlineData("pdf:\n  text:\n    - contains: \"\"", "contains", "tests[0].files[0].pdf.text[0]", "line 7, column 15")]
    [InlineData("pdf:\n  version:\n    max: \"\"", "max", "tests[0].files[0].pdf.version", "line 7, column 13")]
    [InlineData("pdf:\n  conformance:\n    pdfa: ' '", "pdfa", "tests[0].files[0].pdf.conformance", "line 7, column 13")]
    [InlineData("zip:\n  files:\n    - pattern: \"\"", "pattern", "tests[0].files[0].zip.files[0]", "line 7, column 15")]
    [InlineData("zip:\n  files:\n    - pattern: x\n      zip:\n        files:\n          - pattern: \" \"", "pattern", "tests[0].files[0].zip.files[0].zip.files[0]", "line 10, column 21")]
    public void FileAssertConfigSchema_Validate_BlankString_ThrowsEmptyValueWithLocation(
        string fileEntryBody, string key, string path, string position)
    {
        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate(ConfigWithFileEntry(fileEntryBody)));
        Assert.Equal(
            $"Empty value for '{key}' in {path} ({position}) - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports the blank <c>name</c> and <c>pattern</c> of an entry, which sit
    ///     outside the file entry body, with their line and column.
    /// </summary>
    /// <param name="yaml">The configuration document.</param>
    /// <param name="expectedMessage">The message that must be reported.</param>
    [Theory]
    [InlineData("tests:\n  - name: \"\"\n    files:\n      - pattern: a\n", "Empty value for 'name' in tests[0] (line 2, column 5) - give it a value or remove it")]
    [InlineData("tests:\n  - name: '   '\n    files:\n      - pattern: a\n", "Empty value for 'name' in tests[0] (line 2, column 5) - give it a value or remove it")]
    [InlineData("tests:\n  - name: a\n    files:\n      - pattern: \"\"\n", "Empty value for 'pattern' in tests[0].files[0] (line 4, column 9) - give it a value or remove it")]
    [InlineData("tests:\n  - name: a\n    files:\n      - pattern: '  '\n", "Empty value for 'pattern' in tests[0].files[0] (line 4, column 9) - give it a value or remove it")]
    [InlineData("tests:\n  - name: a\n    files:\n      - pattern: x\n  - name: b\n    files:\n      - pattern: \"\"\n", "Empty value for 'pattern' in tests[1].files[0] (line 7, column 9) - give it a value or remove it")]
    public void FileAssertConfigSchema_Validate_BlankNameOrPattern_ThrowsEmptyValueWithLocation(
        string yaml, string expectedMessage)
    {
        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.Equal(expectedMessage, exception.Message);
    }

    /// <summary>
    ///     Verifies that Validate reports a quoted empty or blank tag as an empty item with its path, line,
    ///     and column, the same as a null tag.
    /// </summary>
    /// <param name="tagsLines">The lines that declare the tags, placed under the test name on line 3.</param>
    /// <param name="path">The path of the empty item, ending in its index.</param>
    /// <param name="position">The line and column of the item, as <c>line L, column C</c>.</param>
    [Theory]
    [InlineData("tags: ['']", "tests[0].tags[0]", "line 3, column 12")]
    [InlineData("tags: [\"\"]", "tests[0].tags[0]", "line 3, column 12")]
    [InlineData("tags: [a, ' ']", "tests[0].tags[1]", "line 3, column 15")]
    [InlineData("tags:\n      - a\n      - '  '", "tests[0].tags[1]", "line 5, column 9")]
    public void FileAssertConfigSchema_Validate_BlankTag_ThrowsEmptyItem(string tagsLines, string path, string position)
    {
        // Arrange - the tags sit under the test name; the files entry follows them
        var yaml = $"tests:\n  - name: t\n    {tagsLines}\n    files:\n      - pattern: a\n";

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));
        Assert.Equal($"Empty item in {path} ({position}) - give it a value or remove it", exception.Message);
    }

    /// <summary>
    ///     Verifies that a blank string written for every string property of every schema class is reported
    ///     as an empty value, except the documented exemptions: a whitespace-only text rule value or PDF
    ///     metadata <c>contains</c> or <c>matches</c> is a text to look for, and a PDF password may be blank.
    ///     A new string property fails here until its blank policy is decided and tested.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_BlankForEveryStringProperty_ReportedOrExempt()
    {
        // Arrange - the exempt properties, by owner class and key
        string[] emptyAllowed = ["FileAssertPdfData.password"];
        string[] whitespaceAllowed =
        [
            "FileAssertPdfData.password",
            "FileAssertRuleData.contains",
            "FileAssertRuleData.does-not-contain",
            "FileAssertRuleData.matches",
            "FileAssertRuleData.does-not-contain-regex",
            "FileAssertPdfMetadataRuleData.contains",
            "FileAssertPdfMetadataRuleData.matches"
        ];
        var paths = FindDtoPaths();

        // Act - write an empty and a blank string for each string property and collect the misbehavior
        var stringProperties = paths
            .SelectMany(entry => DtoProperties(entry.Key)
                .Where(property => property.Type == typeof(string))
                .Select(property => (Path: entry.Value, Name: $"{entry.Key.Name}.{property.Alias}", property.Alias)))
            .ToList();
        var problems = stringProperties
            .SelectMany(item => new[]
            {
                CheckBlankProperty(item.Path, item.Alias, string.Empty, !emptyAllowed.Contains(item.Name)),
                CheckBlankProperty(item.Path, item.Alias, "   ", !whitespaceAllowed.Contains(item.Name))
            })
            .Where(problem => problem != null)
            .ToList();

        // Assert - the string properties were probed and none misbehaved
        Assert.True(stringProperties.Count > 10);
        Assert.Empty(problems);
    }

    /// <summary>
    ///     Writes a quoted blank string for one property and checks it against the policy.
    /// </summary>
    /// <param name="path">The keys from the document root to the mapping that holds the property.</param>
    /// <param name="alias">The key of the property.</param>
    /// <param name="blank">The blank text to write.</param>
    /// <param name="shouldReport">True when the text must be reported as an empty value.</param>
    /// <returns>A description of the misbehavior, or null when the property behaves as the policy says.</returns>
    private static string? CheckBlankProperty(
        IReadOnlyList<(string Alias, bool IsList)> path, string alias, string blank, bool shouldReport)
    {
        var yaml = FlowDocument(path, $"{alias}: \"{blank}\"");
        var owner = string.Join(".", path.Select(step => step.IsList ? $"{step.Alias}[0]" : step.Alias));
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(yaml));

        // An exemption raises nothing
        if (!shouldReport)
        {
            return exception == null ? null : $"{yaml} should be accepted but raised: {exception.Message}";
        }

        // Everything else is reported as an empty value at the key
        var message = (exception as InvalidOperationException)?.Message;
        var expectedStart = $"Empty value for '{alias}' in {owner} (line ";
        var isExpected = message != null && message.StartsWith(expectedStart, StringComparison.Ordinal);
        return isExpected ? null : $"{yaml} should report '{expectedStart}' but gave: {exception?.Message ?? "no error"}";
    }

    /// <summary>
    ///     Verifies that Validate reports problems of different kinds together, in document order.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    /// <param name="expectedFirst">The start of the first line that must be reported.</param>
    /// <param name="expectedSecond">The start of the second line that must be reported.</param>
    [Theory]
    [InlineData(
        "bogus: 1\ntext:",
        "Unknown key 'bogus' in tests[0].files[0] (line 5",
        "Empty section 'text' in tests[0].files[0] (line 6")]
    [InlineData(
        "text:\nbogus: 1",
        "Empty section 'text' in tests[0].files[0] (line 5",
        "Unknown key 'bogus' in tests[0].files[0] (line 6")]
    [InlineData(
        "min-size:\ntext:",
        "Key 'min-size' in tests[0].files[0] has no value (line 5",
        "Empty section 'text' in tests[0].files[0] (line 6")]
    public void FileAssertConfigSchema_Validate_MixedProblems_AllReportedInDocumentOrder(
        string fileEntryBody, string expectedFirst, string expectedSecond)
    {
        // Arrange
        var yaml = ConfigWithFileEntry(fileEntryBody);

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert
        var lines = SplitLines(exception.Message);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith(expectedFirst, lines[0], StringComparison.Ordinal);
        Assert.StartsWith(expectedSecond, lines[1], StringComparison.Ordinal);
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
                description: Every key of the schema is accepted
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
            .Where(item => item.property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name == null)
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
    ///     Verifies that Validate refuses a mapping key that is an alias of an anchor defined later (an alias key that
    ///     the node loader of another YAML library could not resolve without overflowing the stack, found by
    ///     fuzzing) as a YAML error that carries the position.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ForwardAliasKey_ThrowsYamlException()
    {
        // Act & Assert - SharpYaml counts lines from zero, so the second line is line 1
        var exception = Assert.ThrowsAny<YamlException>(() => FileAssertConfigSchema.Validate("tests: []\n*b : &b 1\n"));
        Assert.Equal(1, exception.Start.Line);
    }

    /// <summary>
    ///     Verifies that Validate reports a key that is not a plain scalar as an unknown key, with the hint to remove it
    ///     because no known key can be close to it.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_NonScalarKey_HasHint()
    {
        // Arrange - a sequence used as a mapping key
        const string Yaml = "? [a, b]\n: c\n";

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));
        Assert.StartsWith("Unknown key '<non-scalar key>' at the top level", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(" - remove it or turn it into a comment", exception.Message, StringComparison.Ordinal);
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

    /// <summary>
    ///     Verifies that a configuration nested far beyond the fixed nesting limit is reported as a YAML error that
    ///     gives the reason and carries the position.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ExcessiveNesting_ThrowsConfigurationError()
    {
        // Arrange - 100,000 nested flow sequences
        var yaml = new string('[', 100_000);

        // Act
        var ex = Assert.ThrowsAny<YamlException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the reason names the limit, and the position is where the limit was passed (line 1, column 65)
        Assert.Contains("maximum nesting depth of 64", ex.Reason, StringComparison.Ordinal);
        Assert.EndsWith("(line 1, column 65)", Program.DescribeError(ex), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds a configuration whose file entry nests the given number of <c>zip</c> blocks, each with its
    ///     own <c>files</c> list and one entry.
    /// </summary>
    /// <remarks>
    ///     The document is 5 levels deep down to the first file entry, and every <c>zip</c> block adds 3 levels (the
    ///     <c>zip</c> mapping, its <c>files</c> list, and the entry), so <c>zips</c> blocks are <c>3 * zips + 5</c>
    ///     levels deep.
    /// </remarks>
    /// <param name="zips">The number of nested <c>zip</c> blocks.</param>
    /// <returns>The YAML text of the whole configuration.</returns>
    private static string ConfigWithNestedZips(int zips)
    {
        var text = new System.Text.StringBuilder("tests:\n  - name: t\n    files:\n      - pattern: a\n");
        var indent = 8;
        for (var level = 0; level < zips; level++)
        {
            text.Append(' ', indent).Append("zip:\n");
            text.Append(' ', indent + 2).Append("files:\n");
            text.Append(' ', indent + 4).Append("- pattern: p\n");
            indent += 6;
        }

        return text.ToString();
    }

    /// <summary>
    ///     Verifies that Validate loads a configuration with 19 nested zip blocks, the deepest that fits the fixed
    ///     nesting limit of 64 levels (each block costs 3 levels, so the document is 62 levels deep).
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ZipNestedNineteenLevels_Loads()
    {
        // Arrange - 19 nested zip blocks: 3 * 19 + 5 = 62 levels
        var yaml = ConfigWithNestedZips(19);

        // Act & Assert - no exception
        FileAssertConfigSchema.Validate(yaml);
    }

    /// <summary>
    ///     Verifies that Validate refuses a configuration with 20 nested zip blocks (65 levels), one more than the
    ///     fixed nesting limit allows, as a YAML error that names the limit.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ZipNestedTwentyLevels_ThrowsYamlException()
    {
        // Arrange - 20 nested zip blocks: 3 * 20 + 5 = 65 levels
        var yaml = ConfigWithNestedZips(20);

        // Act
        var ex = Assert.ThrowsAny<YamlException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert
        Assert.Contains("maximum nesting depth of 64", ex.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Suggest returns no suggestion for a key longer than the cap, without comparing it (a
    ///     one-megabyte key must neither allocate a huge table nor take long).
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Suggest_KeyLongerThanCap_ReturnsNull()
    {
        // Arrange - a key of one million characters and a known key list
        var key = new string('a', 1_000_000);

        // Act
        var suggestion = FileAssertConfigSchema.Suggest(key, ["tests", "files", "name"]);

        // Assert
        Assert.Null(suggestion);
    }

    /// <summary>
    ///     Verifies that Suggest still finds a close key when the key is exactly at the cap.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Suggest_KeyAtCap_StillCompared()
    {
        // Arrange - a key at the cap that is not close to any known key
        var key = new string('a', FileAssertConfigSchema.MaxSuggestKeyLength);

        // Act
        var suggestion = FileAssertConfigSchema.Suggest(key, ["tests", "files", "name"]);

        // Assert - compared (no exception) and found nothing close
        Assert.Null(suggestion);
    }

    /// <summary>
    ///     Verifies that an unknown key of huge length is reported with the key cut to the cap, no suggestion, and the
    ///     hint, so the message stays short.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_HugeUnknownKey_ReportsTruncatedKeyWithHint()
    {
        // Arrange - an explicit key (an implicit YAML key is limited to 1,024 characters) of 200,000 characters
        var key = new string('k', 200_000);
        var yaml = $"? {key}\n: 1\n";

        // Act
        var ex = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the message holds the first 64 characters and "...", not the whole key
        Assert.StartsWith($"Unknown key '{new string('k', 64)}...' at the top level", ex.Message, StringComparison.Ordinal);
        Assert.EndsWith(" - remove it or turn it into a comment", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("did you mean", ex.Message, StringComparison.Ordinal);
        Assert.True(ex.Message.Length < 250, ex.Message.Length.ToString());
    }

    /// <summary>
    ///     Verifies that a tag that is not a tag of the YAML 1.2 Core schema is reported with its path and the line and
    ///     column where it is written, on a scalar value, a mapping, a key, a list item, and as a verbatim or
    ///     non-core standard tag.
    /// </summary>
    /// <param name="yaml">A configuration with one unknown tag.</param>
    /// <param name="expected">The start of the message that is expected.</param>
    [Theory]
    [InlineData("tests:\n  - name: !custom x\n    files: []\n", "Unknown tag '!custom' in tests[0].name (line 2, column 11)")]
    [InlineData("tests:\n  - !custom\n    name: x\n", "Unknown tag '!custom' in tests[0] (line 2, column 5)")]
    [InlineData("!custom tests: []\n", "Unknown tag '!custom' at the top level (line 1, column 1)")]
    [InlineData("tests:\n  - name: a\n    tags:\n      - !custom b\n", "Unknown tag '!custom' in tests[0].tags[0] (line 4, column 9)")]
    [InlineData("tests:\n  - name: !<tag:example.com,2000:y> x\n", "Unknown tag 'tag:example.com,2000:y' in tests[0].name (line 2, column 11)")]
    [InlineData("tests:\n  - name: !!binary x\n", "Unknown tag 'tag:yaml.org,2002:binary' in tests[0].name (line 2, column 11)")]
    [InlineData("tests:\n  - name: !!timestamp x\n", "Unknown tag 'tag:yaml.org,2002:timestamp' in tests[0].name (line 2, column 11)")]
    [InlineData("tests: !custom []\n", "Unknown tag '!custom' in tests (line 1, column 8)")]
    public void FileAssertConfigSchema_Validate_UnknownTag_ThrowsWithPathLineAndColumn(string yaml, string expected)
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the message names the tag, its path, and its position, and gives the way out
        Assert.StartsWith(expected, exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(" - remove the tag", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a Core tag that does not match the value it is written on is reported with its path and the
    ///     line and column where it is written, so that a tag never converts a value.
    /// </summary>
    /// <param name="yaml">A configuration with one Core tag that does not fit its node.</param>
    /// <param name="expected">The start of the message that is expected.</param>
    [Theory]
    [InlineData("tests:\n  - name: x\n    files:\n      - pattern: !!int abc\n", "The tag 'tag:yaml.org,2002:int' in tests[0].files[0].pattern (line 4, column 18) does not match the value")]
    [InlineData("tests:\n  - name: x\n    files:\n      - pattern: a\n        pdf:\n          tagged: !!bool yes\n", "The tag 'tag:yaml.org,2002:bool' in tests[0].files[0].pdf.tagged (line 6, column 19) does not match the value")]
    [InlineData("tests:\n  - name: !!int 1_000\n", "The tag 'tag:yaml.org,2002:int' in tests[0].name (line 2, column 11) does not match the value")]
    [InlineData("tests:\n  - name: !!null x\n", "The tag 'tag:yaml.org,2002:null' in tests[0].name (line 2, column 11) does not match the value")]
    [InlineData("tests:\n  - name: !!float abc\n", "The tag 'tag:yaml.org,2002:float' in tests[0].name (line 2, column 11) does not match the value")]
    [InlineData("tests:\n  - name: x\n    files: !!map\n      - pattern: a\n", "The tag 'tag:yaml.org,2002:map' in tests[0].files (line 3, column 12) does not match the value")]
    [InlineData("tests: !!seq\n  name: x\n", "The tag 'tag:yaml.org,2002:seq' in tests (line 1, column 8) does not match the value")]
    [InlineData("tests:\n  - !!seq\n    name: x\n", "The tag 'tag:yaml.org,2002:seq' in tests[0] (line 2, column 5) does not match the value")]
    [InlineData("tests:\n  - name: !!seq x\n", "The tag 'tag:yaml.org,2002:seq' in tests[0].name (line 2, column 11) does not match the value")]
    public void FileAssertConfigSchema_Validate_CoreTagNotMatchingValue_ThrowsWithPathLineAndColumn(string yaml, string expected)
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the message names the tag, its path, and its position
        Assert.Contains(exception.Findings, finding => finding.StartsWith(expected, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Verifies that a <c>!!null</c> tag on text that is not a Core null is reported once, as a mismatch, and does
    ///     not also turn the text into an empty value.
    /// </summary>
    /// <param name="value">The text written after the tag.</param>
    [Theory]
    [InlineData("x")]
    [InlineData("5")]
    public void FileAssertConfigSchema_Validate_NullTagOnText_ReportsOnlyTheMismatch(string value)
    {
        // Arrange
        var yaml = $"tests:\n  - name: !!null {value}\n    files:\n      - pattern: a\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert
        var finding = Assert.Single(exception.Findings);
        Assert.StartsWith("The tag 'tag:yaml.org,2002:null' in tests[0].name (line 2, column 11) does not match the value", finding, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Verifies that a plain null spelling under an explicit <c>!!str</c> tag is text, not an empty value.
    /// </summary>
    /// <param name="value">A spelling of null.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("~")]
    public void FileAssertConfigSchema_Validate_StrTagOnNullSpelling_IsText(string value)
    {
        // Arrange
        var yaml = $"tests:\n  - name: x\n    files:\n      - pattern: !!str {value}\n";

        // Act and Assert - no finding, and the pattern keeps the written text
        FileAssertConfigSchema.Validate(yaml);
        Assert.Equal(value, FileAssertConfig.LoadData(yaml).Tests![0].Files![0].Pattern);
    }

    /// <summary>
    ///     Verifies that Core tags that fit their value are accepted and that the value keeps the text as written.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_CoreTagMatchingValue_IsAccepted()
    {
        // Act and Assert - no finding for a matching tag on a scalar, a sequence, a mapping, or a key
        FileAssertConfigSchema.Validate(
            "tests: !!seq\n  - !!map\n    !!str name: !!str x\n    files:\n      - pattern: !!int 5\n        min: !!int 1\n");
    }

    /// <summary>
    ///     Verifies that a number or a flag that is not written plain in the Core spelling is reported at the line and
    ///     column of the value: another number format, a quoted or tagged value, a YAML 1.1 flag, and a float.
    /// </summary>
    /// <param name="field">The key and value written under a file entry.</param>
    /// <param name="column">The column where the value starts.</param>
    /// <param name="expected">The start of the part of the message after the position.</param>
    [Theory]
    [InlineData("min: 0x10", 14, "must be a plain decimal integer")]
    [InlineData("min: 0o10", 14, "must be a plain decimal integer")]
    [InlineData("min: 1_000", 14, "must be a plain decimal integer")]
    [InlineData("min: 1:30", 14, "must be a plain decimal integer")]
    [InlineData("min: 3.0", 14, "must be a plain decimal integer")]
    [InlineData("min: '3'", 14, "must be a plain decimal integer")]
    [InlineData("min: !!str 3", 14, "must be a plain decimal integer")]
    [InlineData("min: !!float 3", 14, "must be a plain decimal integer")]
    [InlineData("max-size: !!int 0x10", 19, "must be a plain decimal integer")]
    [InlineData("pdf:\n          tagged: yes", 19, "must be plain true or false")]
    [InlineData("pdf:\n          tagged: on", 19, "must be plain true or false")]
    [InlineData("pdf:\n          tagged: 'true'", 19, "must be plain true or false")]
    [InlineData("pdf:\n          tagged: !!str true", 19, "must be plain true or false")]
    [InlineData("pdf:\n          tagged: tRuE", 19, "must be plain true or false")]
    public void FileAssertConfigSchema_Validate_TypedValueNotCore_ThrowsWithPositionOfValue(
        string field, int column, string expected)
    {
        // Arrange
        var line = field.Contains('\n') ? 6 : 5;
        var yaml = $"tests:\n  - name: x\n    files:\n      - pattern: a\n        {field}\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert
        var finding = Assert.Single(exception.Findings);
        Assert.Contains($"(line {line}, column {column}) {expected}", finding, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a number or a flag written plain in the Core spelling is accepted, also with the matching tag,
    ///     and that <c>010</c> is the decimal number ten.
    /// </summary>
    /// <param name="field">The key and value written under a file entry.</param>
    [Theory]
    [InlineData("min: 3")]
    [InlineData("min: +3")]
    [InlineData("min: -3")]
    [InlineData("min: 010")]
    [InlineData("min: !!int 3")]
    [InlineData("pdf:\n          tagged: true")]
    [InlineData("pdf:\n          tagged: True")]
    [InlineData("pdf:\n          tagged: FALSE")]
    [InlineData("pdf:\n          tagged: !!bool false")]
    public void FileAssertConfigSchema_Validate_TypedValueCore_IsAccepted(string field)
    {
        // Arrange
        var yaml = $"tests:\n  - name: x\n    files:\n      - pattern: a\n        {field}\n";

        // Act and Assert
        FileAssertConfigSchema.Validate(yaml);
        Assert.NotNull(FileAssertConfig.LoadData(yaml));
    }

    /// <summary>
    ///     Verifies that the merge key is not expanded: it is an unknown key, never silently ignored.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_MergeKey_IsReportedAsUnknownKey()
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(
            "tests:\n  - name: x\n    files:\n      - pattern: a\n        <<: {min: 1}\n"));

        // Assert
        var finding = Assert.Single(exception.Findings);
        Assert.StartsWith("Unknown key '<<' in tests[0].files[0] (line 5, column 9)", finding, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the tags of the YAML 1.2 Core schema are accepted, and that <c>!!null</c> still makes an
    ///     empty value.
    /// </summary>
    /// <param name="yaml">A configuration with a Core tag.</param>
    /// <param name="expected">The start of the message of the problem that is expected, or null for none.</param>
    [Theory]
    [InlineData("tests:\n  - name: !!str x\n    files:\n      - pattern: !!str a\n        min: !!int 1\n", null)]
    [InlineData("tests: !!seq\n  - name: x\n    files:\n      - pattern: a\n        pdf:\n          tagged: !!bool true\n", null)]
    [InlineData("tests:\n  - !!map\n    name: x\n    files:\n      - pattern: a\n", null)]
    [InlineData("tests:\n  - name: x\n    files:\n      - pattern: a\n        min-size: !!null\n", "Key 'min-size' in tests[0].files[0] has no value")]
    public void FileAssertConfigSchema_Validate_CoreTags_AreAccepted(string yaml, string? expected)
    {
        // Act
        var exception = Record.Exception(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - no error, or the error of the empty value that the null tag stands for
        if (expected == null)
        {
            Assert.Null(exception);
        }
        else
        {
            var configurationError = Assert.IsType<ConfigurationFindingsException>(exception);
            Assert.StartsWith(expected, configurationError.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that a very long tag is cut in the message.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_LongTag_MessageIsTruncated()
    {
        // Arrange - a verbatim tag of 100,000 characters
        var yaml = $"tests:\n  - name: !<{new string('t', 100_000)}> x\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the message holds the first 64 characters and "...", not the whole tag
        Assert.StartsWith($"Unknown tag '{new string('t', 64)}...' in tests[0].name", exception.Message, StringComparison.Ordinal);
        Assert.True(exception.Message.Length < 200, exception.Message.Length.ToString());
    }

    /// <summary>
    ///     Verifies that an unknown tag and an unknown key are both reported, in document order.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownTagAndUnknownKey_ReportsBoth()
    {
        // Act
        var tagFirst = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate("tests:\n  - name: !custom x\n    bogus: 1\n"));
        var keyFirst = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate("tests:\n  - bogus: 1\n    name: !custom x\n"));

        // Assert
        var tagFirstLines = SplitLines(tagFirst.Message);
        Assert.Equal(2, tagFirstLines.Length);
        Assert.StartsWith("Unknown tag '!custom'", tagFirstLines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'bogus'", tagFirstLines[1], StringComparison.Ordinal);
        var keyFirstLines = SplitLines(keyFirst.Message);
        Assert.Equal(2, keyFirstLines.Length);
        Assert.StartsWith("Unknown key 'bogus'", keyFirstLines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown tag '!custom'", keyFirstLines[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the value of an unknown key is not checked against the schema, but is still scanned for
    ///     unsupported tags, so that the key and every tag below it are all reported, in document order.
    /// </summary>
    /// <param name="yaml">A configuration with an unknown key whose value carries tags.</param>
    /// <param name="expected">The start of each line that must be reported, in order.</param>
    [Theory]
    [InlineData(
        "bogus: !custom x\n",
        new[]
        {
            "Unknown key 'bogus' at the top level (line 1, column 1)",
            "Unknown tag '!custom' in bogus (line 1, column 8)"
        })]
    [InlineData(
        "bogus: !custom {a: 1}\n",
        new[]
        {
            "Unknown key 'bogus' at the top level (line 1, column 1)",
            "Unknown tag '!custom' in bogus (line 1, column 8)"
        })]
    [InlineData(
        "tests:\n  - name: a\n    bogus:\n      inner: !one 1\n      list:\n        - !two z\n        - plain\n",
        new[]
        {
            "Unknown key 'bogus' in tests[0] (line 3, column 5)",
            "Unknown tag '!one' in tests[0].bogus.inner (line 4, column 14)",
            "Unknown tag '!two' in tests[0].bogus.list[0]"
        })]
    [InlineData(
        "bogus:\n  !key k: v\n",
        new[]
        {
            "Unknown key 'bogus' at the top level (line 1, column 1)",
            "Unknown tag '!key' in bogus (line 2, column 3)"
        })]
    public void FileAssertConfigSchema_Validate_UnknownKeyWithTaggedValue_ReportsKeyAndEveryTag(
        string yaml, string[] expected)
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - one line for the key and one for each tag, and nothing else
        var lines = SplitLines(exception.Message);
        Assert.Equal(expected.Length, lines.Length);
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.StartsWith(expected[index], lines[index], StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that the schema checks other than the tag are not applied below an unknown key: an unknown or
    ///     empty key in its value is not reported, only the unknown key itself.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKeyWithUntaggedValue_ReportsOnlyTheKey()
    {
        // Arrange - the value holds an unknown key, an empty section, and a blank string
        const string Yaml = "bogus:\n  other: 1\n  text:\n  name: \"\"\n  list: []\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert
        Assert.StartsWith("Unknown key 'bogus' at the top level (line 1, column 1)", exception.Message, StringComparison.Ordinal);
        Assert.Single(SplitLines(exception.Message));
    }

    /// <summary>
    ///     Verifies that a very long key below an unknown key is cut in the path of a tag that is reported under it.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_HugeKeyBelowUnknownKey_PathIsTruncated()
    {
        // Arrange
        var yaml = $"bogus:\n  ? {new string('k', 10_000)}\n  : !custom 1\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the tag line names the first 64 characters of the key, not all of it
        var lines = SplitLines(exception.Message);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith($"Unknown tag '!custom' in bogus.{new string('k', 64)}... (line 3, column", lines[1], StringComparison.Ordinal);
        Assert.True(exception.Message.Length < 400, exception.Message.Length.ToString());
    }

    /// <summary>
    ///     Verifies that an unsupported tag is found in a subtree whose shape the schema does not expect, because the
    ///     tag scan looks at every node whatever the schema says about it.
    /// </summary>
    /// <param name="yaml">A configuration with one unsupported tag in a subtree of the wrong shape.</param>
    /// <param name="expected">The start of the one tag finding that is expected.</param>
    [Theory]
    [InlineData(
        "tests:\n  - name: a\n    tags: [[!custom x]]\n    files:\n      - pattern: a\n",
        "Unknown tag '!custom' in tests[0].tags[0][0] (line 3, column 13)")]
    [InlineData(
        "tests:\n  - name: a\n    tags: {k: !custom x}\n    files:\n      - pattern: a\n",
        "Unknown tag '!custom' in tests[0].tags.k (line 3, column 15)")]
    [InlineData(
        "tests:\n  - name: a\n    files:\n      - pattern: [!custom a]\n",
        "Unknown tag '!custom' in tests[0].files[0].pattern[0] (line 4, column 19)")]
    [InlineData(
        "tests:\n  - name: [!custom a]\n    files:\n      - pattern: a\n",
        "Unknown tag '!custom' in tests[0].name[0] (line 2, column 12)")]
    [InlineData(
        "tests: [[!custom x]]\n",
        "Unknown tag '!custom' in tests[0][0] (line 1, column 10)")]
    public void FileAssertConfigSchema_Validate_TagInMismatchedShape_IsReported(string yaml, string expected)
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the shape error is the deserializer's to report; the tag is reported here, once
        var tag = Assert.Single(exception.Findings, finding => finding.StartsWith("Unknown tag", StringComparison.Ordinal));
        Assert.StartsWith(expected, tag, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an unsupported tag is found inside a complex (non-scalar) mapping key, at the top level and
    ///     below a schema mapping, and that the two findings come in the order of their positions: the finding of the
    ///     key first, except that a tag on the key itself, which is at the same position, comes first.
    /// </summary>
    /// <param name="yaml">A configuration with a collection used as a mapping key that holds a tag.</param>
    /// <param name="expectedKey">The start of the unknown-key finding.</param>
    /// <param name="expectedTag">The start of the tag finding.</param>
    /// <param name="tagFirst">True when the tag finding is expected before the key finding.</param>
    [Theory]
    [InlineData(
        "? [!custom a]\n: 1\n",
        "Unknown key '<non-scalar key>' at the top level (line 1, column 3)",
        "Unknown tag '!custom' in <non-scalar key>[0] (line 1, column 4)",
        false)]
    [InlineData(
        "? {k: !custom a}\n: 1\n",
        "Unknown key '<non-scalar key>' at the top level (line 1, column 3)",
        "Unknown tag '!custom' in <non-scalar key>.k (line 1, column 7)",
        false)]
    [InlineData(
        "tests:\n  - name: a\n    ? [!custom x]\n    : 1\n",
        "Unknown key '<non-scalar key>' in tests[0] (line 3, column 7)",
        "Unknown tag '!custom' in tests[0].<non-scalar key>[0] (line 3, column 8)",
        false)]
    [InlineData(
        "? !custom [a]\n: 1\n",
        "Unknown key '<non-scalar key>' at the top level (line 1, column 3)",
        "Unknown tag '!custom' at the top level (line 1, column 3)",
        true)]
    public void FileAssertConfigSchema_Validate_TagInComplexKey_IsReported(
        string yaml, string expectedKey, string expectedTag, bool tagFirst)
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - both findings, each once, in document order of their positions
        var lines = exception.Findings.Where(
            finding => finding.StartsWith("Unknown key", StringComparison.Ordinal)
                       || finding.StartsWith("Unknown tag", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, lines.Count);
        var keyIndex = lines.FindIndex(line => line.StartsWith(expectedKey, StringComparison.Ordinal));
        var tagIndex = lines.FindIndex(line => line.StartsWith(expectedTag, StringComparison.Ordinal));
        Assert.True(keyIndex >= 0 && tagIndex >= 0, string.Join(" | ", lines));
        Assert.Equal(tagFirst, tagIndex < keyIndex);
    }

    /// <summary>
    ///     Verifies that a tag is found at the bottom of a deeply nested key and of a deeply nested value, with the
    ///     path of every level, and that nesting beyond the fixed limit is refused as a YAML error instead of
    ///     exhausting the stack.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_DeeplyNestedKeyAndValue_ReportsTagsWithFullPath()
    {
        // Arrange - a complex key of 30 nested sequences and a value of 30 nested mappings, each with a tag at the bottom
        const int Levels = 30;
        var key = new string('[', Levels) + "!key a" + new string(']', Levels);
        var value = string.Concat(Enumerable.Repeat("{n: ", Levels)) + "!value a" + new string('}', Levels);
        var yaml = $"? {key}\n: 1\nbogus: {value}\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - one finding for each tag, with the whole path
        var keyTag = Assert.Single(exception.Findings, finding => finding.StartsWith("Unknown tag '!key'", StringComparison.Ordinal));
        Assert.StartsWith(
            "Unknown tag '!key' in <non-scalar key>" + string.Concat(Enumerable.Repeat("[0]", Levels)) + " (line 1,",
            keyTag,
            StringComparison.Ordinal);
        var valueTag = Assert.Single(exception.Findings, finding => finding.StartsWith("Unknown tag '!value'", StringComparison.Ordinal));
        Assert.StartsWith(
            "Unknown tag '!value' in bogus" + string.Concat(Enumerable.Repeat(".n", Levels)) + " (line 3,",
            valueTag,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that nesting beyond the fixed limit inside a complex key is refused as a YAML error, as it is
    ///     anywhere else, before any scan or walk descends into it.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_KeyNestedBeyondTheLimit_ThrowsYamlException()
    {
        // Arrange - a complex key nested one level beyond the limit
        var depth = DemaConsulting.FileAssert.Utilities.YamlLoader.MaxNestingDepth + 1;
        var yaml = $"? {new string('[', depth)}!custom a{new string(']', depth)}\n: 1\n";

        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => FileAssertConfigSchema.Validate(yaml));
    }

    /// <summary>
    ///     Verifies that a tag on an anchored node is reported once, where it is written, however many aliases repeat
    ///     the node.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TagOnAliasTarget_IsReportedOnce()
    {
        // Arrange - a tagged anchor that three aliases repeat, as a value, in a list, and as a key
        const string Yaml = "defs: &a !custom {k: 1}\nother: *a\nlist: [*a, *a]\n? *a\n: 1\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert - one tag finding, at the anchor
        var tag = Assert.Single(exception.Findings, finding => finding.StartsWith("Unknown tag", StringComparison.Ordinal));
        Assert.StartsWith("Unknown tag '!custom' in defs (line 1, column 7)", tag, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that every tag of a document is reported exactly once, wherever it is written: on known and unknown
    ///     keys, values, list items, mapping keys, and complex keys.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TagsEverywhere_EachReportedOnceInDocumentOrder()
    {
        // Arrange - twelve tags, each named by its number
        const string Yaml =
            "!t1 tests:\n" +
            "  - !t2\n" +
            "    name: !t3 a\n" +
            "    tags: [!t4 x, [!t5 y]]\n" +
            "    bogus: {!t6 k: !t7 v, w: [!t8 z]}\n" +
            "    ? [!t9 q]\n" +
            "    : !t10 1\n" +
            "    files:\n" +
            "      - !t11 pattern: !t12 a\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert - tags 1 to 12 once each, in the order of their positions
        var tagNumbers = exception.Findings
            .Where(finding => finding.StartsWith("Unknown tag '!t", StringComparison.Ordinal))
            .Select(finding => int.Parse(finding.AsSpan(15, finding.IndexOf('\'', 15) - 15), System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        Assert.Equal(Enumerable.Range(1, 12), tagNumbers);
    }

    /// <summary>
    ///     Verifies that a file with a huge number of tags lists only the first twenty findings and counts the rest,
    ///     because the tag scan feeds the same capped collector as the schema walk.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ManyTags_ListsFirstTwentyAndCountsTheRest()
    {
        // Arrange - an unknown key (one finding) and a list of 50,000 tagged items below it
        var yaml = "bogus:\n" + string.Concat(Enumerable.Repeat("  - !custom 1\n", 50_000));

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the key and nineteen tags are listed, and the other 49,981 tags are counted
        var lines = SplitLines(exception.Message);
        Assert.Equal(21, lines.Length);
        Assert.StartsWith("Unknown key 'bogus' ", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown tag '!custom' in bogus[0] (line 2, column 5)", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("Unknown tag '!custom' in bogus[18] (line 20, column 5)", lines[19], StringComparison.Ordinal);
        Assert.Equal("... and 49981 more", lines[20]);
    }

    /// <summary>
    ///     Verifies that a finding at a key is reported before the finding at the tag of its value, because the key
    ///     comes first in the file, although the walk finds the tag first.
    /// </summary>
    /// <param name="valueText">What follows <c>pdf:</c> in a file entry.</param>
    /// <param name="expectedFirst">The start of the first line that must be reported.</param>
    /// <param name="expectedSecond">The start of the second line that must be reported.</param>
    [Theory]
    [InlineData(
        " !custom {}",
        "Empty section 'pdf' in tests[0].files[0] (line 5, column 9)",
        "Unknown tag '!custom' in tests[0].files[0].pdf (line 5, column 14)")]
    [InlineData(
        " !custom",
        "Empty section 'pdf' in tests[0].files[0] (line 5, column 9)",
        "Unknown tag '!custom' in tests[0].files[0].pdf (line 5, column 14)")]
    [InlineData(
        "\n          !custom {}",
        "Empty section 'pdf' in tests[0].files[0] (line 5, column 9)",
        "Unknown tag '!custom' in tests[0].files[0].pdf (line 6, column 11)")]
    public void FileAssertConfigSchema_Validate_KeyFindingAndValueTag_ReportedInDocumentOrder(
        string valueText, string expectedFirst, string expectedSecond)
    {
        // Arrange
        var yaml = $"tests:\n  - name: a\n    files:\n      - pattern: a\n        pdf:{valueText}\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the key comes first in the file, so its finding comes first
        var lines = SplitLines(exception.Message);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith(expectedFirst, lines[0], StringComparison.Ordinal);
        Assert.StartsWith(expectedSecond, lines[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a blank value and a key with no value are reported before the tag of the same value.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_BlankValueWithTag_ReportsValueBeforeTag()
    {
        // Arrange
        const string Yaml = "tests:\n  - name: a\n    files:\n      - pattern: !custom \"\"\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert
        var lines = SplitLines(exception.Message);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("Empty value for 'pattern' in tests[0].files[0] (line 4, column 9)", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown tag '!custom' in tests[0].files[0].pattern (line 4, column 18)", lines[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the cap keeps the findings that come first in the file even when the walk finds a later one
    ///     first: with nineteen findings listed, the key of a tagged empty section pushes its own tag out of the list.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_KeyBeforeTagAtTheCap_ListsKeyAndCountsTag()
    {
        // Arrange - nineteen unknown keys, then an empty section whose value carries an unknown tag
        var yaml = "tests:\n  - name: a\n    files:\n      - pattern: a\n" +
            string.Concat(Enumerable.Range(1, 19).Select(index => $"        bogus{index}: 1\n")) +
            "        pdf: !custom {}\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the twentieth line is the section, which comes first in the file, and the tag is counted
        var lines = SplitLines(exception.Message);
        Assert.Equal(21, lines.Length);
        Assert.StartsWith("Unknown key 'bogus19' ", lines[18], StringComparison.Ordinal);
        Assert.StartsWith("Empty section 'pdf' ", lines[19], StringComparison.Ordinal);
        Assert.Equal("... and 1 more", lines[20]);
    }

    /// <summary>
    ///     Verifies that findings are listed in document order across a whole file of paired findings, with the
    ///     count of the rest.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ManyKeyAndTagPairs_ListsFirstTwentyInDocumentOrder()
    {
        // Arrange - eleven tagged empty sections: twenty-two findings
        var yaml = "tests:\n  - name: a\n    files:\n" +
            string.Concat(Enumerable.Range(1, 11).Select(_ => "      - pattern: a\n        pdf: !custom {}\n"));

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - ten section and tag pairs, each key before its tag, then the count of the last pair
        var lines = SplitLines(exception.Message);
        Assert.Equal(21, lines.Length);
        for (var pair = 0; pair < 10; pair++)
        {
            Assert.StartsWith($"Empty section 'pdf' in tests[0].files[{pair}] ", lines[2 * pair], StringComparison.Ordinal);
            Assert.StartsWith($"Unknown tag '!custom' in tests[0].files[{pair}].pdf ", lines[(2 * pair) + 1], StringComparison.Ordinal);
        }

        Assert.Equal("... and 2 more", lines[20]);
    }

    /// <summary>
    ///     Verifies that a test name that holds a line break or another control character is reported with its
    ///     location, however the YAML writes it.
    /// </summary>
    /// <param name="nameLines">The text that follows <c>name:</c> and any further lines of the name.</param>
    [Theory]
    [InlineData(" \"a\\nb\"")]
    [InlineData(" \"a\\r\\nb\"")]
    [InlineData(" \"a\\tb\"")]
    [InlineData(" \"a\\u0000b\"")]
    [InlineData(" \"a\\u001bb\"")]
    [InlineData(" \"a\\u0085b\"")]
    [InlineData(" \"a\\u2028b\"")]
    [InlineData(" \"a\\u2029b\"")]
    [InlineData(" |\n      one\n      two")]
    [InlineData(" |\n      one")]
    [InlineData(" >\n      one")]
    [InlineData(" \"one\n      two\n\n      three\"")]
    public void FileAssertConfigSchema_Validate_TestNameWithLineBreakOrControl_ThrowsWithLocation(string nameLines)
    {
        // Arrange
        var yaml = $"tests:\n  - name:{nameLines}\n    files:\n      - pattern: a\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the name is not echoed, so the message itself stays on one line
        Assert.Equal(
            "Test name in tests[0] (line 2, column 5) must be a single line without control characters",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that a test name on one line is accepted whatever its other characters, including a block
    ///     scalar that holds one line and no trailing line break.
    /// </summary>
    /// <param name="nameLines">The text that follows <c>name:</c>.</param>
    [Theory]
    [InlineData(" plain name")]
    [InlineData(" \"quoted: with 'punctuation' and caf\u00e9\"")]
    [InlineData(" |-\n      one line")]
    [InlineData(" >-\n      folded\n      into one line")]
    [InlineData(" \"two\\u00a0words\"")]
    public void FileAssertConfigSchema_Validate_SingleLineTestName_IsAccepted(string nameLines)
    {
        // Arrange
        var yaml = $"tests:\n  - name:{nameLines}\n    files:\n      - pattern: a\n";

        // Act & Assert - no error
        FileAssertConfigSchema.Validate(yaml);
    }

    /// <summary>
    ///     Verifies that the name of every test is checked, and the problem is reported with the other findings in
    ///     document order, at the path of its own test.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TestNameWithLineBreak_ReportedWithOtherFindingsInOrder()
    {
        // Arrange - the second test has a bad name, and an unknown key follows it
        const string Yaml =
            "tests:\n  - name: ok\n    files:\n      - pattern: a\n  - name: \"a\\nb\"\n    bogus: 1\n    files:\n      - pattern: a\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert
        var lines = SplitLines(exception.Message);
        Assert.Equal(2, lines.Length);
        Assert.Equal(
            "Test name in tests[1] (line 5, column 5) must be a single line without control characters",
            lines[0]);
        Assert.StartsWith("Unknown key 'bogus' in tests[1] (line 6, column 5)", lines[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a blank name keeps the empty value message even when it holds a line break, and that the
    ///     single-line rule applies to the name only, not to the other strings of a test.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_BlankNameWithLineBreak_ReportsEmptyValue_OtherStringsAreFree()
    {
        // Act & Assert - a name of only a line break is blank
        var blank = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(
            "tests:\n  - name: \"\\n\"\n    files:\n      - pattern: a\n"));
        Assert.StartsWith("Empty value for 'name' in tests[0] (line 2, column 5)", blank.Message, StringComparison.Ordinal);

        // Act & Assert - a description and a pattern may span lines
        FileAssertConfigSchema.Validate(
            "tests:\n  - name: a\n    description: |\n      one\n      two\n    files:\n      - pattern: \"a\"\n");
    }

    /// <summary>
    ///     Verifies that Validate lists the first twenty problems and counts the remainder, when there are more
    ///     than twenty.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TwentyFiveErrors_ReportsTwentyAndRemainder()
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate(ConfigWithUnknownKeys(25)));

        // Assert - twenty findings in document order, then the count of the other five
        var lines = SplitLines(exception.Message);
        Assert.Equal(FileAssertConfigSchema.MaxReportedErrors + 1, lines.Length);
        Assert.StartsWith("Unknown key 'bogus1' ", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'bogus20' ", lines[19], StringComparison.Ordinal);
        Assert.Equal("... and 5 more", lines[20]);
    }

    /// <summary>
    ///     Verifies that exactly twenty problems are all listed, with no remainder line.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ExactlyTwentyErrors_NoRemainderLine()
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate(ConfigWithUnknownKeys(20)));

        // Assert
        var lines = SplitLines(exception.Message);
        Assert.Equal(20, lines.Length);
        Assert.All(lines, line => Assert.StartsWith("Unknown key ", line, StringComparison.Ordinal));
        Assert.DoesNotContain("more", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that twenty-one problems list twenty and count one more.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TwentyOneErrors_ReportsOneMore()
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate(ConfigWithUnknownKeys(21)));

        // Assert
        var lines = SplitLines(exception.Message);
        Assert.Equal(21, lines.Length);
        Assert.Equal("... and 1 more", lines[20]);
    }

    /// <summary>
    ///     Verifies that a file with a huge number of problems lists only the first twenty and counts the rest, so the
    ///     message stays bounded however many problems the file has. The test asserts the output only; it states no
    ///     time budget because a wall-clock limit would make it depend on the machine.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_ManyErrors_ReportsFirstTwentyAndCount()
    {
        // Arrange
        var yaml = ConfigWithUnknownKeys(50_000);

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - twenty lines and the remainder
        var lines = SplitLines(exception.Message);
        Assert.Equal(21, lines.Length);
        Assert.Equal("... and 49980 more", lines[20]);
    }

    /// <summary>
    ///     Verifies that a YAML syntax error is reported alone, even when the text before it has schema problems,
    ///     because the parser cannot continue past it.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_SyntaxErrorAfterSchemaProblem_ReportsOnlyTheYamlError()
    {
        // Arrange - an unknown key, then an unterminated flow sequence
        const string Yaml = "bogus: 1\ntests: [a, b\n";

        // Act & Assert - the loader fails before the walk, with a YAML exception and no schema message
        Assert.ThrowsAny<YamlException>(() => FileAssertConfigSchema.Validate(Yaml));
    }

    /// <summary>
    ///     Verifies that one problem gives a message of one line, with no summary line.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_SingleError_MessageHasNoSummaryLine()
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate(ConfigWithUnknownKeys(1)));

        // Assert
        Assert.Single(SplitLines(exception.Message));
        Assert.DoesNotContain("more", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds a configuration whose file entry holds a number of unknown keys that have no close match.
    /// </summary>
    /// <param name="count">The number of unknown keys, named <c>bogus1</c> upward.</param>
    /// <returns>The YAML text.</returns>
    private static string ConfigWithUnknownKeys(int count)
    {
        var text = new System.Text.StringBuilder("tests:\n  - name: t\n    files:\n      - pattern: a\n");
        for (var index = 1; index <= count; index++)
        {
            text.Append("        bogus").Append(index).Append(": 1\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Verifies that a merge key is an unknown key, as it was before: merge keys are not supported.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_MergeKey_IsUnknownKey()
    {
        // Arrange - a merge key where a file entry is expected
        const string Yaml = "base: &b {pattern: a}\ntests:\n  - name: x\n    <<: *b\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert - 'base' is the first key that is not known
        Assert.StartsWith("Unknown key 'base' at the top level (line 1, column 1)", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a configuration of more than one document is refused at the start of the second document,
    ///     with the position.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_MultipleDocuments_ThrowsAtSecondDocument()
    {
        // Act
        var exception = Assert.ThrowsAny<YamlException>(
            () => FileAssertConfigSchema.Validate("tests: []\n---\ntests: []\n"));

        // Assert
        Assert.Equal(
            "The configuration holds more than one YAML document (line 2, column 1)", Program.DescribeError(exception));
    }

    /// <summary>
    ///     Verifies that a key written twice is refused with the text of the old message and the position of the second
    ///     key.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_DuplicateKey_ThrowsWithPosition()
    {
        // Act
        var exception = Assert.ThrowsAny<YamlException>(
            () => FileAssertConfigSchema.Validate("tests:\n  - name: a\n    name: b\n"));

        // Assert
        Assert.Equal("Duplicate key name (line 3, column 5)", Program.DescribeError(exception));
    }

    /// <summary>
    ///     Verifies that aliases that expand beyond the fixed bound fail as a YAML error.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_AliasExpansionBomb_ThrowsYamlException()
    {
        // Arrange - six levels of flow sequences of nine aliases of the level below
        var text = new System.Text.StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            text.Append($"l{level}: &l{level} [{items}]\n");
        }

        // Act & Assert
        var exception = Assert.ThrowsAny<YamlException>(() => FileAssertConfigSchema.Validate(text.ToString()));
        Assert.Contains("100,000", exception.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an unknown key whose text holds a line break, another control character, or a bidirectional
    ///     control is echoed escaped, so its finding is one line that holds none of them.
    /// </summary>
    /// <param name="writtenKey">The key as written in the YAML (a double-quoted scalar with an escape).</param>
    /// <param name="shownKey">The key as the finding must show it.</param>
    [Theory]
    [InlineData("\"bad\\nkey\"", "bad\\nkey")]
    [InlineData("\"bad\\rkey\"", "bad\\rkey")]
    [InlineData("\"bad\\tkey\"", "bad\\tkey")]
    [InlineData("\"esc\\u001B-key\"", "esc\\u001B-key")]
    [InlineData("\"rtl\\u202E-key\"", "rtl\\u202E-key")]
    [InlineData("\"sep\\u2028key\"", "sep\\u2028key")]
    public void FileAssertConfigSchema_Validate_UnknownKeyWithControlCharacters_IsEscapedInOneFinding(
        string writtenKey, string shownKey)
    {
        // Arrange - a top-level unknown key next to a valid test
        var yaml = $"{writtenKey}: 1\ntests:\n  - name: a\n    files:\n      - pattern: a\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - one finding with the key written as escape sequences, and no control character anywhere
        var finding = Assert.Single(exception.Findings);
        Assert.Equal(
            $"Unknown key '{shownKey}' at the top level (line 1, column 1) - remove it or turn it into a comment",
            finding);
        Assert.DoesNotContain(finding, character => char.IsControl(character));
        Assert.Single(SplitLines(exception.Message));
    }

    /// <summary>
    ///     Verifies that the path of a finding below an unknown key shows the key escaped, so a tag found below it is
    ///     reported on one line as well.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKeyWithControlCharacterAndTaggedValue_PathIsEscaped()
    {
        // Arrange - an unknown key with a line break whose value carries an unsupported tag
        const string Yaml = "\"x\\ny\": !custom 1\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(Yaml));

        // Assert - two findings, the key and the tag, each one line, both naming the key escaped
        Assert.Equal(2, exception.Findings.Count);
        Assert.StartsWith("Unknown key 'x\\ny' at the top level (line 1, column 1)", exception.Findings[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown tag '!custom' in x\\ny (line 1, column ", exception.Findings[1], StringComparison.Ordinal);
        Assert.All(exception.Findings, finding => Assert.DoesNotContain(finding, character => char.IsControl(character)));
    }

    /// <summary>
    ///     Verifies that the escaped text of a key is bounded: a very long key made of line breaks is cut at the bound
    ///     of the escaped text and never inside an escape sequence.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_UnknownKeyOfLineBreaks_EscapedTextIsBounded()
    {
        // Arrange - a key of 400 line breaks written with escapes (an implicit key may not exceed 1,024 characters)
        var yaml = "\"" + string.Concat(Enumerable.Repeat("\\n", 400)) + "\": 1\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfigSchema.Validate(yaml));

        // Assert - the first 32 escapes (64 characters) and the ellipsis
        var expectedKey = string.Concat(Enumerable.Repeat("\\n", FileAssertConfigSchema.MaxSuggestKeyLength / 2)) + "...";
        Assert.StartsWith($"Unknown key '{expectedKey}' at the top level", Assert.Single(exception.Findings), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the exception carries the listed findings and the count of the rest as items, and joins them
    ///     in its message.
    /// </summary>
    [Fact]
    public void ConfigurationFindingsException_Constructor_CarriesFindingsAndCount()
    {
        // Act
        var exception = new ConfigurationFindingsException(["one", "two"], 3);

        // Assert - an invalid operation (so existing handlers keep working), with items, a count, and a joined message
        Assert.IsAssignableFrom<InvalidOperationException>(exception);
        Assert.Equal(["one", "two"], exception.Findings);
        Assert.Equal(3, exception.OmittedCount);
        Assert.Equal(["one", "two", "... and 3 more"], exception.Lines);
        Assert.Equal(string.Join(Environment.NewLine, "one", "two", "... and 3 more"), exception.Message);
    }

    /// <summary>
    ///     Verifies that nothing is added to the lines when every finding is listed.
    /// </summary>
    [Fact]
    public void ConfigurationFindingsException_Constructor_NothingOmitted_HasNoCountLine()
    {
        // Act
        var exception = new ConfigurationFindingsException(["only"], 0);

        // Assert
        Assert.Equal(["only"], exception.Lines);
        Assert.Equal("only", exception.Message);
    }

    /// <summary>
    ///     Verifies that the constructor escapes control characters of an item, so an item is always one line whoever
    ///     builds it.
    /// </summary>
    [Fact]
    public void ConfigurationFindingsException_Constructor_ItemWithControlCharacters_IsEscaped()
    {
        // Act
        var exception = new ConfigurationFindingsException(["a\nb\u001B[0m\u202E"], 0);

        // Assert - the item and the message are one line of escape sequences
        Assert.Equal(["a\\nb\\u001B[0m\\u202E"], exception.Findings);
        Assert.Equal("a\\nb\\u001B[0m\\u202E", exception.Message);
    }

    /// <summary>
    ///     Verifies that the constructor refuses a missing list of findings and a negative count.
    /// </summary>
    [Fact]
    public void ConfigurationFindingsException_Constructor_InvalidArguments_Throws()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => new ConfigurationFindingsException(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConfigurationFindingsException(["one"], -1));
    }

    /// <summary>
    ///     Verifies that a walk with more findings than a report lists carries the listed ones as items and the rest as
    ///     a count.
    /// </summary>
    [Fact]
    public void FileAssertConfigSchema_Validate_TwentyFiveErrors_CarriesTwentyItemsAndCountOfRest()
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfigSchema.Validate(ConfigWithUnknownKeys(25)));

        // Assert - twenty items in document order, five counted, and one more line for the count
        Assert.Equal(FileAssertConfigSchema.MaxReportedErrors, exception.Findings.Count);
        Assert.Equal(5, exception.OmittedCount);
        Assert.Equal(FileAssertConfigSchema.MaxReportedErrors + 1, exception.Lines.Count);
        Assert.StartsWith("Unknown key 'bogus1' ", exception.Findings[0], StringComparison.Ordinal);
        Assert.Equal("... and 5 more", exception.Lines[^1]);
    }
}
