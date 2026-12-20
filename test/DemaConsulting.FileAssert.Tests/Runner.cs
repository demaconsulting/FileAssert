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

using System.Diagnostics;

namespace DemaConsulting.FileAssert.Tests;

/// <summary>
///     Program runner class for integration testing.
/// </summary>
internal static class Runner
{
    /// <summary>
    ///     The longest time a program may run before it is stopped and the run fails.
    /// </summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     Runs the specified program and captures its output.
    /// </summary>
    /// <param name="output">Program output (stdout and stderr combined).</param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    public static int Run(out string output, string program, params string[] arguments) =>
        RunInDirectory(out output, null, program, arguments);

    /// <summary>
    ///     Runs the specified program in a working directory and captures its output.
    /// </summary>
    /// <param name="output">Program output (stdout and stderr combined).</param>
    /// <param name="workingDirectory">Working directory for the process, or null for the current directory.</param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    public static int RunInDirectory(
        out string output,
        string? workingDirectory,
        string program,
        params string[] arguments) =>
        RunWithEnvironment(out output, workingDirectory, null, program, arguments);

    /// <summary>
    ///     Runs the specified program with changes to its environment variables and captures its output.
    /// </summary>
    /// <remarks>
    ///     Only the environment of the child process is changed, so tests that need an environment variable
    ///     never modify the environment of the test process itself.
    /// </remarks>
    /// <param name="output">Program output (stdout and stderr combined).</param>
    /// <param name="workingDirectory">Working directory for the process, or null for the current directory.</param>
    /// <param name="environment">
    ///     Environment variable changes for the child process: a value sets the variable and a null value
    ///     removes it. May be null for no changes.
    /// </param>
    /// <param name="program">Program name or path.</param>
    /// <param name="arguments">Program arguments.</param>
    /// <returns>Program exit code.</returns>
    /// <exception cref="InvalidOperationException">Thrown when process fails to start.</exception>
    /// <exception cref="TimeoutException">Thrown when the process does not exit within five minutes.</exception>
    public static int RunWithEnvironment(
        out string output,
        string? workingDirectory,
        IReadOnlyDictionary<string, string?>? environment,
        string program,
        params string[] arguments)
    {
        // Construct the start information
        var startInfo = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Set the working directory if one was provided
        if (workingDirectory != null)
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        // Apply the environment changes to the child process only
        foreach (var (name, value) in environment ?? new Dictionary<string, string?>())
        {
            if (value == null)
            {
                startInfo.Environment.Remove(name);
            }
            else
            {
                startInfo.Environment[name] = value;
            }
        }

        // Add the arguments
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Start the process
        using var process = Process.Start(startInfo) ??
                            throw new InvalidOperationException("Failed to start process");

        // Read output asynchronously to avoid buffer overflow
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();

        // Wait for the process to exit, but not forever
        if (!process.WaitForExit(Timeout))
        {
            // Stop the whole process tree so that the pipes close, then report what was captured so far
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException(
                $"Process '{program}' did not exit within {Timeout}. Output so far:{Environment.NewLine}" +
                outputTask.GetAwaiter().GetResult() + errorTask.GetAwaiter().GetResult());
        }

        // Wait for the streams to be read completely: WaitForExit(TimeSpan) does not wait for the redirected streams
        process.WaitForExit();

        // Combine stdout and stderr, save the output and return the exit code
        var stdout = outputTask.GetAwaiter().GetResult();
        var stderr = errorTask.GetAwaiter().GetResult();
        output = stdout + stderr;
        return process.ExitCode;
    }
}
