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
using DemaConsulting.FileAssert.SelfTest;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Tests.SelfTest;

/// <summary>
///     Unit tests for the Validation class.
/// </summary>
[Collection("Sequential")]
public class ValidationTests
{
    /// <summary>
    ///     Test that Run throws ArgumentNullException when context is null.
    /// </summary>
    [Fact]
    public void Validation_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange
        // No setup required — null is the input under test.

        // Act & Assert
        // Proves that Run guards against null context with ArgumentNullException.
        Assert.Throws<ArgumentNullException>(() => Validation.Run(null!));
    }

    /// <summary>
    ///     Test that Run prints a summary containing total, passed, and failed counts.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_PrintsSummary()
    {
        // Arrange
        // A unique log file path is used to capture output from the silent context.
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act
                Validation.Run(context);
            }

            // Assert
            // Proves that Run writes the three expected summary lines to the output.
            // The context is disposed above so the log file is fully flushed and closed.
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("Total Tests:", logContent);
            Assert.Contains("Passed:", logContent);
            Assert.Contains("Failed:", logContent);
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
    ///     Test that every row of the validation information table, including the header and separator,
    ///     has the same width.
    /// </summary>
    [Fact]
    public void Validation_Run_InformationTable_AllRowsHaveSameWidth()
    {
        // Arrange: a unique log file path to capture silent context output
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation, which writes the information table
                Validation.Run(context);
            }

            // Assert: the header, separator, and all five value rows have one width
            var rows = File.ReadAllLines(logFile).Where(line => line.StartsWith('|')).ToList();
            Assert.Equal(7, rows.Count);
            Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
            Assert.StartsWith("| Information", rows[0], StringComparison.Ordinal);
            Assert.StartsWith("| :", rows[1], StringComparison.Ordinal);
            Assert.Contains(rows, row => row.StartsWith("| Time Stamp", StringComparison.Ordinal));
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
    ///     Test that Run exits with code zero when all self-validation tests pass.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_ExitCodeIsZero()
    {
        // Arrange
        using var context = Context.Create(["--silent"]);

        // Act
        Validation.Run(context);

        // Assert
        // Proves that a successful validation run leaves the exit code at 0.
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Run writes a valid TRX file when the results path ends with .trx.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_WritesTrxFile()
    {
        // Arrange
        var trxFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.trx");
        try
        {
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act
            Validation.Run(context);

            // Assert
            // Proves that Run creates a TRX-format file at the requested path.
            Assert.True(File.Exists(trxFile));
            var content = File.ReadAllText(trxFile);
            Assert.Contains("<TestRun", content);
        }
        finally
        {
            if (File.Exists(trxFile))
            {
                File.Delete(trxFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run writes the results file into a folder that does not exist yet.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFileInMissingFolder_WritesFile()
    {
        // Arrange: a TRX path below a folder that does not exist
        var rootDir = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}");
        var trxFile = Path.Combine(rootDir, "results", "validation.trx");
        try
        {
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act: run validation with the results file in the missing folder
            Validation.Run(context);

            // Assert: the folder and the TRX file were created, and no error was reported
            Assert.Contains("<TestRun", File.ReadAllText(trxFile));
            Assert.Equal(0, context.ExitCode);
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
    ///     Test that Run replaces a results file at a hard link as a name, so the other name of the linked
    ///     file keeps its content.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFileAtHardLink_ReplacesLinkNotTarget()
    {
        // Arrange: validation.trx is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original content");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "validation.trx", "original.txt", out var link, out var reason);
        Assert.True(created, reason);
        using var context = Context.Create(["--silent", "--results", link]);

        // Act
        Validation.Run(context);

        // Assert: the link name holds the results and the linked file was not written through
        Assert.Equal(0, context.ExitCode);
        Assert.Contains("<TestRun", File.ReadAllText(link));
        Assert.Equal("original content", File.ReadAllText(original));
    }

    /// <summary>
    ///     Test that Run reports an error and sets exit code 1 when the results folder cannot be created.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFolderBlockedByFile_ReportsError()
    {
        // Arrange: a file that stands where the folder of the results file must be, and a log to capture errors
        var blockingFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.txt");
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            var trxFile = Path.Combine(blockingFile, "validation.trx");
            using (var context = Context.Create(["--silent", "--log", logFile, "--results", trxFile]))
            {
                // Act: run validation with the results file below the blocking file
                Validation.Run(context);

                // Assert: the error sets exit code 1
                Assert.Equal(1, context.ExitCode);
            }

            // Assert: the error is reported in the usual form
            Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
        }
        finally
        {
            File.Delete(blockingFile);
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run escapes and bounds the extension of an unsupported results file in the error.
    /// </summary>
    [Fact]
    public void Validation_Run_UnsupportedResultsExtensionWithControlCharacters_IsEscaped()
    {
        // Arrange: a results path whose extension holds a control character, a bidi override and far more
        // characters than the name bound allows
        var resultsPath = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.\u0001\u202E" +
                                                           new string('e', 300));
        try
        {
            using var context = Context.Create(["--silent", "--results", resultsPath]);

            // Act
            Validation.Run(context);

            // Assert: one error line names the extension escaped and cut at the name bound
            var message = Assert.Single(context.ErrorMessages, m => m.Contains("Unsupported results file format"));
            Assert.Contains("\\u0001\\u202E", message);
            Assert.DoesNotContain('\u0001', message);
            Assert.DoesNotContain('\u202E', message);
            Assert.Contains("...", message);
            Assert.True(message.Length < 200, $"message length {message.Length}");
        }
        finally
        {
            if (File.Exists(resultsPath))
            {
                File.Delete(resultsPath);
            }
        }
    }

    /// <summary>
    ///     Test that Run bounds the text of a results write failure that embeds a very long path.
    /// </summary>
    [Fact]
    public void Validation_Run_ResultsWriteFailure_IsBounded()
    {
        // Arrange: a results path below a file, with a very long folder name
        var blockingFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");
        try
        {
            var trxFile = Path.Combine(blockingFile, new string('d', 700), "validation.trx");
            using var context = Context.Create(["--silent", "--results", trxFile]);

            // Act
            Validation.Run(context);

            // Assert: the failure is one line whose exception text stays within the path bound
            Assert.Equal(1, context.ExitCode);
            const string prefix = "Error: Failed to write results file: ";
            var message = Assert.Single(context.ErrorMessages, m => m.StartsWith(prefix, StringComparison.Ordinal));
            Assert.DoesNotContain('\n', message);
            Assert.True(message.Length <= prefix.Length + MessageText.MaxPathLength + 3, $"length {message.Length}");
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that Run writes a valid JUnit XML file when the results path ends with .xml.
    /// </summary>
    [Fact]
    public void Validation_Run_WithXmlResultsFile_WritesXmlFile()
    {
        // Arrange
        var xmlFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.xml");
        try
        {
            using var context = Context.Create(["--silent", "--results", xmlFile]);

            // Act
            Validation.Run(context);

            // Assert
            // Proves that Run creates a JUnit-format XML file at the requested path.
            Assert.True(File.Exists(xmlFile));
            var content = File.ReadAllText(xmlFile);
            Assert.Contains("<testsuites", content);
        }
        finally
        {
            if (File.Exists(xmlFile))
            {
                File.Delete(xmlFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run does not write a results file when the extension is unsupported.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile()
    {
        // Arrange
        var jsonFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.json");
        try
        {
            using var context = Context.Create(["--silent", "--results", jsonFile]);

            // Act
            Validation.Run(context);

            // Assert
            // Proves that Run does not create a file for unsupported formats.
            Assert.False(File.Exists(jsonFile));
        }
        finally
        {
            if (File.Exists(jsonFile))
            {
                File.Delete(jsonFile);
            }
        }
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Results result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertResults()
    {
        // Act & Assert
        // Proves that the FileAssert_Results self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Results - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_File result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertFile()
    {
        // Act & Assert
        // Proves that the FileAssert_File self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_File - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Text result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertText()
    {
        // Act & Assert
        // Proves that the FileAssert_Text self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Text - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Html result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertHtml()
    {
        // Act & Assert
        // Proves that the FileAssert_Html self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Html - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Xml result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertXml()
    {
        // Act & Assert
        // Proves that the FileAssert_Xml self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Xml - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Yaml result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertYaml()
    {
        // Act & Assert
        // Proves that the FileAssert_Yaml self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Yaml - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Json result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertJson()
    {
        // Act & Assert
        // Proves that the FileAssert_Json self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Json - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Pdf result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertPdf()
    {
        // Act & Assert
        // Proves that the FileAssert_Pdf self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Pdf - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_Zip result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertZip()
    {
        // Act & Assert
        // Proves that the FileAssert_Zip self-validation test is executed and passes.
        AssertLogContains("✓ FileAssert_Zip - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_NoMatchingFiles result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertNoMatchingFiles()
    {
        // Act & Assert
        // Proves that a pattern matching no file is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_NoMatchingFiles - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_EmptySuite result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertEmptySuite()
    {
        // Act & Assert
        // Proves that an empty test suite is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_EmptySuite - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_NoMatchingTest result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertNoMatchingTest()
    {
        // Act & Assert
        // Proves that a filter selecting no test is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_NoMatchingTest - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_MissingConfig result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertMissingConfig()
    {
        // Act & Assert
        // Proves that a missing default configuration file is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_MissingConfig - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_UnknownKey result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertUnknownKey()
    {
        // Act & Assert
        // Proves that an unknown configuration key is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_UnknownKey - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_MultiKeyRule result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertMultiKeyRule()
    {
        // Act & Assert
        // Proves that a text rule with more than one key is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_MultiKeyRule - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_EmptySection result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertEmptySection()
    {
        // Act & Assert
        // Proves that a section written with nothing in it is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_EmptySection - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_TestDescription result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertTestDescription()
    {
        // Act & Assert
        // Proves that a failed test reports its failure header, with the description when it has one, and a
        // passing test reports none.
        AssertLogContains("✓ FileAssert_TestDescription - Passed");
    }

    /// <summary>
    ///     Test that Run logs a passing FileAssert_NoMatchingQuery result.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_LogContainsFileAssertNoMatchingQuery()
    {
        // Act & Assert
        // Proves that a query that matches nothing is verified to be reported as an error.
        AssertLogContains("✓ FileAssert_NoMatchingQuery - Passed");
    }

    /// <summary>
    ///     Test that Run uses the specified depth for the markdown heading.
    /// </summary>
    [Fact]
    public void Validation_Run_WithDepth_UsesSpecifiedHeadingDepth()
    {
        // Arrange
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile, "--depth", "3"]))
            {
                // Act
                Validation.Run(context);
            }

            // Assert
            var logContent = File.ReadAllText(logFile);
            Assert.Contains("### DEMA Consulting FileAssert", logContent);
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
    ///     Runs <see cref="Validation.Run"/> with a silent context backed by a temporary log file,
    ///     then asserts that <paramref name="expectedText"/> appears in the log.
    /// </summary>
    /// <param name="expectedText">The text that must appear in the log output.</param>
    private static void AssertLogContains(string expectedText)
    {
        // Arrange
        // A unique log file path is used to capture output from the silent context.
        var logFile = Path.Combine(Path.GetTempPath(), $"validation_test_{Guid.NewGuid()}.log");
        try
        {
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act
                Validation.Run(context);
            }

            // Assert
            var logContent = File.ReadAllText(logFile);
            Assert.Contains(expectedText, logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }
}
