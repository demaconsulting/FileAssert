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

using System.IO.Compression;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Fuzz.Targets;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Tests.Fuzz;

/// <summary>
///     Replays the committed seed corpora of the fuzz harness through its targets on every test run.
/// </summary>
/// <remarks>
///     <para>
///         The fuzz harness (<c>fuzz/DemaConsulting.FileAssert.Fuzz</c>) drives ten targets, each a real FileAssert
///         code path, with inputs that SharpFuzz instruments and libFuzzer mutates. This class compiles the same
///         target source files into the test assembly and runs every committed input once, so a defect that the
///         fuzzer once found (kept as a <c>regression-*.seed</c> file) cannot return unnoticed, and the targets
///         themselves cannot silently rot. Nothing here depends on SharpFuzz, libFuzzer, the network, or the
///         clock.
///     </para>
///     <para>
///         These tests are also the evidence of the SharpFuzz and libFuzzer requirements: a seed is exactly the
///         kind of file that libFuzzer saves for a crashing, hanging, or memory-hungry input, and replaying it
///         exercises the code that the instrumentation makes visible to the fuzzer. An empty or missing corpus
///         fails, so a target without inputs is never a silent pass.
///     </para>
/// </remarks>
[Collection("Sequential")]
public class FuzzCorpusReplayTests
{
    /// <summary>
    ///     The fixed configuration of the marker test: a text check that an entry whose content has no <c>a</c> fails.
    /// </summary>
    private const string MarkerConfig = """
        tests:
          - name: marker-test
            files:
              - pattern: fuzz.zip
                zip:
                  files:
                    - pattern: "**/*.txt"
                      min: 0
                      text:
                        - contains: "a"
        """;

    /// <summary>
    ///     Verifies that every input of the configuration corpus is handled by the configuration target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Config_EveryInputIsHandled() => ReplayCorpus("config");

    /// <summary>
    ///     Verifies that every input of the text corpus is handled by the text target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Text_EveryInputIsHandled() => ReplayCorpus("text");

    /// <summary>
    ///     Verifies that every input of the XML corpus is handled by the XML target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Xml_EveryInputIsHandled() => ReplayCorpus("xml");

    /// <summary>
    ///     Verifies that every input of the HTML corpus is handled by the HTML target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Html_EveryInputIsHandled() => ReplayCorpus("html");

    /// <summary>
    ///     Verifies that every input of the JSON corpus is handled by the JSON target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Json_EveryInputIsHandled() => ReplayCorpus("json");

    /// <summary>
    ///     Verifies that every input of the YAML corpus is handled by the YAML target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Yaml_EveryInputIsHandled() => ReplayCorpus("yaml");

    /// <summary>
    ///     Verifies that every input of the zip corpus is handled by the zip target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Zip_EveryInputIsHandled() => ReplayCorpus("zip");

    /// <summary>
    ///     Verifies that every input of the PDF corpus is handled by the PDF target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Pdf_EveryInputIsHandled() => ReplayCorpus("pdf");

    /// <summary>
    ///     Verifies that every input of the environment template corpus is handled by its target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_EnvironmentTemplate_EveryInputIsHandled() => ReplayCorpus("environment-template");

    /// <summary>
    ///     Verifies that every input of the glob pattern corpus is handled by the glob target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_Glob_EveryInputIsHandled() => ReplayCorpus("glob");

    /// <summary>
    ///     Verifies that every target has at least one seed, so that no target is replayed over nothing.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Seeds_EveryTarget_HasAtLeastOneSeed()
    {
        // Arrange - the targets without a seed
        var withoutSeed = FuzzTargets.Names.Where(name => Seeds(name).Count == 0).ToList();

        // Assert
        Assert.True(withoutSeed.Count == 0, $"Targets without a seed: {string.Join(", ", withoutSeed)}");
    }

    /// <summary>
    ///     Verifies that every corpus folder belongs to a registered target and every target has a corpus folder, so
    ///     a renamed target cannot silently leave its seeds out of the replay.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Registry_EveryTarget_IsRegistered()
    {
        // Arrange - the corpus folders that exist next to the tests
        var corpusRoot = Path.Combine(AppContext.BaseDirectory, "Fuzz", "Corpus");
        var folders = Directory.Exists(corpusRoot)
            ? Directory.GetDirectories(corpusRoot).Select(folder => Path.GetFileName(folder)).Order(StringComparer.Ordinal).ToList()
            : [];

        // Assert - the registry and the corpus folders name the same targets, and the registry is not empty
        Assert.NotEmpty(FuzzTargets.Names);
        Assert.Equal(FuzzTargets.Names, folders);
    }

