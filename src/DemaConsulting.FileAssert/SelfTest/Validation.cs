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

using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.TestResults.IO;

namespace DemaConsulting.FileAssert.SelfTest;

/// <summary>
///     Provides self-validation functionality for FileAssert.
/// </summary>
internal static partial class Validation
{
    /// <summary>
    ///     Runs self-validation tests and optionally writes results to a file.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    public static void Run(Context context)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(context);

        // Print validation header
        PrintValidationHeader(context);

        // Create test results collection
        var testResults = new DemaConsulting.TestResults.TestResults
        {
            Name = "FileAssert Self-Validation"
        };

        // Run core functionality tests
        RunVersionTest(context, testResults);
        RunHelpTest(context, testResults);
        RunResultsTest(context, testResults);

        // Run per-assertion-type tests
        RunFileTest(context, testResults);
        RunTextTest(context, testResults);
        RunHtmlTest(context, testResults);
        RunXmlTest(context, testResults);
        RunYamlTest(context, testResults);
        RunJsonTest(context, testResults);
        RunPdfTest(context, testResults);
        RunZipTest(context, testResults);

        // Run the tests for runs that must fail because nothing was checked
        RunNoMatchingFilesTest(context, testResults);
        RunNoMatchingQueryTest(context, testResults);
        RunEmptySuiteTest(context, testResults);
        RunNoMatchingTestTest(context, testResults);
        RunMissingConfigTest(context, testResults);

        // Run the tests for configuration that must be rejected instead of being ignored
        RunUnknownKeyTest(context, testResults);
        RunMultiKeyRuleTest(context, testResults);
        RunEmptySectionTest(context, testResults);

        // Run the test for the failure header and the description of a test
        RunTestDescriptionTest(context, testResults);

