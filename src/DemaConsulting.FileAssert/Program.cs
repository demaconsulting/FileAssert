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

using System.Reflection;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.SelfTest;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;
using SharpYaml;

namespace DemaConsulting.FileAssert;

/// <summary>
///     Main program entry point for FileAssert.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     Gets the application version string.
    /// </summary>
    /// <remarks>
    ///     Reads the informational version from <see cref="AssemblyInformationalVersionAttribute"/> so
    ///     that CI-injected pre-release labels are preserved. Falls back to the assembly version, then
    ///     to the hard-coded sentinel <c>"0.0.0"</c> if neither attribute is present.
    /// </remarks>
    /// <returns>
    ///     A non-null, non-empty version string; falls back through assembly version then <c>"0.0.0"</c>.
    /// </returns>
    public static string Version
    {
        get
        {
            // Get the assembly containing this program
            var assembly = typeof(Program).Assembly;

            // Try to get version from assembly attributes, fallback to AssemblyVersion, or default to 0.0.0
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? assembly.GetName().Version?.ToString()
                   ?? "0.0.0";
        }
    }

    /// <summary>
    ///     Main entry point for FileAssert.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Exit code: 0 for success, non-zero for failure.</returns>
    /// <remarks>
    ///     <para>
    ///         Declared <c>public</c> so that unit tests can invoke it directly. The <c>help</c> command is
    ///         answered first, by <see cref="HelpCommand"/>, before the command-line options are parsed:
    ///         <c>help</c> is a command and not an option, so <see cref="Context.Create"/> would treat it as a
    ///         test filter. Its exit code is returned as is.
    ///     </para>
    ///     <para>
    ///         Expected failures (see <see cref="IsExpectedError"/>) have their messages written to
    ///         stderr as <c>Error: {message}</c> (with <c>Error: </c> in front of every line of a multi-line message,
    ///         see <see cref="FormatError"/>), and exit code 1 is returned without a stack trace. Any
    ///         other exception is written to stderr as <c>Error: Unexpected error: {Type}: {Message}</c> and
    ///         also returns exit code 1: it is never re-thrown, so a defect cannot crash the process with a
    ///         runtime stack trace and the exit code stays one a caller can test for.
    ///     </para>
    /// </remarks>
    public static int Main(string[] args) => Execute(args, Run);

    /// <summary>
    ///     Runs the program with a delegate that performs the work, containing every exception it throws.
    /// </summary>
    /// <remarks>
    ///     This is the seam behind <see cref="Main"/>: <see cref="Main"/> passes <see cref="Run"/>, and a unit
    ///     test passes a delegate that throws, to prove that no exception reaches the caller. The <c>help</c>
    ///     command is answered first and does not call <paramref name="run"/>.
    /// </remarks>
    /// <param name="args">Command-line arguments.</param>
    /// <param name="run">The delegate that runs the program logic for the context created from the arguments.</param>
    /// <returns>Exit code: 0 for success, 1 for any failure including an unexpected exception.</returns>
    internal static int Execute(string[] args, Action<Context> run)
    {
        try
        {
            // Answer the help command before the options are parsed
            if (HelpCommand.Default.TryRun(args, out var helpExitCode))
            {
                return helpExitCode;
            }

            // Create context from command-line arguments
            using var context = Context.Create(args);

            // Run the program logic
            run(context);

            // Return the exit code from the context
            return context.ExitCode;
        }
        catch (Exception ex) when (IsExpectedError(ex))
        {
            // Print expected failures (bad arguments, file or data problems) and return error code
            Console.Error.WriteLine(FormatError(ex));
            return 1;
        }
        // Generic catch is justified here as the last line of defense of the process: any other exception is a
        // defect, which is reported as an error with its type and message and a failing exit code, instead of
        // crashing the process with a stack trace. It is deliberately not re-thrown.
        catch (Exception ex)
        {
            // The message can quote a file under test, so it is escaped (no forged line) and bounded
            Console.Error.WriteLine($"Error: Unexpected error: {ex.GetType().Name}: {MessageText.Sanitize(ex.Message)}");
            return 1;
        }
    }

    /// <summary>
    ///     Determines whether an exception is an expected failure that is reported as a plain error.
    /// </summary>
    /// <param name="ex">The exception that reached <see cref="Main"/>. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> for argument and operation errors, file-system errors
    ///     (<see cref="IOException"/> and its subclasses, <see cref="UnauthorizedAccessException"/>),
    ///     bad-data errors (<see cref="FormatException"/>, <see cref="InvalidDataException"/>), and the
    ///     parser errors of the configuration and PDF readers (<see cref="YamlException"/>,
    ///     <see cref="PdfException"/>); otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    ///     These failures come from what the user supplied (arguments, files, data), so a one-line
    ///     <c>Error:</c> message and exit code 1 serve the user better than a stack trace and a runtime
    ///     crash code. <see cref="YamlException"/> is raised when the YAML configuration file is not valid
    ///     YAML or does not match the configuration schema. <see cref="PdfException"/> is the base of every
    ///     PDF-specific failure (malformed input, unsupported feature, wrong password) and can be
    ///     raised while the document information or pages of a malformed PDF are read, after the document
    ///     was opened. JSON and XML
    ///     parser errors are reported by the assertions themselves and never reach <see cref="Main"/>, and
    ///     the tool does no network I/O. Stateless and thread-safe.
    /// </remarks>
    internal static bool IsExpectedError(Exception ex) =>
        ex is ArgumentException
            or InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or FormatException
            or InvalidDataException
            or YamlException
            or PdfException;

    /// <summary>
    ///     Describes an expected failure for the <c>Error:</c> line that <see cref="Main"/> prints.
    /// </summary>
    /// <param name="ex">The expected failure (see <see cref="IsExpectedError"/>). Must not be null.</param>
    /// <returns>
    ///     The reason of a <see cref="YamlException"/> (without the position prefix that SharpYaml puts in its
    ///     message), followed by the one-based line and column where the problem starts (from
    ///     <see cref="YamlException.Start"/>, which counts from zero), so the user can find it in the configuration
    ///     file; the message of any other exception. A <see cref="YamlException"/> without a reason is described by
    ///     its message.
    /// </returns>
    /// <remarks>Stateless and thread-safe.</remarks>
    internal static string DescribeError(Exception ex) =>
        ex is YamlException yamlException
            ? YamlLoader.Describe(yamlException)
            : ex.Message;

    /// <summary>
    ///     Formats an expected failure as the text that <see cref="Main"/> prints to stderr.
    /// </summary>
    /// <param name="ex">The expected failure (see <see cref="IsExpectedError"/>). Must not be null.</param>
    /// <returns>
    ///     The description of the failure (see <see cref="DescribeError"/>) with <c>Error: </c> in front of every
    ///     line, so a failure whose message has several lines prints one <c>Error:</c> line for each, joined with
    ///     <see cref="Environment.NewLine"/>; a one-line description gives the single line <c>Error: {message}</c>.
    ///     A <see cref="ConfigurationFindingsException"/> (the configuration schema check lists one finding per line) is
    ///     printed from its items, never from its message: exactly one <c>Error:</c> line for each finding and one for
    ///     <c>... and N more</c>, so text of the configuration file that a finding echoes can never add a line.
    /// </returns>
    /// <remarks>Stateless and thread-safe.</remarks>
    internal static string FormatError(Exception ex)
    {
        // A schema failure carries its findings as items, each already one line of escaped text
        if (ex is ConfigurationFindingsException findings)
        {
            return string.Join(Environment.NewLine, findings.Lines.Select(line => $"Error: {line}"));
        }

        // Split on the line feed and drop a carriage return, so both line endings give clean lines
        var lines = DescribeError(ex).Split('\n').Select(line => $"Error: {line.TrimEnd('\r')}");
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    ///     Runs the program logic based on the provided context.
    /// </summary>
    /// <remarks>
    ///     Declared <c>public</c> so that unit tests and self-validation tests can invoke it
    ///     directly without spawning a child process. Dispatches in priority order: version query,
    ///     help, self-validation, then main tool logic. Each path writes its output through
    ///     <paramref name="context"/> and leaves the exit code in <see cref="Context.ExitCode"/>.
    /// </remarks>
    /// <param name="context">The context containing command line arguments and program state.</param>
    public static void Run(Context context)
    {
        // Priority 1: Version query
        if (context.Version)
        {
            context.WriteLine(Version);
            return;
        }

        // Print application banner
        PrintBanner(context);

        // Priority 2: Help
        if (context.Help)
        {
            PrintHelp(context);
            return;
        }

        // Priority 3: Self-Validation
        if (context.Validate)
        {
            Validation.Run(context);
            return;
        }

        // Priority 4: Main tool functionality
        RunToolLogic(context);
    }

    /// <summary>
    ///     Prints the application banner.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintBanner(Context context)
    {
        context.WriteLine($"FileAssert version {Version}");
        context.WriteLine("Copyright (c) DEMA Consulting");
        context.WriteLine("");
    }

    /// <summary>
    ///     Prints usage information, ending with a pointer to the built-in help topics.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintHelp(Context context)
    {
        context.WriteLine($"Usage: {HelpCommand.ToolName} [options] [<name-or-tag>...]");
        context.WriteLine($"       {HelpCommand.ToolName} help [topic]");
        context.WriteLine("");
        context.WriteLine("Options:");
        context.WriteLine("  -v, --version              Display version information");
        context.WriteLine("  -?, -h, --help             Display this help message");
        context.WriteLine("  --silent                   Suppress console output");
        context.WriteLine("  --validate                 Run self-validation");
        context.WriteLine("  --config <file>            Configuration file (default: .fileassert.yaml)");
        context.WriteLine("  --results <file>, --result <file>");
        context.WriteLine("                             Write test results to file (.trx or .xml)");
        context.WriteLine("  --log <file>               Write output to log file");
        context.WriteLine("  --depth <#>                Heading depth for --validate output (1-6, default: 1)");
        context.WriteLine("");
        context.WriteLine(HelpCommand.Default.Footer);
    }

    /// <summary>
    ///     Runs the main tool logic.
    /// </summary>
    /// <remarks>
    ///     A missing configuration file is an error whether it was named with <c>--config</c> or is the
    ///     default <c>.fileassert.yaml</c>, so a run from the wrong folder cannot pass without checking
    ///     anything. The message for the missing default keeps the guidance on creating a configuration file.
    /// </remarks>
    /// <param name="context">The context containing command line arguments and program state.</param>
    private static void RunToolLogic(Context context)
    {
        // If the configuration file does not exist, report an error
        if (!File.Exists(context.ConfigFile))
        {
            if (context.IsConfigFileExplicit)
            {
                // User explicitly specified a file that cannot be found
                context.WriteError($"Configuration file not found: '{MessageText.Sanitize(context.ConfigFile, MessageText.MaxPathLength)}'");
            }
            else
            {
                // No explicit config file; a run that cannot find its configuration checked nothing, so it
                // is an error, and the message keeps the guidance on how to get started
                context.WriteError(
                    $"No configuration file found at '{MessageText.Sanitize(context.ConfigFile, MessageText.MaxPathLength)}'. " +
                    "Create a configuration file or specify one with '--config <file>'.");
            }

            return;
        }

        // Load the configuration and run all matching tests
        var config = FileAssertConfig.ReadFromFile(context.ConfigFile);
        config.Run(context, context.Filters);
    }
}
