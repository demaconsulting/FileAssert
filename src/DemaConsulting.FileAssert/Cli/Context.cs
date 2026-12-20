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

using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Cli;

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
/// <remarks>
///     A context is used by one thread at a time; its output methods are not synchronized. When a log file is
///     open, the output methods write to it as they report, so a failure of the log writer after the file was
///     opened (a full disk, a removed device) propagates to the caller as an <see cref="IOException"/>.
/// </remarks>
internal sealed class Context : IContext, IDisposable
{
    /// <summary>
    ///     Log file stream writer (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     Indicates whether errors have been reported.
    /// </summary>
    private bool _hasErrors;

    /// <summary>
    ///     Total count of errors reported since this context was created.
    /// </summary>
    private int _errorCount;

    /// <summary>
    ///     Every error message reported since this context was created, in the order reported.
    /// </summary>
    private readonly List<string> _errorMessages = [];

    /// <summary>
    ///     Every line of informational output written since this context was created, in the order written.
    /// </summary>
    private readonly List<string> _outputLines = [];

    /// <summary>
    ///     Gets a value indicating whether the version flag was specified.
    /// </summary>
    public bool Version { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the help flag was specified.
    /// </summary>
    public bool Help { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the silent flag was specified.
    /// </summary>
    public bool Silent { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the validate flag was specified.
    /// </summary>
    public bool Validate { get; private init; }

    /// <summary>
    ///     Gets the markdown heading depth for validation output (default: 1).
    /// </summary>
    public int Depth { get; private init; } = 1;

    /// <summary>
    ///     Gets the validation results file path.
    /// </summary>
    public string? ResultsFile { get; private init; }

    /// <summary>
    ///     Gets the configuration file path. Defaults to <c>.fileassert.yaml</c>.
    /// </summary>
    public string ConfigFile { get; private init; } = ".fileassert.yaml";

    /// <summary>
    ///     Gets a value indicating whether the configuration file was explicitly provided via <c>--config</c>.
    /// </summary>
    internal bool IsConfigFileExplicit { get; private init; }

    /// <summary>
    ///     Gets the list of test name or tag filters provided as positional arguments.
    /// </summary>
    public IReadOnlyList<string> Filters { get; private init; } = [];

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    public int ExitCode => _hasErrors ? 1 : 0;

    /// <summary>
    ///     Gets the total number of errors reported since this context was created.
    /// </summary>
    internal int ErrorCount => _errorCount;

    /// <summary>
    ///     Gets the error messages reported since this context was created, in the order reported.
    /// </summary>
    /// <remarks>
    ///     The messages are recorded whether or not <see cref="Silent"/> is set, so a results file can carry
    ///     the reason of a failure. They are the same text written to the error console and the log file.
    /// </remarks>
    internal IReadOnlyList<string> ErrorMessages => _errorMessages;

    /// <summary>
    ///     Gets the lines of informational output written since this context was created, in the order written.
    /// </summary>
    /// <remarks>
    ///     The lines are recorded whether or not <see cref="Silent"/> is set.
    /// </remarks>
    internal IReadOnlyList<string> OutputLines => _outputLines;

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    private Context()
    {
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="args"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when arguments are invalid.</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(args);

        var result = new Context
        {
            Version = parser.Version,
            Help = parser.Help,
            Silent = parser.Silent,
            Validate = parser.Validate,
            Depth = parser.Depth,
            ResultsFile = parser.ResultsFile,
            ConfigFile = parser.ConfigFile,
            IsConfigFileExplicit = parser.IsConfigFileExplicit,
            Filters = parser.Filters.AsReadOnly()
        };

        // Open log file if specified
        if (parser.LogFile != null)
        {
            result.OpenLogFile(parser.LogFile);
        }

        return result;
    }

    /// <summary>
    ///     Opens the log file for writing.
    /// </summary>
    /// <param name="logFile">Log file path.</param>
    /// <remarks>
    ///     A log from an earlier run is replaced when the file is opened, and the folder of the log file
    ///     is created when it does not exist.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the folder cannot be created or the log file cannot be opened due to an I/O or access error.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Replace any previous log and create missing folders in one step, then wrap the stream with
            // AutoFlush enabled so log entries are immediately written to disk even if the application
            // terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(PathHelpers.OpenLogStream(logFile)) { AutoFlush = true };
        }
        // Generic catch is justified here to wrap any file system exception with context.
        // Expected exceptions include IOException, UnauthorizedAccessException, ArgumentException,
        // NotSupportedException, and other file system-related exceptions. Resource exhaustion is not wrapped.
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            throw new InvalidOperationException(
                $"Failed to open log file '{MessageText.Sanitize(logFile, MessageText.MaxPathLength)}': {MessageText.Sanitize(ex.Message)}", ex);
        }
    }