    /// <summary>
    ///     Verifies that the harness context still reports an unexpected failure that was reported after it stopped
    ///     storing ordinary messages, so the message cap cannot hide a crash from a target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Context_UnexpectedErrorAfterMessageCap_IsStillDetected()
    {
        // Arrange - far more ordinary errors than the context stores, then one safety-net failure
        IContext context = new FuzzContext();
        for (var i = 0; i < 1500; i++)
        {
            context.WriteError($"ordinary error {i}");
        }

        context.WriteUnexpectedError("file.txt: check could not be run: boom");

        // Act
        var fuzzContext = (FuzzContext)context;
        var crash = Assert.Throws<FuzzCrashException>(fuzzContext.AssertNoUnexpectedFailure);

        // Assert - the message was not stored, yet it is reported
        Assert.Equal(1501, fuzzContext.ErrorCount);
        Assert.True(fuzzContext.Errors.Count < fuzzContext.ErrorCount);
        Assert.Contains("boom", crash.Message);
    }

    /// <summary>
    ///     Verifies that the harness context accepts ordinary errors without reporting a crash, even when a message
    ///     contains the text of the unexpected-failure marker (as the name of a fuzzed file can).
    /// </summary>
    [Fact]
    public void FuzzCorpus_Context_OrdinaryErrorsOnly_IsNotACrash()
    {
        // Arrange - an ordinary failure whose message holds the marker text, for example a zip entry named so
        var context = new FuzzContext();
        context.WriteError("file.txt: does not contain 'x'");
        context.WriteError($"File 'archive.zip > {FileAssertFile.UnexpectedFailureMarker}.txt' does not contain 'x'");

        // Act and Assert - no exception: only the typed call is a defect
        context.AssertNoUnexpectedFailure();
        Assert.Equal(2, context.ErrorCount);
    }

