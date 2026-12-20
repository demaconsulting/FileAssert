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

namespace DemaConsulting.FileAssert.SelfTest;

/// <summary>
///     Provides the self-validation test for the failure header and the description of a test.
/// </summary>
/// <remarks>
///     A failed test is introduced by one header line that carries its description when it has one. The test
///     expects the failing runs to exit with code 1 and to write the header, and the passing run to write none.
/// </remarks>
internal static partial class Validation
{
    /// <summary>
    ///     Runs a test that a failed test reports a failure header, with its description when it has one.
    /// </summary>
    /// <remarks>
    ///     Verifies that a failing test with a description is introduced by
    ///     <c>Test '{name}' failed - description: {description}</c>, that a failing test without one is introduced
    ///     by <c>Test '{name}' failed</c> alone, and that a passing test writes no header.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunTestDescriptionTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_TestDescription", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var describedFailing = tempDir.GetFilePath("described-failing.yaml");
            var plainFailing = tempDir.GetFilePath("plain-failing.yaml");
            var passing = tempDir.GetFilePath("passing.yaml");

            // A described test whose check fails, a test without a description whose check fails, and a passing described test
            File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
            File.WriteAllText(describedFailing,
                """
                tests:
                  - name: FileAssert_TestDescription_Described
                    description: The present file is at least 1000 bytes
                    files:
                      - pattern: "present.txt"
                        min-size: 1000
                """);
            File.WriteAllText(plainFailing,
                """
                tests:
                  - name: FileAssert_TestDescription_Plain
                    files:
                      - pattern: "present.txt"
                        min-size: 1000
                """);
            File.WriteAllText(passing,
                """
                tests:
                  - name: FileAssert_TestDescription_Passing
                    description: The present file exists
                    files:
                      - pattern: "present.txt"
                        count: 1
                """);

            // Each failing run must start its failure with the header; the passing run must write none
            return RunExpectingFailure(
                       ["--config", describedFailing],
                       "Test 'FileAssert_TestDescription_Described' failed - description: " +
                       "The present file is at least 1000 bytes",
                       "Failing test with a description")
                   ?? RunExpectingFailure(
                       ["--config", plainFailing],
                       $"Test 'FileAssert_TestDescription_Plain' failed{Environment.NewLine}",
                       "Failing test without a description")
                   ?? RunExpectingNoHeader(passing, "Passing test");
        });
    }

    /// <summary>
    ///     Runs the program on a configuration whose tests pass and checks that no failure header is written.
    /// </summary>
    /// <param name="configFile">The configuration file whose tests pass.</param>
    /// <param name="scenario">A description of the scenario, used to prefix a failure message.</param>
    /// <returns><c>null</c> when the run passed without a header; otherwise a description of what went wrong.</returns>
    private static string? RunExpectingNoHeader(string configFile, string scenario)
    {
        // A passing run exits with code 0 and never mentions a failed test
        var (exitCode, text) = RunCapturing(["--config", configFile]);
        if (exitCode != 0)
        {
            return $"{scenario}: expected exit code 0 but got {exitCode}";
        }

        return text.Contains("failed", StringComparison.Ordinal)
            ? $"{scenario}: output contained a failure header"
            : null;
    }
}
