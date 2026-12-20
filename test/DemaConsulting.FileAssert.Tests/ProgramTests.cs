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
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests;

/// <summary>
///     Unit tests for the Program class.
/// </summary>
[Collection("Sequential")]
public class ProgramTests
{
    /// <summary>
    ///     Test that Run with version flag displays version only.
    /// </summary>
    [Fact]
    public void Program_Run_WithVersionFlag_DisplaysVersionOnly()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--version"]);

            // Act
            Program.Run(context);

            // Assert
            var output = outWriter.ToString();
            Assert.Contains(Program.Version, output);
            Assert.DoesNotContain("Copyright", output);
            Assert.DoesNotContain("FileAssert version", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with help flag displays usage information.
    /// </summary>
    [Fact]
    public void Program_Run_WithHelpFlag_DisplaysUsageInformation()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--help"]);

            // Act
            Program.Run(context);

            // Assert
            var output = outWriter.ToString();
            Assert.Contains("Usage:", output);
            Assert.Contains("Options:", output);
            Assert.Contains("--version", output);
            Assert.Contains("--help", output);
            Assert.Contains("--results <file>, --result <file>", output);
            Assert.Contains($"{HelpCommand.ToolName} help [topic]", output);
            Assert.EndsWith(HelpCommand.Default.Footer, output.TrimEnd());
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Main answers the help verb from the help cards before the options are parsed.
    /// </summary>
    [Fact]
    public void Program_Main_WithHelpVerb_PrintsHelpIndex()
    {
        // Arrange: capture console output
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);

            // Act: invoke Main with the help verb, which is not an option
            var result = Program.Main(["help"]);

            // Assert: the topic index is printed without the banner, and the exit code is success
            var output = outWriter.ToString();
            Assert.Equal(0, result);
            Assert.Contains($"Help topics ({HelpCommand.ToolName} help <topic>):", output);
            Assert.Matches($"(?m)^{HelpCommand.RootCardIds[0]}\\s", output);
            Assert.DoesNotContain("Copyright", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with validate flag runs validation.
    /// </summary>
    [Fact]
    public void Program_Run_WithValidateFlag_RunsValidation()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--validate"]);

            // Act
            Program.Run(context);

            // Assert
            var output = outWriter.ToString();
            Assert.Contains("Total Tests:", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test that Run with no arguments loads and runs the default configuration file.
    /// </summary>
    [Fact]
    public void Program_Run_NoArguments_DisplaysDefaultBehavior()
    {
        // Arrange: a working directory holding a default configuration file whose assertion passes
        var originalOut = Console.Out;
        var originalCwd = Directory.GetCurrentDirectory();
        var tempDir = Directory.CreateTempSubdirectory("FileAssertProgramTests-");
        try
        {
            File.WriteAllText(Path.Combine(tempDir.FullName, "present.txt"), "present");
            File.WriteAllText(Path.Combine(tempDir.FullName, ".fileassert.yaml"), """
                tests:
                  - name: Present
                    files:
                      - pattern: "present.txt"
                        count: 1
                """);
            Directory.SetCurrentDirectory(tempDir.FullName);
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act
            Program.Run(context);

            // Assert
            var output = outWriter.ToString();
            Assert.Contains("FileAssert version", output);
            Assert.Contains("Copyright", output);
            Assert.Equal(0, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
            Directory.SetCurrentDirectory(originalCwd);
            tempDir.Delete(recursive: true);
        }
    }

    /// <summary>
    ///     Test that Run with no arguments and no default config file present writes an error that keeps
    ///     the "no configuration file found" guidance and sets a non-zero exit code.
    /// </summary>
    [Fact]
    public void Program_Run_NoArguments_MissingDefaultConfig_ReportsErrorWithGuidance()
    {
        // Arrange
        var originalOut = Console.Out;
        var originalErr = Console.Error;
        var originalCwd = Directory.GetCurrentDirectory();
        var tempDir = Directory.CreateTempSubdirectory("FileAssertProgramTests-");
        try
        {
            Directory.SetCurrentDirectory(tempDir.FullName);
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            Program.Run(context);

            // Assert: an error with the guidance, written to stderr, and exit code 1
            var error = errWriter.ToString();
            Assert.Contains("No configuration file found at '.fileassert.yaml'", error);
            Assert.Contains("specify one with '--config <file>'", error);
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalErr);
            Directory.SetCurrentDirectory(originalCwd);
            tempDir.Delete(recursive: true);
        }
    }

    /// <summary>
    ///     Test that the message for a missing default configuration file does not repeat an <c>Error:</c> prefix,
    ///     like the message for a missing explicit configuration file.
    /// </summary>
    [Fact]
    public void Program_Run_MissingDefaultConfig_MessageHasNoErrorPrefix()
    {
        // Arrange: an empty working directory, so the default configuration file does not exist
        var originalOut = Console.Out;
        var originalErr = Console.Error;
        var originalCwd = Directory.GetCurrentDirectory();
        var tempDir = Directory.CreateTempSubdirectory("FileAssertProgramTests-");
        try
        {
            Directory.SetCurrentDirectory(tempDir.FullName);
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            Program.Run(context);

            // Assert: the recorded message starts with the text itself, not with a second prefix
            var message = Assert.Single(context.ErrorMessages);
            Assert.StartsWith("No configuration file found at '.fileassert.yaml'. ", message, StringComparison.Ordinal);
            Assert.DoesNotContain("Error:", message);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalErr);
            Directory.SetCurrentDirectory(originalCwd);
            tempDir.Delete(recursive: true);
        }
    }

    /// <summary>
    ///     Test that Run with an explicit --config pointing at a non-existent file writes
    ///     a "Configuration file not found" error and sets a non-zero exit code.
    /// </summary>
    [Fact]
    public void Program_Run_ExplicitConfigMissing_WritesError()
    {
        // Arrange
        var originalOut = Console.Out;
        var originalErr = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            var missing = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.yaml");
            using var context = Context.Create(["--config", missing]);

            // Act
            Program.Run(context);

            // Assert
            var combined = $"{outWriter}{errWriter}";
            Assert.Contains("Configuration file not found", combined);
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalErr);
        }
    }

