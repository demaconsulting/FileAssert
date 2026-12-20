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

using System.Text.Json.Serialization;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.TestResults.IO;
using SharpYaml;

namespace DemaConsulting.FileAssert.Configuration;

/// <summary>
///     Top-level configuration that loads a YAML file and runs its defined tests.
/// </summary>
internal sealed class FileAssertConfig
{
    /// <summary>
    ///     Tool name used consistently in results serialization.
    /// </summary>
    private const string ToolName = "FileAssert";

    /// <summary>
    ///     Path to the configuration file, used to compute the base directory for file patterns.
    /// </summary>
    private readonly string _configPath;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertConfig"/> class.
    /// </summary>
    /// <param name="configPath">Path to the configuration file.</param>
    /// <param name="tests">The tests loaded from the configuration.</param>
    private FileAssertConfig(string configPath, IReadOnlyList<FileAssertTest> tests)
    {
        // Store the config path so the base directory can be computed at run time
        _configPath = configPath;
        Tests = tests;
    }

    /// <summary>
    ///     Gets the list of tests defined in this configuration.
    /// </summary>
    internal IReadOnlyList<FileAssertTest> Tests { get; }

    /// <summary>
    ///     Reads and parses a YAML configuration file, returning a populated <see cref="FileAssertConfig"/>.
    /// </summary>
    /// <remarks>
    ///     The checks run in a fixed order, which is the documented precedence: first the YAML is parsed and
    ///     checked for unknown keys and for empty sections, keys, and list items
    ///     (<see cref="FileAssertConfigSchema.Validate"/>), then it is deserialized, then the structure is
    ///     checked (at least one test, each test with a file entry). Every schema problem is therefore reported,
    ///     in document order, before a missing or empty <c>tests</c> or <c>files</c> list, which keep their own
    ///     messages.
    /// </remarks>
    /// <param name="path">Path to the YAML configuration file to load.</param>
    /// <returns>A new <see cref="FileAssertConfig"/> instance with all tests created.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="FileNotFoundException">Thrown when the specified configuration file does not exist.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the file contains an unknown key or an empty section, key, or list item (the message
    ///     lists every such problem, up to <see cref="FileAssertConfigSchema.MaxReportedErrors"/>, one per line with
    ///     its path, line, and column), defines no test (no <c>tests</c> key, an empty list, or an
    ///     empty file), or a test is invalid, for example because it declares no entry under <c>files:</c>.
    /// </exception>
    /// <exception cref="SharpYaml.YamlException">
    ///     Thrown when the file is not valid YAML, is more than one document, repeats a key, is nested too deeply,
    ///     or a value has the wrong type (for example <c>yes</c> for a boolean; YAML 1.2 does not read it as one).
    /// </exception>
    internal static FileAssertConfig ReadFromFile(string path)
    {
        // Validate that a path was provided
        ArgumentNullException.ThrowIfNull(path);

        // Ensure the configuration file exists before attempting to read it
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Configuration file not found: {MessageText.Sanitize(path, MessageText.MaxPathLength)}", path);
        }

