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

using System.Runtime.ExceptionServices;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Replays one saved input through a fuzz target with a deadline, so that an input that hangs is reported
///     instead of blocking the replay.
/// </summary>
/// <remarks>
///     <para>
///         This is the single replay mechanism: the <c>replay</c> command of the harness and the corpus replay tests
///         both call <see cref="Run"/> with <see cref="DefaultDeadline"/>, so the behavior that the tests verify is
///         the behavior that a saved <c>timeout-*</c> artifact meets when it is replayed.
///     </para>
///     <para>
///         The target runs on a thread-pool thread, which is a background thread: a target that never returns keeps
///         its thread, but cannot keep the process alive. Only a time deadline is enforced here; memory exhaustion is
///         found by the scheduled libFuzzer runs, which cap the memory of the process.
///     </para>
/// </remarks>
internal static class SeedReplay
{
    /// <summary>
    ///     How long one input may take in a target before the replay reports a hang. An input is a few kilobytes and
    ///     a target handles it in milliseconds, so the deadline is generous (the fuzzer itself calls a hang after 30
    ///     seconds) and only a real hang, never a slow machine, reaches it.
    /// </summary>
    internal static readonly TimeSpan DefaultDeadline = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Runs one input through a target and gives up on it after a deadline.
    /// </summary>
    /// <remarks>
    ///     Any exception that escapes the target is the defect that is reported, except an exception that signals
    ///     resource exhaustion (see <see cref="InputLimits.IsResourceFatal"/>): that one is thrown again, because
    ///     continuing under memory or stack pressure would hide it.
    /// </remarks>
    /// <param name="action">The target.</param>
    /// <param name="path">The path of the input file.</param>
    /// <param name="deadline">How long the target may take.</param>
    /// <param name="includeStackTrace">
    ///     True to describe an exception with its type, message, and stack trace (for the command line); false for
    ///     its type and message only.
    /// </param>
    /// <returns>A description of the defect the input exposed, or null when the target handled it.</returns>
    internal static string? Run(FuzzTargetAction action, string path, TimeSpan deadline, bool includeStackTrace = false)
    {
        var name = Path.GetFileName(path);
        var data = File.ReadAllBytes(path);
        var task = Task.Run(() => action(data));
        try
        {
            return task.Wait(deadline)
                ? null
                : $"{name}: did not finish within {deadline.TotalSeconds:0.###} seconds (a hang)";
        }
        // Every exception that escapes a target is a finding, and the task wraps it in an AggregateException, whose
        // base exception is the one the target threw
        catch (AggregateException ex)
        {
            var inner = ex.GetBaseException();

            // Resource exhaustion ends the replay with the original exception
            if (InputLimits.IsResourceFatal(inner))
            {
                ExceptionDispatchInfo.Capture(inner).Throw();
            }

            return includeStackTrace
                ? $"{name}: {inner}"
                : $"{name}: {inner.GetType().Name}: {inner.Message}";
        }
    }
}
