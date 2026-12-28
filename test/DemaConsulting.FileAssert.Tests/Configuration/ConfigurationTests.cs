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

using System.Xml.Linq;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Fuzz.Targets;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;

namespace DemaConsulting.FileAssert.Tests.Configuration;

/// <summary>
///     Subsystem tests for the Configuration subsystem.
/// </summary>
[Collection("Sequential")]
public class ConfigurationTests
{
    /// <summary>
    ///     Verifies that the Configuration subsystem loads a YAML file and builds the
    ///     complete test hierarchy (tests → files → rules) correctly.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_BuildsCompleteTestHierarchy()
    {
        // Arrange - write a YAML configuration with nested test, file, and rule entries
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "License Check"
                tags:
                  - license
                files:
                  - pattern: "**/*.txt"
                    min: 1
                    text:
                      - contains: "Copyright"
            """);

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert - the full hierarchy is correctly constructed
        var test = Assert.Single(config.Tests);
        Assert.Equal("License Check", test.Name);
        var tag = Assert.Single(test.Tags);
        Assert.Equal("license", tag);
        var file = Assert.Single(test.Files);
        Assert.Equal("**/*.txt", file.Pattern);
        Assert.Equal(1, file.Min);
        Assert.Single(file.TextAssert!.Rules);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem loads the optional description of a test: a test that writes one
    ///     has it (trimmed as written), and a test that does not has none.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_TestDescription_BuildsTestWithDescription()
    {
        // Arrange - one test with a description and one without
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Described"
                description: Why this test exists
                files:
                  - pattern: "*.txt"
                    count: 0
              - name: "Plain"
                files:
                  - pattern: "*.txt"
                    count: 0
            """);

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert
        Assert.Equal("Why this test exists", config.Tests[0].Description);
        Assert.Null(config.Tests[1].Description);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem carries the failure header of each failed test, with the
    ///     description when it has one, as the first line of that test's message in both results formats.
    /// </summary>
    [Fact]
    public void Configuration_Run_FailingTests_ResultsFilesCarryHeaders()
    {
        // Arrange - a described failing test and a failing test without a description
        using var tempDir = new TemporaryDirectory();
        var trxFile = tempDir.GetFilePath("results.trx");
        var xmlFile = tempDir.GetFilePath("results.xml");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Described"
                description: Why this test exists
                files:
                  - pattern: "a-*.none"
              - name: "Plain"
                files:
                  - pattern: "b-*.none"
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Act
        using (var context = Context.Create(["--silent", "--results", trxFile]))
        {
            config.Run(context, []);
            Assert.Equal(1, context.ExitCode);
            Assert.Equal(2, context.ErrorCount);
        }

        using (var context = Context.Create(["--silent", "--results", xmlFile]))
        {
            config.Run(context, []);
        }

        // Assert - each message starts with its own header, and the descriptions do not leak across tests
        var trxMessages = XDocument.Load(trxFile).Descendants()
            .Where(e => e.Name.LocalName == "Message")
            .Select(e => e.Value)
            .ToList();
        Assert.StartsWith("Test 'Described' failed - description: Why this test exists", trxMessages[0], StringComparison.Ordinal);
        Assert.StartsWith("Test 'Plain' failed", trxMessages[1], StringComparison.Ordinal);
        Assert.DoesNotContain("description", trxMessages[1], StringComparison.Ordinal);
        var failures = XDocument.Load(xmlFile).Descendants("failure").ToList();
        Assert.StartsWith("Test 'Described' failed - description: Why this test exists", (string?)failures[0].Attribute("message"), StringComparison.Ordinal);
        Assert.StartsWith("Test 'Plain' failed", (string?)failures[1].Attribute("message"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem executes only tests that match
    ///     the provided filters when running a configuration with multiple tests.
    /// </summary>
    [Fact]
    public void Configuration_RunWithFilter_ExecutesOnlyMatchingTests()
    {
        // Arrange - two tests in config; only one file exists so only that test should pass
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Alpha"
                files:
                  - pattern: "alpha.txt"
                    min: 1
              - name: "Beta"
                files:
                  - pattern: "beta.txt"
                    min: 1
            """);

        // Create only alpha.txt so the Alpha test passes and Beta would fail
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "content");

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act - run with the "Alpha" filter only
        config.Run(context, ["Alpha"]);

        // Assert - no errors because only Alpha ran (and alpha.txt exists)
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that the Configuration subsystem executes only tests whose tag matches
    ///     the provided filter when running a configuration with multiple tests.
    /// </summary>
    [Fact]
    public void Configuration_RunWithTagFilter_ExecutesOnlyMatchingTests()
    {
        // Arrange - two tests with different tags; only one file exists so only that test passes
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Alpha"
                tags:
                  - smoke
                files:
                  - pattern: "alpha.txt"
                    min: 1
              - name: "Beta"
                tags:
                  - regression
                files:
                  - pattern: "beta.txt"
                    min: 1
            """);

        // Create only alpha.txt so the Alpha test passes and Beta would fail
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "content");

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act - run with the "smoke" tag filter only
        config.Run(context, ["smoke"]);

        // Assert - no errors because only Alpha ran (matching the smoke tag) and alpha.txt exists
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a configuration that defines no test.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_EmptySuite_ThrowsInvalidOperationException()
    {
        // Arrange - a configuration whose tests list is empty
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, "tests: []");

        // Act & Assert - the load fails instead of producing a suite that checks nothing
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Contains("at least one test", exception.Message);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a test that declares no files.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_TestWithoutFiles_ThrowsInvalidOperationException()
    {
        // Arrange - a named test with no files key
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Alpha"
            """);

        // Act & Assert - the load fails and names the test
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Contains("Test 'Alpha' must specify at least one entry under 'files:'", exception.Message);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects an unknown key in the blocks of the file, and
    ///     reports its path and its position, so that no block of the schema silently ignores a misspelled key.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_UnknownKey_NestedBlocks_ThrowsWithPathAndLocation()
    {
        // Arrange - a document with the same misspelled key in each of several nested blocks
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        var variants = new (string Block, string Path)[]
        {
            ("    szie: 1", "tests[0].files[0]"),
            ("    text:\n      - contains: a\n        txt: b", "tests[0].files[0].text[0]"),
            ("    pdf:\n      pagez:\n        min: 1", "tests[0].files[0].pdf"),
            ("    pdf:\n      signatures:\n        count:\n          mn: 1", "tests[0].files[0].pdf.signatures.count"),
            ("    xml:\n      - query: /a\n        cnt: 1", "tests[0].files[0].xml[0]"),
            ("    html:\n      - query: //a\n        cnt: 1", "tests[0].files[0].html[0]"),
            ("    yaml:\n      - query: a\n        cnt: 1", "tests[0].files[0].yaml[0]"),
            ("    json:\n      - query: $.a\n        cnt: 1", "tests[0].files[0].json[0]"),
            ("    zip:\n      files:\n        - pattern: b\n          zip:\n            files:\n              - pattern: c\n                szie: 1",
                "tests[0].files[0].zip.files[0].zip.files[0]")
        };

        // Act & Assert - each variant fails to load and names its own path
        foreach (var (block, path) in variants)
        {
            // The blocks are written as keys of a file entry; indent them to sit beside 'pattern'
            var indented = string.Join('\n', block.Split('\n').Select(line => "    " + line));
            File.WriteAllText(configPath, $"tests:\n  - name: t\n    files:\n      - pattern: a\n{indented}\n");
            var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
            Assert.Contains($" in {path} (line ", exception.Message);
        }
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a section written with no value, as <c>[]</c>,
    ///     or as <c>{}</c> in the blocks of the file, and reports its path and its position, so that no
    ///     block of the schema silently accepts a section that checks nothing.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_EmptySection_NestedBlocks_ThrowsWithPathAndLocation()
    {
        // Arrange - the same kind of empty section in each of several nested blocks
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        var variants = new (string Block, string Key, string Path)[]
        {
            ("    text:", "text", "tests[0].files[0]"),
            ("    text: []", "text", "tests[0].files[0]"),
            ("    pdf: {}", "pdf", "tests[0].files[0]"),
            ("    pdf:\n      pages: {}", "pages", "tests[0].files[0].pdf"),
            ("    pdf:\n      signatures:\n        count: {}", "count", "tests[0].files[0].pdf.signatures"),
            ("    xml: []", "xml", "tests[0].files[0]"),
            ("    html:", "html", "tests[0].files[0]"),
            ("    yaml: []", "yaml", "tests[0].files[0]"),
            ("    json: []", "json", "tests[0].files[0]"),
            ("    zip: {}", "zip", "tests[0].files[0]"),
            ("    zip:\n      files:\n        - pattern: b\n          zip:", "zip", "tests[0].files[0].zip.files[0]")
        };

        // Act & Assert - each variant fails to load and names its own section and path
        foreach (var (block, key, path) in variants)
        {
            var indented = string.Join('\n', block.Split('\n').Select(line => "    " + line));
            File.WriteAllText(configPath, $"tests:\n  - name: t\n    files:\n      - pattern: a\n{indented}\n");
            var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
            Assert.StartsWith($"Empty section '{key}' in {path} (line ", exception.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a key written with no value and a list item
    ///     written with nothing in it, and reports each with its path and its position.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_EmptyKeyAndItem_ThrowsWithPathAndLocation()
    {
        // Arrange - a scalar key with no value, then a null list item
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");

        // Act & Assert - the key with no value
        File.WriteAllText(configPath, "tests:\n  - name: t\n    files:\n      - pattern: a\n        min-size:\n");
        var noValue = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(
            "Key 'min-size' in tests[0].files[0] has no value (line 5, column 9) - give it a value or remove it",
            noValue.Message);

        // Act & Assert - the null item of the text list
        File.WriteAllText(
            configPath,
            "tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - contains: x\n          -\n");
        var emptyItem = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.StartsWith("Empty item in tests[0].files[0].text[1] (line 7, column ", emptyItem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem reports every schema error of a file, in document order, across
    ///     the blocks of the file and across kinds of error.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_SeveralSchemaErrors_ReportsAllInOrder()
    {
        // Arrange - an unknown key with a close match, an empty section, a key with no value, and an unknown key in
        // the second test
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "tests:\n" +
            "  - name: a\n" +
            "    files:\n" +
            "      - pattern: a\n" +
            "        szie: 1\n" +
            "        text:\n" +
            "        min-size:\n" +
            "  - name: b\n" +
            "    note: x\n" +
            "    files:\n" +
            "      - pattern: b\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert - four lines, in the order of the file
        var lines = exception.Message.Split(["\r\n", "\n"], StringSplitOptions.None);
        Assert.Equal(4, lines.Length);
        Assert.StartsWith("Unknown key 'szie' in tests[0].files[0] (line 5, column 9)", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Empty section 'text' in tests[0].files[0] (line 6, column 9)", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("Key 'min-size' in tests[0].files[0] has no value (line 7, column 9)", lines[2], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'note' in tests[1] (line 9, column 5)", lines[3], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem echoes text of the file escaped: a key that holds a line break, an
    ///     escape character, and a bidirectional control is one finding that shows them as escape sequences, and a
    ///     missing file is named escaped.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_KeyWithControlCharacters_ReportsOneEscapedFinding()
    {
        // Arrange - one unknown key whose text would split the message and disguise it
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "\"bad\\nkey\\u001B[0m\\u202E\": 1\ntests:\n  - name: a\n    files:\n      - pattern: a\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        var missing = Assert.Throws<FileNotFoundException>(
            () => FileAssertConfig.ReadFromFile(Path.Combine(tempDir.DirectoryPath, "missing\u001B.yaml")));

        // Assert - one finding, escaped, and a message of one line that names the missing file escaped
        Assert.Equal(
            "Unknown key 'bad\\nkey\\u001B[0m\\u202E' at the top level (line 1, column 1) - remove it or turn it into a comment",
            Assert.Single(exception.Findings));
        Assert.Single(exception.Message.Split(["\r\n", "\n"], StringSplitOptions.None));
        Assert.Contains("missing\\u001B.yaml", missing.Message, StringComparison.Ordinal);
        Assert.DoesNotContain('\u001B', missing.Message);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem tells the user what to do with an unknown key that is not close to
    ///     any known key: the finding says to remove it or turn it into a comment.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_UnknownKeyWithoutSuggestion_ReportsHint()
    {
        // Arrange - 'description' is not a key of a file entry, and is not close to one
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "tests:\n  - name: t\n    files:\n      - pattern: a\n        description: x\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        Assert.Equal(
            "Unknown key 'description' in tests[0].files[0] (line 5, column 9) - remove it or turn it into a comment",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a quoted empty or blank string where a value
    ///     is required, and reports each with its path and its position.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_BlankValueAndBlankTag_ThrowsWithPathAndLocation()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");

        // Act & Assert - an empty text rule value
        File.WriteAllText(
            configPath,
            "tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - contains: \"\"\n");
        var emptyValue = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(
            "Empty value for 'contains' in tests[0].files[0].text[0] (line 6, column 13) - give it a value or remove it",
            emptyValue.Message);

        // Act & Assert - a blank tag
        File.WriteAllText(configPath, "tests:\n  - name: t\n    tags: [a, ' ']\n    files:\n      - pattern: a\n");
        var blankTag = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(
            "Empty item in tests[0].tags[1] (line 3, column 15) - give it a value or remove it",
            blankTag.Message);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a test name that holds a line break or another control
    ///     character when the file is loaded, naming the test and the position of the name, and reports it in document
    ///     order with the other findings of the file.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_TestNameWithLineBreak_ThrowsWithLocation()
    {
        // Arrange - a block scalar name that spans two lines, and an unknown key after it
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "tests:\n  - name: |\n      one\n      two\n    bogus: 1\n    files:\n      - pattern: a\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        var lines = exception.Message.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal(
            "Test name in tests[0] (line 2, column 5) must be a single line without control characters",
            lines[0]);
        Assert.StartsWith("Unknown key 'bogus' in tests[0] (line 5, column 5)", lines[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem reports an unknown key and the unsupported tags in its value
    ///     together, and a key before the tag of its own value, in the order of the file.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_UnknownKeyWithTag_ReportsKeyThenTagInDocumentOrder()
    {
        // Arrange - an unknown key with a tagged value, then an empty section with a tagged value
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "tests:\n  - name: t\n    bogus: !custom x\n    files:\n      - pattern: a\n        pdf: !other {}\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        var lines = exception.Message.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);
        Assert.StartsWith("Unknown key 'bogus' in tests[0] (line 3, column 5)", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown tag '!custom' in tests[0].bogus (line 3, column 12)", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("Empty section 'pdf' in tests[0].files[0] (line 6, column 9)", lines[2], StringComparison.Ordinal);
        Assert.StartsWith("Unknown tag '!other' in tests[0].files[0].pdf (line 6, column 14)", lines[3], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem leaves an absent or empty <c>tests</c> or <c>files</c>
    ///     list to the messages that those lists already have.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_ContainerLists_KeepOwnMessages()
    {
        // Arrange - an empty tests list, then a test whose files list is empty or has no value
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");

        // Act & Assert - the tests list
        File.WriteAllText(configPath, "tests:\n");
        var noTests = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal("Configuration must specify at least one test under 'tests:'", noTests.Message);

        // Act & Assert - the files list, empty and without a value
        foreach (var files in new[] { "files: []", "files:" })
        {
            File.WriteAllText(configPath, $"tests:\n  - name: Alpha\n    {files}\n");
            var noFiles = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
            Assert.Equal("Test 'Alpha' must specify at least one entry under 'files:'", noFiles.Message);
        }
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem loads a document that uses every block of the schema.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_AllKnownKeys_LoadsWithoutError()
    {
        // Arrange - every block and key of the schema, with values that are valid
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Everything"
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
                      - does-not-contain: b
                      - matches: c
                      - does-not-contain-regex: d
                    pdf:
                      metadata:
                        - field: Title
                          contains: a
                          matches: b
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
                        pdfa: 3
                        pdfua: 1
                      pdfa-clean: true
                      pdfua-clean: false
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
                          count: 1
            """);

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert - the document loads and the test is built
        var test = Assert.Single(config.Tests);
        Assert.Equal("Everything", test.Name);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a blank description when the file is loaded, as an empty
    ///     value with its path and position, in document order with the other findings.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_BlankDescription_ReportsConfigurationError()
    {
        // Arrange - a blank description (quoted white space), then an unknown key after it
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "tests:\n  - name: t\n    description: \"  \"\n    bogus: 1\n    files:\n      - pattern: a\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert - the blank description is reported first, with the unknown key after it
        Assert.Equal(2, exception.Findings.Count);
        Assert.Equal(
            "Empty value for 'description' in tests[0] (line 3, column 5) - give it a value or remove it",
            exception.Findings[0]);
        Assert.StartsWith("Unknown key 'bogus' in tests[0] (line 4, column 5)", exception.Findings[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects a description on any block other than a test: it is an
    ///     unknown key there, reported with its path and position.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_DescriptionOnNonTestBlock_ReportsConfigurationError()
    {
        // Arrange - a description at the top level, on a file entry, and on a pdf block
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "description: top\ntests:\n  - name: t\n    files:\n      - pattern: a\n        description: entry\n" +
            "        pdf:\n          description: block\n          tagged: true\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert - one unknown-key finding for each block, in document order
        Assert.Equal(3, exception.Findings.Count);
        Assert.StartsWith("Unknown key 'description' at the top level (line 1, column 1)", exception.Findings[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'description' in tests[0].files[0] (line 6, column 9)", exception.Findings[1], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'description' in tests[0].files[0].pdf (line 8, column 11)", exception.Findings[2], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem lists the first twenty problems of a file and counts the rest,
    ///     in one message, however many problems the file has.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_MoreThanTwentyErrors_ReportsTwentyAndCount()
    {
        // Arrange - a file entry with twenty-five unknown keys
        var keys = string.Concat(Enumerable.Range(1, 25).Select(i => $"        bogus{i}: x\n"));
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: t\n    files:\n      - pattern: a\n" + keys);

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert - twenty findings, then the count of the remaining five
        Assert.Equal(20, exception.Findings.Count);
        Assert.All(exception.Findings, finding => Assert.StartsWith("Unknown key 'bogus", finding, StringComparison.Ordinal));
        var lines = exception.Message.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(21, lines.Length);
        Assert.Equal("... and 5 more", lines[20]);
    }

    /// <summary>
    ///     Verifies that a YAML syntax error is reported alone, as a YAML error with its position, even when the text
    ///     before it has schema problems, because the parser cannot continue past it.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_SyntaxError_ReportedAlone()
    {
        // Arrange - an unknown key, then an unterminated flow sequence
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, "bogus: 1\ntests: [a, b\n");

        // Act - a configuration finding would be a ConfigurationFindingsException, which is not a YAML error
        var exception = Assert.ThrowsAny<SharpYaml.YamlException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert - the error has a position and names no schema problem
        Assert.True(exception.Start.Line >= 1, $"line {exception.Start.Line}");
        Assert.DoesNotContain("Unknown key", Program.DescribeError(exception), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that aliases that expand beyond the fixed bound are reported as a YAML error that names the bound,
    ///     promptly, instead of exhausting memory.
    /// </summary>
    [Fact]
    public void Configuration_HostileConfig_AliasExpansionBeyondLimit_ReportsYamlError()
    {
        // Arrange - an alias-expansion limit probe, built by code: six levels of nine aliases of the level below
        var text = new System.Text.StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            text.Append($"l{level}: &l{level} [{items}]\n");
        }

        // Act
        var exception = Assert.ThrowsAny<SharpYaml.YamlException>(() => FileAssertConfig.Parse(text.ToString(), "fuzz.yaml"));

        // Assert - the error names the bound and carries a position
        Assert.Equal("The aliases of the document expand to more than 100,000 nodes", exception.Reason);
        Assert.StartsWith(
            "The aliases of the document expand to more than 100,000 nodes (line ",
            Program.DescribeError(exception),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a malformed environment variable reference in a PDF password is a configuration error that
    ///     names the problem and never echoes the password text.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_MalformedPasswordReference_ReportsConfigurationError()
    {
        // Arrange - a password with an unterminated reference
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Malformed"
                files:
                  - pattern: "secure.pdf"
                    pdf:
                      password: 'subsystem-secret-${UNTERMINATED'
            """);

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        Assert.Contains("malformed environment variable reference", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("subsystem-secret", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a filter with control characters is echoed escaped when it selects no test, so it cannot split
    ///     the message.
    /// </summary>
    [Fact]
    public void Configuration_Run_UnmatchedFilterWithControlCharacters_IsEscaped()
    {
        // Arrange - a valid configuration and a filter with a line break, an escape character, and a bidi control
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: Alpha\n    files:\n      - pattern: alpha.txt\n        min: 1\n");
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act
        config.Run(context, ["night\nly\u001B[0m\u202E"]);

        // Assert - one error line that shows the filter as escape sequences
        var message = Assert.Single(context.ErrorMessages);
        Assert.Equal("Error: no test matches 'night\\nly\\u001B[0m\\u202E'", message);
    }

    /// <summary>
    ///     Verifies that an unknown tag that decodes to text with a bidirectional control is echoed escaped by the
    ///     finding that reports it.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_TagWithControlCharacters_IsEscaped()
    {
        // Arrange - a tag whose text holds a bidirectional control
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        // (a verbatim tag may carry any character as a percent-encoded octet sequence)
        File.WriteAllText(configPath, "tests:\n  - name: !<tag:bad%E2%80%AEtag> t\n    files:\n      - pattern: a\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        var finding = Assert.Single(exception.Findings);
        Assert.StartsWith("Unknown tag 'tag:bad\\u202Etag' in tests[0].name", finding, StringComparison.Ordinal);
        Assert.DoesNotContain('\u202E', exception.Message);
    }

    /// <summary>
    ///     Verifies that an unknown key that is close to a known key is reported with the suggestion and without the
    ///     advice to remove it, which only a key that is not close to any known key gets.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_CloseKey_GivesSuggestionWithoutAdvice()
    {
        // Arrange - 'tag' is one letter away from 'tags'
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            "tests:\n  - name: t\n    tag: a\n    files:\n      - pattern: a\n");

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        var finding = Assert.Single(exception.Findings);
        Assert.Contains("did you mean 'tags'?", finding, StringComparison.Ordinal);
        Assert.DoesNotContain("remove it", finding, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Verifies that the Configuration subsystem reports a filter that selects no test as an error.
    /// </summary>
    [Fact]
    public void Configuration_Run_NoMatchingFilter_ReportsError()
    {
        // Arrange - a valid configuration and a filter that names no test or tag
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        var logPath = tempDir.GetFilePath("run.log");
        File.WriteAllText(configPath, """
            tests:
              - name: "Alpha"
                files:
                  - pattern: "alpha.txt"
                    min: 1
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Act - the context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            config.Run(context, ["nightly"]);
            exitCode = context.ExitCode;
        }

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: no test matches 'nightly'", File.ReadAllText(logPath));
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem writes a TRX results file
    ///     when a .trx results path is provided to the context.
    /// </summary>
    [Fact]
    public void Configuration_Run_WithResultsFile_WritesTrxResultsFile()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        var resultsPath = tempDir.GetFilePath("results.trx");
        File.WriteAllText(configPath, """
            tests:
              - name: "Exists Check"
                files:
                  - pattern: "*.yaml"
                    min: 1
            """);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", resultsPath]);

        // Act
        config.Run(context, []);

        // Assert - results file was written
        Assert.True(File.Exists(resultsPath),
            "TRX results file should be written when --results is provided.");
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem writes a JUnit XML results file
    ///     when a results path with an `.xml` extension is provided to the context.
    /// </summary>
    [Fact]
    public void Configuration_Run_WithResultsFile_WritesJUnitResultsFile()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        var resultsPath = tempDir.GetFilePath("results.xml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Exists Check"
                files:
                  - pattern: "*.yaml"
                    min: 1
            """);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", resultsPath]);

        // Act
        config.Run(context, []);

        // Assert - a JUnit XML results file was written with the expected root element
        Assert.True(File.Exists(resultsPath),
            "JUnit results file should be written when --results with an .xml path is provided.");
        var contents = File.ReadAllText(resultsPath);
        Assert.Contains("<testsuites", contents);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem records the failure message of a failing test
    ///     in both the TRX and the JUnit results files.
    /// </summary>
    [Fact]
    public void Configuration_Run_FailingTest_ResultsFilesCarryFailureMessage()
    {
        // Arrange - a file that lacks the expected text, and one results file of each format
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "LicenseCheck"
                files:
                  - pattern: "sample.txt"
                    text:
                      - contains: "Copyright"
            """);
        var trxPath = tempDir.GetFilePath("results.trx");
        var xmlPath = tempDir.GetFilePath("results.xml");

        // Act - run the same configuration once per results format
        var config = FileAssertConfig.ReadFromFile(configPath);
        using (var context = Context.Create(["--silent", "--results", trxPath]))
        {
            config.Run(context, []);
        }

        using (var context = Context.Create(["--silent", "--results", xmlPath]))
        {
            config.Run(context, []);
        }

        // Assert - both files name the failed check rather than carrying an empty failure
        var trx = XDocument.Load(trxPath);
        Assert.Contains("Copyright", trx.Descendants().First(e => e.Name.LocalName == "Message").Value);
        var failure = XDocument.Load(xmlPath).Descendants("failure").Single();
        Assert.Contains("Copyright", (string?)failure.Attribute("message"));
    }

    /// <summary>
    ///     Verifies that ReadFromFile throws when the YAML is syntactically invalid.
    /// </summary>
    [Fact]
    public void Configuration_ReadFromFile_InvalidYaml_ThrowsException()
    {
        // Arrange - write syntactically broken YAML
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("bad.yaml");
        File.WriteAllText(configPath, "tests: [unclosed bracket");

        // Act / Assert - invalid YAML must not silently produce an empty config: it is a YAML error, reported alone
        Assert.ThrowsAny<SharpYaml.YamlException>(() => FileAssertConfig.ReadFromFile(configPath));
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem loads a <c>pdf:</c> block with a <c>password</c> key and
    ///     that the resulting hierarchy opens an encrypted PDF using the password from the environment.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_PdfPassword_OpensProtectedPdf_NoError()
    {
        // Arrange - an encrypted PDF and a configuration that names the password variable
        const string variable = "FILEASSERT_TEST_CONFIGURATION_PDF_PASSWORD";
        using var tempDir = new TemporaryDirectory();
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.A4);
            File.WriteAllBytes(
                tempDir.GetFilePath("secure.pdf"),
                document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("subsystem-secret") }));
        }

        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Protected"
                files:
                  - pattern: "secure.pdf"
                    min: 1
                    pdf:
                      password: '${FILEASSERT_TEST_CONFIGURATION_PDF_PASSWORD}'
                      pages:
                        min: 1
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);
        Environment.SetEnvironmentVariable(variable, "subsystem-secret");

        try
        {
            // Act
            config.Run(context, []);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem loads the document-level keys of a <c>pdf:</c> block,
    ///     builds the hierarchy, and applies the checks to a generated PDF.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_PdfDocumentChecks_BuildsAndRuns_NoError()
    {
        // Arrange - a PDF/A-3B document with one attachment and a language
        using var tempDir = new TemporaryDirectory();
        using (var document = PdfDocument.Create())
        {
            document.Language = "en-US";
            document.AddPage(PdfPageSize.A4);
            document.EmbeddedFileBuilder.Add("data.txt", "data"u8.ToArray(), PdfEmbeddedFileOptions.Default);
            document.EnablePdfA(PdfAConformance.A3b);
            File.WriteAllBytes(tempDir.GetFilePath("checks.pdf"), document.ToArray());
        }

        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Checks"
                files:
                  - pattern: "checks.pdf"
                    min: 1
                    pdf:
                      version:
                        min: "1.4"
                      encrypted: false
                      conformance:
                        pdfa: 3
                      attachments:
                        min: 1
                      form-fields:
                        max: 0
                      well-formed: true
                      metadata:
                        - field: Language
                          matches: "^en"
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act
        config.Run(context, []);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem loads the PDF/A and PDF/UA problem check keys, builds
    ///     the hierarchy, and applies the checks to a generated PDF.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_PdfConformanceChecks_BuildsAndRuns_NoError()
    {
        // Arrange - a PDF/A-3B document that is clean for PDF/A and has PDF/UA problems
        using var tempDir = new TemporaryDirectory();
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.A4);
            document.EnablePdfA(PdfAConformance.A3b);
            File.WriteAllBytes(tempDir.GetFilePath("checks.pdf"), document.ToArray());
        }

        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Conformance"
                files:
                  - pattern: "checks.pdf"
                    min: 1
                    pdf:
                      pdfa-clean: true
                      pdfua-clean: false
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act
        config.Run(context, []);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem loads the <c>signatures</c> block of a <c>pdf:</c> block,
    ///     builds the hierarchy, and applies the checks to a generated signed PDF.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_PdfSignatureChecks_BuildsAndRuns_NoError()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("signed.pdf"), Modeling.FileAssertPdfSignatureChecksTests.BuildSignedPdf());
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Signatures"
                files:
                  - pattern: "signed.pdf"
                    min: 1
                    pdf:
                      signatures:
                        count: { min: 1, max: 1 }
                        valid: true
                        covers-whole-file: true
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act
        config.Run(context, []);

        // Assert
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects an invalid <c>signatures</c> block while loading.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_PdfSignatureChecksInvalid_ThrowsInvalidOperationException()
    {
        // Arrange - the block asks for a trusted signature to be absent
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Invalid"
                files:
                  - pattern: "signed.pdf"
                    pdf:
                      signatures:
                        trusted: false
            """);

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Contains("'signatures trusted' must be true", ex.Message);
    }

    /// <summary>
    ///     Verifies that the Configuration subsystem rejects an invalid document-check value while loading.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_PdfDocumentChecksInvalidValue_ThrowsInvalidOperationException()
    {
        // Arrange - the attachment range is empty
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Invalid"
                files:
                  - pattern: "checks.pdf"
                    pdf:
                      attachments:
                        min: 3
                        max: 1
            """);

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Contains("'attachments' has min greater than max", ex.Message);
    }

    /// <summary>
    ///     Verifies that hostile configuration text (nesting far beyond the fixed nesting limit, and an unknown
    ///     key of enormous length) is reported as a configuration error, promptly and with a short message.
    /// </summary>
    [Fact]
    public void Configuration_HostileConfig_DeepNestingAndHugeKey_ReportConfigurationError()
    {
        // Arrange - a deeply nested document, and a document with an unknown key of one million characters
        var deep = new string('[', 100_000);
        var hugeKey = $"? {new string('k', 1_000_000)}\n: 1\n";

        // Act
        var deepError = Assert.ThrowsAny<SharpYaml.YamlException>(() => FileAssertConfig.Parse(deep, "fuzz.yaml"));
        var keyError = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(hugeKey, "fuzz.yaml"));

        // Assert - both are configuration errors; the first names the limit, the second does not echo the whole key
        Assert.Contains("maximum nesting depth of 64", Program.DescribeError(deepError), StringComparison.Ordinal);
        Assert.StartsWith("Unknown key '", keyError.Message, StringComparison.Ordinal);
        Assert.True(keyError.Message.Length < 200, keyError.Message.Length.ToString());
    }

    /// <summary>
    ///     Verifies that the YAML 1.2 rules of the configuration (a boolean spelled <c>yes</c>, a word where a number
    ///     is required, an unknown tag, a repeated key, a second document, and nesting beyond the fixed limit) are each reported as an error with
    ///     a reason and a position, by the full load pipeline.
    /// </summary>
    [Fact]
    public void Configuration_LoadYaml_Yaml12Rules_ReportConfigurationErrors()
    {
        // Arrange
        const string Prefix = "tests:\n  - name: t\n    files:\n      - pattern: a\n";
        var boolean = Prefix + "        pdf:\n          tagged: yes\n";
        var tag = Prefix + "        min-size: !custom 5\n";
        var duplicate = Prefix + "        pattern: b\n";
        var documents = Prefix + "---\ntests: []\n";
        var number = Prefix + "        min: five\n";
        var deep = new string('[', 100);

        // Act
        var booleanError = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(boolean, "c.yaml"));
        var tagError = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(tag, "c.yaml"));
        var duplicateError = Assert.ThrowsAny<SharpYaml.YamlException>(() => FileAssertConfig.Parse(duplicate, "c.yaml"));
        var documentsError = Assert.ThrowsAny<SharpYaml.YamlException>(() => FileAssertConfig.Parse(documents, "c.yaml"));
        var numberError = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(number, "c.yaml"));
        var deepError = Assert.ThrowsAny<SharpYaml.YamlException>(() => FileAssertConfig.Parse(deep, "c.yaml"));

        // Assert - each error names its cause and gives a position
        Assert.StartsWith("Value of 'tagged' in tests[0].files[0].pdf (line 6, column 19) must be plain true or false", booleanError.Message, StringComparison.Ordinal);
        Assert.Contains("Unknown tag '!custom'", tagError.Message, StringComparison.Ordinal);
        Assert.Contains("(line 5, column 19)", tagError.Message, StringComparison.Ordinal);
        Assert.Equal("Duplicate key pattern (line 5, column 9)", Program.DescribeError(duplicateError));
        Assert.Equal("The configuration holds more than one YAML document (line 5, column 1)", Program.DescribeError(documentsError));
        Assert.StartsWith("Value of 'min' in tests[0].files[0] (line 5, column 14) must be a plain decimal integer", numberError.Message, StringComparison.Ordinal);
        Assert.Contains("maximum nesting depth of 64", Program.DescribeError(deepError), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a repeated key, a second document, and a defect in a later document are refused by every
    ///     way of loading a configuration, with the reason that a user reads, so that no entry point can skip the
    ///     safeguards of the YAML loader.
    /// </summary>
    /// <param name="suffix">The text appended to a valid configuration.</param>
    /// <param name="reason">The reason that every entry point gives.</param>
    [Theory]
    [InlineData("        pattern: b\n", "Duplicate key pattern")]
    [InlineData("---\ntests: []\n", "The configuration holds more than one YAML document")]
    [InlineData("---\nb: [unclosed\n", "The configuration holds more than one YAML document")]
    [InlineData("---\nb: *missing\n", "The configuration holds more than one YAML document")]
    public void Configuration_EveryEntryPoint_UnsafeYaml_IsRefused(string suffix, string reason)
    {
        // Arrange - a valid configuration followed by the unsafe text, and every way to load a configuration
        var yaml = "tests:\n  - name: t\n    files:\n      - pattern: a\n" + suffix;
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, yaml);
        var entryPoints = new (string Name, Action Load)[]
        {
            ("ReadFromFile", () => FileAssertConfig.ReadFromFile(configPath)),
            ("Parse", () => FileAssertConfig.Parse(yaml, "c.yaml")),
            ("LoadData", () => FileAssertConfig.LoadData(yaml)),
            ("Validate", () => FileAssertConfigSchema.Validate(yaml)),
            ("Fuzz LoadFileData", () => TargetSupport.LoadFileData(yaml))
        };

        // Act & Assert - each one throws the YAML error with the reason and a position
        Assert.All(entryPoints, entry =>
        {
            var failure = Assert.ThrowsAny<SharpYaml.YamlException>(entry.Load);
            Assert.True(
                Program.DescribeError(failure).StartsWith(reason, StringComparison.Ordinal),
                $"{entry.Name}: {Program.DescribeError(failure)}");
        });
    }

    /// <summary>
    ///     Verifies that the fuzz configuration target sees the errors that a user sees: the failure of the real
    ///     load is a documented configuration error, and the target handles it without reporting a crash.
    /// </summary>
    /// <param name="text">The text of a configuration that is refused.</param>
    [Theory]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pattern: b\n")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n---\ntests: []\n")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n---\nb: [unclosed\n")]
    public void Configuration_FuzzConfigTarget_UnsafeYaml_IsTheSameConfigurationError(string text)
    {
        // Act
        var failure = Assert.ThrowsAny<Exception>(() => FileAssertConfig.Parse(text, "fuzz.yaml"));
        var targetException = Record.Exception(() => ConfigTarget.Run(System.Text.Encoding.UTF8.GetBytes(text)));

        // Assert - a documented configuration error to the user, and no crash for the fuzzer
        Assert.True(Program.IsExpectedError(failure), failure.GetType().Name);
        Assert.Null(targetException);
    }

    /// <summary>
    ///     Verifies that the fuzz harness reads its fixed configuration through the safe load path: a valid one
    ///     gives its first file entry, and one with a repeated key is refused.
    /// </summary>
    [Fact]
    public void Configuration_FuzzLoadFileData_FixedConfiguration_UsesTheSafeLoadPath()
    {
        // Act
        var file = TargetSupport.LoadFileData("tests:\n  - name: t\n    files:\n      - pattern: a.txt\n");
        var failure = Assert.ThrowsAny<SharpYaml.YamlException>(() => TargetSupport.LoadFileData(
            "tests:\n  - name: t\n    files:\n      - pattern: a.txt\n        pattern: b.txt\n"));

        // Assert
        Assert.Equal("a.txt", file.Pattern);
        Assert.StartsWith("Duplicate key pattern", Program.DescribeError(failure), StringComparison.Ordinal);
    }
}