    /// <summary>
    ///     Verifies that an archive whose entry is named with the marker text and fails a check is an ordinary
    ///     failure, not a crash: the message that names the entry holds the marker text, and only the typed
    ///     unexpected-failure call is a defect.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_ZipEntryNamedLikeMarker_IsNotACrash()
    {
        // Arrange - an archive with one entry named like the marker whose content fails the text check (no 'a'), so
        // that an ordinary error that names the entry, and therefore holds the marker text, is written
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry($"{FileAssertFile.UnexpectedFailureMarker}.txt").Open());
            writer.Write("bcd");
        }

        var file = FileAssertFile.Create(TargetSupport.LoadFileData(MarkerConfig), "marker-test", InputLimits.Fuzz);
        var context = new FuzzContext();

        // Act
        file.Run(context, new ByteArrayFileContainer("fuzz.zip", stream.ToArray()));

        // Assert - the failure message holds the marker text (so a classification by text would call it a crash),
        // and the context still reports no crash
        Assert.Contains(context.Errors, error => error.Contains(FileAssertFile.UnexpectedFailureMarker, StringComparison.Ordinal));
        context.AssertNoUnexpectedFailure();
    }

    /// <summary>
    ///     Verifies that the replay deadline reports a target that never returns as a failure that names the seed,
    ///     and that a target that returns in time, or throws, is reported by its own outcome.
    /// </summary>
    [Fact]
    public void FuzzCorpus_SeedReplay_HangingTarget_ReportsFailureNamingSeed()
    {
        // Arrange - a seed file, a target that blocks until released, a quick target, and a throwing target
        using var release = new ManualResetEventSlim(false);
        var seed = Seeds("text")[0];
        FuzzTargetAction hanging = _ => release.Wait();
        FuzzTargetAction quick = _ => { };
        FuzzTargetAction throwing = _ => throw new InvalidOperationException("boom");

        try
        {
            // Act
            var hangResult = SeedReplay.Run(hanging, seed, TimeSpan.FromMilliseconds(200));
            var quickResult = SeedReplay.Run(quick, seed, SeedReplay.DefaultDeadline);
            var throwResult = SeedReplay.Run(throwing, seed, SeedReplay.DefaultDeadline);

            // Assert - the hang names the seed and the deadline; the other two behave as without a deadline
            Assert.NotNull(hangResult);
            Assert.StartsWith(Path.GetFileName(seed), hangResult, StringComparison.Ordinal);
            Assert.Contains("did not finish within 0.2 seconds (a hang)", hangResult, StringComparison.Ordinal);
            Assert.Null(quickResult);
            Assert.Equal($"{Path.GetFileName(seed)}: InvalidOperationException: boom", throwResult);
        }
        finally
        {
            // Let the blocked thread finish; it is a background thread, so it could not hold the process either way
            release.Set();
        }
    }

    /// <summary>
    ///     Verifies that replaying several inputs reports every defect, but ends at the first hang, so that the stuck
    ///     work of a hung input (which cannot be cancelled) is never joined by the work of later inputs.
    /// </summary>
    [Fact]
    public void FuzzCorpus_SeedReplay_RunAll_HangEndsReplay()
    {
        // Arrange - three seeds; the target throws for the first, blocks for the second, and would be run for the third
        using var release = new ManualResetEventSlim(false);
        var seeds = Seeds("text");
        Assert.True(seeds.Count >= 3);
        var inputs = seeds.Take(3).ToList();
        var calls = 0;
        FuzzTargetAction target = _ =>
        {
            var call = Interlocked.Increment(ref calls);
            if (call == 1)
            {
                throw new InvalidOperationException("boom");
            }

            release.Wait();
        };

        try
        {
            // Act
            var report = SeedReplay.RunAll(target, inputs, TimeSpan.FromMilliseconds(200));

            // Assert - the throw and the hang are reported, the third input was never started
            Assert.True(report.StoppedOnHang);
            Assert.Equal(2, report.Replayed);
            Assert.Equal(2, calls);
            Assert.Equal(2, report.Failures.Count);
            Assert.Equal(inputs[0], report.Failures[0].Path);
            Assert.Contains("InvalidOperationException: boom", report.Failures[0].Failure, StringComparison.Ordinal);
            Assert.Equal(inputs[1], report.Failures[1].Path);
            Assert.Contains("(a hang)", report.Failures[1].Failure, StringComparison.Ordinal);
        }
        finally
        {
            // Let the blocked thread finish
            release.Set();
        }
    }

    /// <summary>
    ///     Verifies that replaying several inputs that all return or throw replays every one of them.
    /// </summary>
    [Fact]
    public void FuzzCorpus_SeedReplay_RunAll_NoHang_ReplaysEveryInput()
    {
        // Arrange - every input throws
        var inputs = Seeds("text").Take(3).ToList();
        FuzzTargetAction target = _ => throw new InvalidOperationException("boom");

        // Act
        var report = SeedReplay.RunAll(target, inputs, SeedReplay.DefaultDeadline);

        // Assert - all inputs were replayed and all failures reported
        Assert.False(report.StoppedOnHang);
        Assert.Equal(inputs.Count, report.Replayed);
        Assert.Equal(inputs.Count, report.Failures.Count);
    }

    /// <summary>
    ///     Verifies that the replay uses a deadline of 30 seconds by default, the one the fuzzer applies.
    /// </summary>
    [Fact]
    public void FuzzCorpus_SeedReplay_DefaultDeadline_IsThirtySeconds()
    {
        // Assert
        Assert.Equal(TimeSpan.FromSeconds(30), SeedReplay.DefaultDeadline);
    }

    /// <summary>
    ///     Verifies that the replay describes an exception with its stack trace when asked, as the command line does.
    /// </summary>
    [Fact]
    public void FuzzCorpus_SeedReplay_IncludeStackTrace_DescribesExceptionWithStack()
    {
        // Arrange
        var seed = Seeds("text")[0];
        FuzzTargetAction throwing = _ => throw new InvalidOperationException("boom");

        // Act
        var result = SeedReplay.Run(throwing, seed, SeedReplay.DefaultDeadline, includeStackTrace: true);

        // Assert - the type, the message, and a stack frame are present
        Assert.NotNull(result);
        Assert.StartsWith(Path.GetFileName(seed), result, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException: boom", result, StringComparison.Ordinal);
        Assert.Contains("   at ", result, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the replay throws an exception that signals resource exhaustion again, instead of
    ///     reporting it as the failure of one seed.
    /// </summary>
    [Fact]
    public void FuzzCorpus_SeedReplay_ResourceFatalException_IsRethrown()
    {
        // Arrange
        var seed = Seeds("text")[0];
        FuzzTargetAction exhausting = _ => throw new OutOfMemoryException("exhausted");

        // Act and Assert - the original exception type reaches the caller
        var exception = Assert.Throws<OutOfMemoryException>(() => SeedReplay.Run(exhausting, seed, SeedReplay.DefaultDeadline));
        Assert.Equal("exhausted", exception.Message);
    }

    /// <summary>
    ///     Replays every seed of a target and fails with the name of each seed that exposed a defect.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    private static void ReplayCorpus(string target)
    {
        // Arrange - an empty corpus would replay nothing and pass vacuously
        var seeds = Seeds(target);
        Assert.NotEmpty(seeds);
        var action = FuzzTargets.Get(target);

        // Act - every seed is replayed so that all defects are reported at once; the first hang ends the replay,
        // because its stuck work cannot be cancelled in this process
        var report = SeedReplay.RunAll(action, seeds, SeedReplay.DefaultDeadline);

        // Assert
        var stopped = report.StoppedOnHang ? $"{Environment.NewLine}The replay stopped at the first hang." : string.Empty;
        Assert.True(
            report.Failures.Count == 0,
            $"Seeds of target '{target}' that exposed a defect:{Environment.NewLine}" +
            $"{string.Join(Environment.NewLine, report.Failures.Select(entry => entry.Failure))}{stopped}");
    }

    /// <summary>
    ///     Gets the seed files of a target, in ordinal order.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    /// <returns>The paths of the seed files; empty when the corpus folder does not exist.</returns>
    private static List<string> Seeds(string target)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Fuzz", "Corpus", target);
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, "*.seed").Order(StringComparer.Ordinal)]
            : [];
    }
}
