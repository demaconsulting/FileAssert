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

namespace DemaConsulting.FileAssert.Cli;

/// <summary>
///     Defines the output contract for reporting assertion results and errors.
/// </summary>
/// <remarks>
///     IContext is implemented by Context. Accepting IContext in Run methods allows
///     asserters to report output and errors without depending on the concrete Context
///     implementation.
/// </remarks>
internal interface IContext
{
    /// <summary>
    ///     Writes a line of informational output.
    /// </summary>
    /// <param name="message">The message to write.</param>
    void WriteLine(string message);

    /// <summary>
    ///     Writes an error message, marking the context as having errors.
    /// </summary>
    /// <param name="message">The error message to write.</param>
    void WriteError(string message);

    /// <summary>
    ///     Writes an error message for a failure that FileAssert did not anticipate and contained as a failure of
    ///     one file or test, marking the context as having errors.
    /// </summary>
    /// <remarks>
    ///     The default implementation reports it exactly like <see cref="WriteError"/>, so the output, the exit code,
    ///     and the results of a run are the same. A context that wants to tell the two apart (the fuzz harness, which
    ///     treats an unexpected failure as a defect) overrides it. It is a distinct member, rather than a marker
    ///     searched for in the text, because the text can contain names taken from the files under test.
    /// </remarks>
    /// <param name="message">The error message to write.</param>
    void WriteUnexpectedError(string message) => WriteError(message);

    /// <summary>
    ///     Writes a line of failure output that is part of the report of a failure but is not an error itself,
    ///     such as the header that introduces the error lines of a failed test.
    /// </summary>
    /// <remarks>
    ///     A context that implements it reports the line like an error (the error console unless silent, the log
    ///     file, and the recorded error messages) but does not mark the context as having errors and does not
    ///     count it, so it cannot change the exit code or the outcome of a run. The default implementation
    ///     writes an ordinary line of output, so a context that does not distinguish the two keeps working.
    /// </remarks>
    /// <param name="message">The line to write.</param>
    void WriteErrorNote(string message) => WriteLine(message);

    /// <summary>
    ///     Writes a warning message. A warning does not mark the context as having errors.
    /// </summary>
    /// <param name="message">The warning message to write.</param>
    void WriteWarning(string message);
}
