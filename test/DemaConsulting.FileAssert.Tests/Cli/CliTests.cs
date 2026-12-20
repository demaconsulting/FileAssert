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
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests.Cli;

/// <summary>
///     Subsystem tests for the Cli subsystem.
/// </summary>
[Collection("Sequential")]
public class CliTests
{
    /// <summary>
    ///     Verifies that the Cli subsystem correctly parses the --silent, --validate, and --log flags.
    /// </summary>
    [Fact]
    public void Cli_CreateContext_ParsesSilentValidateAndLogFlags()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("out.log");

        // Act - create a context with the silent, validate, and log flags
        using var context = Context.Create(
        [
            "--silent",
            "--validate",
            "--log", logPath
        ]);

        // Assert - all flags are reflected in the context properties
        Assert.True(context.Silent);
        Assert.True(context.Validate);
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.Equal(".fileassert.yaml", context.ConfigFile);
        Assert.Equal(0, context.ExitCode);

    }

    /// <summary>
    ///     Verifies that the Cli subsystem correctly parses --version, --help, --config, and --results flags.
    /// </summary>
    [Fact]
    public void Cli_CreateContext_ParsesVersionHelpConfigResultsFlags()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("custom.yaml");
        var resultsPath = tempDir.GetFilePath("results.trx");

        // Act - create a context with the version, help, config, and results flags
        using var context = Context.Create(
        [
            "--version",
            "--help",
            "--config", configPath,
            "--results", resultsPath
        ]);

        // Assert - all flags are reflected in the context properties
        Assert.True(context.Version);
        Assert.True(context.Help);
        Assert.Equal(configPath, context.ConfigFile);
        Assert.Equal(resultsPath, context.ResultsFile);

    }

    /// <summary>
    ///     Verifies that the Cli subsystem captures positional arguments as test name/tag filters.
    /// </summary>
    [Fact]
    public void Cli_CreateContext_WithFilters_ParsesPositionalArguments()
    {
        // Arrange & Act
        using var context = Context.Create(["--silent", "smoke", "regression"]);

        // Assert - positional arguments are captured in the Filters collection
        Assert.Equal(2, context.Filters.Count);
        Assert.Equal("smoke", context.Filters[0]);
        Assert.Equal("regression", context.Filters[1]);
    }

    /// <summary>
    ///     Verifies that the Cli subsystem throws ArgumentException for unknown flags.
    /// </summary>
    [Fact]
    public void Cli_CreateContext_UnknownArgument_ThrowsArgumentException()
    {
        // Act / Assert - an unrecognized flag starting with '-' must throw
        Assert.Throws<ArgumentException>(() => Context.Create(["--unknown-flag"]));
    }

    /// <summary>
    ///     Verifies that the Cli subsystem echoes an unsupported argument escaped, so the error is one line without a
    ///     raw control or bidirectional character.
    /// </summary>
    [Fact]
    public void Cli_UnsupportedArgumentWithControlCharacters_MessageIsEscaped()
    {
        // Act
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--bad\n\u001B-opt\u202E"]));

        // Assert
        Assert.Equal("Unsupported argument '--bad\\n\\u001B-opt\\u202E'", exception.Message);
    }

    /// <summary>
    ///     Verifies that WriteError changes the context exit code from 0 to 1 after a successful Create.
    /// </summary>
    [Fact]
    public void Cli_WriteError_AfterSuccessfulCreate_ChangesExitCodeToOne()
    {
        // Arrange
        using var context = Context.Create(["--silent"]);
        Assert.Equal(0, context.ExitCode);

        // Act
        context.WriteError("something went wrong");

        // Assert
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Verifies that the Cli subsystem routes an error note through the same pipeline as an error (the log file
    ///     even when silent) without failing the run.
    /// </summary>
    [Fact]
    public void Cli_ErrorNote_FollowsSilentAndLog_AndDoesNotFailRun()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("out.log");

        // Act - a silent context with logging writes an error note
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            context.WriteErrorNote("Test 'A' failed - description: Why");
            exitCode = context.ExitCode;
        }

        // Assert - the note is in the log and the exit code is unchanged
        Assert.Contains("Test 'A' failed - description: Why", File.ReadAllText(logPath));
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Verifies that WriteLine and WriteError messages reach the console when --silent is absent.
    /// </summary>
    [Fact]
    public void Cli_OutputPipeline_WithoutSilentFlag_WritesMessagesToConsole()
    {
        // Arrange
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var outWriter = new System.IO.StringWriter();
        using var errorWriter = new System.IO.StringWriter();

        try
        {
            Console.SetOut(outWriter);
            Console.SetError(errorWriter);

            // Act - create a context WITHOUT --silent, write messages
            using (var context = Context.Create(Array.Empty<string>()))
            {
                context.WriteLine("informational message");
                context.WriteError("error message");
            }

            // Assert - messages appear on the respective streams
            Assert.Contains("informational message", outWriter.ToString());
            Assert.Contains("error message", errorWriter.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Verifies that the Cli subsystem routes both informational and error messages
    ///     through the log file when a log path is specified.
    /// </summary>
    [Fact]
    public void Cli_OutputPipeline_WithLogPathAndSilentFlag_WritesMessagesToLogFile()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("out.log");

        // Act - create a silent context with logging, write messages, dispose to flush
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            context.WriteLine("informational message");
            context.WriteError("error message");
        }

        // Assert - both messages appear in the log file
        var logContent = File.ReadAllText(logPath);
        Assert.Contains("informational message", logContent);
        Assert.Contains("error message", logContent);
    }

    /// <summary>
    ///     Verifies that the Cli subsystem creates the missing folder of the log file named by --log and writes the
    ///     log into it.
    /// </summary>
    [Fact]
    public void Cli_LogFile_MissingFolder_CreatesFolderAndWritesLog()
    {
        // Arrange - a log path below folders that do not exist yet
        using var tempDir = new TemporaryDirectory();
        var logPath = Path.Combine(tempDir.DirectoryPath, "logs", "run", "out.log");

        // Act - write one message through a silent context and dispose it
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            context.WriteLine("informational message");
        }

        // Assert - the folders were created and the log holds the message
        Assert.Contains("informational message", File.ReadAllText(logPath), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Cli subsystem replaces the log of an earlier run when it opens the log file, instead of
    ///     appending to it.
    /// </summary>
    [Fact]
    public void Cli_LogFile_ExistingLog_IsReplaced()
    {
        // Arrange - a log from an earlier run
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("out.log");
        File.WriteAllText(logPath, "message of the earlier run");

        // Act - a new run writes its own message
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            context.WriteLine("message of this run");
        }

        // Assert - only this run's message is in the log
        var logContent = File.ReadAllText(logPath);
        Assert.Contains("message of this run", logContent, StringComparison.Ordinal);
        Assert.DoesNotContain("message of the earlier run", logContent, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the Cli subsystem exposes the --depth flag value as the typed Depth property.
    /// </summary>
    [Fact]
    public void Cli_CreateContext_ParsesDepthFlag()
    {
        // Arrange: a non-default depth value to confirm the flag is parsed and exposed
        const int expectedDepth = 3;

        // Act
        using var context = Context.Create(["--silent", "--depth", "3"]);

        // Assert - the Depth property reflects the parsed flag value
        Assert.Equal(expectedDepth, context.Depth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that the help command prints a requested topic from the built-in help cards.
    /// </summary>
    [Fact]
    public void Cli_HelpCommand_TopicRequested_PrintsTopic()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: ask for the command-line topic
        var answered = command.TryRun(["help", "command-line"], out var exitCode);

        // Assert: the topic card is printed and the exit code is success
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        Assert.Contains("# Command-line options", output.ToString());
    }
}
