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
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.FileScope;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Opt-in benchmark of file selection over a large directory tree.
/// </summary>
/// <remarks>
///     The benchmark records how long <see cref="FileAssertFile"/> takes to select files in a tree of 5,000
///     files and writes the numbers as diagnostic messages. It asserts nothing about time (a wall-clock
///     budget would make the test depend on the machine) and it is not linked to a requirement: it exists
///     so that the performance design property recorded in the File Selection design (see the FileAssertFile
///     design document) can be re-measured. It is skipped unless the environment variable
///     <c>FILEASSERT_BENCHMARK</c> is <c>1</c>.
/// </remarks>
[Collection("Sequential")]
public class FileAssertFileBenchmarkTests
{
    /// <summary>
    ///     The number of timed runs of each pattern; the best of them is reported to hide start-up noise.
    /// </summary>
    private const int Runs = 8;

    /// <summary>
    ///     Measures file selection for broad and anchored patterns over a 5,000-file tree.
    /// </summary>
    [Fact]
    public void FileAssertFile_Benchmark_SelectFilesInLargeTree_ReportsTimings()
    {
        // Arrange - skip unless asked for; build 100 folders (10 x 10 x 50 files) of .txt, .md, and other files
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("FILEASSERT_BENCHMARK") == "1",
            "Set FILEASSERT_BENCHMARK=1 to run the benchmark.");
        using var scratch = ScratchDirectory.Create();
        BuildTree(scratch);
        using var container = new DirectoryFileContainer(scratch.Path);
        string[] patterns = ["**/*.txt", "**/f1*.txt", "**/*", "d5/e5/*.md"];

        // Act - time each pattern, best of several runs, and report the result
        foreach (var pattern in patterns)
        {
            var best = Measure(pattern, container);
            TestContext.Current.SendDiagnosticMessage($"FileAssertFile '{pattern}': {best.TotalMilliseconds:F1} ms");
        }

        // Assert - the benchmark states no time budget; reaching here means every run completed
        Assert.True(Directory.Exists(scratch.Path));
    }

    /// <summary>
    ///     Times the best of several runs of one pattern over a container.
    /// </summary>
    /// <param name="pattern">The glob pattern to run.</param>
    /// <param name="container">The container to run it against.</param>
    /// <returns>The shortest elapsed time of the runs.</returns>
    private static TimeSpan Measure(string pattern, IFileContainer container)
    {
        // A count constraint of zero or more avoids the per-file work, so the time is the selection time
        var file = FileAssertFile.Create(new FileAssertFileData { Pattern = pattern, Min = 0 });
        var best = TimeSpan.MaxValue;
        for (var run = 0; run < Runs; run++)
        {
            var start = Stopwatch.GetTimestamp();
            file.Run(new NullContext(), container);
            var elapsed = Stopwatch.GetElapsedTime(start);
            best = elapsed < best ? elapsed : best;
        }

        return best;
    }

    /// <summary>
    ///     Writes the benchmark tree: ten top folders, ten sub folders each, and fifty files in each.
    /// </summary>
    /// <param name="scratch">The scratch folder to fill.</param>
    private static void BuildTree(ScratchDirectory scratch)
    {
        // 10 x 10 folders with 50 files each is 5,000 files; every fifth file is markdown
        var folders = Enumerable.Range(0, 10)
            .SelectMany(top => Enumerable.Range(0, 10).Select(sub => $"d{top}/e{sub}"));
        foreach (var folder in folders)
        {
            scratch.CreateFolder(folder);
            Enumerable.Range(0, 50).ToList().ForEach(index =>
                scratch.WriteText($"{folder}/f{index}.{(index % 5 == 0 ? "md" : "txt")}", "x"));
        }
    }

    /// <summary>
    ///     A context that discards all output.
    /// </summary>
    private sealed class NullContext : IContext
    {
        /// <inheritdoc/>
        public void WriteLine(string message)
        {
            // Output is not part of the measurement
        }

        /// <inheritdoc/>
        public void WriteError(string message)
        {
            // Output is not part of the measurement
        }

        /// <inheritdoc/>
        public void WriteWarning(string message)
        {
            // Output is not part of the measurement
        }
    }
}