        // Calculate totals
        var totalTests = testResults.Results.Count;
        var passedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Passed);
        var failedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Failed);

        // Print summary
        context.WriteLine("");
        context.WriteLine($"Total Tests: {totalTests}");
        context.WriteLine($"Passed: {passedTests}");
        if (failedTests > 0)
        {
            context.WriteError($"Failed: {failedTests}");
        }
        else
        {
            context.WriteLine($"Failed: {failedTests}");
        }

        // Write results file if requested
        if (context.ResultsFile != null)
        {
            WriteResultsFile(context, testResults);
        }
    }

    /// <summary>
    ///     Minimum width of the value column of the validation information table.
    /// </summary>
    /// <remarks>
    ///     Typical values fit in 50 characters; a longer value widens the whole column so every row
    ///     of the table keeps the same width.
    /// </remarks>
    private const int MinimumValueWidth = 50;

    /// <summary>
    ///     Prints the validation header with system information.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintValidationHeader(Context context)
    {
        var heading = new string('#', context.Depth);
        context.WriteLine($"{heading} DEMA Consulting FileAssert");
        context.WriteLine("");

        // Collect the rows first so both columns can be as wide as their longest entry
        const string NameHeader = "Information";
        const string ValueHeader = "Value";
        (string Name, string Value)[] rows =
        [
            ("Tool Version", Program.Version),
            ("Machine Name", Environment.MachineName),
            ("OS Version", RuntimeInformation.OSDescription),
            ("DotNet Runtime", RuntimeInformation.FrameworkDescription),
            ("Time Stamp", $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC")
        ];
        var nameWidth = Math.Max(NameHeader.Length, rows.Max(row => row.Name.Length));
        var valueWidth = Math.Max(MinimumValueWidth, rows.Max(row => row.Value.Length));

        // Write the header, separator, and rows with every cell padded to its column width
        context.WriteLine($"| {NameHeader.PadRight(nameWidth)} | {ValueHeader.PadRight(valueWidth)} |");
        context.WriteLine($"| :{new string('-', nameWidth - 1)} | :{new string('-', valueWidth - 1)} |");
        foreach (var (name, value) in rows)
        {
            context.WriteLine($"| {name.PadRight(nameWidth)} | {value.PadRight(valueWidth)} |");
        }

        context.WriteLine("");
    }

    /// <summary>
    ///     Runs a test for version display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunVersionTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_VersionDisplay", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var logFile = tempDir.GetFilePath("version-test.log");

            // Run the program capturing output to a log file
            int exitCode;
            using (var testContext = Context.Create(["--silent", "--log", logFile, "--version"]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            if (exitCode != 0)
            {
                return $"Program exited with code {exitCode}";
            }

            // Verify version string is present in the log (must match N.N.N semantic version format)
            var logContent = File.ReadAllText(logFile);
            return (!string.IsNullOrWhiteSpace(logContent) && VersionRegex().IsMatch(logContent))
                ? null : "Version string not found in log";
        });
    }

    /// <summary>
    ///     Runs a test for help display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunHelpTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_HelpDisplay", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var logFile = tempDir.GetFilePath("help-test.log");

            // Run the program capturing output to a log file
            int exitCode;
            using (var testContext = Context.Create(["--silent", "--log", logFile, "--help"]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            if (exitCode != 0)
            {
                return $"Program exited with code {exitCode}";
            }

            // Verify expected help headings are present in the log
            var logContent = File.ReadAllText(logFile);
            return (logContent.Contains("Usage:") && logContent.Contains("Options:"))
                ? null : "Help text not found in log";
        });
    }

    /// <summary>
    ///     Runs a test for results generation functionality with both passing and failing tests.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunResultsTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_Results", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var configFile = tempDir.GetFilePath(".fileassert.yaml");
            var resultsFile = tempDir.GetFilePath("results.trx");

            // Create a file that will satisfy the passing test
            File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");

            // Write a config with one passing test (present.txt exists) and one failing test (absent.txt missing)
            File.WriteAllText(configFile,
                """
                tests:
                  - name: FileAssert_Results_Pass
                    files:
                      - pattern: "present.txt"
                        count: 1
                  - name: FileAssert_Results_Fail
                    files:
                      - pattern: "absent.txt"
                        count: 1
                """);

            // Run the program
            int exitCode;
            using (var testContext = Context.Create(["--silent", "--config", configFile, "--results", resultsFile]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            // The failing test must produce a non-zero exit code and the --results flag must have
            // caused a results file to be created
            if (exitCode == 0)
            {
                return "Expected non-zero exit code for failing test configuration";
            }

            return File.Exists(resultsFile) ? null : "Results file was not created";
        });
    }

    /// <summary>
    ///     Runs the program with the given arguments and captures its outcome without a child process.
    /// </summary>
    /// <remarks>
    ///     The run is made with <c>--silent</c> and a log file so that nothing reaches the console. An
    ///     expected failure that escapes <see cref="Program.Run"/> (see <see cref="Program.IsExpectedError"/>)
    ///     is converted the same way <see cref="Program.Main"/> converts it (see <see cref="Program.FormatError"/>):
    ///     exit code 1 and an <c>Error: </c> line for every line of the message, so the self-test sees what a
    ///     user would see.
    /// </remarks>
    /// <param name="args">The command-line arguments, without <c>--silent</c> and <c>--log</c>.</param>
    /// <returns>The exit code and the text that the run wrote (log file content plus any escaped error).</returns>
    private static (int ExitCode, string Text) RunCapturing(string[] args)
    {
        using var logDir = new TemporaryDirectory();
        var logFile = logDir.GetFilePath("run.log");

        // Run the program, mapping an expected failure to exit code 1 and its error line
        var exitCode = 0;
        var thrown = string.Empty;
        try
        {
            using var testContext = Context.Create(["--silent", "--log", logFile, .. args]);
            Program.Run(testContext);
            exitCode = testContext.ExitCode;
        }
        catch (Exception ex) when (Program.IsExpectedError(ex))
        {
            exitCode = 1;
            thrown = $"{Program.FormatError(ex)}{Environment.NewLine}";
        }

        // The context is disposed by now, so the log file is complete and unlocked
        var logText = File.Exists(logFile) ? File.ReadAllText(logFile) : string.Empty;
        return (exitCode, thrown + logText);
    }

    /// <summary>
    ///     Runs the program and checks that it fails with exit code 1 and writes the expected text.
    /// </summary>
    /// <param name="args">The command-line arguments, without <c>--silent</c> and <c>--log</c>.</param>
    /// <param name="expectedText">The text that the run must write.</param>
    /// <param name="scenario">A description of the scenario, used to prefix a failure message.</param>
    /// <returns><c>null</c> when the run failed as expected; otherwise a description of what went wrong.</returns>
    private static string? RunExpectingFailure(string[] args, string expectedText, string scenario)
    {
        // A run that checked nothing must not pass
        var (exitCode, text) = RunCapturing(args);
        if (exitCode != 1)
        {
            return $"{scenario}: expected exit code 1 but got {exitCode}";
        }

        // The failure must say why
        return text.Contains(expectedText, StringComparison.Ordinal)
            ? null
            : $"{scenario}: output did not contain '{expectedText}'";
    }

    /// <summary>
    ///     Runs a single validation test, recording the outcome in the test results collection.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="testName">The name of the test.</param>
    /// <param name="testBody">
    ///     A function that performs the test logic. Returns <c>null</c> on success, or an error
    ///     message string on failure.
    /// </param>
    private static void RunValidationTest(
        Context context,
        DemaConsulting.TestResults.TestResults testResults,
        string testName,
        Func<string?> testBody)
    {
        // Record when the test started so duration can be calculated at the end
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult(testName);

        try
        {
            // Execute the test body and interpret null as success, non-null as failure
            var errorMessage = testBody();
            if (errorMessage == null)
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                context.WriteLine($"✓ {testName} - Passed");
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = errorMessage;
                context.WriteError($"✗ {testName} - Failed: {errorMessage}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting. Resource exhaustion is not
        // recorded as a test failure: it reaches the top-level handler of Program as an unexpected error.
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
            test.ErrorMessage = $"Exception: {ex.Message}";
            context.WriteError($"✗ {testName} - Failed: {ex.Message}");
        }

        test.Duration = DateTime.UtcNow - startTime;
        testResults.Results.Add(test);
    }

    /// <summary>
    ///     Writes test results to a file in TRX or JUnit format.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results to write.</param>
    private static void WriteResultsFile(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        if (context.ResultsFile == null)
        {
            return;
        }

        try
        {
            var extension = Path.GetExtension(context.ResultsFile).ToLowerInvariant();
            string content;

            if (extension == ".trx")
            {
                content = TrxSerializer.Serialize(testResults);
            }
            else if (extension == ".xml")
            {
                // Assume JUnit format for .xml extension
                content = JUnitSerializer.Serialize(testResults);
            }
            else
            {
                // The extension comes from the command line: escape and bound it before echoing it
                var shownExtension = MessageText.Sanitize(extension, MessageText.MaxNameLength);
                context.WriteError(
                    $"Error: Unsupported results file format '{shownExtension}'. Use .trx or .xml extension.");
                return;
            }

            // Write the results file in one step (creating missing folders), so it is never left partial
            PathHelpers.WriteOutputFile(context.ResultsFile, content);
            var shownResultsFile = MessageText.Sanitize(context.ResultsFile, MessageText.MaxPathLength);
            context.WriteLine($"Results written to {shownResultsFile}");
        }
        // Generic catch is justified here as a top-level handler to log file write errors. Expected exceptions
        // include IOException, UnauthorizedAccessException, and the FileScope path exceptions from
        // PathHelpers.WriteOutputFile, which are reported as an error (exit code 1) rather than a crash. Resource
        // exhaustion is not reported here: it reaches the top-level handler of Program as an unexpected error.
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            // The exception text can embed the results path (any length, any characters): escape and bound it
            context.WriteError(
                $"Error: Failed to write results file: {MessageText.Sanitize(ex.Message, MessageText.MaxPathLength)}");
        }
    }

    /// <summary>
    ///     Creates a new test result object with common properties.
    /// </summary>
    /// <param name="testName">The name of the test.</param>
    /// <returns>A new test result object.</returns>
    private static DemaConsulting.TestResults.TestResult CreateTestResult(string testName)
    {
        return new DemaConsulting.TestResults.TestResult
        {
            Name = testName,
            ClassName = "Validation",
            CodeBase = "FileAssert"
        };
    }

    /// <summary>
    ///     Source-generated regex for matching semantic version strings (N.N.N format).
    /// </summary>
    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex VersionRegex();
}