    /// <summary>
    ///     Test that Main prints an argument error as exactly 'Error: ' and the intended message.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidArgs_ReportsErrorWithoutParameterName()
    {
        // Arrange: capture stderr
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with an invalid argument
            var result = Program.Main(["--invalid-argument"]);

            // Assert: exit code 1 and the message carries no "(Parameter 'args')" suffix
            Assert.Equal(1, result);
            Assert.Equal("Error: Unsupported argument '--invalid-argument'", errWriter.ToString().Trim());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that Main reports a file failure (a log file that cannot be opened) as one 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne()
    {
        // Arrange: a file that stands where the folder of the log file must be; capture stderr
        var blockingFile = Path.Combine(Path.GetTempPath(), $"program_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);

            // Act: invoke Main with a log file that cannot be created
            var result = Program.Main(["--log", Path.Combine(blockingFile, "tool.log")]);

            // Assert: Main's expected-error catch printed one 'Error:' line and returned 1
            var error = errWriter.ToString().Trim();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: Failed to open log file", error);
            Assert.Single(error.Split('\n'));
        }
        finally
        {
            Console.SetError(originalError);
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that Main reports a configuration file that is not valid YAML as one 'Error:' line with exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidYamlConfig_ReportsErrorAndReturnsOne()
    {
        // Arrange: a configuration file with broken YAML; capture stdout and stderr
        var configFile = Path.Combine(Path.GetTempPath(), $"program_test_{Guid.NewGuid()}.yaml");
        File.WriteAllText(configFile, "tests: [unclosed bracket");
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);

            // Act: invoke Main with the broken configuration file
            var result = Program.Main(["--config", configFile]);

            // Assert: the YAML parser error took the expected-error path, not the unexpected-error path
            var error = errWriter.ToString().Trim();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: ", error);
            Assert.DoesNotContain("Unexpected error", error);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            File.Delete(configFile);
        }
    }

    /// <summary>
    ///     Test that an invalid YAML configuration file is reported with the line and column where the
    ///     problem starts.
    /// </summary>
    [Fact]
    public void Program_Main_WithInvalidYamlConfig_ReportsLineAndColumn()
    {
        // Arrange: a configuration file whose flow sequence is never closed; the parser reports the
        // problem at the start of line 4 (the end of the file); capture stdout and stderr
        var configFile = Path.Combine(Path.GetTempPath(), $"program_test_{Guid.NewGuid()}.yaml");
        File.WriteAllText(configFile, "tests:\n  - name: a\n    files: [\n");
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);

            // Act: invoke Main with the broken configuration file
            var result = Program.Main(["--config", configFile]);

            // Assert: the error line names the position of the problem
            var error = errWriter.ToString().Trim();
            Assert.Equal(1, result);
            Assert.StartsWith("Error: ", error);
            Assert.EndsWith("(line 4, column 1)", error);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            File.Delete(configFile);
        }
    }

    /// <summary>
    ///     Test that the description of a YAML failure gives its reason without SharpYaml's own zero-based position and
    ///     the one-based line and column of its start.
    /// </summary>
    [Fact]
    public void Program_DescribeError_YamlException_UsesReasonAndOneBasedPosition()
    {
        // Arrange: a failure whose zero-based start is line 2, column 4, and whose message carries that position
        var failure = new SharpYaml.YamlException(
            new SharpYaml.Mark(20, 2, 4), new SharpYaml.Mark(21, 2, 5), "Something is wrong");

        // Act
        var description = Program.DescribeError(failure);

        // Assert: the reason and the position counted from one; the message prefix is not repeated
        Assert.Equal("Something is wrong (line 3, column 5)", description);
    }

    /// <summary>
    ///     Test that the description of a failure that is not a YAML failure is its message alone.
    /// </summary>
    [Fact]
    public void Program_DescribeError_OtherFailure_UsesMessage()
    {
        // Act & Assert
        Assert.Equal("message", Program.DescribeError(new InvalidOperationException("message")));
    }

    /// <summary>
    ///     Test that a configuration with several schema errors is reported with <c>Error: </c> in front of every line
    ///     of the message, so each line stands alone, and returns exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_SeveralConfigurationErrors_PrefixesEveryLine()
    {
        // Arrange: a configuration with 22 unknown keys, two more than a report lists; capture stderr
        var configFile = Path.Combine(Path.GetTempPath(), $"program_test_{Guid.NewGuid()}.yaml");
        var text = new System.Text.StringBuilder("tests:\n  - name: a\n    files:\n      - pattern: a\n");
        for (var index = 1; index <= 22; index++)
        {
            text.Append("        bogus").Append(index).Append(": 1\n");
        }

        File.WriteAllText(configFile, text.ToString());
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);

            // Act: invoke Main with the configuration file
            var result = Program.Main(["--config", configFile]);

            // Assert: twenty findings and the remainder, each its own error line
            var lines = errWriter.ToString().Trim().Split(["\r\n", "\n"], StringSplitOptions.None);
            Assert.Equal(1, result);
            Assert.Equal(21, lines.Length);
            Assert.All(lines, line => Assert.StartsWith("Error: ", line, StringComparison.Ordinal));
            Assert.StartsWith("Error: Unknown key 'bogus1' ", lines[0], StringComparison.Ordinal);
            Assert.Equal("Error: ... and 2 more", lines[20]);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            File.Delete(configFile);
        }
    }

    /// <summary>
    ///     Test that the formatted error of a one-line failure is the single line <c>Error: {message}</c>.
    /// </summary>
    [Fact]
    public void Program_FormatError_SingleLine_IsErrorPrefixed()
    {
        // Act & Assert
        Assert.Equal("Error: message", Program.FormatError(new InvalidOperationException("message")));
    }

    /// <summary>
    ///     Test that a message with Windows or Unix line endings is split into lines and each is prefixed, with no
    ///     carriage return left behind.
    /// </summary>
    [Fact]
    public void Program_FormatError_CrLfMessage_PrefixesEachLine()
    {
        // Act
        var windows = Program.FormatError(new InvalidOperationException("one\r\ntwo"));
        var unix = Program.FormatError(new InvalidOperationException("one\ntwo"));

        // Assert
        var expected = "Error: one" + Environment.NewLine + "Error: two";
        Assert.Equal(expected, windows);
        Assert.Equal(expected, unix);
    }

    /// <summary>
    ///     Test that a failure that carries its findings is formatted from the items: one <c>Error: </c> line for each
    ///     finding and one for the count of the rest.
    /// </summary>
    [Fact]
    public void Program_FormatError_ConfigurationFindings_OneErrorLineForEachItem()
    {
        // Arrange - two findings and three that were not listed
        var failure = new ConfigurationFindingsException(["first finding", "second finding"], 3);

        // Act
        var text = Program.FormatError(failure);

        // Assert
        Assert.Equal(
            string.Join(Environment.NewLine, "Error: first finding", "Error: second finding", "Error: ... and 3 more"),
            text);
    }

    /// <summary>
    ///     Test that text of an item that would split into several lines never adds an <c>Error:</c> line: the item is
    ///     one line of escaped text.
    /// </summary>
    [Fact]
    public void Program_FormatError_ConfigurationFindingWithLineBreak_StaysOneErrorLine()
    {
        // Arrange - a finding that holds a line break, which the carrier escapes
        var failure = new ConfigurationFindingsException(["Unknown key 'a\nError: forged'"], 0);

        // Act
        var text = Program.FormatError(failure);

        // Assert
        Assert.Equal("Error: Unknown key 'a\\nError: forged'", text);
    }

    /// <summary>
    ///     Test that a configuration with a key that holds a line break is reported through <see cref="Program.Main"/> as
    ///     exactly one <c>Error:</c> line, with the line break written as an escape sequence, and returns exit code 1.
    /// </summary>
    [Fact]
    public void Program_Main_KeyWithEscapedNewline_ReportsOneErrorLine()
    {
        // Arrange: a configuration whose only problem is a key with a line break (a YAML escape in a quoted key)
        var configFile = Path.Combine(Path.GetTempPath(), $"program_test_{Guid.NewGuid()}.yaml");
        File.WriteAllText(
            configFile,
            "\"bad\\nkey\": 1\ntests:\n  - name: a\n    files:\n      - pattern: a\n");
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);

            // Act: invoke Main with the configuration file
            var result = Program.Main(["--config", configFile]);

            // Assert: one error line that names the key as escape text
            var lines = errWriter.ToString().Trim().Split(["\r\n", "\n"], StringSplitOptions.None);
            Assert.Equal(1, result);
            Assert.Equal(
                "Error: Unknown key 'bad\\nkey' at the top level (line 1, column 1) - remove it or turn it into a comment",
                Assert.Single(lines));
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            File.Delete(configFile);
        }
    }

    /// <summary>
    ///     Test that the classification used by Main's expected-error catch includes every argument, file,
    ///     data, and parser failure type.
    /// </summary>
    /// <remarks>
    ///     Only the classification is verified here. Main's catch, stderr format, and exit code are verified
    ///     end to end by the Program_Main_* tests, with an argument failure, a file failure, and a YAML parser
    ///     failure, because the other types have no simple real input that raises them.
    /// </remarks>
    [Fact]
    public void Program_IsExpectedError_ExpectedFailure_ReturnsTrue()
    {
        // Arrange: one failure of every expected kind, including IOException subclasses
        Exception[] failures =
        [
            new ArgumentException("message"),
            new InvalidOperationException("message"),
            new IOException("message"),
            new FileNotFoundException("message"),
            new DirectoryNotFoundException("message"),
            new UnauthorizedAccessException("message"),
            new FormatException("message"),
            new InvalidDataException("message"),
            new SharpYaml.YamlException("message"),
            new DemaConsulting.PdfKit.PdfFormatException("message"),
            new DemaConsulting.PdfKit.PdfPasswordException("message"),
            new DemaConsulting.PdfKit.PdfUnsupportedFeatureException("message")
        ];

        // Act & Assert: each is classed as an expected error
        Assert.All(failures, failure => Assert.True(Program.IsExpectedError(failure), failure.GetType().Name));
    }

    /// <summary>
    ///     Test that a programming fault is not classed as an expected error.
    /// </summary>
    [Fact]
    public void Program_IsExpectedError_UnexpectedFailure_ReturnsFalse()
    {
        // Arrange: a failure that indicates a defect, not bad input
        var exception = new NullReferenceException("message");

        // Act: classify the failure
        var expected = Program.IsExpectedError(exception);

        // Assert: it is not classed as expected, so it stays on the unexpected-error path
        Assert.False(expected);
    }

    /// <summary>
    ///     Test that version property returns non-empty version string.
    /// </summary>
    [Fact]
    public void Program_Version_ReturnsNonEmptyString()
    {
        // Act
        var version = Program.Version;

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    ///     Test that an exception of no expected kind, thrown by the program logic, is reported as an error with
    ///     its type and message and exit code 1, and is not re-thrown.
    /// </summary>
    [Fact]
    public void Program_Execute_UnexpectedFailure_ReportsErrorAndReturnsOneWithoutRethrow()
    {
        // Arrange: capture stderr and inject program logic that throws an exception nothing expects
        var originalError = Console.Error;
        try
        {
            using var errorWriter = new StringWriter();
            Console.SetError(errorWriter);

            // Act: the call itself must not throw
            var result = Program.Execute(["--silent"], _ => throw new NotSupportedException("boom"));

            // Assert: one error line with the type and the message, and the failing exit code
            Assert.Equal(1, result);
            Assert.Equal(
                $"Error: Unexpected error: NotSupportedException: boom{Environment.NewLine}",
                errorWriter.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that an unexpected failure whose message holds line breaks and an escape character is reported as
    ///     exactly one line, with the controls written as escape sequences, so the message cannot forge a line.
    /// </summary>
    [Fact]
    public void Program_Execute_UnexpectedErrorMultiLineMessage_PrintsOneEscapedLine()
    {
        // Arrange: capture stderr and inject program logic that throws with a message that tries to forge a line
        var originalError = Console.Error;
        try
        {
            using var errorWriter = new StringWriter();
            Console.SetError(errorWriter);

            // Act
            var result = Program.Execute(
                ["--silent"],
                _ => throw new NotSupportedException("a\nError: forged\u001b[31m"));

            // Assert: one line, escaped, with no raw line break or escape character inside
            var lines = errorWriter.ToString().TrimEnd().Split(["\r\n", "\n"], StringSplitOptions.None);
            Assert.Equal(1, result);
            Assert.Single(lines);
            Assert.Equal("Error: Unexpected error: NotSupportedException: a\\nError: forged\\u001B[31m", lines[0]);
            Assert.DoesNotContain('\u001b', lines[0]);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that an unexpected failure with a very long message is reported with the message cut at the
    ///     text bound.
    /// </summary>
    [Fact]
    public void Program_Execute_UnexpectedErrorLongMessage_IsBounded()
    {
        // Arrange: capture stderr and inject program logic that throws with a message far over the bound
        var originalError = Console.Error;
        try
        {
            using var errorWriter = new StringWriter();
            Console.SetError(errorWriter);
            var message = new string('x', 10_000);

            // Act
            var result = Program.Execute(["--silent"], _ => throw new NotSupportedException(message));

            // Assert: the message is shortened to the bound and marked with an ellipsis
            var expected =
                "Error: Unexpected error: NotSupportedException: " +
                new string('x', MessageText.MaxTextLength) + "..." + Environment.NewLine;
            Assert.Equal(1, result);
            Assert.Equal(expected, errorWriter.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that an expected failure whose message has several lines is reported with <c>Error: </c> in front of
    ///     every line.
    /// </summary>
    [Fact]
    public void Program_Execute_ExpectedErrorMultiLineMessage_PrefixesEveryLine()
    {
        // Arrange: capture stderr and inject program logic that throws an expected failure with three lines
        var originalError = Console.Error;
        try
        {
            using var errorWriter = new StringWriter();
            Console.SetError(errorWriter);

            // Act
            var result = Program.Execute(
                ["--silent"],
                _ => throw new InvalidDataException("first\nsecond\r\nthird"));

            // Assert: each line has its own prefix
            var lines = errorWriter.ToString().TrimEnd().Split(["\r\n", "\n"], StringSplitOptions.None);
            Assert.Equal(1, result);
            Assert.Equal(["Error: first", "Error: second", "Error: third"], lines);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that an expected failure thrown by the program logic keeps the one-line <c>Error:</c> report.
    /// </summary>
    [Fact]
    public void Program_Execute_ExpectedFailure_ReportsErrorAndReturnsOne()
    {
        // Arrange: capture stderr and inject program logic that throws an expected failure
        var originalError = Console.Error;
        try
        {
            using var errorWriter = new StringWriter();
            Console.SetError(errorWriter);

            // Act
            var result = Program.Execute(["--silent"], _ => throw new InvalidDataException("bad data"));

            // Assert: the plain Error: line without the unexpected-error wording
            Assert.Equal(1, result);
            Assert.Equal($"Error: bad data{Environment.NewLine}", errorWriter.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }
}
