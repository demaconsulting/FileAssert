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
using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Tests.Cli;

/// <summary>
///     Unit tests for the Context class.
/// </summary>
[Collection("Sequential")]
public class ContextTests
{
    /// <summary>
    ///     Test creating a context with no arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReturnsDefaultContext()
    {
        // Act
        using var context = Context.Create([]);

        // Assert
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Silent);
        Assert.False(context.Validate);
        Assert.Null(context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the version flag.
    /// </summary>
    [Fact]
    public void Context_Create_VersionFlag_SetsVersionTrue()
    {
        // Act
        using var context = Context.Create(["--version"]);

        // Assert
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short version flag.
    /// </summary>
    [Fact]
    public void Context_Create_ShortVersionFlag_SetsVersionTrue()
    {
        // Act
        using var context = Context.Create(["-v"]);

        // Assert
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the help flag.
    /// </summary>
    [Fact]
    public void Context_Create_HelpFlag_SetsHelpTrue()
    {
        // Act
        using var context = Context.Create(["--help"]);

        // Assert
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -h.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_H_SetsHelpTrue()
    {
        // Act
        using var context = Context.Create(["-h"]);

        // Assert
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -?.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_Question_SetsHelpTrue()
    {
        // Act
        using var context = Context.Create(["-?"]);

        // Assert
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the silent flag.
    /// </summary>
    [Fact]
    public void Context_Create_SilentFlag_SetsSilentTrue()
    {
        // Act
        using var context = Context.Create(["--silent"]);

        // Assert
        Assert.True(context.Silent);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the validate flag.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateFlag_SetsValidateTrue()
    {
        // Act
        using var context = Context.Create(["--validate"]);

        // Assert
        Assert.True(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the results flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_SetsResultsFile()
    {
        // Act
        using var context = Context.Create(["--results", "test.trx"]);

        // Assert
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the result alias flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_SetsResultsFile()
    {
        // Act
        using var context = Context.Create(["--result", "test.trx"]);

        // Assert
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the log flag.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpensLogFile()
    {
        // Arrange
        var logFile = Path.GetTempFileName();
        try
        {
            // Act
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
                Assert.Equal(0, context.ExitCode);
            }

            // Assert
            // Verify log file was written
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test message", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test creating a context with an unknown argument throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));
        Assert.Contains("Unsupported argument", exception.Message);
    }

    /// <summary>
    ///     Test that an argument error message is exactly the intended text, with no parameter-name suffix.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_MessageHasNoParameterName()
    {
        // Act: parse an unknown argument
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));

        // Assert: the message is the intended text only, as Program prints it to the user
        Assert.Equal("Unsupported argument '--unknown'", exception.Message);
    }

    /// <summary>
    ///     Test that an unsupported argument with a control or bidirectional character is echoed escaped, so the
    ///     message is one line.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgumentWithControlCharacters_MessageEscapesThem()
    {
        // Act: parse an unknown option that holds a line break, an escape character, and a right-to-left override
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--bad\n\u001B-opt\u202E"]));

        // Assert
        Assert.Equal("Unsupported argument '--bad\\n\\u001B-opt\\u202E'", exception.Message);
    }

    /// <summary>
    ///     Test that an unknown argument that is very long is cut with the ellipsis in the message that reports it.
    /// </summary>
    [Fact]
    public void Context_Create_OversizedUnknownArgument_MessageIsBounded()
    {
        // Arrange: an option of 400 characters
        var argument = "--" + new string('x', 398);

        // Act
        var exception = Assert.Throws<ArgumentException>(() => Context.Create([argument]));

        // Assert: the first 200 characters and the ellipsis
        Assert.Equal($"Unsupported argument '{argument[..MessageText.MaxTextLength]}...'", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --log value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the log file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log", "--silent"]));

        // Assert: the usual missing-value error is reported instead of taking '--silent' as the file name
        Assert.Equal("--log requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --results value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the results file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results", "--validate"]));

        // Assert: the usual missing-value error is reported
        Assert.Equal("--results requires a results filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --config value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_ConfigFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the configuration file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--config", "--log"]));

        // Assert: the usual missing-value error is reported
        Assert.Equal("--config requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --depth value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the depth belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "--help"]));

        // Assert: the usual missing-value error is reported
        Assert.Equal("--depth requires a numeric depth argument", exception.Message);
    }

    /// <summary>
    ///     Test that a value starting with '-' that is not an option of the tool is still accepted.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile()
    {
        // Act: give a file name that starts with '-' but is not an option name
        using var context = Context.Create(["--results", "-results.trx"]);

        // Assert: the value is taken as the file name
        Assert.Equal("-results.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --log flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log"]));
        Assert.Contains("--log", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --results flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results"]));
        Assert.Contains("--results", exception.Message);
    }

    /// <summary>
    ///     Test WriteLine writes to console output when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_NotSilent_WritesToConsole()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteLine("Test message");

            // Assert
            var output = outWriter.ToString();
            Assert.Contains("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteLine does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_Silent_DoesNotWriteToConsole()
    {
        // Arrange
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteLine("Test message");

            // Assert
            var output = outWriter.ToString();
            Assert.DoesNotContain("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteError does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_Silent_DoesNotWriteToConsole()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteError("Test error message");

            // Assert - error output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError sets exit code to 1.
    /// </summary>
    [Fact]
    public void Context_WriteError_SetsErrorExitCode()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteError("Test error message");

            // Assert
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_NotSilent_WritesToConsole()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteError("Test error message");

            // Assert
            var output = errWriter.ToString();
            Assert.Contains("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteError_WritesToLogFile()
    {
        // Arrange
        var logFile = Path.GetTempFileName();
        try
        {
            // Act - use silent to avoid console output; verify the error still goes to the log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteError("Test error in log");
                Assert.Equal(1, context.ExitCode);
            }

            // Assert - log file should contain the error message
            Assert.True(File.Exists(logFile));
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Test error in log", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test WriteErrorNote writes the message to the error console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteErrorNote_NotSilent_WritesToErrorConsole()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteErrorNote("Test 'A' failed");

            // Assert
            Assert.Contains("Test 'A' failed", errWriter.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteErrorNote does not write to the console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteErrorNote_Silent_DoesNotWriteToConsole()
    {
        // Arrange
        var originalError = Console.Error;
        var originalOut = Console.Out;
        try
        {
            using var errWriter = new StringWriter();
            using var outWriter = new StringWriter();
            Console.SetError(errWriter);
            Console.SetOut(outWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteErrorNote("Test 'A' failed");

            // Assert
            Assert.DoesNotContain("Test 'A' failed", errWriter.ToString());
            Assert.DoesNotContain("Test 'A' failed", outWriter.ToString());
        }
        finally
        {
            Console.SetError(originalError);
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteErrorNote writes the message to the log file, even when silent.
    /// </summary>
    [Fact]
    public void Context_WriteErrorNote_WritesToLogFile()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("run.log");

        // Act
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            context.WriteErrorNote("Test 'A' failed");
        }

        // Assert
        Assert.Contains("Test 'A' failed", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test WriteErrorNote does not change the exit code or the error count.
    /// </summary>
    [Fact]
    public void Context_WriteErrorNote_DoesNotChangeExitCodeOrErrorCount()
    {
        // Arrange
        using var context = Context.Create(["--silent"]);

        // Act
        context.WriteErrorNote("Test 'A' failed");

        // Assert
        Assert.Equal(0, context.ExitCode);
        Assert.Equal(0, context.ErrorCount);
    }

    /// <summary>
    ///     Test WriteErrorNote is recorded with the error messages, in order, and not as output.
    /// </summary>
    [Fact]
    public void Context_WriteErrorNote_IsRecordedInErrorMessagesAndNotOutputLines()
    {
        // Arrange
        using var context = Context.Create(["--silent"]);

        // Act
        context.WriteErrorNote("Test 'A' failed");
        context.WriteError("File 'x' is missing");

        // Assert - the note comes first, only the error is counted, and nothing is output
        Assert.Equal(["Test 'A' failed", "File 'x' is missing"], context.ErrorMessages);
        Assert.Equal(1, context.ErrorCount);
        Assert.Empty(context.OutputLines);
    }

    /// <summary>
    ///     Test IContext.WriteErrorNote defaults to writing an ordinary line for a context that does not implement it.
    /// </summary>
    [Fact]
    public void IContext_WriteErrorNote_DefaultImplementation_WritesLine()
    {
        // Arrange - a context that implements only the required members
        var stub = new LineRecordingContext();
        IContext context = stub;

        // Act
        context.WriteErrorNote("Test 'A' failed");

        // Assert
        Assert.Equal(["Test 'A' failed"], stub.Lines);
    }

    /// <summary>
    ///     A context that implements only the required members of <see cref="IContext"/> and records its lines.
    /// </summary>
    private sealed class LineRecordingContext : IContext
    {
        /// <summary>Gets the lines of informational output written.</summary>
        public List<string> Lines { get; } = [];

        /// <inheritdoc/>
        public void WriteLine(string message) => Lines.Add(message);

        /// <inheritdoc/>
        public void WriteError(string message) { }

        /// <inheritdoc/>
        public void WriteWarning(string message) { }
    }

    /// <summary>
    ///     Test WriteWarning writes the prefixed message to the error console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_NotSilent_WritesToConsole()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act
            context.WriteWarning("Test warning message");

            // Assert
            var output = errWriter.ToString();
            Assert.Contains("Warning: Test warning message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteWarning does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_Silent_DoesNotWriteToConsole()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act
            context.WriteWarning("Test warning message");

            // Assert - warning output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test warning message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteWarning writes the prefixed message to the log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_WritesToLogFile()
    {
        // Arrange
        var logFile = Path.GetTempFileName();
        try
        {
            // Act - use silent to avoid console output; verify the warning still goes to the log
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                context.WriteWarning("Test warning in log");
            }

            // Assert - log file should contain the prefixed warning message
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Warning: Test warning in log", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test WriteWarning does not change the exit code or the error count.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_DoesNotChangeExitCodeOrErrorCount()
    {
        // Arrange
        using var context = Context.Create(["--silent"]);

        // Act
        context.WriteWarning("Test warning message");

        // Assert
        Assert.Equal(0, context.ExitCode);
        Assert.Equal(0, context.ErrorCount);
    }

    /// <summary>
    ///     Test that ErrorCount starts at zero and increments with each WriteError call.
    /// </summary>
    [Fact]
    public void Context_ErrorCount_IncrementsOnEachWriteError()
    {
        // Arrange
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Assert initial state
            Assert.Equal(0, context.ErrorCount);

            // Act - report two errors
            context.WriteError("First error");
            Assert.Equal(1, context.ErrorCount);

            context.WriteError("Second error");

            // Assert
            Assert.Equal(2, context.ErrorCount);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the messages and output lines are recorded in order, even in silent mode.
    /// </summary>
    [Fact]
    public void Context_Messages_Silent_AreRecordedInOrder()
    {
        // Arrange
        using var context = Context.Create(["--silent"]);

        // Act - write output and two errors
        context.WriteLine("Line one");
        context.WriteError("First error");
        context.WriteLine("Line two");
        context.WriteError("Second error");

        // Assert - silent mode hides the console output but not the record
        Assert.Equal(["First error", "Second error"], context.ErrorMessages);
        Assert.Equal(["Line one", "Line two"], context.OutputLines);
    }

    /// <summary>
    ///     Test that a warning is recorded as neither an error message nor an output line.
    /// </summary>
    [Fact]
    public void Context_Messages_Warning_IsNotRecorded()
    {
        // Arrange
        using var context = Context.Create(["--silent"]);

        // Act
        context.WriteWarning("Something to note");

        // Assert
        Assert.Empty(context.ErrorMessages);
        Assert.Empty(context.OutputLines);
    }

    /// <summary>
    ///     Test creating a context with --depth flag sets the Depth property.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_SetsDepth()
    {
        // Act
        using var context = Context.Create(["--depth", "3"]);

        // Assert
        Assert.Equal(3, context.Depth);
    }

    /// <summary>
    ///     Test creating a context with no arguments defaults Depth to 1.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_DepthDefaultsToOne()
    {
        // Act
        using var context = Context.Create([]);

        // Assert
        Assert.Equal(1, context.Depth);
    }

    /// <summary>
    ///     Test creating a context with --depth flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and non-numeric value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_NonNumeric_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "abc"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and zero value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_Zero_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "0"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and value above 6 throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_AboveSix_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "7"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test that the lowest and the highest allowed --depth values are accepted.
    /// </summary>
    /// <param name="value">The value of the --depth option.</param>
    [Theory]
    [InlineData("1")]
    [InlineData("6")]
    public void Context_Create_DepthBoundaries_AreAccepted(string value)
    {
        // Act
        using var context = Context.Create(["--depth", value]);

        // Assert
        Assert.Equal(int.Parse(value, System.Globalization.CultureInfo.InvariantCulture), context.Depth);
    }
    /// <summary>
    ///     Test that --log creates the folder of the log file when it does not exist.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesLogFile()
    {
        // Arrange: a log file path below a folder that does not exist
        var rootDir = Path.Combine(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}");
        var logFile = Path.Combine(rootDir, "missing", "output.log");
        try
        {
            // Act: open the log and write to it
            using (var context = Context.Create(["--log", logFile]))
            {
                context.WriteLine("Test message");
            }

            // Assert: the folder and the log file were created
            Assert.Contains("Test message", File.ReadAllText(logFile));
        }
        finally
        {
            if (Directory.Exists(rootDir))
            {
                Directory.Delete(rootDir, true);
            }
        }
    }

    /// <summary>
    ///     Test that --log reports an InvalidOperationException when the folder of the log file cannot be created.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException()
    {
        // Arrange: a file that stands where the folder of the log file must be
        var blockingFile = Path.Combine(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            // Act & Assert: the usual log-open error is reported
            var exception = Assert.Throws<InvalidOperationException>(() =>
                Context.Create(["--log", Path.Combine(blockingFile, "output.log")]));
            Assert.StartsWith("Failed to open log file", exception.Message);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that the error for a log file that cannot be opened escapes the control characters of the path and
    ///     bounds its length, so a path that comes from the command line cannot forge a line or flood the output.
    /// </summary>
    [Fact]
    public void Context_Create_LogFileCannotBeOpened_EscapesAndBoundsPath()
    {
        // Arrange: a path below a file, with a control character, a bidirectional control, and a very long name
        var blockingFile = Path.Combine(Path.GetTempPath(), $"context_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            var logPath = Path.Combine(blockingFile, "\u0001\u202E" + new string('l', 600), "output.log");

            // Act
            var exception = Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", logPath]));

            // Assert: the path is escaped and cut at the path bound
            var message = exception.Message;
            Assert.StartsWith("Failed to open log file '", message, StringComparison.Ordinal);
            Assert.DoesNotContain('\u0001', message);
            Assert.DoesNotContain('\u202E', message);
            Assert.DoesNotContain('\n', message);
            Assert.DoesNotContain(new string('l', 600), message, StringComparison.Ordinal);
            Assert.Contains("...'", message, StringComparison.Ordinal);
            Assert.True(
                message.Length <= "Failed to open log file ''".Length + MessageText.MaxPathLength + 3 + 2 + MessageText.MaxTextLength + 3,
                $"message length {message.Length}");
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that an unexpected error is counted, recorded with the other error messages, and sets the exit code,
    ///     and that it follows the log file like any error.
    /// </summary>
    [Fact]
    public void Context_WriteUnexpectedError_CountsRecordsAndSetsExitCode()
    {
        // Arrange: a silent context with a log file, used through the interface that declares the member
        using var scratch = ScratchDirectory.Create();
        var logFile = Path.Combine(scratch.Path, "output.log");
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            IContext reporter = context;

            // Act
            reporter.WriteUnexpectedError("unexpected failure");

            // Assert: counted, recorded in order with the other errors, and failing the run
            Assert.Equal(1, context.ErrorCount);
            Assert.Equal("unexpected failure", Assert.Single(context.ErrorMessages));
            Assert.Equal(1, context.ExitCode);
            Assert.Empty(context.OutputLines);
        }

        // Assert: the log carries the line
        Assert.Contains("unexpected failure", File.ReadAllText(logFile), StringComparison.Ordinal);
    }
    /// <summary>
    ///     Test that --log replaces the log from an earlier run when the log is opened, instead of appending.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_ExistingLog_IsReplacedNotAppended()
    {
        // Arrange: a log from an earlier run
        using var scratch = ScratchDirectory.Create();
        var logFile = scratch.WriteText("output.log", "previous run" + Environment.NewLine);

        // Act: open the log, write one message, and close it
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            context.WriteLine("this run");
        }

        // Assert: only this run's message is in the log
        Assert.Equal("this run" + Environment.NewLine, File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that a message is in the log file as soon as it is written, before the context is disposed,
    ///     so the log survives a run that ends without disposing it.
    /// </summary>
    [Fact]
    public void Context_WriteLine_LogFlag_MessageIsInFileBeforeDispose()
    {
        // Arrange: an open log
        using var scratch = ScratchDirectory.Create();
        var logFile = Path.Combine(scratch.Path, "output.log");
        using var context = Context.Create(["--silent", "--log", logFile]);

        // Act: write a message and read the log with a reader that shares read, write, and delete access
        context.WriteLine("flushed message");
        using var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var content = reader.ReadToEnd();

        // Assert: the message was already written
        Assert.Contains("flushed message", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that --log replaces a hard link at the log path as a name, so the other name of the linked
    ///     file keeps its content.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_HardLinkAtPath_ReplacesLinkNotTarget()
    {
        // Arrange: output.log is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original content");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "output.log", "original.txt", out var link, out var reason);
        Assert.True(created, reason);

        // Act
        using (var context = Context.Create(["--silent", "--log", link]))
        {
            context.WriteLine("this run");
        }

        // Assert: the link name holds the log; the linked file was not written through
        Assert.Contains("this run", File.ReadAllText(link), StringComparison.Ordinal);
        Assert.Equal("original content", File.ReadAllText(original));
    }
}
