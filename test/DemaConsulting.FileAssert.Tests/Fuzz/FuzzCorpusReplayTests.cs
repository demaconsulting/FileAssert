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
    ///     How long one seed may take in a target before the replay reports a hang. A seed is a few kilobytes and a
    ///     target handles it in milliseconds, so the deadline is generous (the fuzzer itself calls a hang after 30
    ///     seconds) and only a real hang, never a slow machine, reaches it.
    /// </summary>
    private static readonly TimeSpan SeedDeadline = TimeSpan.FromSeconds(30);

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
    ///     Verifies that an archive whose entry is named with the marker text is not a crash when it is replayed
    ///     through the zip target.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Replay_ZipEntryNamedLikeMarker_IsNotACrash()
    {
        // Arrange - an archive with one entry named like the marker, which the zip configuration does not match
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry($"{FileAssertFile.UnexpectedFailureMarker}.txt").Open());
            writer.Write("a text");
        }

        // Act and Assert - the target handles the input without a crash
        FuzzTargets.Get("zip")(stream.ToArray());
    }

    /// <summary>
    ///     Verifies that the replay deadline reports a target that never returns as a failure that names the seed,
    ///     and that a target that returns in time, or throws, is reported as before.
    /// </summary>
    [Fact]
    public void FuzzCorpus_Deadline_HangingTarget_IsReportedAsFailure()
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
            var hangResult = Replay(hanging, seed, TimeSpan.FromMilliseconds(200));
            var quickResult = Replay(quick, seed, TimeSpan.FromSeconds(30));
            var throwResult = Replay(throwing, seed, TimeSpan.FromSeconds(30));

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
    ///     Replays every seed of a target and fails with the name of each seed that exposed a defect.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    private static void ReplayCorpus(string target)
    {
        // Arrange - an empty corpus would replay nothing and pass vacuously
        var seeds = Seeds(target);
        Assert.NotEmpty(seeds);
        var action = FuzzTargets.Get(target);

        // Act - every seed is replayed so that all defects are reported at once
        var failures = seeds.Select(seed => Replay(action, seed)).Where(failure => failure != null).ToList();

        // Assert
        Assert.True(failures.Count == 0, $"Seeds of target '{target}' that exposed a defect:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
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

    /// <summary>
    ///     Runs one seed through a target.
    /// </summary>
    /// <param name="action">The target.</param>
    /// <param name="seed">The path of the seed file.</param>
    /// <returns>A description of the defect the seed exposed, or null when the target handled it.</returns>
    private static string? Replay(FuzzTargetAction action, string seed) => Replay(action, seed, SeedDeadline);

    /// <summary>
    ///     Runs one seed through a target on a background task and gives up on it after a deadline, so that a target
    ///     that hangs fails the test instead of hanging the whole test run.
    /// </summary>
    /// <remarks>
    ///     The task runs on a thread-pool thread, which is a background thread: a target that never returns keeps its
    ///     thread, but cannot keep the test process alive. Only a time deadline is enforced here; memory exhaustion is
    ///     found by the scheduled libFuzzer runs, which cap the memory of the process.
    /// </remarks>
    /// <param name="action">The target.</param>
    /// <param name="seed">The path of the seed file.</param>
    /// <param name="deadline">How long the target may take.</param>
    /// <returns>A description of the defect the seed exposed, or null when the target handled it.</returns>
    private static string? Replay(FuzzTargetAction action, string seed, TimeSpan deadline)
    {
        var name = Path.GetFileName(seed);
        var data = File.ReadAllBytes(seed);
        var task = Task.Run(() => action(data));
        try
        {
            return task.Wait(deadline)
                ? null
                : $"{name}: did not finish within {deadline.TotalSeconds:0.###} seconds (a hang)";
        }
        // Generic catch is justified: any exception that escapes a target is the defect this test reports. The task
        // wraps it in an AggregateException, whose base exception is the one the target threw.
        catch (AggregateException ex)
        {
            var inner = ex.GetBaseException();
            return $"{name}: {inner.GetType().Name}: {inner.Message}";
        }
    }
}
