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
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;
using SharpYaml;

namespace DemaConsulting.FileAssert.Tests.Configuration;

/// <summary>
///     Unit tests for the <see cref="FileAssertConfig"/> class.
/// </summary>
[Collection("Sequential")]
public class FileAssertConfigTests
{
    /// <summary>
    ///     Minimal valid YAML configuration used across multiple tests.
    /// </summary>
    private const string SimpleYaml = """
        tests:
          - name: "Test Alpha"
            files:
              - pattern: "alpha.txt"
          - name: "Test Beta"
            files:
              - pattern: "beta.txt"
        """;

    /// <summary>
    ///     YAML configuration with one test that fails when sample.txt lacks the text "Copyright".
    /// </summary>
    private const string FailingTestYaml = """
        tests:
          - name: "LicenseCheck"
            files:
              - pattern: "sample.txt"
                text:
                  - contains: "Copyright"
        """;

    /// <summary>
    ///     Verifies that ReadFromFile successfully parses a valid YAML configuration file.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_ValidFile_ReturnsConfig()
    {
        // Arrange - write a minimal config to a temp file
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Sample Test"
                files:
                  - pattern: "*.txt"
            """);

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert
        var test = Assert.Single(config.Tests);
        Assert.Equal("Sample Test", test.Name);

    }

    /// <summary>
    ///     Verifies that ReadFromFile keeps the description of a test, folding a multi-line quoted one into one line.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_TestDescription_ParsesFoldedMultiLineText()
    {
        // Arrange - one test with a folded double-quoted multi-line description and one with a block scalar
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Folded"
                description: "First part
                  and second part"
                files:
                  - pattern: "*.txt"
              - name: "Block"
                description: |
                  Line one
                  Line two
                files:
                  - pattern: "*.txt"
            """);

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert
        Assert.Equal("First part and second part", config.Tests[0].Description);
        Assert.Equal("Line one\nLine two", config.Tests[1].Description?.ReplaceLineEndings("\n"));
    }

    /// <summary>
    ///     Verifies that a test without a description has a null description.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_NoDescription_DescriptionIsNull()
    {
        // Act
        var config = FileAssertConfig.Parse(SimpleYaml, "config.yaml");

        // Assert
        Assert.All(config.Tests, test => Assert.Null(test.Description));
    }

    /// <summary>
    ///     Verifies that ReadFromFile throws <see cref="FileNotFoundException"/> for a missing file.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_FileNotFound_ThrowsFileNotFoundException()
    {
        // Arrange - construct a path that does not exist
        var missingPath = Path.Combine(Path.GetTempPath(), $"nonexistent_{Guid.NewGuid()}.yaml");

        // Act & Assert
        Assert.Throws<FileNotFoundException>(() => FileAssertConfig.ReadFromFile(missingPath));
    }

    /// <summary>
    ///     Verifies that ReadFromFile throws <see cref="ArgumentNullException"/> when path is null.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_NullPath_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertConfig.ReadFromFile(null!));
    }

    /// <summary>
    ///     Verifies that Parse creates the tests of a valid configuration text without reading any file.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_ValidText_ReturnsConfig()
    {
        // Act - the path names a file that does not exist: Parse must not read it
        var config = FileAssertConfig.Parse(SimpleYaml, Path.Combine(Path.GetTempPath(), $"nonexistent_{Guid.NewGuid()}.yaml"));

        // Assert
        Assert.Equal(["Test Alpha", "Test Beta"], config.Tests.Select(test => test.Name));
    }

    /// <summary>
    ///     Verifies that Parse throws a <see cref="YamlException"/> for text that is not valid YAML.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_InvalidYaml_ThrowsYamlException()
    {
        // Act & Assert - an unterminated flow sequence is a syntax error
        Assert.ThrowsAny<YamlException>(() => FileAssertConfig.Parse("tests: [unclosed", "config.yaml"));
    }

    /// <summary>
    ///     Verifies that Parse and ReadFromFile accept the same text and reject the same text with the same message.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_EquivalentToReadFromFile_SameResultAndSameError()
    {
        // Arrange - one valid configuration and one with an unknown key
        const string unknownKeyYaml = "tests:\n  - name: bad\n    files:\n      - pattern: \"*.txt\"\n        mincount: 1\n";
        using var tempDir = new TemporaryDirectory();
        var validPath = tempDir.GetFilePath("valid.yaml");
        var invalidPath = tempDir.GetFilePath("invalid.yaml");
        File.WriteAllText(validPath, SimpleYaml);
        File.WriteAllText(invalidPath, unknownKeyYaml);

        // Act
        var fromFile = FileAssertConfig.ReadFromFile(validPath);
        var fromText = FileAssertConfig.Parse(SimpleYaml, validPath);
        var fileError = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(invalidPath));
        var textError = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(unknownKeyYaml, invalidPath));

        // Assert
        Assert.Equal(fromFile.Tests.Select(test => test.Name), fromText.Tests.Select(test => test.Name));
        Assert.Equal(fileError.Message, textError.Message);
    }

    /// <summary>
    ///     Verifies that Parse throws <see cref="ArgumentNullException"/> when the text or the path is null.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_NullArguments_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertConfig.Parse(null!, "config.yaml"));
        Assert.Throws<ArgumentNullException>(() => FileAssertConfig.Parse(SimpleYaml, null!));
    }

    /// <summary>
    ///     Verifies that Run with no filter executes all tests.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithNoFilter_RunsAllTests()
    {
        // Arrange - create temp directory with files that satisfy both test patterns
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        File.WriteAllText(tempDir.GetFilePath("beta.txt"), "beta content");

        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, SimpleYaml);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act
        config.Run(context, []);

        // Assert - both tests ran and found their files with no errors
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run with a matching filter only executes the matching test.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithMatchingFilter_RunsMatchingTest()
    {
        // Arrange - only create alpha.txt; beta.txt missing would cause an error if Test Beta ran
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");

        // beta.txt is intentionally absent; Test Beta with min=1 would fail if executed
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Test Alpha"
                files:
                  - pattern: "alpha.txt"
              - name: "Test Beta"
                files:
                  - pattern: "beta.txt"
                    min: 1
            """);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act - filter to only "Test Alpha"
        config.Run(context, ["Test Alpha"]);

        // Assert - no error because Test Beta was skipped
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that Run with a non-matching filter reports an error and skips all tests.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithNonMatchingFilter_WritesError()
    {
        // Arrange - both patterns would fail if executed (files are absent with min=1)
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Test Alpha"
                files:
                  - pattern: "alpha.txt"
                    min: 1
              - name: "Test Beta"
                files:
                  - pattern: "beta.txt"
                    min: 1
            """);

        // Act - filter that matches nothing
        var (exitCode, log) = RunWithFilters(configPath, ["No Match"]);

        // Assert - the filter is reported and no test ran (neither pattern reported its missing file)
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: no test matches 'No Match'", log, StringComparison.Ordinal);
        Assert.DoesNotContain("alpha.txt", log, StringComparison.Ordinal);
        Assert.DoesNotContain("beta.txt", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run reports each filter that selects no test and still runs the tests that
    ///     the other filters select.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_OneUnmatchedFilterAmongSeveral_WritesErrorAndRunsOthers()
    {
        // Arrange - Test Alpha passes; Test Beta would fail if it ran
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Test Alpha"
                files:
                  - pattern: "alpha.txt"
                    count: 1
              - name: "Test Beta"
                files:
                  - pattern: "beta.txt"
                    min: 1
            """);

        // Act - one filter selects Test Alpha, the other selects nothing
        var (exitCode, log) = RunWithFilters(configPath, ["Test Alpha", "typo"]);

        // Assert - only the unmatched filter is reported, and Test Beta did not run
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: no test matches 'typo'", log, StringComparison.Ordinal);
        Assert.DoesNotContain("no test matches 'Test Alpha'", log, StringComparison.Ordinal);
        Assert.DoesNotContain("beta.txt", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Run reports a tag filter that selects no test and accepts one that does.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_NonMatchingTag_WritesError()
    {
        // Arrange - one test with a tag, and a passing file
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Test Alpha"
                tags: [smoke]
                files:
                  - pattern: "alpha.txt"
                    count: 1
            """);

        // Act
        var (matchingExit, matchingLog) = RunWithFilters(configPath, ["smoke"]);
        var (missingExit, missingLog) = RunWithFilters(configPath, ["nightly"]);

        // Assert - the known tag selects the test; the unknown tag is reported
        Assert.Equal(0, matchingExit);
        Assert.DoesNotContain("no test matches", matchingLog, StringComparison.Ordinal);
        Assert.Equal(1, missingExit);
        Assert.Contains("Error: no test matches 'nightly'", missingLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the path of a configuration file that does not exist is echoed escaped in the error.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_MissingFileWithControlCharacter_MessageEscapesPath()
    {
        // Arrange - a path with an escape character, which names no file
        using var tempDir = new TemporaryDirectory();
        var path = Path.Combine(tempDir.DirectoryPath, "missing\u001B.yaml");

        // Act
        var exception = Assert.Throws<FileNotFoundException>(() => FileAssertConfig.ReadFromFile(path));

        // Assert
        Assert.EndsWith("missing\\u001B.yaml", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain('\u001B', exception.Message);
    }

    /// <summary>
    ///     Verifies that a filter (which comes from the command line) with a line break, a control character, or a
    ///     bidirectional control is echoed escaped in the error that reports it, so the error stays one line and cannot
    ///     forge another.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_FilterWithControlCharacters_ErrorEscapesIt()
    {
        // Arrange - a valid configuration and a filter that selects nothing
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Test Alpha"
                files:
                  - pattern: "alpha.txt"
                    count: 1
            """);

        // Act
        var (exitCode, log) = RunWithFilters(configPath, ["bad\n\u001B[0m\u202E"]);

        // Assert - one error line, with the filter written as escape sequences and no control character in the log
        Assert.Equal(1, exitCode);
        var errorLines = log.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.Contains("no test matches", StringComparison.Ordinal))
            .ToList();
        Assert.Equal("Error: no test matches 'bad\\n\\u001B[0m\\u202E'", Assert.Single(errorLines));
        Assert.DoesNotContain('\u001B', log);
        Assert.DoesNotContain('\u202E', log);
    }

    /// <summary>
    ///     Verifies that an oversized filter is cut with the ellipsis in the error that reports it, while a filter
    ///     of the same length still selects the test it names in full.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_OversizedFilter_ErrorIsBoundedAndMatchingUsesFullValue()
    {
        // Arrange - a test whose name has 300 characters, and a filter that is the name with one letter changed
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        var name = new string('n', 300);
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, $"""
            tests:
              - name: "{name}"
                files:
                  - pattern: "alpha.txt"
                    count: 1
            """);

        // Act
        var (missExit, missLog) = RunWithFilters(configPath, [new string('n', 299) + "x"]);
        var (hitExit, hitLog) = RunWithFilters(configPath, [name]);

        // Assert - the miss shows the first 200 characters and the ellipsis; the exact full name selects the test
        Assert.Equal(1, missExit);
        Assert.Contains($"Error: no test matches '{new string('n', MessageText.MaxTextLength)}...'", missLog, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('n', MessageText.MaxTextLength + 1), missLog, StringComparison.Ordinal);
        Assert.Equal(0, hitExit);
        Assert.DoesNotContain("no test matches", hitLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the path of a missing configuration file is cut with the ellipsis when it is very long.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_MissingFileWithVeryLongPath_MessageIsBounded()
    {
        // Arrange - a path of more than the path bound, which names no file
        using var tempDir = new TemporaryDirectory();
        var path = Path.Combine(tempDir.DirectoryPath, string.Join('/', Enumerable.Repeat(new string('d', 100), 7)), "missing.yaml");

        // Act
        var exception = Assert.Throws<FileNotFoundException>(() => FileAssertConfig.ReadFromFile(path));

        // Assert
        Assert.Equal($"Configuration file not found: {path[..MessageText.MaxPathLength]}...", exception.Message);
    }

    /// <summary>
    ///     Verifies that Run still writes the results file when a filter selects no test.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_NonMatchingFilter_StillWritesResultsFile()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        var resultsPath = tempDir.GetFilePath("results.trx");
        File.WriteAllText(configPath, SimpleYaml);
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Act
        using (var context = Context.Create(["--silent", "--results", resultsPath]))
        {
            config.Run(context, ["No Match"]);
        }

        // Assert
        Assert.True(File.Exists(resultsPath));
    }

    /// <summary>
    ///     Verifies that ReadFromFile throws when the file has no tests key.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_NoTestsKey_ThrowsInvalidOperationException()
    {
        // Arrange - an empty mapping has no tests key (any other key would be an unknown key)
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, "{}");

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal("Configuration must specify at least one test under 'tests:'", exception.Message);
    }

    /// <summary>
    ///     Verifies that ReadFromFile rejects an unknown key and reports where it is.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_UnknownKey_ThrowsWithPathAndLocation()
    {
        // Arrange - a file entry with a misspelled optional key
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Sample Test"
                files:
                  - pattern: "*.txt"
                    szie: 1
            """);

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(
            "Unknown key 'szie' in tests[0].files[0] (line 5, column 9) - did you mean 'min-size'?",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that an unknown key is reported before a missing tests list, so a misspelled top-level key
    ///     is not reported as an empty suite.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_MisspelledTests_ReportsUnknownKeyNotMissingTests()
    {
        // Arrange - the only key is 'teests', so the file also has no 'tests' key
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            teests:
              - name: "Sample Test"
            """);

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(
            "Unknown key 'teests' at the top level (line 1, column 1) - did you mean 'tests'?",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that a text rule item with two keys makes the whole file fail to load.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_MultiKeyRule_ThrowsNamingKeys()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Sample Test"
                files:
                  - pattern: "*.txt"
                    text:
                      - contains: "hello"
                        matches: "qqq"
            """);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal("Rule must specify only one key, but specifies 'contains' and 'matches'", exception.Message);
    }

    /// <summary>
    ///     Verifies that a value of the wrong shape still fails, with the deserializer's own error.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_WrongShape_ThrowsYamlException()
    {
        // Arrange - 'files' must be a list, not a scalar
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Sample Test"
                files: foo
            """);

        // Act & Assert
        Assert.ThrowsAny<YamlException>(() => FileAssertConfig.ReadFromFile(configPath));
    }

    /// <summary>
    ///     Verifies that ReadFromFile rejects a section written with no value and reports where it is.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_EmptySection_ThrowsWithPathAndLocation()
    {
        // Arrange - 'text:' has no value, which the deserializer would read as an absent key
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Sample Test"
                files:
                  - pattern: "*.txt"
                    text:
            """);

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(
            "Empty section 'text' in tests[0].files[0] (line 5, column 9)" +
            " - it would check nothing; add a check or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that ReadFromFile reports an empty section and an unknown key together, in document order.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_EmptySectionAndUnknownKey_ReportsBothInDocumentOrder()
    {
        // Arrange - one file with the empty section first, one with the unknown key first
        using var tempDir = new TemporaryDirectory();
        var emptyFirst = tempDir.GetFilePath("empty-first.yaml");
        var unknownFirst = tempDir.GetFilePath("unknown-first.yaml");
        File.WriteAllText(emptyFirst, "tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf: {}\n        szie: 1\n");
        File.WriteAllText(unknownFirst, "tests:\n  - name: t\n    files:\n      - pattern: a\n        szie: 1\n        pdf: {}\n");

        // Act
        var first = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(emptyFirst));
        var second = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(unknownFirst));

        // Assert - both problems of each file, in the order of the file
        var firstLines = first.Message.Split(["\r\n", "\n"], StringSplitOptions.None);
        Assert.Equal(2, firstLines.Length);
        Assert.StartsWith("Empty section 'pdf' in tests[0].files[0] (line 5", firstLines[0], StringComparison.Ordinal);
        Assert.StartsWith("Unknown key 'szie' in tests[0].files[0] (line 6", firstLines[1], StringComparison.Ordinal);
        var secondLines = second.Message.Split(["\r\n", "\n"], StringSplitOptions.None);
        Assert.Equal(2, secondLines.Length);
        Assert.StartsWith("Unknown key 'szie' in tests[0].files[0] (line 5", secondLines[0], StringComparison.Ordinal);
        Assert.StartsWith("Empty section 'pdf' in tests[0].files[0] (line 6", secondLines[1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that Parse throws one message that holds every schema error of the text, one per line, and that the
    ///     structure checks that come after the schema check are not reached.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_SeveralSchemaErrors_ThrowsOneMessageWithEveryError()
    {
        // Arrange - a misspelled top-level key and two unknown keys with no close match; the file also has no
        // tests, which is a structure problem that must not hide the schema errors
        const string Text = "teests: 1\nbogus: 2\nfiles:\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(Text, "fuzz.yaml"));

        // Assert
        var lines = exception.Message.Split(["\r\n", "\n"], StringSplitOptions.None);
        Assert.Equal(3, lines.Length);
        Assert.Equal(
            "Unknown key 'teests' at the top level (line 1, column 1) - did you mean 'tests'?", lines[0]);
        Assert.Equal(
            "Unknown key 'bogus' at the top level (line 2, column 1) - remove it or turn it into a comment", lines[1]);
        Assert.Equal(
            "Unknown key 'files' at the top level (line 3, column 1) - remove it or turn it into a comment", lines[2]);
    }

    /// <summary>
    ///     Verifies that ReadFromFile rejects a null tag with its location, so that a filtered run can never
    ///     reach a null tag.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_NullTag_ThrowsEmptyItemWithLocation()
    {
        // Arrange - 'tags: [null]' deserializes to a list holding a null string
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: Tagged\n    tags: [null]\n    files:\n      - pattern: a.txt\n");

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.StartsWith("Empty item in tests[0].tags[0] (line 3, column ", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(" - give it a value or remove it", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that ReadFromFile reports a YAML null written for a scalar key at every level of the
    ///     configuration as a key with no value, with its path and line, and never as a null reference.
    /// </summary>
    /// <param name="yaml">The configuration document.</param>
    /// <param name="expectedStart">The start of the message that must be reported.</param>
    [Theory]
    [InlineData("tests:\n  - name: ~\n    files:\n      - pattern: a\n", "Key 'name' in tests[0] has no value (line 2")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: ~\n", "Key 'pattern' in tests[0].files[0] has no value (line 4")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: !!null\n", "Key 'pattern' in tests[0].files[0] has no value (line 4")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        min: ~\n", "Key 'min' in tests[0].files[0] has no value (line 5")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        max-size: null\n", "Key 'max-size' in tests[0].files[0] has no value (line 5")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - contains: ~\n", "Key 'contains' in tests[0].files[0].text[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - does-not-contain: ~\n", "Key 'does-not-contain' in tests[0].files[0].text[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - matches: ~\n", "Key 'matches' in tests[0].files[0].text[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - does-not-contain-regex: ~\n", "Key 'does-not-contain-regex' in tests[0].files[0].text[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        xml:\n          - query: ~\n", "Key 'query' in tests[0].files[0].xml[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        html:\n          - query: ~\n", "Key 'query' in tests[0].files[0].html[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        yaml:\n          - query: ~\n", "Key 'query' in tests[0].files[0].yaml[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        json:\n          - query: ~\n", "Key 'query' in tests[0].files[0].json[0] has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        json:\n          - query: $.a\n            count: ~\n", "Key 'count' in tests[0].files[0].json[0] has no value (line 7")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          metadata:\n            - field: ~\n", "Key 'field' in tests[0].files[0].pdf.metadata[0] has no value (line 7")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          metadata:\n            - field: Title\n              contains: ~\n", "Key 'contains' in tests[0].files[0].pdf.metadata[0] has no value (line 8")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          metadata:\n            - field: Title\n              matches: ~\n", "Key 'matches' in tests[0].files[0].pdf.metadata[0] has no value (line 8")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          password: ~\n", "Key 'password' in tests[0].files[0].pdf has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          pages:\n            max: ~\n", "Key 'max' in tests[0].files[0].pdf.pages has no value (line 7")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          version:\n            min: ~\n", "Key 'min' in tests[0].files[0].pdf.version has no value (line 7")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          conformance:\n            pdfa: ~\n", "Key 'pdfa' in tests[0].files[0].pdf.conformance has no value (line 7")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          conformance:\n            pdfua: ~\n", "Key 'pdfua' in tests[0].files[0].pdf.conformance has no value (line 7")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          well-formed: ~\n", "Key 'well-formed' in tests[0].files[0].pdf has no value (line 6")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          signatures:\n            trusted: ~\n", "Key 'trusted' in tests[0].files[0].pdf.signatures has no value (line 7")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        zip:\n          files:\n            - pattern: ~\n", "Key 'pattern' in tests[0].files[0].zip.files[0] has no value (line 7")]
    public void FileAssertConfig_ReadFromFile_NullScalar_ThrowsNoValueWithLocation(string yaml, string expectedStart)
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, yaml);

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.StartsWith(expectedStart, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that ReadFromFile rejects a quoted empty or blank string where a value is required with a
    ///     message that names the key and gives its line and column, never with a null reference or an
    ///     obscure exception.
    /// </summary>
    /// <param name="yaml">The configuration document.</param>
    /// <param name="expectedMessage">The message that must be reported.</param>
    [Theory]
    [InlineData("tests:\n  - name: ''\n    files:\n      - pattern: a\n", "Empty value for 'name' in tests[0] (line 2, column 5) - give it a value or remove it")]
    [InlineData("tests:\n  - name: '  '\n    files:\n      - pattern: a\n", "Empty value for 'name' in tests[0] (line 2, column 5) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: ''\n", "Empty value for 'pattern' in tests[0].files[0] (line 4, column 9) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: '  '\n", "Empty value for 'pattern' in tests[0].files[0] (line 4, column 9) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    tags: ['']\n    files:\n      - pattern: a\n", "Empty item in tests[0].tags[0] (line 3, column 12) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    tags: [a, ' ']\n    files:\n      - pattern: a\n", "Empty item in tests[0].tags[1] (line 3, column 15) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        xml:\n          - query: ''\n", "Empty value for 'query' in tests[0].files[0].xml[0] (line 6, column 13) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        html:\n          - query: ''\n", "Empty value for 'query' in tests[0].files[0].html[0] (line 6, column 13) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        yaml:\n          - query: ' '\n", "Empty value for 'query' in tests[0].files[0].yaml[0] (line 6, column 13) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        json:\n          - query: ''\n", "Empty value for 'query' in tests[0].files[0].json[0] (line 6, column 13) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          metadata:\n            - field: ''\n", "Empty value for 'field' in tests[0].files[0].pdf.metadata[0] (line 7, column 15) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          metadata:\n            - field: Title\n              contains: ''\n", "Empty value for 'contains' in tests[0].files[0].pdf.metadata[0] (line 8, column 15) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          metadata:\n            - field: Title\n              matches: ''\n", "Empty value for 'matches' in tests[0].files[0].pdf.metadata[0] (line 8, column 15) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          text:\n            - contains: ''\n", "Empty value for 'contains' in tests[0].files[0].pdf.text[0] (line 7, column 15) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          version:\n            min: ''\n", "Empty value for 'min' in tests[0].files[0].pdf.version (line 7, column 13) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          conformance:\n            pdfa: ' '\n", "Empty value for 'pdfa' in tests[0].files[0].pdf.conformance (line 7, column 13) - give it a value or remove it")]
    [InlineData("tests:\n  - name: t\n    files:\n      - pattern: a\n        zip:\n          files:\n            - pattern: ''\n", "Empty value for 'pattern' in tests[0].files[0].zip.files[0] (line 7, column 15) - give it a value or remove it")]
    public void FileAssertConfig_ReadFromFile_BlankString_ThrowsEmptyValueWithLocation(string yaml, string expectedMessage)
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, yaml);

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(expectedMessage, exception.Message);
    }

    /// <summary>
    ///     Verifies that ReadFromFile rejects a PDF block that holds only a password, which checks nothing.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfWithoutCheck_ThrowsInvalidOperationException()
    {
        // Arrange - a block with only a password opens the file but checks nothing
        using var tempDir = new TemporaryDirectory();
        var passwordOnly = tempDir.GetFilePath("password-only.yaml");
        File.WriteAllText(passwordOnly, "tests:\n  - name: t\n    files:\n      - pattern: a\n        pdf:\n          password: x\n");

        // Act & Assert
        var noCheck = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(passwordOnly));
        Assert.Equal(
            "PDF assertion must specify at least one check, such as 'pages', 'metadata', 'text', or 'well-formed'",
            noCheck.Message);
    }

    /// <summary>
    ///     Verifies that ReadFromFile rejects an empty string as the value of each rule key with the line and
    ///     column of the key.
    /// </summary>
    /// <param name="key">The rule key that is given an empty string.</param>
    [Theory]
    [InlineData("contains")]
    [InlineData("does-not-contain")]
    [InlineData("matches")]
    [InlineData("does-not-contain-regex")]
    public void FileAssertConfig_ReadFromFile_EmptyRuleValue_ThrowsEmptyValueWithLocation(string key)
    {
        // Arrange - the key sits on line 6 under the file entry
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(
            configPath,
            $"tests:\n  - name: t\n    files:\n      - pattern: a\n        text:\n          - {key}: \"\"\n");

        // Act & Assert
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal(
            $"Empty value for '{key}' in tests[0].files[0].text[0] (line 6, column 13) - give it a value or remove it",
            exception.Message);
    }

    /// <summary>
    ///     Verifies that ReadFromFile accepts a whitespace-only text rule value, which is a text to look for,
    ///     and a blank PDF password, which is the empty user password.
    /// </summary>
    /// <param name="fileEntryBody">The lines that follow <c>pattern: a</c> inside the file entry.</param>
    [Theory]
    [InlineData("text:\n  - contains: ' '")]
    [InlineData("text:\n  - does-not-contain: '   '")]
    [InlineData("pdf:\n  password: ''\n  well-formed: true")]
    [InlineData("pdf:\n  password: ' '\n  well-formed: true")]
    [InlineData("pdf:\n  metadata:\n    - field: Title\n      contains: ' '")]
    public void FileAssertConfig_ReadFromFile_LegitimateBlankValue_Accepted(string fileEntryBody)
    {
        // Arrange - indent the body to sit beside the 'pattern' key
        var indented = string.Join("\n", fileEntryBody.Split('\n').Select(line => "        " + line));
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, $"tests:\n  - name: t\n    files:\n      - pattern: a\n{indented}\n");

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert
        Assert.Single(config.Tests);
    }

    /// <summary>
    ///     Verifies that ReadFromFile throws when the tests list is empty or has no value.
    /// </summary>
    [Theory]
    [InlineData("tests: []")]
    [InlineData("tests:")]
    public void FileAssertConfig_ReadFromFile_EmptyTestsList_ThrowsInvalidOperationException(string yaml)
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, yaml);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal("Configuration must specify at least one test under 'tests:'", exception.Message);
    }

    /// <summary>
    ///     Verifies that ReadFromFile throws when the file is empty.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_EmptyFile_ThrowsInvalidOperationException()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, string.Empty);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));
        Assert.Equal("Configuration must specify at least one test under 'tests:'", exception.Message);
    }

    /// <summary>
    ///     Loads a configuration file and runs it with the given filters.
    /// </summary>
    /// <param name="configPath">The configuration file to load.</param>
    /// <param name="filters">The name or tag filters.</param>
    /// <returns>The exit code and the text written to the log.</returns>
    private static (int ExitCode, string Log) RunWithFilters(string configPath, string[] filters)
    {
        // The context is disposed before the log is read so that the log writer is flushed
        var logPath = configPath + ".log";
        var config = FileAssertConfig.ReadFromFile(configPath);

        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            config.Run(context, filters);
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty);
    }

    /// <summary>
    ///     Verifies that Run writes a TRX results file with Passed outcome when all tests pass.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithResultsFile_WritesTrxWithPassedOutcome()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var trxFile = tempDir.GetFilePath("results.trx");
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "Copyright");

        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "LicenseCheck"
                files:
                  - pattern: "sample.txt"
                    text:
                      - contains: "Copyright"
            """);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act
        config.Run(context, []);

        // Assert - TRX file contains the test name with Passed outcome
        Assert.Equal(0, context.ExitCode);
        Assert.True(File.Exists(trxFile));
        var trxContent = File.ReadAllText(trxFile);
        Assert.Contains("LicenseCheck", trxContent);
        Assert.Contains("outcome=\"Passed\"", trxContent);

    }

    /// <summary>
    ///     Verifies that Run writes a JUnit XML results file with failure entries when tests fail.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithResultsFile_WritesJUnitWithFailedOutcome()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var xmlFile = tempDir.GetFilePath("results.xml");
        // File does NOT contain the expected text - assertion will fail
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

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", xmlFile]);

        // Act
        config.Run(context, []);

        // Assert - JUnit file contains the test name with a failure entry
        Assert.NotEqual(0, context.ExitCode);
        Assert.True(File.Exists(xmlFile));
        var xmlContent = File.ReadAllText(xmlFile);
        Assert.Contains("LicenseCheck", xmlContent);
        Assert.Contains("failures=\"1\"", xmlContent);

    }

    /// <summary>
    ///     Verifies that a failing test carries its failure message in the TRX results file.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_FailingTest_WritesFailureMessageToTrx()
    {
        // Arrange - a file that lacks the expected text
        using var tempDir = new TemporaryDirectory();
        var trxFile = tempDir.GetFilePath("results.trx");
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, FailingTestYaml);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act
        config.Run(context, []);

        // Assert - the failure message (header first, then the error) is in the TRX output and the exit code is unchanged
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(2, context.ErrorMessages.Count);
        Assert.Equal("Test 'LicenseCheck' failed", context.ErrorMessages[0]);
        var message = context.ErrorMessages[1];
        Assert.Contains("Copyright", message);
        var trx = XDocument.Load(trxFile);
        var output = trx.Descendants().First(e => e.Name.LocalName == "Output");
        var trxMessage = output.Descendants().First(e => e.Name.LocalName == "Message").Value;
        Assert.StartsWith("Test 'LicenseCheck' failed\n", trxMessage.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains(message, trxMessage);
    }

    /// <summary>
    ///     Verifies that a failing test with a description carries the description in the header that starts its
    ///     failure message in the TRX results file, and that a passing described test carries no message.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_FailingDescribedTest_TrxMessageStartsWithDescriptionHeader()
    {
        // Arrange - a described failing test and a described passing test
        using var tempDir = new TemporaryDirectory();
        var trxFile = tempDir.GetFilePath("results.trx");
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Failing"
                description: The license header is present
                files:
                  - pattern: "sample.txt"
                    text:
                      - contains: "Copyright"
              - name: "Passing"
                description: The sample exists
                files:
                  - pattern: "sample.txt"
            """);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act
        config.Run(context, []);

        // Assert - the failing result begins with the header and the passing result has no message
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(1, context.ErrorCount);
        var results = XDocument.Load(trxFile).Descendants().Where(e => e.Name.LocalName == "UnitTestResult").ToList();
        Assert.Equal(2, results.Count);
        var failingMessage = results[0].Descendants().First(e => e.Name.LocalName == "Message").Value;
        Assert.StartsWith(
            "Test 'Failing' failed - description: The license header is present\n",
            failingMessage.ReplaceLineEndings("\n"),
            StringComparison.Ordinal);
        Assert.Contains("Copyright", failingMessage);
        Assert.DoesNotContain(results[1].Descendants(), e => e.Name.LocalName == "Message");
    }

    /// <summary>
    ///     Verifies that a failing test carries its failure message in the JUnit results file.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_FailingTest_WritesFailureMessageToJUnit()
    {
        // Arrange - a file that lacks the expected text
        using var tempDir = new TemporaryDirectory();
        var xmlFile = tempDir.GetFilePath("results.xml");
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, FailingTestYaml);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", xmlFile]);

        // Act
        config.Run(context, []);

        // Assert - the failure element carries a non-empty message that starts with the header
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(2, context.ErrorMessages.Count);
        Assert.Equal("Test 'LicenseCheck' failed", context.ErrorMessages[0]);
        var message = context.ErrorMessages[1];
        var failure = XDocument.Load(xmlFile).Descendants("failure").Single();
        var failureText = (string?)failure.Attribute("message") + failure.Value;
        Assert.False(string.IsNullOrWhiteSpace((string?)failure.Attribute("message")));
        Assert.Contains("Test 'LicenseCheck' failed", failureText);
        Assert.Contains(message, failureText);
    }

    /// <summary>
    ///     Verifies that a failing test with a description carries the description header in the JUnit results file.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_FailingDescribedTest_JUnitMessageCarriesDescriptionHeader()
    {
        // Arrange - a described failing test
        using var tempDir = new TemporaryDirectory();
        var xmlFile = tempDir.GetFilePath("results.xml");
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Failing"
                description: The license header is present
                files:
                  - pattern: "sample.txt"
                    text:
                      - contains: "Copyright"
            """);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", xmlFile]);

        // Act
        config.Run(context, []);

        // Assert - the failure message carries the header with the description, and the exit code is unchanged
        Assert.Equal(1, context.ExitCode);
        var failure = XDocument.Load(xmlFile).Descendants("failure").Single();
        Assert.Contains(
            "Test 'Failing' failed - description: The license header is present",
            (string?)failure.Attribute("message") + failure.Value);
    }

    /// <summary>
    ///     Verifies that each test carries only the messages raised while it ran, and a passing test none.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_MixedTests_MessagesBelongToTheirTest()
    {
        // Arrange - a failing test followed by a passing test
        using var tempDir = new TemporaryDirectory();
        var xmlFile = tempDir.GetFilePath("results.xml");
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");
        File.WriteAllText(tempDir.GetFilePath("other.md"), "content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Failing"
                files:
                  - pattern: "sample.txt"
                    text:
                      - contains: "Copyright"
              - name: "Passing"
                files:
                  - pattern: "other.md"
            """);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", xmlFile]);

        // Act
        config.Run(context, []);

        // Assert - only the failing test case has a failure element
        var cases = XDocument.Load(xmlFile).Descendants("testcase").ToList();
        Assert.Equal(2, cases.Count);
        Assert.Single(cases[0].Descendants("failure"));
        Assert.Empty(cases[1].Descendants("failure"));
    }

    /// <summary>
    ///     Verifies that the output a test wrote is the standard output of its result, in both result formats.
    /// </summary>
    [Fact]
    public void FileAssertConfig_CreateResult_OutputLines_AreSerializedAsStandardOutput()
    {
        // Arrange - no assertion writes output today, so the context records lines as a running test would
        using var context = Context.Create(["--silent"]);
        context.WriteLine("before the test");
        var errorsBefore = context.ErrorCount;
        var errorMessagesBefore = context.ErrorMessages.Count;
        var outputLinesBefore = context.OutputLines.Count;
        context.WriteLine("first output line");
        context.WriteLine("second output line");

        // Act
        var result = FileAssertConfig.CreateResult(
            context, "OutputCheck", TimeSpan.FromSeconds(1), errorsBefore, errorMessagesBefore, outputLinesBefore);
        var results = new DemaConsulting.TestResults.TestResults { Name = "FileAssert" };
        results.Results.Add(result);
        var trx = DemaConsulting.TestResults.IO.TrxSerializer.Serialize(results);
        var junit = DemaConsulting.TestResults.IO.JUnitSerializer.Serialize(results);

        // Assert - only the lines of the test are the output, and a passing test has no failure message
        Assert.Equal(DemaConsulting.TestResults.TestOutcome.Passed, result.Outcome);
        Assert.Equal("", result.ErrorMessage);
        var expected = $"first output line{Environment.NewLine}second output line";
        Assert.Equal(expected, result.SystemOutput);
        var stdOut = XDocument.Parse(trx).Descendants().First(e => e.Name.LocalName == "StdOut").Value;
        // XML parsing normalizes line breaks, so the parsed text is compared with line feeds
        Assert.Equal("first output line\nsecond output line", stdOut);
        var systemOut = XDocument.Parse(junit).Descendants("system-out").Single().Value;
        Assert.Contains("first output line", systemOut);
        Assert.DoesNotContain("before the test", trx + junit);
    }

    /// <summary>
    ///     Verifies that Run writes the results file into a folder that does not exist yet.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithResultsFileInMissingFolder_WritesFile()
    {
        // Arrange - a passing test and a TRX path below folders that do not exist
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        File.WriteAllText(tempDir.GetFilePath("beta.txt"), "beta content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, SimpleYaml);
        var trxFile = Path.Combine(tempDir.DirectoryPath, "missing", "results", "results.trx");

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act
        config.Run(context, []);

        // Assert - the folders and the TRX file were created, and no error was reported
        Assert.Equal(0, context.ExitCode);
        Assert.Contains("<TestRun", File.ReadAllText(trxFile));
    }

    /// <summary>
    ///     Verifies that Run replaces a results file at a hard link as a name, so the other name of the
    ///     linked file keeps its content.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithResultsFileAtHardLink_ReplacesLinkNotTarget()
    {
        // Arrange - a passing test and a results path that is a second name of original.txt
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        File.WriteAllText(tempDir.GetFilePath("beta.txt"), "beta content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, SimpleYaml);
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original content");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "results.trx", "original.txt", out var link, out var reason);
        Assert.True(created, reason);

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", link]);

        // Act
        config.Run(context, []);

        // Assert - the link name holds the results and the linked file was not written through
        Assert.Equal(0, context.ExitCode);
        Assert.Contains("<TestRun", File.ReadAllText(link));
        Assert.Equal("original content", File.ReadAllText(original));
    }

    /// <summary>
    ///     Verifies that Run reports an error and sets exit code 1 when the results folder cannot be created.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_WithResultsFolderBlockedByFile_ReportsError()
    {
        // Arrange - a passing test, a file that stands where the results folder must be, and a log for errors
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        File.WriteAllText(tempDir.GetFilePath("beta.txt"), "beta content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, SimpleYaml);
        var blockingFile = tempDir.GetFilePath("blocking.txt");
        File.WriteAllText(blockingFile, "not a folder");
        var logFile = tempDir.GetFilePath("run.log");
        var trxFile = Path.Combine(blockingFile, "results.trx");

        var config = FileAssertConfig.ReadFromFile(configPath);
        using (var context = Context.Create(["--silent", "--log", logFile, "--results", trxFile]))
        {
            // Act
            config.Run(context, []);

            // Assert - the write failure sets exit code 1
            Assert.Equal(1, context.ExitCode);
        }

        // Assert - the error is reported in the usual form
        Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Verifies that Run escapes and bounds the extension of an unsupported results file in the error.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_UnsupportedResultsExtensionWithControlCharacters_IsEscaped()
    {
        // Arrange - a passing test and a results path whose extension holds a control character, a bidi
        // override and far more characters than the name bound allows
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        File.WriteAllText(tempDir.GetFilePath("beta.txt"), "beta content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, SimpleYaml);
        var resultsPath = tempDir.GetFilePath("results.\u0001\u202E" + new string('e', 300));

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", resultsPath]);

        // Act
        config.Run(context, []);

        // Assert - one error line names the extension escaped and cut at the name bound
        var message = Assert.Single(context.ErrorMessages, m => m.Contains("Unsupported results file format"));
        Assert.Contains("\\u0001\\u202E", message);
        Assert.DoesNotContain('\u0001', message);
        Assert.DoesNotContain('\u202E', message);
        Assert.Contains("...", message);
        Assert.True(message.Length < 200, $"message length {message.Length}");
        Assert.False(File.Exists(resultsPath));
    }

    /// <summary>
    ///     Verifies that Run bounds the text of a results write failure that embeds a very long path.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Run_ResultsWriteFailureWithLongPath_IsBoundedAndEscaped()
    {
        // Arrange - a passing test and a results path below a file, with a very long folder name
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("alpha.txt"), "alpha content");
        File.WriteAllText(tempDir.GetFilePath("beta.txt"), "beta content");
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, SimpleYaml);
        var blockingFile = tempDir.GetFilePath("blocking.txt");
        File.WriteAllText(blockingFile, "not a folder");
        var trxFile = Path.Combine(blockingFile, new string('d', 700), "results.trx");

        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act
        config.Run(context, []);

        // Assert - the failure is one line whose exception text stays within the path bound
        Assert.Equal(1, context.ExitCode);
        const string prefix = "Error: Failed to write results file: ";
        var message = Assert.Single(context.ErrorMessages, m => m.StartsWith(prefix, StringComparison.Ordinal));
        Assert.DoesNotContain('\n', message);
        Assert.True(message.Length <= prefix.Length + MessageText.MaxPathLength + 3, $"message length {message.Length}");
    }

    /// <summary>
    ///     Verifies that ReadFromFile correctly parses a YAML configuration containing a PDF assertion block.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfAssertConfig_ParsesCorrectly()
    {
        // Arrange - write a config with a pdf: block containing metadata and pages
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "PDF Check"
                files:
                  - pattern: "report.pdf"
                    pdf:
                      metadata:
                        - field: "Title"
                          contains: "Annual Report"
                      pages:
                        min: 1
                        max: 100
                      text:
                        - contains: "Summary"
            """);

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert - one test was parsed with one file assertion and populated PDF settings
        var test = Assert.Single(config.Tests);
        Assert.Equal("PDF Check", test.Name);
        var fileAssertion = Assert.Single(test.Files);
        Assert.Equal("report.pdf", fileAssertion.Pattern);
        Assert.NotNull(fileAssertion.PdfAssert);

    }

    /// <summary>
    ///     Builds an AES-256 encrypted one-page PDF with a title and body text.
    /// </summary>
    /// <param name="userPassword">The user password of the document.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildProtectedPdfBytes(string userPassword)
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Protected Title";
        document.AddPage(PdfPageSize.A4)
            .BeginContent()
            .BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .MoveText(50, 700)
            .ShowText("Protected body text")
            .EndText()
            .Finish();
        return document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256(userPassword) });
    }

    /// <summary>
    ///     Verifies that the <c>password</c> key of a <c>pdf:</c> block is read and used to open an encrypted
    ///     PDF, both as a quoted literal and as an unquoted environment variable reference.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfPassword_OpensProtectedPdf_NoError()
    {
        // Arrange - an encrypted PDF, one test with a quoted literal password and one with an unquoted reference
        const string variable = "FILEASSERT_TEST_CONFIG_PDF_PASSWORD";
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("secure.pdf"), BuildProtectedPdfBytes("config-secret-1"));
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Literal"
                files:
                  - pattern: "secure.pdf"
                    min: 1
                    pdf:
                      password: 'config-secret-1'
                      metadata:
                        - field: Title
                          contains: "Protected Title"
              - name: "Reference"
                files:
                  - pattern: "secure.pdf"
                    min: 1
                    pdf:
                      password: ${FILEASSERT_TEST_CONFIG_PDF_PASSWORD}
                      text:
                        - contains: "Protected body text"
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);
        Environment.SetEnvironmentVariable(variable, "config-secret-1");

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
        Assert.Equal(2, config.Tests.Count);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that a malformed environment variable reference in the <c>password</c> key is rejected
    ///     when the file is loaded, without echoing the password.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfPasswordMalformedReference_ThrowsInvalidOperationException()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Malformed"
                files:
                  - pattern: "secure.pdf"
                    pdf:
                      password: 'config-secret-2-${UNTERMINATED'
            """);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        Assert.Contains("malformed environment variable reference", ex.Message);
        Assert.DoesNotContain("config-secret-2", ex.Message);
    }

    /// <summary>
    ///     Builds a PDF/A-3B document with a language, one attachment, and two bookmarks.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildDocumentChecksPdfBytes()
    {
        using var document = PdfDocument.Create();
        document.Language = "en-US";
        var page = document.AddPage(PdfPageSize.A4);
        document.EmbeddedFileBuilder.Add("data.txt", "data"u8.ToArray(), PdfEmbeddedFileOptions.Default);
        document.OutlineBuilder.Add("One", PdfDestinationTarget.Fit(page));
        document.OutlineBuilder.Add("Two", PdfDestinationTarget.Fit(page));
        document.EnablePdfA(PdfAConformance.A3b);
        return document.ToArray();
    }

    /// <summary>
    ///     Verifies that every document-level key of a <c>pdf:</c> block is read (with an unquoted
    ///     <c>2.0</c> and <c>3b</c>) and applied to a generated PDF.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfDocumentChecks_ParsesAllKeys_NoError()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("checks.pdf"), BuildDocumentChecksPdfBytes());
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Document checks"
                files:
                  - pattern: "checks.pdf"
                    min: 1
                    pdf:
                      version:
                        min: 1.4
                        max: 2.0
                      tagged: false
                      encrypted: false
                      conformance:
                        pdfa: 3b
                      attachments:
                        min: 1
                        max: 1
                      bookmarks:
                        min: 2
                      form-fields:
                        max: 0
                      well-formed: true
                      text-complete: true
                      hidden-text: false
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act
        config.Run(context, []);

        // Assert - every key was read and satisfied by the document
        var pdf = Assert.Single(config.Tests).Files[0].PdfAssert;
        Assert.NotNull(pdf);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Builds a blank-page PDF/A-3B document that carries no PDF/UA structure.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPdfaBytes()
    {
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        document.EnablePdfA(PdfAConformance.A3b);
        return document.ToArray();
    }

    /// <summary>
    ///     Verifies that the <c>pdfa-clean</c> and <c>pdfua-clean</c> keys of a <c>pdf:</c> block are read
    ///     with both polarities and applied to a generated PDF.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfConformanceChecks_ParsesKeys_NoError()
    {
        // Arrange - the document is clean for PDF/A and has PDF/UA problems
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("checks.pdf"), BuildPdfaBytes());
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Conformance checks"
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

        // Assert - both keys were read and satisfied by the document
        var pdf = Assert.Single(config.Tests).Files[0].PdfAssert;
        Assert.NotNull(pdf);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that every key of the <c>signatures</c> block is read and applied to a generated signed PDF.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfSignatureChecks_ParsesAllKeys_ReportsOnlyUntrusted()
    {
        // Arrange - the signature is valid and covers the file but is self-signed, so a key that is read
        // and satisfied passes (count, valid, covers-whole-file) and the trusted key reports the one failure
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
                        count:
                          min: 1
                          max: 1
                        valid: true
                        trusted: true
                        covers-whole-file: true
            """);
        var config = FileAssertConfig.ReadFromFile(configPath);
        using var context = Context.Create(["--silent"]);

        // Act
        config.Run(context, []);

        // Assert - every key was read: the satisfied ones passed and the self-signed signature is not trusted
        var pdf = Assert.Single(config.Tests).Files[0].PdfAssert;
        Assert.NotNull(pdf);
        Assert.Equal(1, context.ExitCode);
        Assert.Equal(1, context.ErrorCount);
    }

    /// <summary>
    ///     Verifies that an empty <c>signatures</c> block is rejected when the file is loaded.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfSignatureChecksEmpty_ThrowsInvalidOperationException()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Invalid"
                files:
                  - pattern: "signed.pdf"
                    pdf:
                      signatures: {}
            """);

        // Act
        var ex = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert - the schema walk reports the empty section before the modeling check can run
        Assert.StartsWith("Empty section 'signatures' in tests[0].files[0].pdf (line 6", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a malformed <c>version</c> bound is rejected when the file is loaded.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfDocumentChecksInvalidVersion_ThrowsInvalidOperationException()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Invalid"
                files:
                  - pattern: "checks.pdf"
                    pdf:
                      version:
                        min: "seven"
            """);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        Assert.Contains("'seven' is not a valid version", ex.Message);
    }

    /// <summary>
    ///     Verifies that an invalid <c>conformance.pdfa</c> value is rejected when the file is loaded.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_PdfDocumentChecksInvalidPdfa_ThrowsInvalidOperationException()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Invalid"
                files:
                  - pattern: "checks.pdf"
                    pdf:
                      conformance:
                        pdfa: 5z
            """);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertConfig.ReadFromFile(configPath));

        // Assert
        Assert.Contains("pdfa '5z' is not valid", ex.Message);
    }

    /// <summary>
    ///     Verifies that a boolean written as <c>yes</c> (or another YAML 1.1 spelling) is a configuration error that
    ///     names the key and the line and column of the value, because YAML 1.2 does not read it as a boolean.
    /// </summary>
    /// <param name="spelling">The YAML 1.1 spelling of a boolean.</param>
    [Theory]
    [InlineData("yes")]
    [InlineData("no")]
    [InlineData("on")]
    [InlineData("off")]
    [InlineData("Yes")]
    [InlineData("Y")]
    [InlineData("n")]
    public void FileAssertConfig_Parse_BooleanSpelledYes_ThrowsFindingWithLocation(string spelling)
    {
        // Arrange - 'tagged' is a boolean key; the value is on line 6 at column 19
        var yaml = $"tests:\n  - name: t\n    files:\n      - pattern: a.pdf\n        pdf:\n          tagged: {spelling}\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(yaml, "config.yaml"));

        // Assert
        Assert.StartsWith(
            "Value of 'tagged' in tests[0].files[0].pdf (line 6, column 19) must be plain true or false",
            exception.Message,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Asserts the reason and the position that a YAML error carries, without going through the text that the
    ///     program prints for it.
    /// </summary>
    /// <param name="exception">The YAML error.</param>
    /// <param name="reason">The expected reason.</param>
    /// <param name="line">The expected line, counting from one.</param>
    /// <param name="column">The expected column, counting from one.</param>
    private static void AssertYamlError(YamlException exception, string reason, int line, int column)
    {
        Assert.Equal(reason, exception.Reason);
        Assert.Equal((line, column), (exception.Start.Line + 1, exception.Start.Column + 1));
    }

    /// <summary>
    ///     Verifies that the YAML 1.2 spellings of a boolean are accepted.
    /// </summary>
    /// <param name="spelling">A YAML 1.2 spelling of a boolean.</param>
    [Theory]
    [InlineData("true")]
    [InlineData("True")]
    [InlineData("TRUE")]
    [InlineData("false")]
    public void FileAssertConfig_Parse_BooleanTrueSpellings_AreAccepted(string spelling)
    {
        // Arrange
        var yaml = $"tests:\n  - name: t\n    files:\n      - pattern: a.pdf\n        pdf:\n          tagged: {spelling}\n";

        // Act
        var config = FileAssertConfig.Parse(yaml, "config.yaml");

        // Assert
        Assert.Single(config.Tests);
    }

    /// <summary>
    ///     Verifies that an integer with a leading zero is decimal, as YAML 1.2 reads it (YAML 1.1 read it as octal).
    /// </summary>
    [Fact]
    public void FileAssertConfig_LoadData_LeadingZeroInteger_IsDecimal()
    {
        // Act
        var data = FileAssertConfig.LoadData("tests:\n  - name: t\n    files:\n      - pattern: a\n        min: 010\n");

        // Assert
        Assert.Equal(10, data.Tests![0].Files![0].Min);
    }

    /// <summary>
    ///     Verifies that every document-level key of a <c>pdf:</c> block is mapped to its own property of the data,
    ///     so a key cannot be read into the wrong member.
    /// </summary>
    [Fact]
    public void FileAssertConfig_LoadData_PdfDocumentChecks_MapsEveryKey()
    {
        // Act
        var data = FileAssertConfig.LoadData("""
            tests:
              - name: "Document checks"
                files:
                  - pattern: "checks.pdf"
                    pdf:
                      version:
                        min: 1.4
                        max: 2.0
                      tagged: false
                      encrypted: true
                      conformance:
                        pdfa: 3b
                        pdfua: 2
                      attachments:
                        min: 1
                        max: 3
                      bookmarks:
                        min: 2
                        max: 4
                      form-fields:
                        min: 5
                        max: 6
                      well-formed: true
                      text-complete: false
                      hidden-text: true
            """);

        // Assert - each key reached its own member, with the value that was written
        var pdf = data.Tests![0].Files![0].Pdf!;
        Assert.Equal("1.4", pdf.Version!.Min);
        Assert.Equal("2.0", pdf.Version.Max);
        Assert.False(pdf.Tagged);
        Assert.True(pdf.Encrypted);
        Assert.Equal("3b", pdf.Conformance!.Pdfa);
        Assert.Equal(2, pdf.Conformance.Pdfua);
        Assert.Equal((1, 3), (pdf.Attachments!.Min, pdf.Attachments.Max));
        Assert.Equal((2, 4), (pdf.Bookmarks!.Min, pdf.Bookmarks.Max));
        Assert.Equal((5, 6), (pdf.FormFields!.Min, pdf.FormFields.Max));
        Assert.True(pdf.WellFormed);
        Assert.False(pdf.TextComplete);
        Assert.True(pdf.HiddenText);
    }

    /// <summary>
    ///     Verifies that the <c>pdfa-clean</c> and <c>pdfua-clean</c> keys are mapped to their own properties with both
    ///     polarities.
    /// </summary>
    [Fact]
    public void FileAssertConfig_LoadData_PdfConformanceChecks_MapsEveryKey()
    {
        // Act
        var data = FileAssertConfig.LoadData("""
            tests:
              - name: "Conformance checks"
                files:
                  - pattern: "checks.pdf"
                    pdf:
                      pdfa-clean: true
                      pdfua-clean: false
            """);

        // Assert
        var pdf = data.Tests![0].Files![0].Pdf!;
        Assert.True(pdf.PdfaClean);
        Assert.False(pdf.PdfuaClean);
    }

    /// <summary>
    ///     Verifies that every key of the <c>signatures</c> block is mapped to its own property of the data.
    /// </summary>
    [Fact]
    public void FileAssertConfig_LoadData_PdfSignatureChecks_MapsEveryKey()
    {
        // Act
        var data = FileAssertConfig.LoadData("""
            tests:
              - name: "Signatures"
                files:
                  - pattern: "signed.pdf"
                    pdf:
                      signatures:
                        count:
                          min: 1
                          max: 2
                        valid: true
                        trusted: false
                        covers-whole-file: true
            """);

        // Assert
        var signatures = data.Tests![0].Files![0].Pdf!.Signatures!;
        Assert.Equal((1, 2), (signatures.Count!.Min, signatures.Count.Max));
        Assert.True(signatures.Valid);
        Assert.False(signatures.Trusted);
        Assert.True(signatures.CoversWholeFile);
    }

    /// <summary>
    ///     Verifies that every key of the configuration format is mapped to its own property of the data, with the
    ///     value that was written: the test (name, description, tags), the file entry (pattern and the count and size
    ///     constraints), the four rule kinds, the four query kinds, the zip block, and the PDF block.
    /// </summary>
    [Fact]
    public void FileAssertConfig_LoadData_FullConfiguration_MapsEveryProperty()
    {
        // Act
        var data = FileAssertConfig.LoadData("""
            tests:
              - name: "Everything"
                description: "Reads every key"
                tags: [alpha, beta]
                files:
                  - pattern: "*.txt"
                    min: 1
                    max: 9
                    count: 3
                    min-size: 10
                    max-size: 20
                    text:
                      - contains: "has"
                      - does-not-contain: "lacks"
                      - matches: "m+"
                      - does-not-contain-regex: "n+"
                    xml:
                      - query: "//x"
                        count: 1
                        min: 2
                        max: 3
                    html:
                      - query: "//h"
                        count: 4
                        min: 5
                        max: 6
                    yaml:
                      - query: "y.z"
                        count: 7
                        min: 8
                        max: 9
                    json:
                      - query: "j.k"
                        count: 10
                        min: 11
                        max: 12
                    zip:
                      files:
                        - pattern: "inner.txt"
                          text:
                            - contains: "inside"
                    pdf:
                      password: '${PDF_PASSWORD}'
                      metadata:
                        - field: "Title"
                          contains: "Report"
                        - field: "Author"
                          matches: "A.*"
                      pages:
                        min: 1
                        max: 50
                      text:
                        - contains: "Summary"
            """);

        // Assert - the test
        var test = Assert.Single(data.Tests!);
        Assert.Equal("Everything", test.Name);
        Assert.Equal("Reads every key", test.Description);
        Assert.Equal(["alpha", "beta"], test.Tags);

        // Assert - the file entry
        var file = Assert.Single(test.Files!);
        Assert.Equal("*.txt", file.Pattern);
        Assert.Equal((1, 9, 3), (file.Min, file.Max, file.Count));
        Assert.Equal((10L, 20L), (file.MinSize, file.MaxSize));

        // Assert - the four rule kinds, one in each entry
        Assert.Equal(4, file.Text!.Count);
        Assert.Equal("has", file.Text[0].Contains);
        Assert.Equal("lacks", file.Text[1].DoesNotContain);
        Assert.Equal("m+", file.Text[2].Matches);
        Assert.Equal("n+", file.Text[3].DoesNotContainRegex);

        // Assert - the four query kinds, with a different count, min, and max in each
        AssertQuery(file.Xml, "//x", 1, 2, 3);
        AssertQuery(file.Html, "//h", 4, 5, 6);
        AssertQuery(file.Yaml, "y.z", 7, 8, 9);
        AssertQuery(file.Json, "j.k", 10, 11, 12);

        // Assert - the zip block holds file entries of the same shape
        var inner = Assert.Single(file.Zip!.Files!);
        Assert.Equal("inner.txt", inner.Pattern);
        Assert.Equal("inside", Assert.Single(inner.Text!).Contains);

        // Assert - the PDF block
        var pdf = file.Pdf!;
        Assert.Equal("${PDF_PASSWORD}", pdf.Password);
        Assert.Equal(2, pdf.Metadata!.Count);
        Assert.Equal(("Title", "Report", (string?)null), (pdf.Metadata[0].Field, pdf.Metadata[0].Contains, pdf.Metadata[0].Matches));
        Assert.Equal(("Author", (string?)null, "A.*"), (pdf.Metadata[1].Field, pdf.Metadata[1].Contains, pdf.Metadata[1].Matches));
        Assert.Equal((1, 50), (pdf.Pages!.Min, pdf.Pages.Max));
        Assert.Equal("Summary", Assert.Single(pdf.Text!).Contains);
    }

    /// <summary>
    ///     Asserts that a list of query data holds one query with the given text and constraints.
    /// </summary>
    /// <param name="queries">The queries of one kind.</param>
    /// <param name="query">The expected query text.</param>
    /// <param name="count">The expected exact count.</param>
    /// <param name="min">The expected minimum.</param>
    /// <param name="max">The expected maximum.</param>
    private static void AssertQuery(List<FileAssertQueryData>? queries, string query, int count, int min, int max)
    {
        var single = Assert.Single(queries!);
        Assert.Equal(query, single.Query);
        Assert.Equal((count, min, max), (single.Count, single.Min, single.Max));
    }

    /// <summary>
    ///     Verifies that loading the data of an empty or comment-only document gives empty data, and a null text is
    ///     refused.
    /// </summary>
    [Fact]
    public void FileAssertConfig_LoadData_EmptyDocument_ReturnsEmptyDataAndNullThrows()
    {
        // Act
        var empty = FileAssertConfig.LoadData(string.Empty);
        var comment = FileAssertConfig.LoadData("# nothing\n");

        // Assert
        Assert.Null(empty.Tests);
        Assert.Null(comment.Tests);
        Assert.Throws<ArgumentNullException>(() => FileAssertConfig.LoadData(null!));
    }

    /// <summary>
    ///     Verifies that an unknown key is reported by the load of the data, before the deserializer sees it.
    /// </summary>
    [Fact]
    public void FileAssertConfig_LoadData_UnknownKey_ThrowsInvalidOperationExceptionWithLocation()
    {
        // Act
        var ex = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.LoadData("teests: []\n"));

        // Assert
        Assert.Contains("Unknown key 'teests'", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a value that is not a plain decimal integer where a number is required is a configuration
    ///     error that names the key and carries the position of the value.
    /// </summary>
    /// <param name="value">A value that is not an integer.</param>
    [Theory]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("0x1F")]
    [InlineData("1_000")]
    public void FileAssertConfig_Parse_WrongTypeValue_ThrowsFindingWithLocation(string value)
    {
        // Arrange - 'min' is an integer key; the value is on line 5 at column 14
        var yaml = $"tests:\n  - name: t\n    files:\n      - pattern: a\n        min: {value}\n";

        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(() => FileAssertConfig.Parse(yaml, "config.yaml"));

        // Assert
        Assert.StartsWith(
            "Value of 'min' in tests[0].files[0] (line 5, column 14) must be a plain decimal integer",
            exception.Message,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a key written twice is a YAML error with the text and position of the old parser.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_DuplicateKey_ThrowsWithLocation()
    {
        // Act
        var exception = Assert.ThrowsAny<YamlException>(
            () => FileAssertConfig.Parse("tests:\n  - name: a\n    name: b\n", "config.yaml"));

        // Assert
        AssertYamlError(exception, "Duplicate key name", 3, 5);
    }

    /// <summary>
    ///     Verifies that a configuration of more than one document is a YAML error at the start of the second.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_MultipleDocuments_ThrowsWithLocation()
    {
        // Arrange - the seven lines of the simple configuration, then the second document marker on line 8
        var yaml = SimpleYaml + "\n---\ntests: []\n";

        // Act
        var exception = Assert.ThrowsAny<YamlException>(() => FileAssertConfig.Parse(yaml, "config.yaml"));

        // Assert
        AssertYamlError(exception, "The configuration holds more than one YAML document", 8, 1);
    }

    /// <summary>
    ///     Verifies that a tag that is not a tag of the YAML 1.2 Core schema is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertConfig_Parse_UnknownTag_ThrowsConfigurationError()
    {
        // Act
        var exception = Assert.Throws<ConfigurationFindingsException>(
            () => FileAssertConfig.Parse("tests:\n  - name: !custom a\n    files:\n      - pattern: a\n", "config.yaml"));

        // Assert
        Assert.StartsWith("Unknown tag '!custom' in tests[0].name (line 2, column 11)", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a byte that is not UTF-8 in a value is replaced by U+FFFD and the configuration still loads.
    /// </summary>
    [Fact]
    public void FileAssertConfig_ReadFromFile_InvalidUtf8InValue_LoadsWithReplacementCharacter()
    {
        // Arrange - the name of the test holds the byte 0xFF
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("config.yaml");
        byte[] prefix = System.Text.Encoding.UTF8.GetBytes("tests:\n  - name: a");
        byte[] suffix = System.Text.Encoding.UTF8.GetBytes("\n    files:\n      - pattern: x\n");
        File.WriteAllBytes(configPath, [.. prefix, 0xFF, .. suffix]);

        // Act
        var config = FileAssertConfig.ReadFromFile(configPath);

        // Assert
        Assert.Equal("a" + char.ConvertFromUtf32(0xFFFD), Assert.Single(config.Tests).Name);
    }
}