        // Read the full YAML text from the configuration file and parse it
        return Parse(File.ReadAllText(path), path);
    }

    /// <summary>
    ///     Parses the text of a YAML configuration, returning a populated <see cref="FileAssertConfig"/>.
    /// </summary>
    /// <remarks>
    ///     This is the load path of <see cref="ReadFromFile"/> after the file is read, with the same checks in the
    ///     same fixed order (schema validation, strict deserialization, structure), so a configuration is accepted
    ///     or rejected in exactly the same way from memory as from a file. It touches no file and no folder, which
    ///     lets the fuzz harness drive the real load path with in-memory text.
    /// </remarks>
    /// <param name="text">The YAML text of the configuration.</param>
    /// <param name="path">
    ///     The path of the configuration file, used to compute the base directory of the file patterns when the
    ///     tests run. It is not read.
    /// </param>
    /// <param name="limits">
    ///     The fixed limits applied to every file the tests check, or null for <see cref="InputLimits.Default"/>.
    ///     Production code never passes a value; it exists so that tests can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertConfig"/> instance with all tests created.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the text contains an unknown key or an empty section, key, or list item, defines no test, or a
    ///     test is invalid (see <see cref="ReadFromFile"/>).
    /// </exception>
    /// <exception cref="SharpYaml.YamlException">
    ///     Thrown when the text is not valid YAML, is more than one document, repeats a key, is nested too deeply,
    ///     or a value has the wrong type.
    /// </exception>
    internal static FileAssertConfig Parse(string text, string path, InputLimits? limits = null)
    {
        // Validate that the text and the path were provided
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(path);

        // Load the text into the data transfer object hierarchy through the one safe path
        var data = LoadData(text);

        // Convert the raw data objects into fully-validated domain objects; a configuration that
        // defines no test would run nothing and pass, so it is rejected
        if (data.Tests is not { Count: > 0 })
        {
            throw new InvalidOperationException("Configuration must specify at least one test under 'tests:'");
        }

        var tests = data.Tests
            .Select(test => FileAssertTest.Create(test, limits))
            .ToList();

        // Return the configuration bound to its file path for base directory resolution
        return new FileAssertConfig(path, tests.AsReadOnly());
    }

    /// <summary>
    ///     Loads the text of a configuration into the data transfer objects, the one safe path for every load.
    /// </summary>
    /// <remarks>
    ///     The text is first loaded by <see cref="FileAssertConfigSchema.Validate"/>, which applies every rule of
    ///     <see cref="YamlLoader"/> (the whole stream is parsed, a second document, a repeated key, and excessive
    ///     nesting or alias expansion are refused) and reports every unknown key and empty section with its location.
    ///     Only then is it deserialized with the options of <see cref="YamlLoader.CreateOptions"/> (YAML 1.2 Core
    ///     schema, the fixed limits) and an unmapped key is an error, never ignored. The deserializer is private to
    ///     this method, so no caller can reach it without the checks that run first. The structure checks (at least
    ///     one test, each test valid) are not part of this method; <see cref="Parse"/> makes them.
    /// </remarks>
    /// <param name="text">The YAML text of the configuration.</param>
    /// <returns>The data; an empty document gives an empty <see cref="FileAssertConfigData"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the text contains an unknown key or an empty section, key, or list item (the message lists
    ///     every problem, see <see cref="ReadFromFile"/>).
    /// </exception>
    /// <exception cref="SharpYaml.YamlException">
    ///     Thrown when the text is not valid YAML (in any document), is more than one document, repeats a key, is
    ///     nested too deeply, or a value has the wrong type; the exception carries the position.
    /// </exception>
    internal static FileAssertConfigData LoadData(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Reject any key that is not part of the schema, and any section written with nothing in it, before
        // anything else is judged, so that a misspelled key is reported as such (for example 'teests')
        // rather than as a missing 'tests'
        FileAssertConfigSchema.Validate(text);

        // Deserialize the YAML with the strict options; the text has passed every rule of the loader
        return Deserialize(text) ?? new FileAssertConfigData();
    }

    /// <summary>
    ///     Deserializes text that <see cref="FileAssertConfigSchema.Validate"/> has accepted.
    /// </summary>
    /// <param name="text">The validated YAML text of the configuration.</param>
    /// <returns>The data, or null for an empty document.</returns>
    private static FileAssertConfigData? Deserialize(string text) =>
        YamlSerializer.Deserialize<FileAssertConfigData>(
            text, YamlLoader.CreateOptions(JsonUnmappedMemberHandling.Disallow));

    /// <summary>
    ///     Runs all tests that match the provided filters, reporting results via the context.
    /// </summary>
    /// <remarks>
    ///     Every filter that selects no test (by name or tag) is reported as
    ///     <c>Error: no test matches '{filter}'</c> (the filter comes from the command line, so it is escaped and bounded by
    ///     <see cref="MessageText.Sanitize"/>; matching uses the full value), so a misspelled filter is not silently ignored even
    ///     when other filters select tests. The tests that the other filters select still run, and the
    ///     results file is still written.
    /// </remarks>
    /// <param name="context">The context used for reporting errors and output.</param>
    /// <param name="filters">
    ///     Names or tags used to select which tests to run.
    ///     An empty collection runs all tests.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="filters"/> is null.</exception>
    internal void Run(Context context, IEnumerable<string> filters)
    {
        // Validate required parameters before executing any tests
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(filters);

        // Resolve the base directory from the absolute path of the configuration file
        var basePath = Path.GetDirectoryName(Path.GetFullPath(_configPath))
                       ?? Directory.GetCurrentDirectory();

        // Materialize the filter list to avoid repeated enumeration
        var filterList = filters.ToList();

        // Report each filter that selects no test, so that a misspelled name or tag is an error
        // instead of a run that checks nothing
        foreach (var filter in filterList.Where(f => !Tests.Any(t => t.MatchesFilter([f]))))
        {
            context.WriteError($"Error: no test matches '{MessageText.Sanitize(filter)}'");
        }

        // Create a results collection when results serialization is requested
        DemaConsulting.TestResults.TestResults? testResults = context.ResultsFile != null
            ? new DemaConsulting.TestResults.TestResults { Name = ToolName }
            : null;

        // Execute each test that matches the provided filters
        foreach (var test in Tests.Where(t => t.MatchesFilter(filterList)))
        {
            var startTime = DateTime.UtcNow;
            var errorsBefore = context.ErrorCount;
            var errorMessagesBefore = context.ErrorMessages.Count;
            var outputLinesBefore = context.OutputLines.Count;

            test.Run(context, basePath);

            // Record the per-test outcome when results serialization is active
            testResults?.Results.Add(CreateResult(
                context,
                test.Name,
                DateTime.UtcNow - startTime,
                errorsBefore,
                errorMessagesBefore,
                outputLinesBefore));
        }

        // Write the results file after all tests have completed
        if (testResults != null)
        {
            WriteResultsFile(context, testResults);
        }
    }

    /// <summary>
    ///     Creates the result of one test from what the context recorded while the test ran.
    /// </summary>
    /// <param name="context">The context that recorded the errors and output.</param>
    /// <param name="name">The name of the test.</param>
    /// <param name="duration">How long the test ran.</param>
    /// <param name="errorsBefore">The <see cref="Context.ErrorCount"/> before the test ran.</param>
    /// <param name="errorMessagesBefore">The number of <see cref="Context.ErrorMessages"/> before the test ran.</param>
    /// <param name="outputLinesBefore">The number of <see cref="Context.OutputLines"/> before the test ran.</param>
    /// <returns>
    ///     A result that is failed when an error was recorded, with the error messages joined as its message and the
    ///     output lines joined as its standard output; each is empty when the test recorded none. The message of a
    ///     failed test begins with the failure header (<c>Test '{name}' failed</c>, followed by
    ///     <c> - description: {description}</c> when the test has a description), because the header is recorded with
    ///     the error messages; a passing test has no header, so its message stays empty.
    /// </returns>
    internal static DemaConsulting.TestResults.TestResult CreateResult(
        Context context,
        string name,
        TimeSpan duration,
        int errorsBefore,
        int errorMessagesBefore,
        int outputLinesBefore)
    {
        return new DemaConsulting.TestResults.TestResult
        {
            Name = name,
            ClassName = ToolName,
            CodeBase = ToolName,
            Outcome = context.ErrorCount > errorsBefore
                ? DemaConsulting.TestResults.TestOutcome.Failed
                : DemaConsulting.TestResults.TestOutcome.Passed,
            Duration = duration,
            ErrorMessage = string.Join(Environment.NewLine, context.ErrorMessages.Skip(errorMessagesBefore)),
            SystemOutput = string.Join(Environment.NewLine, context.OutputLines.Skip(outputLinesBefore))
        };
    }

    /// <summary>
    ///     Writes test results to a file in TRX or JUnit format.
    /// </summary>
    /// <param name="context">The context for output and error reporting.</param>
    /// <param name="testResults">The collected test results to serialize.</param>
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
}
