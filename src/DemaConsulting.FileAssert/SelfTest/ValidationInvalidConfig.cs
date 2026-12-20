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
///     Provides the self-validation tests for configuration that must be rejected instead of ignored.
/// </summary>
/// <remarks>
///     Like the tests for runs that checked nothing, each test here expects the run to fail with exit
///     code 1 and to say why. A configuration key that is ignored would silently drop a check.
/// </remarks>
internal static partial class Validation
{
    /// <summary>
    ///     Runs a test that an unknown configuration key is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Verifies that a misspelled key inside a file entry is reported with its path, its line and column,
    ///     and a suggestion, that a misspelled top-level key is reported as an unknown key rather
    ///     than as a missing <c>tests</c> list, and that a file with several problems reports every one of them
    ///     in document order, a key with no close match with the advice to remove it or turn it into a comment.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunUnknownKeyTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_UnknownKey", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var nestedFile = tempDir.GetFilePath("unknown-key.yaml");
            var topLevelFile = tempDir.GetFilePath("unknown-top-level-key.yaml");
            var severalFile = tempDir.GetFilePath("several-unknown-keys.yaml");

            // A file entry with a misspelled optional key, which would otherwise be dropped silently
            File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
            File.WriteAllText(nestedFile,
                """
                tests:
                  - name: FileAssert_UnknownKey
                    files:
                      - pattern: "present.txt"
                        szie: 1
                """);

            // A misspelled top-level key: the suite is empty too, but the unknown key must be reported first
            File.WriteAllText(topLevelFile,
                """
                teests:
                  - name: FileAssert_UnknownKey
                """);

            // Two unknown keys in one file entry: one with a close match, one without
            File.WriteAllText(severalFile,
                """
                tests:
                  - name: FileAssert_UnknownKey
                    files:
                      - pattern: "present.txt"
                        szie: 1
                        description: "a note"
                """);

            // Each configuration must fail, naming the key, where it is, and the key that was probably meant
            // or what to do with a key that matches nothing
            var closeMatch = "Error: Unknown key 'szie' in tests[0].files[0] (line 5, column 9)" +
                             " - did you mean 'min-size'?";
            var noMatch = "Error: Unknown key 'description' in tests[0].files[0] (line 6, column 9)" +
                          " - remove it or turn it into a comment";
            return RunExpectingFailure(
                       ["--config", nestedFile],
                       "Unknown key 'szie' in tests[0].files[0] (line 5, column 9) - did you mean 'min-size'?",
                       "Unknown key in a file entry")
                   ?? RunExpectingFailure(
                       ["--config", topLevelFile],
                       "Unknown key 'teests' at the top level (line 1, column 1) - did you mean 'tests'?",
                       "Unknown top-level key")
                   ?? RunExpectingFailure(
                       ["--config", severalFile],
                       closeMatch + Environment.NewLine + noMatch,
                       "Several unknown keys");
        });
    }

    /// <summary>
    ///     Runs a test that a text rule with more than one key is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Verifies that a rule item that specifies both <c>contains</c> and <c>matches</c> is rejected with a
    ///     message that names both keys, whichever order they are written in.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunMultiKeyRuleTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_MultiKeyRule", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var containsFirst = tempDir.GetFilePath("contains-first.yaml");
            var matchesFirst = tempDir.GetFilePath("matches-first.yaml");

            // A rule item that states two checks, where only the first would otherwise be kept
            File.WriteAllText(tempDir.GetFilePath("present.txt"), "hello");
            File.WriteAllText(containsFirst,
                """
                tests:
                  - name: FileAssert_MultiKeyRule
                    files:
                      - pattern: "present.txt"
                        count: 1
                        text:
                          - contains: "hello"
                            matches: "qqq"
                """);

            // The same two keys in the other order, which must be rejected the same way
            File.WriteAllText(matchesFirst,
                """
                tests:
                  - name: FileAssert_MultiKeyRule
                    files:
                      - pattern: "present.txt"
                        count: 1
                        text:
                          - matches: "qqq"
                            contains: "hello"
                """);

            // Each configuration must fail and name both keys
            const string Expected = "Rule must specify only one key, but specifies 'contains' and 'matches'";
            return RunExpectingFailure(["--config", containsFirst], Expected, "Rule with contains first")
                   ?? RunExpectingFailure(["--config", matchesFirst], Expected, "Rule with matches first");
        });
    }

    /// <summary>
    ///     Runs a test that a section written with nothing in it is reported as an error.
    /// </summary>
    /// <remarks>
    ///     Verifies that a <c>text</c> key with no value and a <c>pdf</c> section written as <c>{}</c> are
    ///     each rejected with a message that names the section, its path, and its line and column, instead of
    ///     passing without checking anything.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunEmptySectionTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        RunValidationTest(context, testResults, "FileAssert_EmptySection", () =>
        {
            using var tempDir = new TemporaryDirectory();
            var noValueFile = tempDir.GetFilePath("empty-text.yaml");
            var emptyMappingFile = tempDir.GetFilePath("empty-pdf.yaml");

            // A text section with no value, which the deserializer would treat as an absent key
            File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
            File.WriteAllText(noValueFile,
                """
                tests:
                  - name: FileAssert_EmptySection
                    files:
                      - pattern: "present.txt"
                        text:
                """);

            // A pdf section written as an empty mapping
            File.WriteAllText(emptyMappingFile,
                """
                tests:
                  - name: FileAssert_EmptySection
                    files:
                      - pattern: "present.txt"
                        pdf: {}
                """);

            // Each configuration must fail, naming the section and where it is written
            return RunExpectingFailure(
                       ["--config", noValueFile],
                       "Empty section 'text' in tests[0].files[0] (line 5, column 9)",
                       "Text section with no value")
                   ?? RunExpectingFailure(
                       ["--config", emptyMappingFile],
                       "Empty section 'pdf' in tests[0].files[0] (line 5, column 9)",
                       "Pdf section written as an empty mapping");
        });
    }
}
