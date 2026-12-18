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
///     Provides the self-validation tests for runs that must fail because nothing was checked.
/// </summary>
/// <remarks>
///     Unlike the other self-validation tests, which exercise a success path, each test here
///     expects the run to fail with exit code 1 and to say why.
/// </remarks>
internal static partial class Validation
{
    /// <summary>
    ///     Runs a test that a file pattern matching no file is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Verifies that a top-level pattern and a pattern inside a zip archive fail when they match
    ///     nothing and declare no count constraint, and that an explicit <c>count: 0</c> still passes.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunNoMatchingFilesTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_NoMatchingFiles", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var configFile = tempDir.GetFilePath("no-match.yaml");
            var zeroFile = tempDir.GetFilePath("count-zero.yaml");
            var zipConfigFile = tempDir.GetFilePath("zip-no-match.yaml");

            // Create a zip archive whose only entry is not the one the zip test asks for
            using (var zip = System.IO.Compression.ZipFile.Open(
                       tempDir.GetFilePath("test.zip"), System.IO.Compression.ZipArchiveMode.Create))
            {
                zip.CreateEntry("present.txt");
            }

            // A pattern with no count constraint that matches nothing
            File.WriteAllText(configFile,
                """
                tests:
                  - name: FileAssert_NoMatchingFiles
                    files:
                      - pattern: "nomatch/*.xyz"
                """);

            // The same pattern with an explicit count of zero, which states the emptiness is intended
            File.WriteAllText(zeroFile,
                """
                tests:
                  - name: FileAssert_NoMatchingFiles
                    files:
                      - pattern: "nomatch/*.xyz"
                        count: 0
                """);

            // A zip entry pattern with no count constraint that matches nothing inside the archive
            File.WriteAllText(zipConfigFile,
                """
                tests:
                  - name: FileAssert_NoMatchingFiles
                    files:
                      - pattern: "*.zip"
                        count: 1
                        zip:
                          files:
                            - pattern: "missing.txt"
                """);

            // The unconstrained patterns must fail and name what matched nothing
            var topLevel = RunExpectingFailure(
                ["--config", configFile], "matched no files", "Pattern matching no file");
            if (topLevel != null)
            {
                return topLevel;
            }

            var zipEntry = RunExpectingFailure(
                ["--config", zipConfigFile], "matched no files in", "Zip entry pattern matching no file");
            if (zipEntry != null)
            {
                return zipEntry;
            }

            // The explicit count: 0 must still pass
            var (exitCode, _) = RunCapturing(["--config", zeroFile]);
            return exitCode == 0 ? null : $"Pattern with count: 0 exited with code {exitCode}";
        });
    }

    /// <summary>
    ///     Runs a test that a query matching nothing is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Verifies that an XML query that declares none of <c>count</c>, <c>min</c>, and <c>max</c> and
    ///     matches nothing fails with a message that names the query, and that an explicit <c>count: 0</c>
    ///     still passes.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunNoMatchingQueryTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_NoMatchingQuery", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var configFile = tempDir.GetFilePath("no-match-query.yaml");
            var zeroFile = tempDir.GetFilePath("count-zero-query.yaml");

            // A document that holds no 'missing' element
            File.WriteAllText(tempDir.GetFilePath("present.xml"), "<root/>");

            // A query with no count, min, or max that matches nothing
            File.WriteAllText(configFile,
                """
                tests:
                  - name: FileAssert_NoMatchingQuery
                    files:
                      - pattern: "present.xml"
                        count: 1
                        xml:
                          - query: "//missing"
                """);

            // The same query with an explicit count of zero, which states the emptiness is intended
            File.WriteAllText(zeroFile,
                """
                tests:
                  - name: FileAssert_NoMatchingQuery
                    files:
                      - pattern: "present.xml"
                        count: 1
                        xml:
                          - query: "//missing"
                            count: 0
                """);

            // The unconstrained query must fail and name what matched nothing
            var unconstrained = RunExpectingFailure(
                ["--config", configFile], "query '//missing' matched nothing", "Query matching nothing");
            if (unconstrained != null)
            {
                return unconstrained;
            }

            // The explicit count: 0 must still pass
            var (exitCode, _) = RunCapturing(["--config", zeroFile]);
            return exitCode == 0 ? null : $"Query with count: 0 exited with code {exitCode}";
        });
    }
    /// <summary>
    ///     Runs a test that a configuration with nothing to run is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Verifies that an empty <c>tests</c> list, a test with no <c>files</c>, and a file with
    ///     no <c>tests</c> key are each rejected.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunEmptySuiteTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_EmptySuite", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var emptyTests = tempDir.GetFilePath("empty-tests.yaml");
            var noFiles = tempDir.GetFilePath("no-files.yaml");
            var noTestsKey = tempDir.GetFilePath("no-tests-key.yaml");

            // An empty list of tests
            File.WriteAllText(emptyTests, "tests: []");

            // A test that declares no files
            File.WriteAllText(noFiles,
                """
                tests:
                  - name: FileAssert_EmptySuite
                """);

            // An empty mapping has no tests key; any other key would be reported as an unknown key instead
            File.WriteAllText(noTestsKey, "{}");

            // Each configuration must fail and say that something is required
            return RunExpectingFailure(["--config", emptyTests], "at least one", "Empty tests list")
                   ?? RunExpectingFailure(["--config", noFiles], "at least one", "Test without files")
                   ?? RunExpectingFailure(["--config", noTestsKey], "at least one", "File without a tests key");
        });
    }

    /// <summary>
    ///     Runs a test that a filter selecting no test is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Verifies that a name or tag filter that matches no test fails with a message that names the filter.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunNoMatchingTestTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_NoMatchingTest", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var configFile = tempDir.GetFilePath(".fileassert.yaml");

            // Create a file that satisfies the one test, so only the filter can make the run fail
            File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
            File.WriteAllText(configFile,
                """
                tests:
                  - name: FileAssert_NoMatchingTest
                    files:
                      - pattern: "present.txt"
                        count: 1
                """);

            // A filter that names no test must fail and name the filter
            return RunExpectingFailure(
                ["--config", configFile, "nonexistent"], "no test matches 'nonexistent'", "Filter selecting no test");
        });
    }

    /// <summary>
    ///     Runs a test that a missing default configuration file is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Runs in an empty temporary directory with no <c>--config</c> argument so that the default
    ///     <c>.fileassert.yaml</c> does not exist. The current directory is process-wide state, so it is
    ///     restored before the temporary directory is removed.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunMissingConfigTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_MissingConfig", () =>
        {
            using var tempDir = new TemporaryDirectory();

            // Run from an empty directory so the default configuration file cannot be found
            var originalDirectory = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(tempDir.DirectoryPath);
            try
            {
                return RunExpectingFailure([], "No configuration file found", "Missing default configuration");
            }
            finally
            {
                Directory.SetCurrentDirectory(originalDirectory);
            }
        });
    }
}
