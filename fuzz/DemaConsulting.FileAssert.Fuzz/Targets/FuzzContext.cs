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

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     An <see cref="IContext"/> that records what the code under test reports, so a target can inspect it.
/// </summary>
/// <remarks>
///     The context keeps only error messages, and only up to a fixed number, so a hostile input that provokes
///     thousands of messages cannot make the harness itself the memory problem. Informational output and warnings
///     are counted and dropped.
/// </remarks>
internal sealed class FuzzContext : IContext
{
    /// <summary>
    ///     The most error messages kept; later messages are counted but not stored.
    /// </summary>
    private const int MaxMessages = 1000;

    /// <summary>
    ///     The most exceptions remembered for the report of a crash.
    /// </summary>
    private const int MaxRemembered = 8;

    /// <summary>
    ///     The latest exceptions thrown on this thread while the current input was processed, oldest first. Only the
    ///     references are kept while the input runs (cheap); the text with the stack traces is built only for a crash.
    /// </summary>
    [ThreadStatic]
    private static Queue<Exception>? _remembered;

    /// <summary>
    ///     Whether the process-wide exception hook has been installed: remembers every exception thrown in the
    ///     process, so that the report of a crash can show where an exception that FileAssert contained was thrown.
    ///     The message of a contained failure has no stack trace, and a defect that depends on state left by earlier
    ///     inputs cannot otherwise be located from the artifact alone.
    /// </summary>
    private static readonly bool HookInstalled = InstallHook();

    /// <summary>
    ///     Initializes a new instance of the <see cref="FuzzContext"/> class, for one input.
    /// </summary>
    internal FuzzContext()
    {
        // A new input starts with no remembered exceptions
        _remembered?.Clear();
        _ = HookInstalled;
    }

    /// <summary>
    ///     Installs the hook that remembers the latest exceptions thrown on each thread.
    /// </summary>
    /// <returns>True, once the hook is installed.</returns>
    private static bool InstallHook()
    {
        AppDomain.CurrentDomain.FirstChanceException += (_, args) =>
        {
            var queue = _remembered ??= new Queue<Exception>();
            if (queue.Count == MaxRemembered)
            {
                queue.Dequeue();
            }

            queue.Enqueue(args.Exception);
        };
        return true;
    }

    /// <summary>
    ///     The error messages written so far, in order.
    /// </summary>
    private readonly List<string> _errors = [];

    /// <summary>
    ///     The first error message that FileAssert reported through <see cref="IContext.WriteUnexpectedError"/>, kept
    ///     even past the message cap.
    /// </summary>
    private string? _firstUnexpectedFailure;

    /// <summary>
    ///     Gets the error messages written so far, in order (at most <see cref="MaxMessages"/>).
    /// </summary>
    internal IReadOnlyList<string> Errors => _errors;

    /// <summary>
    ///     Gets the number of error messages written, including those not stored.
    /// </summary>
    internal int ErrorCount { get; private set; }

    /// <inheritdoc />
    public void WriteLine(string message)
    {
        // Informational output is not evidence of a defect, so it is dropped
    }

    /// <inheritdoc />
    public void WriteError(string message)
    {
        ErrorCount++;
        if (_errors.Count < MaxMessages)
        {
            _errors.Add(message);
        }
    }

    /// <inheritdoc />
    public void WriteUnexpectedError(string message)
    {
        // The failure is recorded by the typed call, never by looking for text in the message (the message can
        // hold names taken from the fuzzed file), and apart from the stored messages so the cap cannot hide it
        _firstUnexpectedFailure ??= message;
        WriteError(message);
    }

    /// <inheritdoc />
    public void WriteWarning(string message)
    {
        // A warning does not mark a failure, so it is dropped
    }

    /// <summary>
    ///     Throws when FileAssert reported an unexpected failure through <see cref="IContext.WriteUnexpectedError"/>,
    ///     whether or not its message was stored.
    /// </summary>
    /// <exception cref="FuzzCrashException">Thrown when an unexpected failure was reported.</exception>
    internal void AssertNoUnexpectedFailure()
    {
        if (_firstUnexpectedFailure != null)
        {
            throw new FuzzCrashException(
                $"FileAssert contained an unexpected failure: {_firstUnexpectedFailure}{DescribeRemembered()}");
        }
    }

    /// <summary>
    ///     Describes the exceptions thrown while the input was processed, with their stack traces.
    /// </summary>
    /// <returns>The text to append to the message of a crash, or an empty string when nothing was thrown.</returns>
    private static string DescribeRemembered()
    {
        if (_remembered is not { Count: > 0 })
        {
            return string.Empty;
        }

        return $"{Environment.NewLine}Exceptions thrown while the input was processed, oldest first:" +
            string.Concat(_remembered.Select(ex => $"{Environment.NewLine}--- {ex}"));
    }
}