    /// <summary>
    ///     Helper class for parsing command-line arguments.
    /// </summary>
    private sealed class ArgumentParser
    {
        /// <summary>
        ///     Every option name the parser accepts; keep in step with <see cref="ParseArgument"/>.
        /// </summary>
        /// <remarks>
        ///     An option that takes a value must not swallow another option of the tool as that value
        ///     (for example <c>--log --silent</c>), so the next token is checked against this exact list.
        ///     Other values that start with <c>-</c> are still accepted.
        /// </remarks>
        private static readonly HashSet<string> KnownOptions = new(StringComparer.Ordinal)
        {
            "-v", "--version",
            "-?", "-h", "--help",
            "--silent",
            "--validate",
            "--depth",
            "--log",
            "--results", "--result",
            "--config"
        };

        /// <summary>
        ///     Gets a value indicating whether the version flag was specified.
        /// </summary>
        public bool Version { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the help flag was specified.
        /// </summary>
        public bool Help { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the silent flag was specified.
        /// </summary>
        public bool Silent { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the validate flag was specified.
        /// </summary>
        public bool Validate { get; private set; }

        /// <summary>
        ///     Gets the markdown heading depth for validation output (default: 1).
        /// </summary>
        public int Depth { get; private set; } = 1;

        /// <summary>
        ///     Gets the log file path.
        /// </summary>
        public string? LogFile { get; private set; }

        /// <summary>
        ///     Gets the validation results file path.
        /// </summary>
        public string? ResultsFile { get; private set; }

        /// <summary>
        ///     Gets the configuration file path. Defaults to <c>.fileassert.yaml</c>.
        /// </summary>
        public string ConfigFile { get; private set; } = ".fileassert.yaml";

        /// <summary>
        ///     Gets a value indicating whether the configuration file was explicitly set via <c>--config</c>.
        /// </summary>
        public bool IsConfigFileExplicit { get; private set; }

        /// <summary>
        ///     Gets the list of test name or tag filters collected from positional arguments.
        /// </summary>
        public List<string> Filters { get; } = [];

        /// <summary>
        ///     Parses command-line arguments.
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        public void ParseArguments(string[] args)
        {
            // Validate input
            ArgumentNullException.ThrowIfNull(args);

            int i = 0;
            while (i < args.Length)
            {
                var arg = args[i++];
                i = ParseArgument(arg, args, i);
            }
        }

        /// <summary>
        ///     Parses a single argument.
        /// </summary>
        /// <param name="arg">Argument to parse.</param>
        /// <param name="args">All arguments.</param>
        /// <param name="index">Current index.</param>
        /// <returns>Updated index.</returns>
        /// <exception cref="ArgumentException">Thrown when an unknown flag or a missing required value is encountered.</exception>
        private int ParseArgument(string arg, string[] args, int index)
        {
            switch (arg)
            {
                case "-v":
                case "--version":
                    Version = true;
                    return index;

                case "-?":
                case "-h":
                case "--help":
                    Help = true;
                    return index;

                case "--silent":
                    Silent = true;
                    return index;

                case "--validate":
                    Validate = true;
                    return index;

                case "--depth":
                    var depthStr = GetRequiredStringArgument(arg, args, index, "a numeric depth argument");
                    if (!int.TryParse(depthStr, out var depthValue) || depthValue < 1 || depthValue > 6)
                    {
                        throw new ArgumentException("--depth requires an integer between 1 and 6");
                    }

                    Depth = depthValue;
                    return index + 1;

                case "--log":
                    LogFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                    return index + 1;

                case "--result":
                case "--results":
                    ResultsFile = GetRequiredStringArgument(arg, args, index, "a results filename argument");
                    return index + 1;

                case "--config":
                    ConfigFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                    IsConfigFileExplicit = true;
                    return index + 1;

                default:
                    // Positional arguments (no leading dash) are treated as test name/tag filters
                    if (arg.StartsWith('-'))
                    {
                        // No parameter name: Program prints the message, which must not end in "(Parameter 'args')"
                        throw new ArgumentException($"Unsupported argument '{MessageText.Sanitize(arg)}'");
                    }

                    Filters.Add(arg);
                    return index;
            }
        }

        /// <summary>
        ///     Gets a required string argument value.
        /// </summary>
        /// <param name="arg">Argument name.</param>
        /// <param name="args">All arguments.</param>
        /// <param name="index">Current index.</param>
        /// <param name="description">Description of what's required.</param>
        /// <returns>Argument value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when no value follows the argument flag, or the value is one of the tool's own option names.
        /// </exception>
        private static string GetRequiredStringArgument(string arg, string[] args, int index, string description)
        {
            // A missing value, or another option of the tool in its place, is a missing value
            if (index >= args.Length || KnownOptions.Contains(args[index]))
            {
                throw new ArgumentException($"{arg} requires {description}");
            }

            return args[index];
        }
    }

    /// <summary>
    ///     Writes a line of output to the console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The message to write.</param>
    public void WriteLine(string message)
    {
        // Record the line so a results file can carry the output of a test, even in silent mode
        _outputLines.Add(message);

        // Write to console unless silent mode is enabled
        if (!Silent)
        {
            Console.WriteLine(message);
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes an error message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The error message to write.</param>
    public void WriteError(string message)
    {
        // Mark that we have encountered errors
        _hasErrors = true;
        _errorCount++;

        // Record the message so a results file can carry the reason of a failure, even in silent mode
        _errorMessages.Add(message);

        // Emit the message like any other failure output
        EmitFailureLine(message);
    }

    /// <summary>
    ///     Writes a line of failure output that is not an error to the error console and log file (if logging is
    ///     enabled).
    /// </summary>
    /// <param name="message">The line to write.</param>
    /// <remarks>
    ///     The line is recorded in <see cref="ErrorMessages"/> (so a results file carries it with the errors it
    ///     introduces) and follows <see cref="Silent"/> and the log file exactly like an error, but it does not
    ///     mark the context as having errors, is not counted by <see cref="ErrorCount"/>, and is not part of
    ///     <see cref="OutputLines"/>, so it cannot change the exit code or the outcome of a run.
    /// </remarks>
    public void WriteErrorNote(string message)
    {
        // Record the line without marking an error, so the exit code and the error count are unchanged
        _errorMessages.Add(message);

        // Emit the line like any other failure output
        EmitFailureLine(message);
    }

    /// <summary>
    ///     Writes a line of failure output in red to the error console (unless silent) and to the log file.
    /// </summary>
    /// <param name="message">The line to write.</param>
    private void EmitFailureLine(string message)
    {
        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine(message);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes a warning message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The warning message to write, without the warning prefix.</param>
    /// <remarks>
    ///     A warning never marks the context as having errors, so it does not change the exit code
    ///     or the error count.
    /// </remarks>
    public void WriteWarning(string message)
    {
        var text = $"Warning: {message}";

        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Error.WriteLine(text);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(text);
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    public void Dispose()
    {
        // Close and dispose the log file writer if it exists
        _logWriter?.Dispose();
        _logWriter = null;
    }
}
