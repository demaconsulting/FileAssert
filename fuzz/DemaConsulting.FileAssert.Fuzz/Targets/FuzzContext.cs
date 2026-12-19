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
    ///     The text that marks a message written by FileAssert's safety net for an unexpected failure.
    /// </summary>
    /// <remarks>
    ///     The safety net that contains an unexpected exception to one file (see the failure containment design)
    ///     writes <c>... failed unexpectedly: {Type}: {Message}</c>. A fuzz target treats such a message as a
    ///     crash, because the net must never hide a defect from the fuzzer. This constant mirrors the text of
    ///     <c>FileAssertFile.UnexpectedFailureMarker</c>; it is a separate constant only so that the harness builds
    ///     before that safety net exists, and the replacement is a one-line change.
    /// </remarks>
    internal const string UnexpectedFailureMarker = "failed unexpectedly";

    /// <summary>
    ///     The most error messages kept; later messages are counted but not stored.
    /// </summary>
    private const int MaxMessages = 1000;

    /// <summary>
    ///     The error messages written so far, in order.
    /// </summary>
    private readonly List<string> _errors = [];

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
    public void WriteWarning(string message)
    {
        // A warning does not mark a failure, so it is dropped
    }

    /// <summary>
    ///     Throws when any recorded error was written by FileAssert's safety net for an unexpected failure.
    /// </summary>
    /// <exception cref="FuzzCrashException">Thrown when an error message carries the unexpected-failure marker.</exception>
    internal void AssertNoUnexpectedFailure()
    {
        var unexpected = _errors.FirstOrDefault(
            message => message.Contains(UnexpectedFailureMarker, StringComparison.Ordinal));
        if (unexpected != null)
        {
            throw new FuzzCrashException($"FileAssert contained an unexpected failure: {unexpected}");
        }
    }
}
