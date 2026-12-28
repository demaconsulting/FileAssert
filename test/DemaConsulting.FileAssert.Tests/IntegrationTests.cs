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
using System.Text.RegularExpressions;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.FileScope;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PdfKit;

namespace DemaConsulting.FileAssert.Tests;

/// <summary>
///     Integration tests that run the FileAssert application through dotnet.
/// </summary>
[Collection("Sequential")]
public partial class IntegrationTests
{
    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex SemanticVersionRegex();

    private readonly string _dllPath;

    /// <summary>
    ///     Initialize test by locating the FileAssert DLL.
    /// </summary>
    public IntegrationTests()
    {
        var baseDir = AppContext.BaseDirectory;
        _dllPath = PathHelpers.SafePathCombine(baseDir, "DemaConsulting.FileAssert.dll");
        Assert.True(File.Exists(_dllPath), $"Could not find FileAssert DLL at {_dllPath}");
    }

    /// <summary>
    ///     Test that version flag outputs version information.
    /// </summary>
    [Fact]
    public void IntegrationTest_VersionFlag_OutputsVersion()
    {
        // Arrange: no test-specific state required; _dllPath is resolved in the constructor

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--version");

        // Assert
        Assert.Equal(0, exitCode);
        Assert.True(SemanticVersionRegex().IsMatch(output), $"Output did not contain a semantic version: {output}");
    }

    /// <summary>
    ///     Test that help flag outputs usage information.
    /// </summary>
    [Fact]
    public void IntegrationTest_HelpFlag_OutputsUsageInformation()
    {
        // Arrange: no test-specific state required; _dllPath is resolved in the constructor

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--help");

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("Usage:", output);
        Assert.Contains("Options:", output);
        Assert.Contains("--version", output);
    }

    /// <summary>
    ///     Test that validate flag runs self-validation.
    /// </summary>
    [Fact]
    public void IntegrationTest_ValidateFlag_RunsValidation()
    {
        // Arrange: no test-specific state required; _dllPath is resolved in the constructor

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate");

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("Total Tests:", output);
        Assert.Contains("Passed:", output);
    }

    /// <summary>
    ///     Test that validate with results flag generates TRX file.
    /// </summary>
    [Fact]
    public void IntegrationTest_ValidateWithResults_GeneratesTrxFile()
    {
        // Arrange
        var resultsFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.trx");

        try
        {
            // Act
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var trxContent = File.ReadAllText(resultsFile);
            Assert.Contains("<TestRun", trxContent);
            Assert.Contains("</TestRun>", trxContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that the --depth flag controls the markdown heading depth of the --validate output.
    /// </summary>
    [Fact]
    public void IntegrationTest_DepthFlag_ProducesHeadingsAtSpecifiedDepth()
    {
        // Act - run self-validation with a heading depth of 3
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--validate",
            "--depth",
            "3");

        // Assert - validation passes and the top heading is emitted at the requested depth (###)
        Assert.Equal(0, exitCode);
        Assert.Contains("### DEMA Consulting FileAssert", output);
    }

    /// <summary>
    ///     Test that silent flag suppresses output.
    /// </summary>
    [Fact]
    public void IntegrationTest_SilentFlag_SuppressesOutput()
    {
        // Arrange: a configuration whose only assertion passes, so the run has output to suppress
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--silent",
            "--config",
            configPath);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, output);
    }

    /// <summary>
    ///     Test that log flag writes output to file.
    /// </summary>
    [Fact]
    public void IntegrationTest_LogFlag_WritesOutputToFile()
    {
        // Arrange: a configuration whose only assertion passes
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
            """);
        var logFile = Path.GetTempFileName();

        try
        {
            // Act
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--config",
                configPath,
                "--log",
                logFile);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(logFile), "Log file was not created");

            var logContent = File.ReadAllText(logFile);
            Assert.Contains("FileAssert version", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }

    /// <summary>
    ///     Test that validate with results flag generates JUnit XML file.
    /// </summary>
    [Fact]
    public void IntegrationTest_ValidateWithResults_GeneratesJUnitFile()
    {
        // Arrange
        var resultsFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.xml");

        try
        {
            // Act
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                resultsFile);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(resultsFile), "Results file was not created");

            var xmlContent = File.ReadAllText(resultsFile);
            Assert.Contains("<testsuites", xmlContent);
        }
        finally
        {
            if (File.Exists(resultsFile))
            {
                File.Delete(resultsFile);
            }
        }
    }

    /// <summary>
    ///     Test that unknown argument returns error.
    /// </summary>
    [Fact]
    public void IntegrationTest_UnknownArgument_ReturnsError()
    {
        // Arrange: no test-specific state required; _dllPath is resolved in the constructor

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--unknown");

        // Assert
        Assert.NotEqual(0, exitCode);
        Assert.Contains("Error", output);
    }

    /// <summary>
    ///     Test that --log and --results write into folders that do not exist yet, creating them.
    /// </summary>
    [Fact]
    public void IntegrationTest_OutputFiles_MissingFolder_CreatesFolders()
    {
        // Arrange: log and results paths below folders that do not exist
        var rootDir = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}");
        var logFile = Path.Combine(rootDir, "logs", "tool.log");
        var resultsFile = Path.Combine(rootDir, "results", "validation.trx");

        try
        {
            // Act: run validation with both output files in missing folders
            var exitCode = Runner.Run(
                out var _,
                "dotnet",
                _dllPath,
                "--validate",
                "--log",
                logFile,
                "--results",
                resultsFile);

            // Assert: success, and both files were written into the new folders
            Assert.Equal(0, exitCode);
            Assert.Contains("Total Tests:", File.ReadAllText(logFile));
            Assert.Contains("<TestRun", File.ReadAllText(resultsFile));
        }
        finally
        {
            if (Directory.Exists(rootDir))
            {
                Directory.Delete(rootDir, true);
            }
        }
    }

    /// <summary>
    ///     Test that an assertion run writes its --results file into a folder that does not exist yet.
    /// </summary>
    [Fact]
    public void IntegrationTest_AssertionResults_MissingFolder_CreatesFolder()
    {
        // Arrange: a passing configuration and a results path below folders that do not exist
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "Copyright (c) DEMA Consulting");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "License Check"
                files:
                  - pattern: "*.txt"
                    min: 1
            """);
        var resultsFile = Path.Combine(tempDir.DirectoryPath, "artifacts", "results", "fileassert.xml");

        // Act: run the assertions with the results file in the missing folder
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--config",
            configPath,
            "--results",
            resultsFile);

        // Assert: success, and the JUnit file was written into the new folder
        Assert.Equal(0, exitCode);
        Assert.Contains("<testsuites", File.ReadAllText(resultsFile));
    }

    /// <summary>
    ///     Test that a log folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void IntegrationTest_LogFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the log file must be
        var blockingFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");

        try
        {
            // Act: run the tool with a log file inside the blocking file
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--log",
                Path.Combine(blockingFile, "tool.log"));

            // Assert: a single error line and exit code 1, not a crash
            Assert.Equal(1, exitCode);
            Assert.StartsWith("Error: Failed to open log file", output.Trim());
            Assert.DoesNotContain("Unexpected error", output);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that a results folder that cannot be created is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void IntegrationTest_ResultsFlag_FolderCannotBeCreated_ReportsError()
    {
        // Arrange: a file that stands where the folder of the results file must be
        var blockingFile = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.txt");
        File.WriteAllText(blockingFile, "not a folder");

        try
        {
            // Act: run validation with the results file inside the blocking file
            var exitCode = Runner.Run(
                out var output,
                "dotnet",
                _dllPath,
                "--validate",
                "--results",
                Path.Combine(blockingFile, "validation.trx"));

            // Assert: the tests ran, the write failure is an error line, and the exit code is 1, not a crash
            Assert.Equal(1, exitCode);
            Assert.Contains("Total Tests:", output);
            Assert.Contains("Error: Failed to write results file:", output);
            Assert.DoesNotContain("Unexpected error", output);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    /// <summary>
    ///     Test that a results file at a hard link is replaced as a name: the link name holds the results
    ///     and the file it was linked to keeps its content.
    /// </summary>
    [Fact]
    public void IntegrationTest_ResultsFile_HardLinkAtPath_ReplacesLinkNotTarget()
    {
        // Arrange: results.trx is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original content");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "results.trx", "original.txt", out var link, out var reason);
        Assert.True(created, reason);

        // Act: run validation with the results file at the link
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--validate",
            "--results",
            link);

        // Assert: the results are at the link name and the linked file was not written through
        Assert.Equal(0, exitCode);
        Assert.Contains("<TestRun", File.ReadAllText(link));
        Assert.Equal("original content", File.ReadAllText(original));
    }

    /// <summary>
    ///     Test that a results file from an earlier run is fully replaced, and that no temporary file is
    ///     left beside it.
    /// </summary>
    [Fact]
    public void IntegrationTest_ResultsFile_ExistingFile_IsFullyReplaced()
    {
        // Arrange: a results file from an earlier run that is longer than the new one will be
        using var scratch = ScratchDirectory.Create();
        var resultsFile = scratch.WriteText("results.xml", new string('S', 200_000) + "STALE-RESULTS");

        // Act
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--validate",
            "--results",
            resultsFile);

        // Assert: only the new JUnit document remains, and the results file is the only file in the folder
        Assert.Equal(0, exitCode);
        var content = File.ReadAllText(resultsFile);
        Assert.Contains("<testsuites", content);
        Assert.DoesNotContain("STALE-RESULTS", content);
        Assert.Equal([resultsFile], Directory.GetFiles(scratch.Path));
    }

    /// <summary>
    ///     Test that a log from an earlier run is replaced when the tool opens the log, not appended to.
    /// </summary>
    [Fact]
    public void IntegrationTest_LogFile_PreviousLogReplaced()
    {
        // Arrange: a log from an earlier run
        using var scratch = ScratchDirectory.Create();
        var logFile = scratch.WriteText("tool.log", "PREVIOUS-RUN-LOG" + Environment.NewLine);

        // Act
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--validate",
            "--log",
            logFile);

        // Assert: the log holds this run only
        Assert.Equal(0, exitCode);
        var content = File.ReadAllText(logFile);
        Assert.Contains("Total Tests:", content);
        Assert.DoesNotContain("PREVIOUS-RUN-LOG", content);
    }

    /// <summary>
    ///     Test that a log at a hard link is replaced as a name: the link name holds the log and the file
    ///     it was linked to keeps its content.
    /// </summary>
    [Fact]
    public void IntegrationTest_LogFile_HardLinkAtPath_ReplacesLinkNotTarget()
    {
        // Arrange: tool.log is a second name of original.txt
        using var scratch = ScratchDirectory.Create();
        var original = scratch.WriteText("original.txt", "original content");
        var created = scratch.TryCreateLink(LinkKind.HardLink, "tool.log", "original.txt", out var link, out var reason);
        Assert.True(created, reason);

        // Act
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--validate",
            "--log",
            link);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.Contains("Total Tests:", File.ReadAllText(link));
        Assert.Equal("original content", File.ReadAllText(original));
    }

    /// <summary>
    ///     Test that glob patterns ignore case, match dot-prefixed names, and support the <c>?</c> wildcard
    ///     and <c>[...]</c> classes, so one configuration selects the same files on every platform.
    /// </summary>
    [Fact]
    public void IntegrationTest_GlobPatterns_CaseInsensitiveAndDotFiles_MatchOnEveryPlatform()
    {
        // Arrange: files in a mix of cases, a dot file, and a nested folder; every pattern matches exactly one
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("ready.md"), "ready");
        File.WriteAllText(tempDir.GetFilePath(".hidden"), "hidden");
        Directory.CreateDirectory(tempDir.GetFilePath("Sub"));
        File.WriteAllText(tempDir.GetFilePath("Sub/Deep.TXT"), "deep");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Globs"
                files:
                  - pattern: "READY.MD"
                    count: 1
                  - pattern: ".HID*"
                    count: 1
                  - pattern: "**/*.txt"
                    count: 1
                  - pattern: "sub/*.txt"
                    count: 1
                  - pattern: "read?.md"
                    count: 1
                  - pattern: "read[y].md"
                    count: 1
                  - pattern: "sub/"
                    count: 1
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert
        Assert.True(exitCode == 0, output);
    }

    /// <summary>
    ///     Test that a pattern that climbs out of the configuration folder matches nothing, even when the
    ///     file it names exists there: the pattern text cannot leave the folder. (A link inside the folder
    ///     is followed by design, so this is not a containment guarantee.)
    /// </summary>
    [Fact]
    public void IntegrationTest_GlobPatterns_OutsideConfigFolder_MatchNothing()
    {
        // Arrange: a file beside the configuration folder that the pattern names exactly
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("outer.txt"), "outer");
        Directory.CreateDirectory(tempDir.GetFilePath("config"));
        var configPath = tempDir.GetFilePath("config/.fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Outside"
                files:
                  - pattern: "../outer.txt"
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert: the pattern matched no file
        Assert.Equal(1, exitCode);
        Assert.Contains("pattern '../outer.txt' in test 'Outside' matched no files", output);
    }

    /// <summary>
    ///     Test that a malformed glob pattern is a configuration error that names the pattern and the
    ///     test, and that no assertion runs.
    /// </summary>
    [Fact]
    public void IntegrationTest_InvalidPattern_ReportsErrorNamingPatternAndTest()
    {
        // Arrange: a pattern with ** inside a segment
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "a");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Bad Pattern"
                files:
                  - pattern: "**.txt"
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert: one error naming the pattern and the test, exit code 1, and not a crash
        Assert.Equal(1, exitCode);
        Assert.Contains("Invalid pattern '**.txt' in test 'Bad Pattern'", output);
        Assert.DoesNotContain("Unexpected error", output);
    }

    /// <summary>
    ///     Test that a UNC or drive-absolute pattern is a configuration error that names the pattern and the
    ///     test and exits with code 1 on every operating system, while a single leading slash is accepted as
    ///     anchored at the configuration folder.
    /// </summary>
    [Fact]
    public void IntegrationTest_GlobPatterns_AbsoluteAndUncPatterns_AreConfigurationErrors()
    {
        // Arrange: a file that the single-slash pattern names, and one configuration per rejected form
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "a");
        var okPath = tempDir.GetFilePath("ok.yaml");
        File.WriteAllText(okPath, """
            tests:
              - name: "Anchored"
                files:
                  - pattern: "/a.txt"
                    count: 1
            """);
        var uncPath = tempDir.GetFilePath("unc.yaml");
        File.WriteAllText(uncPath, """
            tests:
              - name: "Unc"
                files:
                  - pattern: '\\server\share\a.txt'
            """);
        var drivePath = tempDir.GetFilePath("drive.yaml");
        File.WriteAllText(drivePath, """
            tests:
              - name: "Drive"
                files:
                  - pattern: "C:/a.txt"
            """);

        // Act
        var okExit = Runner.Run(out var okOutput, "dotnet", _dllPath, "--config", okPath);
        var uncExit = Runner.Run(out var uncOutput, "dotnet", _dllPath, "--config", uncPath);
        var driveExit = Runner.Run(out var driveOutput, "dotnet", _dllPath, "--config", drivePath);

        // Assert: the single slash is accepted; the other two exit with 1 and the exact error
        Assert.True(okExit == 0, okOutput);
        Assert.Equal(1, uncExit);
        Assert.Contains(
            @"Error: Invalid pattern '\\server\share\a.txt' in test 'Unc': absolute and UNC paths are not " +
            "supported; patterns are relative to the configuration folder",
            uncOutput);
        Assert.Equal(1, driveExit);
        Assert.Contains(
            "Error: Invalid pattern 'C:/a.txt' in test 'Drive': absolute and UNC paths are not supported; " +
            "patterns are relative to the configuration folder",
            driveOutput);
    }

    /// <summary>
    ///     Test that an option of the tool given as the --log value is a missing-value error, not a file name.
    /// </summary>
    [Fact]
    public void IntegrationTest_LogFlag_FollowedByOption_ReportsMissingValue()
    {
        // Arrange: an empty working folder, so a stray file named '--silent' would be visible
        var workDir = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(workDir);

        try
        {
            // Act: run the tool with another option where the log file name belongs
            var exitCode = Runner.RunInDirectory(
                out var output,
                workDir,
                "dotnet",
                _dllPath,
                "--log",
                "--silent");

            // Assert: exit code 1, the plain missing-value message, and no file created
            Assert.Equal(1, exitCode);
            Assert.Equal("Error: --log requires a filename argument", output.Trim());
            Assert.Empty(Directory.GetFileSystemEntries(workDir));
        }
        finally
        {
            Directory.Delete(workDir, true);
        }
    }

    /// <summary>
    ///     Test that a configuration file that is not valid YAML is reported as an error with exit code 1.
    /// </summary>
    [Fact]
    public void IntegrationTest_InvalidYamlConfig_ReportsError()
    {
        // Arrange: a configuration file with broken YAML
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath("bad.yaml");
        File.WriteAllText(configPath, "tests: [unclosed bracket");

        // Act: run the tool with the broken configuration file
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert: an 'Error:' line and exit code 1, not a crash with a stack trace
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: ", output);
        Assert.DoesNotContain("Unexpected error", output);
    }

    /// <summary>
    ///     Test that positional name/tag filter arguments cause only matching tests to run.
    /// </summary>
    [Fact]
    public void IntegrationTest_TestFiltering_OnlyRunsMatchingTests()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file that the smoke test will assert against
        File.WriteAllText(tempDir.GetFilePath("smoke.txt"), "smoke content");

        // Write a config with a passing "smoke" test and a failing "regression" test
        // (regression test references a file that does not exist with min: 1)
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "SmokeTest"
                tags: [smoke]
                files:
                  - pattern: "smoke.txt"
                    min: 1
              - name: "RegressionTest"
                tags: [regression]
                files:
                  - pattern: "missing.txt"
                    min: 1
            """);

        // Act - filter to only the "smoke" tag; the regression test should not run
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--config",
            configPath,
            "smoke");

        // Assert - exit code 0 because the failing regression test was skipped by the filter
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a positional filter argument that equals a test name (in a different case) runs only that test.
    /// </summary>
    [Fact]
    public void IntegrationTest_TestFiltering_ByName_OnlyRunsNamedTest()
    {
        // Arrange - a passing test and a failing test with different names and no tags
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present content");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Passing Check"
                files:
                  - pattern: "present.txt"
                    min: 1
              - name: "Failing Check"
                files:
                  - pattern: "missing.txt"
                    min: 1
            """);

        // Act - filter by the exact name of the passing test, in a different case
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--config",
            configPath,
            "--results",
            resultsFile,
            "passing check");

        // Assert - exit code 0 because the failing test was skipped, and only the named test is in the results
        Assert.Equal(0, exitCode);
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal(["Passing Check"], outcomes.Keys);
        Assert.Equal("Passed", outcomes["Passing Check"]);
    }

    /// <summary>
    ///     Test that a valid configuration file causes the tool to run assertions and succeed.
    /// </summary>
    [Fact]
    public void IntegrationTest_ValidConfig_PassingAssertions_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file that satisfies the assertion
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "Copyright (c) DEMA Consulting");

        // Write a config that asserts the file exists and contains the expected text
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "License Check"
                files:
                  - pattern: "*.txt"
                    min: 1
                    text:
                      - contains: "Copyright"
            """);

        // Act
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that, when invoked with no arguments, the tool loads and executes the
    ///     <c>.fileassert.yaml</c> file from the current working directory.
    /// </summary>
    [Fact]
    public void IntegrationTest_DefaultBehavior_RunsConfigFromWorkingDirectory_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file that satisfies the assertion
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "Copyright (c) DEMA Consulting");

        // Write the default-named config in the working directory (no --config argument)
        File.WriteAllText(tempDir.GetFilePath(".fileassert.yaml"), """
            tests:
              - name: "License Check"
                files:
                  - pattern: "*.txt"
                    min: 1
                    text:
                      - contains: "Copyright"
            """);

        // Act: run with no arguments from the temporary working directory (child process only)
        var exitCode = Runner.RunInDirectory(
            out var _,
            tempDir.DirectoryPath,
            "dotnet",
            _dllPath);

        // Assert
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    ///     Test that a pattern that matches no file, with no min, max, or count, is reported as an error.
    /// </summary>
    [Fact]
    public void IntegrationTest_NoMatchingFiles_ReportsErrorAndReturnsNonZero()
    {
        // Arrange: a pattern with no count constraint that matches nothing
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "NoMatch"
                files:
                  - pattern: "nomatch/*.xyz"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: exit code 1 and the message names the pattern and the test
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: pattern 'nomatch/*.xyz' in test 'NoMatch' matched no files", output);
    }

    /// <summary>
    ///     Test that a pattern that matches no file passes when the entry states that with count 0 or max 0.
    /// </summary>
    [Fact]
    public void IntegrationTest_NoMatchingFiles_CountZero_ReturnsZero()
    {
        // Arrange: intended emptiness stated with count: 0 and max: 0
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Absent"
                files:
                  - pattern: "nomatch/*.xyz"
                    count: 0
                  - pattern: "other/*.xyz"
                    max: 0
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("matched no files", output);
    }

    /// <summary>
    ///     Test that an xml, html, json, or yaml query that declares no count, min, or max and matches nothing
    ///     is reported as an error that names the query.
    /// </summary>
    [Fact]
    public void IntegrationTest_NoMatchingQuery_ReportsErrorAndReturnsNonZero()
    {
        // Arrange: four documents, each queried for something absent, with no count constraint
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("data.xml"), "<root><item/></root>");
        File.WriteAllText(tempDir.GetFilePath("data.html"), "<html><body><p>x</p></body></html>");
        File.WriteAllText(tempDir.GetFilePath("data.json"), "{\"items\":[1]}");
        File.WriteAllText(tempDir.GetFilePath("data.yaml"), "items:\n  - a\n");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "NoMatchQuery"
                files:
                  - pattern: "data.xml"
                    count: 1
                    xml:
                      - query: "//missing-xml"
                  - pattern: "data.html"
                    count: 1
                    html:
                      - query: "//missing-html"
                  - pattern: "data.json"
                    count: 1
                    json:
                      - query: "missing-json"
                  - pattern: "data.yaml"
                    count: 1
                    yaml:
                      - query: "missing-yaml"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: exit code 1 and one message per query, each naming the query and the rule that failed
        Assert.Equal(1, exitCode);
        foreach (var query in new[] { "//missing-xml", "//missing-html", "missing-json", "missing-yaml" })
        {
            Assert.Contains($"query '{query}' matched nothing", output);
        }

        Assert.Contains("a query that declares none of count, min, or max must match at least once", output);
    }

    /// <summary>
    ///     Test that a query that matches nothing passes when the query states that with count 0, max 0, or min 0.
    /// </summary>
    [Fact]
    public void IntegrationTest_NoMatchingQuery_CountZero_ReturnsZero()
    {
        // Arrange: intended emptiness stated with count: 0, max: 0, and min: 0
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("data.xml"), "<root><item/></root>");
        File.WriteAllText(tempDir.GetFilePath("data.json"), "{\"items\":[1]}");
        File.WriteAllText(tempDir.GetFilePath("data.yaml"), "items:\n  - a\n");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "AbsentQuery"
                files:
                  - pattern: "data.xml"
                    count: 1
                    xml:
                      - query: "//missing"
                        count: 0
                  - pattern: "data.json"
                    count: 1
                    json:
                      - query: "missing"
                        max: 0
                  - pattern: "data.yaml"
                    count: 1
                    yaml:
                      - query: "missing"
                        min: 0
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("matched nothing", output);
    }

    /// <summary>
    ///     Test that the message of a query that matched nothing is recorded in both the TRX and JUnit results files.
    /// </summary>
    [Fact]
    public void IntegrationTest_NoMatchingQuery_ResultsFilesCarryFailureMessage()
    {
        // Arrange - an xml document that holds no 'missing' element, and a bare query for it
        using var tempDir = new TemporaryDirectory();
        var trxFile = tempDir.GetFilePath("results.trx");
        var xmlFile = tempDir.GetFilePath("results.xml");
        File.WriteAllText(tempDir.GetFilePath("data.xml"), "<root/>");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "NoMatchQuery"
                files:
                  - pattern: "data.xml"
                    count: 1
                    xml:
                      - query: "//missing"
            """);

        // Act - --silent does not stop the message reaching the files
        var trxExit = Runner.Run(
            out var _, "dotnet", _dllPath, "--silent", "--config", configPath, "--results", trxFile);
        var xmlExit = Runner.Run(
            out var _, "dotnet", _dllPath, "--silent", "--config", configPath, "--results", xmlFile);

        // Assert - exit codes are 1 and both files carry the message that names the query
        Assert.Equal(1, trxExit);
        Assert.Equal(1, xmlExit);
        var trx = System.Xml.Linq.XDocument.Load(trxFile);
        Assert.Contains(
            "query '//missing' matched nothing",
            trx.Descendants().First(e => e.Name.LocalName == "Message").Value);
        var failure = System.Xml.Linq.XDocument.Load(xmlFile).Descendants("failure").Single();
        Assert.Contains("query '//missing' matched nothing", (string?)failure.Attribute("message"));
    }

    /// <summary>
    ///     Test that a section written with no value is reported with its path, its location, and a hint.
    /// </summary>
    [Fact]
    public void IntegrationTest_EmptySection_ReportsLocationAndReturnsNonZero()
    {
        // Arrange: 'text:' has no value, which used to be ignored and pass without checking anything
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
                    text:
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Empty section 'text' in tests[0].files[0] (line 6, column 9)" +
            " - it would check nothing; add a check or remove it",
            output);
    }

    /// <summary>
    ///     Test that a scalar key written with no value is reported with its path and its location.
    /// </summary>
    [Fact]
    public void IntegrationTest_EmptyKey_ReportsNoValue()
    {
        // Arrange: 'min-size:' has no value, which used to leave the size unchecked
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
                    min-size:
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Key 'min-size' in tests[0].files[0] has no value (line 6, column 9)" +
            " - give it a value or remove it",
            output);
    }

    /// <summary>
    ///     Test that a configuration error stops the run before any results file is written.
    /// </summary>
    [Fact]
    public void IntegrationTest_EmptySection_WithResults_WritesNoResultsFile()
    {
        // Arrange: a configuration error, with a results file requested
        using var tempDir = new TemporaryDirectory();
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    text: []
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert: the configuration is rejected before any test runs, so there is no per-test result to record
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Empty section 'text'", output);
        Assert.False(File.Exists(resultsFile), "A configuration error must not write a results file");
    }

    /// <summary>
    ///     Test that a pdf block with no check is reported as an error.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfWithoutChecks_ReportsError()
    {
        // Arrange: a pdf block with only a password opens the file but checks nothing
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Pdf"
                files:
                  - pattern: "*.pdf"
                    pdf:
                      password: "secret"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: exit code 1, the message asks for a check, and the password is not echoed
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: PDF assertion must specify at least one check, such as 'pages', 'metadata', 'text', or 'well-formed'",
            output);
        Assert.DoesNotContain("secret", output);
    }

    /// <summary>
    ///     Test that an empty string as the value of a rule key is reported as an error that names the key
    ///     and gives its line and column.
    /// </summary>
    [Fact]
    public void IntegrationTest_EmptyRuleValue_ReportsError()
    {
        // Arrange: an empty 'contains' is always true and would check nothing
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
                    text:
                      - contains: ""
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Empty value for 'contains' in tests[0].files[0].text[0] (line 7, column 13) - give it a value or remove it",
            output);
    }

    /// <summary>
    ///     Test that a pattern inside a zip block that matches no entry is reported as an error naming the archive.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_EntryPatternMatchesNothing_ReportsError()
    {
        // Arrange: an archive without the entry the zip block asks for, and no count constraint
        using var tempDir = new TemporaryDirectory();
        using (var zip = ZipFile.Open(tempDir.GetFilePath("archive.zip"), ZipArchiveMode.Create))
        {
            zip.CreateEntry("readme.txt");
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "ZipEntry"
                files:
                  - pattern: "*.zip"
                    count: 1
                    zip:
                      files:
                        - pattern: "missing.txt"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: exit code 1 and the message names the pattern, the test, and the archive
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: pattern 'missing.txt' in test 'ZipEntry' matched no files in '", output);
        Assert.Contains("archive.zip", output);
    }

    /// <summary>
    ///     Test that a configuration with an empty tests list is reported as an error.
    /// </summary>
    [Fact]
    public void IntegrationTest_EmptySuite_ReportsErrorAndReturnsNonZero()
    {
        // Arrange: a configuration that defines no test
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, "tests: []");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Configuration must specify at least one test under 'tests:'", output);
    }

    /// <summary>
    ///     Test that a test that declares no files is reported as an error.
    /// </summary>
    [Fact]
    public void IntegrationTest_TestWithoutFiles_ReportsErrorAndReturnsNonZero()
    {
        // Arrange: a test with a name but no files
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Empty"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Test 'Empty' must specify at least one entry under 'files:'", output);
    }

    /// <summary>
    ///     Test that a name or tag filter that selects no test is reported as an error.
    /// </summary>
    [Fact]
    public void IntegrationTest_NoMatchingTest_ReportsErrorAndReturnsNonZero()
    {
        // Arrange: a valid passing configuration and a filter that names no test
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "nightly");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: no test matches 'nightly'", output);
    }

    /// <summary>
    ///     Test that a filter from the command line that holds control and bidirectional characters is echoed escaped in
    ///     the no-test-matches error, so the error is one line without them.
    /// </summary>
    [Fact]
    public void IntegrationTest_NoMatchingTest_FilterWithControlCharacters_IsEscaped()
    {
        // Arrange: a valid passing configuration and a filter with an escape character and a right-to-left override
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var logFile = tempDir.GetFilePath("run.log");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
            """);

        // Act
        var exitCode = Runner.Run(
            out var output, "dotnet", _dllPath, "--config", configPath, "--log", logFile, "bad\u001B[0m\u202E");

        // Assert: the filter is written as escape sequences on the console and in the log, which hold no raw control
        const string Expected = "Error: no test matches 'bad\\u001B[0m\\u202E'";
        Assert.Equal(1, exitCode);
        Assert.Contains(Expected, output);
        Assert.Contains(ReadLogLines(logFile), line => line == Expected);
        Assert.DoesNotContain('\u001B', File.ReadAllText(logFile));
        Assert.DoesNotContain('\u202E', File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that a configuration key that holds a line break (written as an escape in a quoted key) is reported as
    ///     exactly one error line, with the line break shown escaped, so the key cannot forge an error line.
    /// </summary>
    [Fact]
    public void IntegrationTest_UnknownKeyWithEscapedNewline_ReportsExactlyOneErrorLine()
    {
        // Arrange: a configuration whose only problem is a key that holds a line break and looks like an error line
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(
            configPath,
            "\"bad\\nError: forged\": 1\ntests:\n  - name: \"Present\"\n    files:\n      - pattern: \"present.txt\"\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: exactly one error line, which shows the line break as text, so the key forges no second one
        Assert.Equal(1, exitCode);
        var lines = output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(
            "Error: Unknown key 'bad\\nError: forged' at the top level (line 1, column 1) - remove it or turn it into a comment",
            Assert.Single(lines, line => line.StartsWith("Error: ", StringComparison.Ordinal)));
        Assert.Single(lines, line => line.Contains("forged", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that an escape character in the description of a failing test is escaped in the failure header on the
    ///     console and in the log file, so the header is one line without a raw control character.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingTestWithEscapeInDescription_HeaderIsEscaped()
    {
        // Arrange: a described test whose description holds an ANSI escape sequence and a line break
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("run.log");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(
            configPath,
            "tests:\n  - name: \"Docs\"\n    description: \"Red \\u001B[31mtext\\u001B[0m\\nsecond line\"\n" +
            "    files:\n      - pattern: \"a-*.none\"\n");
        const string Header = "Test 'Docs' failed - description: Red \\u001B[31mtext\\u001B[0m second line";

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--log", logFile);

        // Assert: the header is one escaped line on the console and in the log, which hold no raw escape character
        Assert.Equal(1, exitCode);
        Assert.Contains(Header, output);
        Assert.Contains(ReadLogLines(logFile), line => line == Header);
        Assert.DoesNotContain('\u001B', File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that an oversized test name, description, and pattern from the configuration are cut with the ellipsis
    ///     in the failure header and in the error line on the console and in the log, and that the full name given as a
    ///     filter still selects the test.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingTestWithOversizedNameDescriptionAndPattern_MessagesAreBounded()
    {
        // Arrange: a test whose name has 250 characters, whose description folds to 499 characters, and whose pattern has 256
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("run.log");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        var name = new string('n', 250);
        var description = string.Join(' ', Enumerable.Repeat("word", 100));
        var pattern = new string('q', 250) + "*.none";
        File.WriteAllText(
            configPath,
            $"tests:\n  - name: \"{name}\"\n    description: \"{description}\"\n    files:\n      - pattern: \"{pattern}\"\n");
        var shownName = name[..200] + "...";
        var header = $"Test '{shownName}' failed - description: {description[..200]}...";
        var error = $"Error: pattern '{pattern[..200]}...' in test '{shownName}' matched no files";

        // Act: run all tests, then run only the test selected by its full name
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--log", logFile);
        var filteredExit = Runner.Run(out var filteredOutput, "dotnet", _dllPath, "--config", configPath, name);

        // Assert: the header and the error show the bounded text on the console and in the log
        Assert.Equal(1, exitCode);
        Assert.Contains(header, output);
        Assert.Contains(error, output);
        Assert.Contains(ReadLogLines(logFile), line => line == header);
        Assert.Contains(ReadLogLines(logFile), line => line == error);
        Assert.DoesNotContain(new string('n', 201), output);

        // The full name selects the test (it runs and fails), so matching did not use the bounded text
        Assert.Equal(1, filteredExit);
        Assert.Contains(header, filteredOutput);
        Assert.DoesNotContain("no test matches", filteredOutput);
    }

    /// <summary>
    ///     Test that an explicit configuration file path that is very long and names no file is cut with the ellipsis
    ///     in the error.
    /// </summary>
    [Fact]
    public void IntegrationTest_MissingConfigFileWithVeryLongPath_ErrorIsBounded()
    {
        // Arrange: a path of 700 characters that names no file
        using var tempDir = new TemporaryDirectory();
        var path = tempDir.GetFilePath(string.Join('/', Enumerable.Repeat(new string('d', 100), 7)) + "/missing.yaml");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", path);

        // Assert: the first 512 characters of the path and the ellipsis
        Assert.Equal(1, exitCode);
        Assert.Contains($"Configuration file not found: '{path[..512]}...'", output);
    }

    /// <summary>
    ///     Test that an unknown key is reported with its path, its location, and a suggestion.
    /// </summary>
    [Fact]
    public void IntegrationTest_UnknownKey_ReportsLocationAndSuggestion()
    {
        // Arrange: a file entry with a misspelled optional key, which used to be ignored silently
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
                    szie: 100
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Unknown key 'szie' in tests[0].files[0] (line 6, column 9) - did you mean 'min-size'?", output);
    }

    /// <summary>
    ///     Test that a misspelled top-level key is reported as an unknown key, not as a missing tests list.
    /// </summary>
    [Fact]
    public void IntegrationTest_UnknownTopLevelKey_MisspelledTests_ReportsUnknownKey()
    {
        // Arrange: the only key is 'teests', so the file has no 'tests' key either
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            teests:
              - name: "Present"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Unknown key 'teests' at the top level (line 1, column 1) - did you mean 'tests'?", output);
        Assert.DoesNotContain("at least one test", output);
    }

    /// <summary>
    ///     Test that several unknown keys are each reported on their own error line, in document order, with a
    ///     suggestion when a known key is close and the advice to remove the key otherwise.
    /// </summary>
    [Fact]
    public void IntegrationTest_SeveralUnknownKeys_ReportsEachWithHintOrSuggestion()
    {
        // Arrange: a misspelled key, a key that matches nothing, and a misspelled test key
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                tag: [smoke]
                files:
                  - pattern: "present.txt"
                    szie: 100
                    description: "A note"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: one error line for each, in the order of the file, and nothing ran
        Assert.Equal(1, exitCode);
        var lines = output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("Error: ", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(3, lines.Length);
        Assert.Equal("Error: Unknown key 'tag' in tests[0] (line 3, column 5) - did you mean 'tags'?", lines[0]);
        Assert.Equal(
            "Error: Unknown key 'szie' in tests[0].files[0] (line 6, column 9) - did you mean 'min-size'?", lines[1]);
        Assert.Equal(
            "Error: Unknown key 'description' in tests[0].files[0] (line 7, column 9)" +
            " - remove it or turn it into a comment",
            lines[2]);
    }

    /// <summary>
    ///     Test that more than twenty configuration errors are reported as twenty error lines followed by the count
    ///     of the rest.
    /// </summary>
    [Fact]
    public void IntegrationTest_MoreThanTwentyErrors_ReportsCapAndRemainder()
    {
        // Arrange: 25 unknown keys that match no known key
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        var yaml = new System.Text.StringBuilder("tests:\n  - name: \"Many\"\n    files:\n      - pattern: \"*.txt\"\n");
        for (var index = 1; index <= 25; index++)
        {
            yaml.Append("        bogus").Append(index).Append(": 1\n");
        }

        File.WriteAllText(configPath, yaml.ToString());

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: exit code 1, twenty findings in document order, then the remainder
        Assert.Equal(1, exitCode);
        var lines = output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("Error: ", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(21, lines.Length);
        Assert.StartsWith("Error: Unknown key 'bogus1' ", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Error: Unknown key 'bogus20' ", lines[19], StringComparison.Ordinal);
        Assert.Equal("Error: ... and 5 more", lines[20]);
        Assert.DoesNotContain("bogus21", output);
    }

    /// <summary>
    ///     Test that a YAML syntax error is reported alone, even when the text before it has schema errors.
    /// </summary>
    [Fact]
    public void IntegrationTest_YamlSyntaxError_ReportsOnlyYamlError()
    {
        // Arrange: an unknown key, then a flow sequence that is never closed
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, "bogus: 1\ntests: [a, b\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert: one error line, from the YAML parser
        Assert.Equal(1, exitCode);
        var lines = output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("Error: ", StringComparison.Ordinal))
            .ToArray();
        Assert.Single(lines);
        Assert.DoesNotContain("Unknown key", output);
    }

    /// <summary>
    ///     Test that a text rule with more than one key is reported as an error that names the keys.
    /// </summary>
    [Fact]
    public void IntegrationTest_MultiKeyRule_ReportsKeys()
    {
        // Arrange: a rule that would pass on 'contains' alone and fail on 'matches' alone
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "hello");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Present"
                files:
                  - pattern: "present.txt"
                    count: 1
                    text:
                      - contains: "hello"
                        matches: "qqq"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Rule must specify only one key, but specifies 'contains' and 'matches'", output);
    }

    /// <summary>
    ///     Test that a missing default configuration file is reported as an error that keeps the guidance.
    /// </summary>
    [Fact]
    public void IntegrationTest_MissingDefaultConfig_ReportsErrorAndReturnsNonZero()
    {
        // Arrange: an empty working directory, so the default configuration file does not exist
        using var tempDir = new TemporaryDirectory();
        // Act: run with no arguments from the empty directory (child process only)
        var exitCode = Runner.RunInDirectory(out var output, tempDir.DirectoryPath, "dotnet", _dllPath);

        // Assert: exit code 1 and an error that keeps the guidance
        Assert.Equal(1, exitCode);
        Assert.Contains("No configuration file found at '.fileassert.yaml'", output);
        Assert.Contains("specify one with '--config <file>'", output);
    }

    /// <summary>
    ///     Test that the tool returns a non-zero exit code when a valid configuration's
    ///     assertions fail.
    /// </summary>
    [Fact]
    public void IntegrationTest_ValidConfig_FailingAssertions_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file that does NOT satisfy the assertion
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");

        // Write a config that asserts the file contains text it does not contain
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "License Check"
                files:
                  - pattern: "*.txt"
                    text:
                      - contains: "Copyright"
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the missing text
        Assert.Equal(1, exitCode);
        Assert.Contains("does not contain expected text 'Copyright'", output);
    }

    /// <summary>
    ///     Test that passing file assertions write a TRX results file with Passed outcomes.
    /// </summary>
    [Fact]
    public void IntegrationTest_PassingAssertions_WritesTrxWithPassedResults()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var resultsFile = tempDir.GetFilePath("results.trx");
        // Create a file that satisfies the assertion
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "Copyright (c) DEMA Consulting");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "LicenseCheck"
                files:
                  - pattern: "*.txt"
                    min: 1
                    text:
                      - contains: "Copyright"
            """);

        // Act
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--config",
            configPath,
            "--results",
            resultsFile);

        // Assert - exit code 0 and TRX file contains LicenseCheck with Passed outcome
        Assert.Equal(0, exitCode);
        Assert.True(File.Exists(resultsFile), "Results file was not created");
        var trxContent = File.ReadAllText(resultsFile);
        Assert.Contains("LicenseCheck", trxContent);
        Assert.Contains("outcome=\"Passed\"", trxContent);

    }

    /// <summary>
    ///     Test that failing file assertions write a JUnit results file with failure entries.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingAssertions_WritesJUnitWithFailedResults()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var resultsFile = tempDir.GetFilePath("results.xml");
        // Create a file that does NOT satisfy the assertion
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "LicenseCheck"
                files:
                  - pattern: "*.txt"
                    text:
                      - contains: "Copyright"
            """);

        // Act
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--silent",
            "--config",
            configPath,
            "--results",
            resultsFile);

        // Assert - non-zero exit code and JUnit file contains LicenseCheck with a failure entry
        Assert.NotEqual(0, exitCode);
        Assert.True(File.Exists(resultsFile), "Results file was not created");
        var xmlContent = File.ReadAllText(resultsFile);
        Assert.Contains("LicenseCheck", xmlContent);
        Assert.Contains("failures=\"1\"", xmlContent);

    }

    /// <summary>
    ///     Test that failing file assertions record the failure message in both the TRX and JUnit results files.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingAssertions_ResultsFilesCarryFailureMessage()
    {
        // Arrange - a file that does NOT satisfy the assertion
        using var tempDir = new TemporaryDirectory();
        var trxFile = tempDir.GetFilePath("results.trx");
        var xmlFile = tempDir.GetFilePath("results.xml");
        File.WriteAllText(tempDir.GetFilePath("sample.txt"), "no license here");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "LicenseCheck"
                files:
                  - pattern: "*.txt"
                    text:
                      - contains: "Copyright"
            """);

        // Act - the --result alias and --silent do not stop the messages reaching the files
        var trxExit = Runner.Run(
            out var _, "dotnet", _dllPath, "--silent", "--config", configPath, "--result", trxFile);
        var xmlExit = Runner.Run(
            out var _, "dotnet", _dllPath, "--silent", "--config", configPath, "--results", xmlFile);

        // Assert - exit codes are unchanged and both files carry a non-empty failure message
        Assert.Equal(1, trxExit);
        Assert.Equal(1, xmlExit);
        var trx = System.Xml.Linq.XDocument.Load(trxFile);
        Assert.Contains(
            "Copyright",
            trx.Descendants().First(e => e.Name.LocalName == "Message").Value);
        var failure = System.Xml.Linq.XDocument.Load(xmlFile).Descendants("failure").Single();
        Assert.Contains("Copyright", (string?)failure.Attribute("message"));
    }

    /// <summary>
    ///     Reads the lines of a log file written by the tool.
    /// </summary>
    /// <param name="logFile">The log file.</param>
    /// <returns>The lines of the log, without line terminators.</returns>
    private static string[] ReadLogLines(string logFile) => File.ReadAllLines(logFile);

    /// <summary>
    ///     Test that a failing test with a description is introduced by one header line that carries the description,
    ///     on the console and in the log file, once for the test and directly before its first error line.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingDescribedTest_ShowsDescriptionOnConsoleAndLog()
    {
        // Arrange - a described test with two failing entries
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("run.log");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Docs"
                description: The documentation files are generated
                files:
                  - pattern: "a-*.none"
                  - pattern: "b-*.none"
            """);
        const string Header = "Test 'Docs' failed - description: The documentation files are generated";

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--log", logFile);

        // Assert - exit code 1, the header on the console, and in the log once, directly before the first error
        Assert.Equal(1, exitCode);
        Assert.Contains(Header, output);
        var lines = ReadLogLines(logFile);
        var headerIndex = Array.IndexOf(lines, Header);
        Assert.True(headerIndex >= 0, "The header is missing from the log");
        Assert.Equal(1, lines.Count(l => l == Header));
        Assert.Contains("pattern 'a-*.none' in test 'Docs' matched no files", lines[headerIndex + 1], StringComparison.Ordinal);
        Assert.Contains("pattern 'b-*.none' in test 'Docs' matched no files", lines[headerIndex + 2], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a failing test without a description is introduced by a header that names only the test, with no
    ///     separator, placeholder, or empty line.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingTestWithoutDescription_ShowsNameOnlyHeader()
    {
        // Arrange - a test without a description whose only entry fails
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("run.log");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Docs"
                files:
                  - pattern: "a-*.none"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--log", logFile);

        // Assert - the header line is exactly the name-only text and the error line follows it directly
        Assert.Equal(1, exitCode);
        Assert.Contains("Test 'Docs' failed", output);
        Assert.DoesNotContain("description", output, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("(none)", output);
        var lines = ReadLogLines(logFile);
        var headerIndex = Array.IndexOf(lines, "Test 'Docs' failed");
        Assert.True(headerIndex >= 0, "The name-only header is missing from the log");
        Assert.Contains("pattern 'a-*.none' in test 'Docs' matched no files", lines[headerIndex + 1], StringComparison.Ordinal);
        Assert.DoesNotContain(lines.Skip(headerIndex), string.IsNullOrWhiteSpace);
    }

    /// <summary>
    ///     Test that a passing test writes no header, with or without a description.
    /// </summary>
    [Fact]
    public void IntegrationTest_PassingTest_ShowsNoHeader()
    {
        // Arrange - a described test and a test without a description that both pass
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Described"
                description: The present file exists
                files:
                  - pattern: "present.txt"
                    count: 1
              - name: "Plain"
                files:
                  - pattern: "present.txt"
                    count: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - nothing mentions a failure or the description
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("failed", output);
        Assert.DoesNotContain("The present file exists", output);
    }

    /// <summary>
    ///     Test that with <c>--silent</c> the failure header is not written to the console but is in the log file.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingDescribedTest_Silent_LogOnly()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("run.log");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Docs"
                description: The documentation files are generated
                files:
                  - pattern: "a-*.none"
            """);

        // Act
        var exitCode = Runner.Run(
            out var output, "dotnet", _dllPath, "--silent", "--config", configPath, "--log", logFile);

        // Assert - the console is silent, the log has the header, and the exit code is the same as without it
        Assert.Equal(1, exitCode);
        Assert.Equal(string.Empty, output);
        Assert.Contains(
            "Test 'Docs' failed - description: The documentation files are generated",
            ReadLogLines(logFile));
    }

    /// <summary>
    ///     Test that a failing test records its header first in the failure message of the TRX and JUnit results
    ///     files, and that the passing test beside it carries no message.
    /// </summary>
    [Fact]
    public void IntegrationTest_FailingDescribedTest_ResultsFilesCarryHeader()
    {
        // Arrange - a failing described test, a failing test without a description, and a passing test
        using var tempDir = new TemporaryDirectory();
        var trxFile = tempDir.GetFilePath("results.trx");
        var xmlFile = tempDir.GetFilePath("results.xml");
        File.WriteAllText(tempDir.GetFilePath("present.txt"), "present");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Described"
                description: The documentation files are generated
                files:
                  - pattern: "a-*.none"
              - name: "Plain"
                files:
                  - pattern: "b-*.none"
              - name: "Passing"
                description: The present file exists
                files:
                  - pattern: "present.txt"
                    count: 1
            """);

        // Act
        var trxExit = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath, "--results", trxFile);
        var xmlExit = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath, "--results", xmlFile);

        // Assert - exit codes are unchanged and each failure message begins with its header
        Assert.Equal(1, trxExit);
        Assert.Equal(1, xmlExit);
        var trxMessages = System.Xml.Linq.XDocument.Load(trxFile).Descendants()
            .Where(e => e.Name.LocalName == "Message")
            .Select(e => e.Value)
            .ToList();
        Assert.Equal(2, trxMessages.Count);
        Assert.StartsWith("Test 'Described' failed - description: The documentation files are generated", trxMessages[0], StringComparison.Ordinal);
        Assert.StartsWith("Test 'Plain' failed", trxMessages[1], StringComparison.Ordinal);
        var failures = System.Xml.Linq.XDocument.Load(xmlFile).Descendants("failure").ToList();
        Assert.Equal(2, failures.Count);
        Assert.StartsWith("Test 'Described' failed - description: The documentation files are generated", (string?)failures[0].Attribute("message"), StringComparison.Ordinal);
        Assert.StartsWith("Test 'Plain' failed", (string?)failures[1].Attribute("message"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a multi-line description is shown as one line with its whitespace collapsed.
    /// </summary>
    [Fact]
    public void IntegrationTest_MultiLineDescription_HeaderIsOneLine()
    {
        // Arrange - a folded double-quoted description over two lines, and a failing entry
        using var tempDir = new TemporaryDirectory();
        var logFile = tempDir.GetFilePath("run.log");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Docs"
                description: "The documentation is generated and
                  contains the dependency report"
                files:
                  - pattern: "a-*.none"
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath, "--log", logFile);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Test 'Docs' failed - description: The documentation is generated and contains the dependency report",
            ReadLogLines(logFile));
    }

    /// <summary>
    ///     Test that a blank description is reported as a configuration error with its location.
    /// </summary>
    [Fact]
    public void IntegrationTest_BlankDescription_ReportsLocation()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Docs"
                description: ""
                files:
                  - pattern: "*.txt"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Empty value for 'description' in tests[0] (line 3, column 5) - give it a value or remove it",
            output);
    }

    /// <summary>
    ///     Test that a test name written over several lines is reported with its location, so the failure header
    ///     and the results can never be broken by a line break in the name.
    /// </summary>
    [Fact]
    public void IntegrationTest_MultiLineTestName_ReportsLocation()
    {
        // Arrange - a block scalar name with two lines
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: |\n      Docs\n      more\n    files:\n      - pattern: \"*.txt\"\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Test name in tests[0] (line 2, column 5) must be a single line without control characters",
            output);
    }

    /// <summary>
    ///     Test that an unknown key and the unsupported tag in its value are both reported, and that a key is
    ///     reported before the tag of its own value, in the order of the file.
    /// </summary>
    [Fact]
    public void IntegrationTest_UnknownKeyWithTag_ReportsKeyAndTagInDocumentOrder()
    {
        // Arrange - an unknown key with a tagged value, then an empty section with a tagged value
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(
            configPath,
            "bogus: !custom x\ntests:\n  - name: Docs\n    files:\n      - pattern: \"*.txt\"\n        pdf: !other {}\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        var lines = output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("Error: ", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(4, lines.Length);
        Assert.StartsWith("Error: Unknown key 'bogus' at the top level (line 1, column 1)", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Error: Unknown tag '!custom' in bogus (line 1, column 8)", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("Error: Empty section 'pdf' in tests[0].files[0] (line 6, column 9)", lines[2], StringComparison.Ordinal);
        Assert.StartsWith("Error: Unknown tag '!other' in tests[0].files[0].pdf (line 6, column 14)", lines[3], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a description on a file entry is reported as an unknown key, because only a test has one.
    /// </summary>
    [Fact]
    public void IntegrationTest_DescriptionOnFileEntry_ReportsUnknownKey()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Docs"
                files:
                  - pattern: "*.txt"
                    description: Why
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Unknown key 'description' in tests[0].files[0] (line 5, column 9)" +
            " - remove it or turn it into a comment",
            output);
    }

    /// <summary>
    ///     Test that a minimum file count constraint returns a non-zero exit code when too few files are found.
    /// </summary>
    [Fact]
    public void IntegrationTest_MinCountConstraint_TooFewFiles_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create no files when the test requires at least one
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "RequiredFileCheck"
                files:
                  - pattern: "*.txt"
                    min: 1
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the unmet minimum
        Assert.Equal(1, exitCode);
        Assert.Contains("matched 0 file(s), but expected at least 1", output);
    }

    /// <summary>
    ///     Test that a maximum file count constraint returns a non-zero exit code when exceeded.
    /// </summary>
    [Fact]
    public void IntegrationTest_MaxCountConstraint_TooManyFiles_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create two files when the test asserts at most one
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "content a");
        File.WriteAllText(tempDir.GetFilePath("b.txt"), "content b");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "UniqueFileCheck"
                files:
                  - pattern: "*.txt"
                    max: 1
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the exceeded maximum
        Assert.Equal(1, exitCode);
        Assert.Contains("matched 2 file(s), but expected at most 1", output);
    }

    /// <summary>
    ///     Test that a regex rule returns a zero exit code when file content matches the pattern.
    /// </summary>
    [Fact]
    public void IntegrationTest_RegexRule_MatchingContent_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file whose content matches the regex pattern
        File.WriteAllText(tempDir.GetFilePath("version.txt"), "Version: 1.2.3");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "VersionFormatCheck"
                files:
                  - pattern: "version.txt"
                    text:
                      - matches: "\\d+\\.\\d+\\.\\d+"
            """);

        // Act
        var exitCode = Runner.Run(
            out var _,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a regex rule returns a non-zero exit code when file content does not match the pattern.
    /// </summary>
    [Fact]
    public void IntegrationTest_RegexRule_NonMatchingContent_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file whose content does NOT match the version regex
        File.WriteAllText(tempDir.GetFilePath("version.txt"), "no version here");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "VersionFormatCheck"
                files:
                  - pattern: "version.txt"
                    text:
                      - matches: "\\d+\\.\\d+\\.\\d+"
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the pattern that did not match
        Assert.Equal(1, exitCode);
        Assert.Contains("does not match pattern", output);
    }

    /// <summary>
    ///     Test that an exact count constraint returns a non-zero exit code when file count is wrong.
    /// </summary>
    [Fact]
    public void IntegrationTest_ExactCountConstraint_WrongCount_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create two files when the test asserts exactly one
        File.WriteAllText(tempDir.GetFilePath("a.txt"), "content a");
        File.WriteAllText(tempDir.GetFilePath("b.txt"), "content b");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "ExactCountCheck"
                files:
                  - pattern: "*.txt"
                    count: 1
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the expected exact count
        Assert.Equal(1, exitCode);
        Assert.Contains("matched 2 file(s), but expected exactly 1", output);
    }

    /// <summary>
    ///     Test that a min-size constraint returns a non-zero exit code when file is too small.
    /// </summary>
    [Fact]
    public void IntegrationTest_FileSizeConstraints_TooSmall_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create an empty file when the test requires at least 10 bytes
        File.WriteAllText(tempDir.GetFilePath("empty.txt"), string.Empty);

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "MinSizeCheck"
                files:
                  - pattern: "*.txt"
                    min-size: 10
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the minimum size
        Assert.Equal(1, exitCode);
        Assert.Contains("is 0 byte(s), which is less than the minimum 10 bytes", output);
    }

    /// <summary>
    ///     Test that a max-size constraint returns a non-zero exit code when file is too large.
    /// </summary>
    [Fact]
    public void IntegrationTest_FileSizeConstraints_TooLarge_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file with content larger than 5 bytes
        File.WriteAllText(tempDir.GetFilePath("large.txt"), "this content is more than five bytes");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "MaxSizeCheck"
                files:
                  - pattern: "*.txt"
                    max-size: 5
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the maximum size
        Assert.Equal(1, exitCode);
        Assert.Contains("which exceeds the maximum 5 bytes", output);
    }

    /// <summary>
    ///     Test that a does-not-contain rule returns a non-zero exit code when forbidden text is present.
    /// </summary>
    [Fact]
    public void IntegrationTest_DoesNotContainRule_ForbiddenTextPresent_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file that contains the forbidden text
        File.WriteAllText(tempDir.GetFilePath("config.txt"), "password123=secret");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "NoSecretsCheck"
                files:
                  - pattern: "*.txt"
                    text:
                      - does-not-contain: "password123"
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the forbidden text
        Assert.Equal(1, exitCode);
        Assert.Contains("contains forbidden text 'password123'", output);
    }

    /// <summary>
    ///     Test that a does-not-contain-regex rule returns a non-zero exit code when the forbidden pattern matches.
    /// </summary>
    [Fact]
    public void IntegrationTest_DoesNotContainRegexRule_ForbiddenPatternMatches_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        // Create a file that matches the forbidden pattern
        File.WriteAllText(tempDir.GetFilePath("app.log"), "FATAL: unexpected error occurred");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "NoFatalErrorsCheck"
                files:
                  - pattern: "*.log"
                    text:
                      - does-not-contain-regex: "FATAL|ERROR"
            """);

        // Act
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert - exit code 1 and the message names the forbidden pattern
        Assert.Equal(1, exitCode);
        Assert.Contains("matches forbidden pattern 'FATAL|ERROR'", output);
    }

    /// <summary>
    ///     Test that an XML assert with a passing query returns a zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_XmlAssert_PassingQuery_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("config.xml"), """
            <configuration>
              <setting key="env">production</setting>
            </configuration>
            """);

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "XmlCheck"
                files:
                  - pattern: "*.xml"
                    xml:
                      - query: "//configuration/setting"
                        min: 1
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that an XML assert with an invalid XML file returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_XmlAssert_InvalidFile_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("config.xml"), "this is not xml <<>>");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "XmlCheck"
                files:
                  - pattern: "*.xml"
                    xml:
                      - query: "//configuration"
                        min: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message says the file is not an XML document
        Assert.Equal(1, exitCode);
        Assert.Contains("config.xml' could not be parsed as an XML document", output);
    }

    /// <summary>
    ///     Test that an HTML assert with a passing query returns a zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_HtmlAssert_PassingQuery_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("index.html"), """
            <html>
              <head><title>Test Page</title></head>
              <body><p>Hello</p></body>
            </html>
            """);

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "HtmlCheck"
                files:
                  - pattern: "*.html"
                    html:
                      - query: "//head/title"
                        count: 1
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a YAML assert with a passing dot-notation query returns a zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_YamlAssert_PassingQuery_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("appsettings.yaml"), """
            server:
              host: localhost
              port: 8080
            """);

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "YamlCheck"
                files:
                  - pattern: "appsettings.yaml"
                    yaml:
                      - query: "server.host"
                        count: 1
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a JSON assert with a passing dot-notation query returns a zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_JsonAssert_PassingQuery_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("appsettings.json"), """
            {
              "ConnectionStrings": {
                "DefaultConnection": "Server=localhost"
              }
            }
            """);

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "JsonCheck"
                files:
                  - pattern: "appsettings.json"
                    json:
                      - query: "ConnectionStrings"
                        count: 1
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a ZIP assert with a passing entry query returns a zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_PassingQuery_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var zipPath = tempDir.GetFilePath("archive.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            zip.CreateEntry("readme.txt");
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: ZipCheck
                files:
                  - pattern: "*.zip"
                    zip:
                      files:
                        - pattern: "*.txt"
                          min: 1
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a ZIP assert with an invalid zip file returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_InvalidFile_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var invalidZipPath = tempDir.GetFilePath("invalid.zip");
        File.WriteAllText(invalidZipPath, "this is not a zip file");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: ZipInvalidCheck
                files:
                  - pattern: "*.zip"
                    zip:
                      files:
                        - pattern: "*.txt"
                          min: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message says the file is not a readable zip archive
        Assert.Equal(1, exitCode);
        Assert.Contains("invalid.zip' could not be read as a zip archive", output);
    }

    /// <summary>
    ///     Test that an HTML assert whose XPath query matches zero elements with min:1 returns a
    ///     non-zero exit code. HtmlAgilityPack parses leniently, so this exercises the zero-match
    ///     assertion-failure path rather than a parse-failure path.
    /// </summary>
    [Fact]
    public void IntegrationTest_HtmlAssert_ZeroMatchingElements_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("index.html"), """
            <html>
              <head><title>Test Page</title></head>
              <body><p>Hello</p></body>
            </html>
            """);

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "HtmlInvalidCheck"
                files:
                  - pattern: "*.html"
                    html:
                      - query: "//nonexistentElement"
                        min: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message names the query that matched nothing
        Assert.Equal(1, exitCode);
        Assert.Contains("query '//nonexistentElement' returned 0 result(s) which is below the minimum of 1", output);
    }

    /// <summary>
    ///     Test that a YAML assert with an invalid YAML file returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_YamlAssert_InvalidFile_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("invalid.yaml"), "server: [host, port\nother: value\n");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "YamlInvalidCheck"
                files:
                  - pattern: "invalid.yaml"
                    yaml:
                      - query: "server.host"
                        count: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message says the file is not a YAML document
        Assert.Equal(1, exitCode);
        Assert.Contains("invalid.yaml' could not be parsed as a YAML document", output);
    }

    /// <summary>
    ///     Test that a JSON assert with an invalid JSON file returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_JsonAssert_InvalidFile_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("invalid.json"), "{invalid json");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "JsonInvalidCheck"
                files:
                  - pattern: "invalid.json"
                    json:
                      - query: "ConnectionStrings"
                        count: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message says the file is not a JSON document
        Assert.Equal(1, exitCode);
        Assert.Contains("invalid.json' could not be parsed as a JSON document", output);
    }

    /// <summary>
    ///     Test that a PDF assert with a failing page-count assertion returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfAssert_FailingAssertion_ReturnsNonZero()
    {
        // Arrange - build a valid single-page PDF and assert a minimum of 2 pages (will fail)
        using var tempDir = new TemporaryDirectory();
        var pdfPath = tempDir.GetFilePath("report.pdf");
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        File.WriteAllBytes(pdfPath, document.ToArray());

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "PdfCheck"
                files:
                  - pattern: "*.pdf"
                    pdf:
                      pages:
                        min: 2
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message names the page count and the minimum
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF has 1 page(s) which is below the minimum of 2", output);
    }

    /// <summary>
    ///     Test that a PDF assert with an invalid file returns a non-zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfAssert_InvalidFile_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("report.pdf"), "not a real pdf");

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "PdfCheck"
                files:
                  - pattern: "*.pdf"
                    pdf:
                      pages:
                        min: 1
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message says the file could not be read as a PDF
        Assert.Equal(1, exitCode);
        Assert.Contains("report.pdf' could not be parsed as a PDF document", output);
    }

    /// <summary>
    ///     Builds a PDF document that satisfies every document check of
    ///     <see cref="WriteDocumentChecksConfig"/>: tagged, PDF/UA and PDF/A-3B claims, a language, one
    ///     attachment, and two bookmarks.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildDocumentChecksPdf()
    {
        using var document = PdfDocument.Create();
        document.Language = "en-US";
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        var structure = document.StructureBuilder;
        structure.EnablePdfUa("Checks");
        var root = structure.BeginElement(PdfStandardStructureType.Document);
        var paragraph = structure.BeginElement(PdfStandardStructureType.P, root);
        using (content.Tag(paragraph))
        {
            content.BeginText()
                .SetFont(PdfStandardFont.Helvetica, 12)
                .MoveText(50, 700)
                .ShowText("Checked body text")
                .EndText();
        }

        paragraph.End();
        root.End();
        content.Finish();
        document.EmbeddedFileBuilder.Add("data.txt", "data"u8.ToArray(), PdfEmbeddedFileOptions.Default);
        document.OutlineBuilder.Add("One", PdfDestinationTarget.Fit(page));
        document.OutlineBuilder.Add("Two", PdfDestinationTarget.Fit(page));
        document.EnablePdfA(PdfAConformance.A3b);
        return document.ToArray();
    }

    /// <summary>
    ///     Writes a configuration that applies every document-level PDF check to <c>*.pdf</c>.
    /// </summary>
    /// <param name="directory">The directory holding the configuration.</param>
    /// <param name="versionMin">The minimum version text.</param>
    /// <returns>The path of the configuration file.</returns>
    private static string WriteDocumentChecksConfig(TemporaryDirectory directory, string versionMin = "1.4")
    {
        var configPath = directory.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, $"""
            tests:
              - name: "PdfDocumentChecks"
                files:
                  - pattern: "*.pdf"
                    min: 1
                    pdf:
                      version:
                        min: "{versionMin}"
                        max: 2.0
                      tagged: true
                      encrypted: false
                      conformance:
                        pdfa: 3b
                        pdfua: 1
                      attachments:
                        min: 1
                        max: 1
                      bookmarks:
                        min: 2
                      form-fields:
                        max: 0
                      well-formed: true
                      text-complete: true
                      hidden-text: false
                      metadata:
                        - field: Language
                          matches: "^en"
            """);
        return configPath;
    }

    /// <summary>
    ///     Test that a PDF satisfying every document-level check returns zero.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfDocumentChecks_AllChecksSatisfied_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("report.pdf"), BuildDocumentChecksPdf());
        var configPath = WriteDocumentChecksConfig(tempDir);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.True(exitCode == 0, output);
    }

    /// <summary>
    ///     Test that a PDF violating the document-level checks returns non-zero and reports each violated check.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfDocumentChecks_ViolatedChecks_ReportsEachFailure()
    {
        // Arrange - a plain PDF: not tagged, no conformance claims, no attachments, no bookmarks, no language
        using var tempDir = new TemporaryDirectory();
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.A4);
            File.WriteAllBytes(tempDir.GetFilePath("report.pdf"), document.ToArray());
        }

        var configPath = WriteDocumentChecksConfig(tempDir);
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, "--silent", "--log", logPath, "--config", configPath);

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("is not a tagged PDF but is required to be", log);
        Assert.Contains("does not claim PDF/A conformance", log);
        Assert.Contains("does not claim PDF/UA conformance", log);
        Assert.Contains("0 attachment(s) which is below the minimum of 1", log);
        Assert.Contains("0 bookmark(s) which is below the minimum of 2", log);
        Assert.Contains("PDF metadata 'Language' does not match '^en'", log);
    }

    /// <summary>
    ///     Test that an invalid document-check value is reported as a configuration error.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfDocumentChecks_InvalidConfiguration_ReportsConfigurationError()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("report.pdf"), BuildDocumentChecksPdf());
        var configPath = WriteDocumentChecksConfig(tempDir, "one.four");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error:", output);
        Assert.Contains("'one.four' is not a valid version", output);
    }

    /// <summary>
    ///     Test that a PDF failing a document check fails only its own test: the other test still runs and
    ///     is recorded as passed in the results file.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfDocumentChecks_FailingFile_OtherTestsStillRun()
    {
        // Arrange - the first test fails a check, the second passes
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("bad.pdf"), BuildPlainPdf());
        File.WriteAllBytes(tempDir.GetFilePath("good.pdf"), BuildDocumentChecksPdf());
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "FailingPdfTest"
                files:
                  - pattern: "bad.pdf"
                    min: 1
                    pdf:
                      tagged: true
              - name: "PassingPdfTest"
                files:
                  - pattern: "good.pdf"
                    min: 1
                    pdf:
                      tagged: true
                      well-formed: true
            """);
        var resultsPath = tempDir.GetFilePath("results.trx");

        // Act
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, "--silent", "--config", configPath, "--results", resultsPath);

        // Assert
        var trx = File.ReadAllText(resultsPath);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("FailingPdfTest", trx);
        Assert.Contains("PassingPdfTest", trx);
        Assert.Contains("Failed", trx);
        Assert.Contains("Passed", trx);
    }

    /// <summary>
    ///     Builds a blank-page PDF document that the PDF/A-3 and PDF/UA problem checks both find clean:
    ///     PDF/A-3B, tagged with an empty document element, with a language and a title.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildConformanceCleanPdf()
    {
        using var document = PdfDocument.Create();
        document.Language = "en-US";
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var structure = document.StructureBuilder;
        structure.EnablePdfUa("Archive");
        structure.BeginElement(PdfStandardStructureType.Document).End();
        content.Finish();
        document.EnablePdfA(PdfAConformance.A3b);
        return document.ToArray();
    }

    /// <summary>
    ///     Builds a blank-page PDF document whose XMP metadata claims PDF/A-1B, which the PDF/A check does not support.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPdfa1ClaimPdf()
    {
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        document.SetXmpMetadata(
            "<?xpacket begin=\"\" id=\"packet\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">" +
            "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            "<rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\">" +
            "<pdfaid:part>1</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance>" +
            "</rdf:Description></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>");
        return document.ToArray();
    }

    /// <summary>
    ///     Writes a configuration that applies the PDF/A and PDF/UA problem checks to <c>*.pdf</c>.
    /// </summary>
    /// <param name="directory">The directory holding the configuration.</param>
    /// <returns>The path of the configuration file.</returns>
    private static string WriteConformanceChecksConfig(TemporaryDirectory directory)
    {
        var configPath = directory.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "Archive copy"
                files:
                  - pattern: "*.pdf"
                    min: 1
                    pdf:
                      pdfa-clean: true
                      pdfua-clean: true
            """);
        return configPath;
    }

    /// <summary>
    ///     Test that a PDF the PDF/A and PDF/UA problem checks find clean returns zero.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfConformanceChecks_CleanDocuments_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("archive.pdf"), BuildConformanceCleanPdf());
        var configPath = WriteConformanceChecksConfig(tempDir);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.True(exitCode == 0, output);
    }

    /// <summary>
    ///     Test that a plain PDF fails both problem checks and each check lists its problems.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfConformanceChecks_ProblemsFound_ReportsEachProblem()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("plain.pdf"), BuildPlainPdf());
        var configPath = WriteConformanceChecksConfig(tempDir);
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, "--silent", "--log", logPath, "--config", configPath);

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("PDF/A check found", log);
        Assert.Contains("PDF/UA check found", log);
    }

    /// <summary>
    ///     Test that a PDF claiming a PDF/A part the check does not support fails with a message that it cannot be validated.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfConformanceChecks_UnsupportedPdfaPart_ReportsCannotBeValidated()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("legacy.pdf"), BuildPdfa1ClaimPdf());
        var configPath = WriteConformanceChecksConfig(tempDir);
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, "--silent", "--log", logPath, "--config", configPath);

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("PDF claims PDF/A-1B; the PDF/A check supports only PDF/A-3", log);
        Assert.Contains("cannot be validated", log);
    }

    /// <summary>
    ///     Writes a configuration that checks the signatures of <c>*.pdf</c>.
    /// </summary>
    /// <param name="directory">The directory holding the configuration.</param>
    /// <param name="valid">The text of the <c>valid</c> value.</param>
    /// <param name="trusted">Whether to add the <c>trusted</c> check.</param>
    /// <returns>The path of the configuration file.</returns>
    private static string WriteSignatureChecksConfig(TemporaryDirectory directory, string valid = "true", bool trusted = false)
    {
        var configPath = directory.GetFilePath(".fileassert.yaml");
        var trustedLine = trusted ? "trusted: true" : string.Empty;
        File.WriteAllText(configPath, $"""
            tests:
              - name: "Signed contract"
                files:
                  - pattern: "*.pdf"
                    count: 1
                    pdf:
                      signatures:
                        count:
                          min: 1
                        valid: {valid}
                        covers-whole-file: true
                        {trustedLine}
            """);
        return configPath;
    }

    /// <summary>
    ///     Test that a PDF with an intact signature that covers the whole file returns zero.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfSignatureChecks_ValidSignature_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("contract-signed.pdf"), Modeling.FileAssertPdfSignatureChecksTests.BuildSignedPdf());
        var configPath = WriteSignatureChecksConfig(tempDir);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.True(exitCode == 0, output);
    }

    /// <summary>
    ///     Test that a PDF changed after it was signed returns non-zero and the log says the signature is not valid.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfSignatureChecks_TamperedSignature_ReportsInvalid()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(
            tempDir.GetFilePath("contract-signed.pdf"),
            Modeling.FileAssertPdfSignatureChecksTests.Tamper(Modeling.FileAssertPdfSignatureChecksTests.BuildSignedPdf()));
        var configPath = WriteSignatureChecksConfig(tempDir);
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, "--silent", "--log", logPath, "--config", configPath);

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("PDF signatures are not valid: signature 'Signature1' is not intact", log);
    }

    /// <summary>
    ///     Test that a self-signed signature is valid but not trusted: the offline operating system policy
    ///     does not trust a certificate that nobody installed.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfSignatureChecks_SelfSignedCertificate_ReportsNotTrusted()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("contract-signed.pdf"), Modeling.FileAssertPdfSignatureChecksTests.BuildSignedPdf());
        var configPath = WriteSignatureChecksConfig(tempDir, trusted: true);
        var logPath = tempDir.GetFilePath("errors.log");

        // Act
        var exitCode = Runner.Run(out _, "dotnet", _dllPath, "--silent", "--log", logPath, "--config", configPath);

        // Assert
        var log = File.ReadAllText(logPath);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("PDF signatures are not trusted", log);
        Assert.DoesNotContain("are not valid", log);
    }

    /// <summary>
    ///     Test that an invalid <c>signatures</c> block is reported as a configuration error.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfSignatureChecks_InvalidConfiguration_ReportsConfigurationError()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(tempDir.GetFilePath("contract-signed.pdf"), Modeling.FileAssertPdfSignatureChecksTests.BuildSignedPdf());
        var configPath = WriteSignatureChecksConfig(tempDir, "false");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error:", output);
        Assert.Contains("'signatures valid' must be true", output);
    }

    /// <summary>
    ///     Builds a plain one-page PDF document.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPlainPdf()
    {
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        return document.ToArray();
    }

    /// <summary>
    ///     Writes an AES-256 encrypted one-page PDF with a title and body text.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="userPassword">The user password of the document.</param>
    private static void WriteProtectedPdf(string path, string userPassword)
    {
        File.WriteAllBytes(path, BuildProtectedPdfBytes(userPassword));
    }

    /// <summary>
    ///     Builds an AES-256 encrypted one-page PDF with a title and body text.
    /// </summary>
    /// <param name="userPassword">The user password of the document.</param>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildProtectedPdfBytes(string userPassword)
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Protected Title";
        document.AddPage(PdfPageSize.A4)
            .BeginContent()
            .BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .MoveText(50, 700)
            .ShowText("Protected body text")
            .EndText()
            .Finish();
        return document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256(userPassword) });
    }

    /// <summary>
    ///     Writes a configuration with one test that asserts a password-protected PDF with the given
    ///     password setting.
    /// </summary>
    /// <param name="directory">The directory holding the configuration.</param>
    /// <param name="passwordLine">The YAML line for the password, or an empty string for none.</param>
    /// <returns>The path of the configuration file.</returns>
    private static string WritePasswordConfig(TemporaryDirectory directory, string passwordLine)
    {
        var configPath = directory.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, $"""
            tests:
              - name: "PdfPasswordCheck"
                files:
                  - pattern: "*.pdf"
                    min: 1
                    pdf:
                      {passwordLine}
                      metadata:
                        - field: Title
                          contains: "Protected Title"
                      text:
                        - contains: "Protected body text"
            """);
        return configPath;
    }

    /// <summary>
    ///     Test that a PDF protected by a user password opens with a literal password.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_LiteralPassword_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        WriteProtectedPdf(tempDir.GetFilePath("report.pdf"), "literal-secret-1");
        var configPath = WritePasswordConfig(tempDir, "password: 'literal-secret-1'");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.True(exitCode == 0, output);
    }

    /// <summary>
    ///     Test that a PDF protected by a user password opens with a password taken from an environment variable.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_EnvironmentVariable_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        WriteProtectedPdf(tempDir.GetFilePath("report.pdf"), "env-secret-2");
        var configPath = WritePasswordConfig(tempDir, "password: '${FILEASSERT_TEST_PDF_PASSWORD}'");
        var environment = new Dictionary<string, string?> { ["FILEASSERT_TEST_PDF_PASSWORD"] = "env-secret-2" };

        // Act
        var exitCode = Runner.RunWithEnvironment(
            out var output,
            null,
            environment,
            "dotnet",
            _dllPath,
            "--silent",
            "--config",
            configPath);

        // Assert
        Assert.True(exitCode == 0, output);
    }

    /// <summary>
    ///     Test that a password-protected PDF inside a zip archive opens with a password taken from an
    ///     environment variable.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_ZipEntryEnvironmentVariable_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        using (var zip = ZipFile.Open(tempDir.GetFilePath("package.zip"), ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("docs/report.pdf");
            using var stream = entry.Open();
            stream.Write(BuildProtectedPdfBytes("zip-secret-3"));
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: "ZipPdfPasswordCheck"
                files:
                  - pattern: "*.zip"
                    zip:
                      files:
                        - pattern: "docs/*.pdf"
                          min: 1
                          pdf:
                            password: '${FILEASSERT_TEST_ZIP_PDF_PASSWORD}'
                            pages:
                              min: 1
                            text:
                              - contains: "Protected body text"
            """);
        var environment = new Dictionary<string, string?> { ["FILEASSERT_TEST_ZIP_PDF_PASSWORD"] = "zip-secret-3" };

        // Act
        var exitCode = Runner.RunWithEnvironment(
            out var output,
            null,
            environment,
            "dotnet",
            _dllPath,
            "--silent",
            "--config",
            configPath);

        // Assert
        Assert.True(exitCode == 0, output);
    }

    /// <summary>
    ///     Test that a password reference to an undefined environment variable fails the test and names the
    ///     variable.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_UndefinedVariable_NamesVariableAndFails()
    {
        // Arrange - the variable is removed from the child process environment
        using var tempDir = new TemporaryDirectory();
        WriteProtectedPdf(tempDir.GetFilePath("report.pdf"), "undefined-secret-4");
        var configPath = WritePasswordConfig(tempDir, "password: '${FILEASSERT_TEST_PDF_UNDEFINED}'");
        var environment = new Dictionary<string, string?> { ["FILEASSERT_TEST_PDF_UNDEFINED"] = null };

        // Act
        var exitCode = Runner.RunWithEnvironment(
            out var output,
            null,
            environment,
            "dotnet",
            _dllPath,
            "--config",
            configPath);

        // Assert
        Assert.NotEqual(0, exitCode);
        Assert.Contains("environment variable 'FILEASSERT_TEST_PDF_UNDEFINED' is not defined", output);
    }

    /// <summary>
    ///     Test that a wrong password is reported as incorrect.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_WrongPassword_ReportsIncorrectPassword()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        WriteProtectedPdf(tempDir.GetFilePath("report.pdf"), "right-secret-5");
        var configPath = WritePasswordConfig(tempDir, "password: 'wrong-secret-5'");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.NotEqual(0, exitCode);
        Assert.Contains("encrypted and the password is incorrect", output);
    }

    /// <summary>
    ///     Test that a missing password is reported with a hint to the password option.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_MissingPassword_ReportsHint()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        WriteProtectedPdf(tempDir.GetFilePath("report.pdf"), "secret-6");
        var configPath = WritePasswordConfig(tempDir, "pages: { min: 1 }");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.NotEqual(0, exitCode);
        Assert.Contains("encrypted and requires a password", output);
        Assert.Contains("'password' option", output);
    }

    /// <summary>
    ///     Test that a malformed environment variable reference in the password is a configuration error
    ///     reported when the file is loaded.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_MalformedReference_ReportsConfigurationError()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        WriteProtectedPdf(tempDir.GetFilePath("report.pdf"), "secret-7");
        var configPath = WritePasswordConfig(tempDir, "password: 'secret-7-${UNTERMINATED'");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.NotEqual(0, exitCode);
        Assert.Contains("Error:", output);
        Assert.Contains("malformed environment variable reference", output);
        Assert.DoesNotContain("secret-7", output);
    }

    /// <summary>
    ///     Test that the password never appears in the console output, the log file, or the TRX and JUnit
    ///     results, whether the run succeeds, uses a wrong password, hits an undefined variable, or is
    ///     rejected for a malformed reference.
    /// </summary>
    [Fact]
    public void IntegrationTest_PdfPassword_Secret_NeverInOutputLogOrResults()
    {
        // Arrange - each scenario is a password setting and the secret texts that must never be written
        using var tempDir = new TemporaryDirectory();
        WriteProtectedPdf(tempDir.GetFilePath("report.pdf"), "doc-secret-8");
        var environment = new Dictionary<string, string?>
        {
            ["FILEASSERT_TEST_PDF_SECRET"] = "doc-secret-8",
            ["FILEASSERT_TEST_PDF_WRONG"] = "env-wrong-secret-8",
            ["FILEASSERT_TEST_PDF_UNDEFINED"] = null
        };
        var scenarios = new (string PasswordLine, bool ExpectSuccess)[]
        {
            ("password: '${FILEASSERT_TEST_PDF_SECRET}'", true),
            ("password: 'doc-secret-8'", true),
            ("password: '${FILEASSERT_TEST_PDF_WRONG}'", false),
            ("password: 'literal-wrong-secret-8'", false),
            ("password: 'prefix-secret-8-${FILEASSERT_TEST_PDF_UNDEFINED}'", false),
            ("password: 'bad-secret-8-${MALFORMED'", false)
        };
        var secrets = new[]
        {
            "doc-secret-8", "env-wrong-secret-8", "literal-wrong-secret-8", "prefix-secret-8", "bad-secret-8"
        };

        foreach (var (passwordLine, expectSuccess) in scenarios)
        {
            var configPath = WritePasswordConfig(tempDir, passwordLine);
            foreach (var resultsName in new[] { "results.trx", "results.xml" })
            {
                var logPath = tempDir.GetFilePath("run.log");
                var resultsPath = tempDir.GetFilePath(resultsName);
                File.Delete(logPath);
                File.Delete(resultsPath);

                // Act
                var exitCode = Runner.RunWithEnvironment(
                    out var output,
                    null,
                    environment,
                    "dotnet",
                    _dllPath,
                    "--config",
                    configPath,
                    "--log",
                    logPath,
                    "--results",
                    resultsPath);

                // Assert - the expected outcome, and no secret in any output channel
                Assert.True((exitCode == 0) == expectSuccess, $"{passwordLine}: {output}");
                var written = output
                              + (File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty)
                              + (File.Exists(resultsPath) ? File.ReadAllText(resultsPath) : string.Empty);
                foreach (var secret in secrets)
                {
                    Assert.DoesNotContain(secret, written);
                }
            }
        }
    }

    /// <summary>
    ///     Test that a ZIP assert with a passing text-content rule on a zip entry returns a
    ///     zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_TextAssertionPassing_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var zipPath = tempDir.GetFilePath("archive.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("readme.txt");
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            writer.Write("hello world");
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: ZipTextCheck
                files:
                  - pattern: "*.zip"
                    zip:
                      files:
                        - pattern: "readme.txt"
                          text:
                            - contains: "hello"
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a ZIP assert with a failing text-content rule on a zip entry returns a
    ///     non-zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_TextAssertionFailing_ReturnsNonZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var zipPath = tempDir.GetFilePath("archive.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("readme.txt");
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            writer.Write("goodbye world");
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: ZipTextFail
                files:
                  - pattern: "*.zip"
                    zip:
                      files:
                        - pattern: "readme.txt"
                          text:
                            - contains: "not-present"
            """);

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1 and the message names the entry inside the archive and the missing text
        Assert.Equal(1, exitCode);
        Assert.Contains("archive.zip > readme.txt", output);
        Assert.Contains("does not contain expected text 'not-present'", output);
    }

    /// <summary>
    ///     Test that a ZIP assert with a passing XML XPath query on a zip entry returns a
    ///     zero exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_XmlAssertionPassing_ReturnsZero()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var zipPath = tempDir.GetFilePath("archive.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("config.xml");
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            writer.Write("""<?xml version="1.0"?><root><item>one</item><item>two</item></root>""");
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: ZipXmlCheck
                files:
                  - pattern: "*.zip"
                    zip:
                      files:
                        - pattern: "config.xml"
                          xml:
                            - query: "//item"
                              count: 2
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that a nested zip-in-zip with a passing text-content assertion returns a zero
    ///     exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_NestedZipTextContent_ReturnsZero()
    {
        // Arrange - build inner.zip in memory containing readme.txt, then wrap it in outer.zip
        using var tempDir = new TemporaryDirectory();
        var outerZipPath = tempDir.GetFilePath("outer.zip");

        using var innerZipStream = new MemoryStream();
        using (var innerArchive = new ZipArchive(innerZipStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var innerEntry = innerArchive.CreateEntry("readme.txt");
            using var innerStream = innerEntry.Open();
            using var innerWriter = new StreamWriter(innerStream, System.Text.Encoding.UTF8);
            innerWriter.Write("hello world");
        }

        var innerZipBytes = innerZipStream.ToArray();

        using (var outerArchive = ZipFile.Open(outerZipPath, ZipArchiveMode.Create))
        {
            var outerEntry = outerArchive.CreateEntry("inner.zip");
            using var outerEntryStream = outerEntry.Open();
            outerEntryStream.Write(innerZipBytes, 0, innerZipBytes.Length);
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: NestedZipCheck
                files:
                  - pattern: "outer.zip"
                    zip:
                      files:
                        - pattern: "inner.zip"
                          min: 1
                          zip:
                            files:
                              - pattern: "readme.txt"
                                min: 1
                                text:
                                  - contains: "hello"
            """);

        // Act
        var exitCode = Runner.Run(out var _, "dotnet", _dllPath, "--silent", "--config", configPath);

        // Assert
        Assert.Equal(0, exitCode);

    }

    /// <summary>
    ///     Test that when a text assertion fails inside a zip entry, the error output contains
    ///     both the zip file name and the failing entry path as breadcrumbs.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAssert_FailingContentAssertion_ErrorContainsEntryPath()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var zipPath = tempDir.GetFilePath("archive.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("readme.txt");
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            writer.Write("goodbye world");
        }

        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: ZipErrorBreadcrumb
                files:
                  - pattern: "archive.zip"
                    zip:
                      files:
                        - pattern: "readme.txt"
                          text:
                            - contains: "not-present"
            """);

        // Act - run without --silent so that error messages are written to stderr and captured
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - error output must carry both the zip filename and the entry path as breadcrumbs
        Assert.NotEqual(0, exitCode);
        Assert.Contains("archive.zip", output);
        Assert.Contains("readme.txt", output);

    }

    /// <summary>
    ///     Writes a zip archive whose first entry has a damaged local file header (its central directory is intact,
    ///     so the archive opens and the entry then fails to read).
    /// </summary>
    /// <param name="path">The path of the archive to write.</param>
    /// <param name="entryName">The name of the entry whose data is damaged.</param>
    private static void WriteArchiveWithCorruptEntry(string path, string entryName)
    {
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry(entryName);
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            writer.Write("good");
        }

        // The signature of the first local file header is the first four bytes of the file
        var bytes = File.ReadAllBytes(path);
        bytes[0] = 0x00;
        File.WriteAllBytes(path, bytes);
    }

    /// <summary>
    ///     Reads the outcome of every test from a TRX results file.
    /// </summary>
    /// <param name="trxFile">The path of the TRX file.</param>
    /// <returns>The outcome (<c>Passed</c> or <c>Failed</c>) of each test, by test name.</returns>
    private static Dictionary<string, string> ReadTrxOutcomes(string trxFile) =>
        System.Xml.Linq.XDocument.Load(trxFile)
            .Descendants()
            .Where(e => e.Name.LocalName == "UnitTestResult")
            .ToDictionary(e => (string)e.Attribute("testName")!, e => (string)e.Attribute("outcome")!);

    /// <summary>
    ///     Test that a damaged entry in an archive fails only the test that checks it, that the next test still
    ///     runs, and that the results file records both outcomes.
    /// </summary>
    [Fact]
    public void IntegrationTest_CorruptZipEntry_FailsOnlyThatTest_RunContinues()
    {
        // Arrange - an archive with a damaged entry, and a healthy file checked by a second test
        using var tempDir = new TemporaryDirectory();
        WriteArchiveWithCorruptEntry(tempDir.GetFilePath("archive.zip"), "inner.txt");
        File.WriteAllText(tempDir.GetFilePath("plain.txt"), "hello");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: Archive
                files:
                  - pattern: "archive.zip"
                    zip:
                      files:
                        - pattern: "inner.txt"
                          text:
                            - contains: "good"
              - name: Plain
                files:
                  - pattern: "plain.txt"
                    text:
                      - contains: "hello"
            """);

        // Act - not silent, so that the messages reach the captured output
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert - the run ends with the failing exit code and no crash, names the damaged entry, and both tests ran
        Assert.Equal(1, exitCode);
        Assert.Contains("archive.zip > inner.txt' could not be read as text", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unexpected error", output, StringComparison.Ordinal);
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal("Failed", outcomes["Archive"]);
        Assert.Equal("Passed", outcomes["Plain"]);
    }

    /// <summary>
    ///     Test that a set of hostile and damaged files (a corrupt archive, an entity-expansion bomb, a query that
    ///     selects no elements, a YAML document nested far too deeply, and JSON with an escaped lone surrogate) each
    ///     fail their own test with a message, never crash the run, and leave the healthy test passing.
    /// </summary>
    [Fact]
    public void IntegrationTest_HostileFiles_ReportFailuresAndNeverCrash()
    {
        // Arrange - one file per hazard, and one healthy file
        using var tempDir = new TemporaryDirectory();
        WriteArchiveWithCorruptEntry(tempDir.GetFilePath("corrupt.zip"), "inner.txt");
        var entities = string.Concat(Enumerable.Range(1, 9).Select(i =>
            $"<!ENTITY e{i} \"{string.Concat(Enumerable.Repeat($"&e{i - 1};", 10))}\">"));
        File.WriteAllText(
            tempDir.GetFilePath("bomb.xml"),
            $"<?xml version=\"1.0\"?><!DOCTYPE root [<!ENTITY e0 \"ha\">{entities}]><root>&e9;</root>");
        File.WriteAllText(tempDir.GetFilePath("count.xml"), "<root><a/><a/></root>");
        File.WriteAllText(tempDir.GetFilePath("deep.yaml"), new string('[', 100_000));
        File.WriteAllText(tempDir.GetFilePath("surrogate.json"), "{\"\\ud83d\":1}");
        File.WriteAllText(tempDir.GetFilePath("good.txt"), "hello");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: CorruptZip
                files:
                  - pattern: "corrupt.zip"
                    zip:
                      files:
                        - pattern: "inner.txt"
                          text:
                            - contains: "good"
              - name: EntityBomb
                files:
                  - pattern: "bomb.xml"
                    xml:
                      - query: "//root"
              - name: CountQuery
                files:
                  - pattern: "count.xml"
                    xml:
                      - query: "count(//a)"
              - name: DeepYaml
                files:
                  - pattern: "deep.yaml"
                    yaml:
                      - query: "name"
              - name: LoneSurrogate
                files:
                  - pattern: "surrogate.json"
                    json:
                      - query: "name"
              - name: Healthy
                files:
                  - pattern: "good.txt"
                    text:
                      - contains: "hello"
            """);

        // Act - not silent, so that the messages reach the captured output
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert - the run completes with the failing exit code and no crash, and every bad file is named
        Assert.Equal(1, exitCode);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unexpected error", output, StringComparison.Ordinal);
        Assert.DoesNotContain("failed unexpectedly", output, StringComparison.Ordinal);
        Assert.Contains("corrupt.zip > inner.txt' could not be read as text", output, StringComparison.Ordinal);
        Assert.Contains("bomb.xml' could not be parsed as an XML document", output, StringComparison.Ordinal);
        Assert.Contains("query 'count(//a)' must select elements", output, StringComparison.Ordinal);
        Assert.Contains("deep.yaml' could not be parsed as a YAML document", output, StringComparison.Ordinal);
        Assert.Contains("surrogate.json' query 'name' could not be evaluated", output, StringComparison.Ordinal);

        // Assert - each hostile file failed its own test, and the healthy test still passed
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal(6, outcomes.Count);
        Assert.All(
            new[] { "CorruptZip", "EntityBomb", "CountQuery", "DeepYaml", "LoneSurrogate" },
            name => Assert.Equal("Failed", outcomes[name]));
        Assert.Equal("Passed", outcomes["Healthy"]);
    }

    /// <summary>
    ///     Test that content larger than the fixed content limit (a 65 MiB text file, and the same size held in a
    ///     zip entry) fails its own test with a message that names the limit, never crashes the run, and leaves the
    ///     healthy test passing.
    /// </summary>
    [Fact]
    public void IntegrationTest_OversizeContent_FailsWithLimitMessage()
    {
        // Arrange - a text file of 65 MiB of zero bytes (written without allocating it), a zip archive whose one
        // entry expands to the same size, and a healthy file
        const long size = 65L * 1024 * 1024;
        using var tempDir = new TemporaryDirectory();
        using (var big = new FileStream(tempDir.GetFilePath("big.txt"), FileMode.Create, FileAccess.Write))
        {
            big.SetLength(size);
        }

        using (var zip = ZipFile.Open(tempDir.GetFilePath("big.zip"), ZipArchiveMode.Create))
        {
            using var entry = zip.CreateEntry("inner.txt").Open();
            var chunk = new byte[1024 * 1024];
            for (var written = 0L; written < size; written += chunk.Length)
            {
                entry.Write(chunk);
            }
        }

        File.WriteAllText(tempDir.GetFilePath("good.txt"), "hello");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: BigText
                files:
                  - pattern: "big.txt"
                    text:
                      - contains: "hello"
              - name: BigZipEntry
                files:
                  - pattern: "big.zip"
                    zip:
                      files:
                        - pattern: "inner.txt"
                          text:
                            - contains: "hello"
              - name: Healthy
                files:
                  - pattern: "good.txt"
                    text:
                      - contains: "hello"
            """);

        // Act - not silent, so that the messages reach the captured output
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert - the run completes with the failing exit code and no crash, and the limit is named
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "big.txt' could not be read as text: The text content exceeds the fixed limit of 67,108,864 bytes",
            output,
            StringComparison.Ordinal);
        Assert.Contains(
            "big.zip > inner.txt' could not be read as text: The text content exceeds the fixed limit of 67,108,864 bytes",
            output,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
        Assert.DoesNotContain("failed unexpectedly", output, StringComparison.Ordinal);
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal("Failed", outcomes["BigText"]);
        Assert.Equal("Failed", outcomes["BigZipEntry"]);
        Assert.Equal("Passed", outcomes["Healthy"]);
    }

    /// <summary>
    ///     Test that XML and HTML documents nested 100,000 levels deep (which take the parsers many seconds without
    ///     the nesting limit) fail their own tests with a message that names the limit, and leave the healthy test
    ///     passing.
    /// </summary>
    [Fact]
    public void IntegrationTest_DeeplyNestedMarkup_FailsWithLimitMessage()
    {
        // Arrange - an unclosed 100,000-level XML document, an HTML document of the same depth, and a healthy file
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("deep.xml"), string.Concat(Enumerable.Repeat("<a>", 100_000)));
        File.WriteAllText(tempDir.GetFilePath("deep.html"), string.Concat(Enumerable.Repeat("<div>", 100_000)) + "<p>x</p>");
        File.WriteAllText(tempDir.GetFilePath("good.txt"), "hello");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: DeepXml
                files:
                  - pattern: "deep.xml"
                    xml:
                      - query: "//a"
              - name: DeepHtml
                files:
                  - pattern: "deep.html"
                    html:
                      - query: "//p"
              - name: Healthy
                files:
                  - pattern: "good.txt"
                    text:
                      - contains: "hello"
            """);

        // Act - not silent, so that the messages reach the captured output
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert - the run completes with the failing exit code and no crash, and the limits are named
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "deep.xml' could not be parsed as an XML document: " +
            "The XML document is nested deeper than the fixed limit of 1,000 levels",
            output,
            StringComparison.Ordinal);
        Assert.Contains("deep.html' could not be parsed as an HTML document: ", output, StringComparison.Ordinal);
        Assert.Contains("1000 nested", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
        Assert.DoesNotContain("failed unexpectedly", output, StringComparison.Ordinal);
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal("Failed", outcomes["DeepXml"]);
        Assert.Equal("Failed", outcomes["DeepHtml"]);
        Assert.Equal("Passed", outcomes["Healthy"]);
    }

    /// <summary>
    ///     Test that a configuration whose aliases expand beyond the fixed limit is reported as an error that names
    ///     the limit and the location, promptly, without a crash.
    /// </summary>
    [Fact]
    public void IntegrationTest_AliasExpansionBeyondLimit_FailsConfigWithoutCrash()
    {
        // Arrange - an alias-expansion limit probe, built by code
        var text = new System.Text.StringBuilder("l0: &l0 [x]\n");
        for (var level = 1; level <= 6; level++)
        {
            var items = string.Join(", ", Enumerable.Repeat($"*l{level - 1}", 9));
            text.Append($"l{level}: &l{level} [{items}]\n");
        }

        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, text.ToString());

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert - exit code 1, the limit is named with a location, and the run did not crash
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: The aliases of the document expand to more than 100,000 nodes (line ",
            output,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
        Assert.DoesNotContain("failed unexpectedly", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a zip archive that announces more entries than the fixed limit fails its own test with a
    ///     message that names the limit, and leaves the healthy test passing.
    /// </summary>
    [Fact]
    public void IntegrationTest_ZipAnnouncingTooManyEntries_FailsWithLimitMessage()
    {
        // Arrange - a small archive whose end record announces 500,001 entries, and a healthy file
        using var tempDir = new TemporaryDirectory();
        File.WriteAllBytes(
            tempDir.GetFilePath("many.zip"),
            ZipTestData.ToZip64(ZipTestData.CreateZipBytes([("a.txt", "hello")]), 500_001, null));
        File.WriteAllText(tempDir.GetFilePath("good.txt"), "hello");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: ManyEntries
                files:
                  - pattern: "many.zip"
                    zip:
                      files:
                        - pattern: "a.txt"
                          min: 1
              - name: Healthy
                files:
                  - pattern: "good.txt"
                    text:
                      - contains: "hello"
            """);

        // Act - not silent, so that the messages reach the captured output
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert - the run completes with the failing exit code and no crash, and the limit is named
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "many.zip' could not be read as a zip archive: The zip archive holds 500,001 entries, " +
            "more than the fixed limit of 500,000 entries",
            output,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
        Assert.DoesNotContain("failed unexpectedly", output, StringComparison.Ordinal);
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal("Failed", outcomes["ManyEntries"]);
        Assert.Equal("Passed", outcomes["Healthy"]);
    }

    /// <summary>
    ///     Test that a zip archive inside another archive that is larger than the fixed nested archive limit (257
    ///     MiB held in a compressed entry) fails its own test with a message that names the limit, and leaves the
    ///     healthy test passing.
    /// </summary>
    [Fact]
    public void IntegrationTest_NestedArchiveOverLimit_FailsWithLimitMessage()
    {
        // Arrange - an outer archive whose one entry holds 257 MiB of zero bytes (compressed to a small file), and a
        // healthy file
        const long size = 257L * 1024 * 1024;
        using var tempDir = new TemporaryDirectory();
        using (var outer = ZipFile.Open(tempDir.GetFilePath("outer.zip"), ZipArchiveMode.Create))
        {
            using var entry = outer.CreateEntry("inner.zip", CompressionLevel.Fastest).Open();
            var chunk = new byte[1024 * 1024];
            for (var written = 0L; written < size; written += chunk.Length)
            {
                entry.Write(chunk);
            }
        }

        File.WriteAllText(tempDir.GetFilePath("good.txt"), "hello");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: NestedArchive
                files:
                  - pattern: "outer.zip"
                    zip:
                      files:
                        - pattern: "inner.zip"
                          zip:
                            files:
                              - pattern: "*.txt"
                                min: 1
              - name: Healthy
                files:
                  - pattern: "good.txt"
                    text:
                      - contains: "hello"
            """);

        // Act - not silent, so that the messages reach the captured output
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert - the run completes with the failing exit code and no crash, and the limit is named
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "outer.zip > inner.zip' could not be read as a zip archive: " +
            "A nested zip archive exceeds the fixed limit of 268,435,456 bytes",
            output,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Unhandled exception", output, StringComparison.Ordinal);
        Assert.DoesNotContain("failed unexpectedly", output, StringComparison.Ordinal);
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal("Failed", outcomes["NestedArchive"]);
        Assert.Equal("Passed", outcomes["Healthy"]);
    }

    /// <summary>
    ///     Test that a boolean key given <c>yes</c> is reported with the scalar and its location (YAML 1.2).
    /// </summary>
    [Fact]
    public void IntegrationTest_ConfigBooleanSpelledYes_ReportsErrorWithLocation()
    {
        // Arrange: 'tagged' is a boolean; YAML 1.2 does not read yes as one
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: t\n    files:\n      - pattern: a.pdf\n        pdf:\n          tagged: yes\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Value of 'tagged' in tests[0].files[0].pdf (line 6, column 19) must be plain true or false", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a tag that is not a tag of the YAML 1.2 Core schema is reported with its path and location.
    /// </summary>
    [Fact]
    public void IntegrationTest_ConfigUnknownTag_ReportsErrorWithLocation()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: !custom t\n    files:\n      - pattern: a.txt\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: Unknown tag '!custom' in tests[0].name (line 2, column 11) - remove the tag",
            output,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a configuration of more than one YAML document is reported with the location of the second.
    /// </summary>
    [Fact]
    public void IntegrationTest_ConfigMultipleDocuments_ReportsErrorWithLocation()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: t\n    files:\n      - pattern: a.txt\n---\ntests: []\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: The configuration holds more than one YAML document (line 5, column 1)",
            output,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a key written twice in the configuration is reported with its text and location.
    /// </summary>
    [Fact]
    public void IntegrationTest_ConfigDuplicateKey_ReportsErrorWithLocation()
    {
        // Arrange
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, "tests:\n  - name: a\n    name: b\n    files:\n      - pattern: a.txt\n");

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Duplicate key name (line 3, column 5)", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a configuration nested beyond the fixed limit is reported with the limit and the location.
    /// </summary>
    [Fact]
    public void IntegrationTest_ConfigNestingBeyondLimit_ReportsErrorWithLocation()
    {
        // Arrange - 100,000 nested flow sequences
        using var tempDir = new TemporaryDirectory();
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, new string('[', 100_000));

        // Act
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "Error: The maximum nesting depth of 64 has been exceeded. (line 1, column 65)",
            output,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a YAML document with an alias key that is not defined before it fails its file and not the process.
    /// </summary>
    [Fact]
    public void IntegrationTest_ForwardAliasKeyYaml_FailsFileWithoutCrash()
    {
        // Arrange - a YAML file whose mapping key is an alias of an anchor defined later (found by fuzzing, and a
        // document that the node loader of another YAML library could not resolve), a healthy file, and a
        // configuration that checks both
        using var tempDir = new TemporaryDirectory();
        File.WriteAllText(tempDir.GetFilePath("loop.yaml"), "a: 1\n*b : &b 1\n");
        File.WriteAllText(tempDir.GetFilePath("good.txt"), "hello");
        var resultsFile = tempDir.GetFilePath("results.trx");
        var configPath = tempDir.GetFilePath(".fileassert.yaml");
        File.WriteAllText(configPath, """
            tests:
              - name: Loop
                files:
                  - pattern: "loop.yaml"
                    yaml:
                      - query: "a"
              - name: Healthy
                files:
                  - pattern: "good.txt"
                    text:
                      - contains: "hello"
            """);

        // Act - not silent, so that the messages reach the captured output
        var exitCode = Runner.Run(out var output, "dotnet", _dllPath, "--config", configPath, "--results", resultsFile);

        // Assert - the run completes with the failing exit code and no crash
        Assert.Equal(1, exitCode);
        Assert.Contains("loop.yaml' could not be parsed as a YAML document", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Stack overflow", output, StringComparison.Ordinal);
        Assert.DoesNotContain("failed unexpectedly", output, StringComparison.Ordinal);
        var outcomes = ReadTrxOutcomes(resultsFile);
        Assert.Equal("Failed", outcomes["Loop"]);
        Assert.Equal("Passed", outcomes["Healthy"]);
    }

    /// <summary>
    ///     Test that the help verb lists the help topics.
    /// </summary>
    [Fact]
    public void IntegrationTest_HelpTopics_HelpVerb_ListsTopics()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: run the tool with the help verb
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "help");

        // Assert: every topic is listed, without the banner
        Assert.Equal(0, exitCode);
        Assert.Contains($"Help topics ({HelpCommand.ToolName} help <topic>):", output);
        foreach (var topic in HelpCommand.RootCardIds)
        {
            Assert.Matches($"(?m)^{topic}\\s", output);
        }

        Assert.DoesNotContain("Copyright", output);
    }

    /// <summary>
    ///     Test that an unknown help topic returns the usage-error exit code.
    /// </summary>
    [Fact]
    public void IntegrationTest_HelpTopics_UnknownTopic_ReturnsUsageError()
    {
        // Arrange: (none — constructor initializes _dllPath)

        // Act: ask for a topic that does not exist
        var exitCode = Runner.Run(
            out var output,
            "dotnet",
            _dllPath,
            "help",
            "no-such-topic");

        // Assert: exit code 2 and a message that names the topic
        Assert.Equal(2, exitCode);
        Assert.Contains("no-such-topic", output);
    }

    /// <summary>
    ///     Test that every command example in the help cards gives the result that its card states.
    /// </summary>
    [Fact]
    public void IntegrationTest_HelpExamples_AllCommandExamples_GiveStatedResults()
    {
        // Arrange: the catalog the tool ships, and the files that the examples check: the text files of the
        // test project, and a PDF manual and a zip package built here so that no binary file is checked in
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());
        using var inputs = new TemporaryDirectory();
        var testDataPath = PathHelpers.SafePathCombine(AppContext.BaseDirectory, "TestData");
        foreach (var file in Directory.GetFiles(PathHelpers.SafePathCombine(testDataPath, "HelpExamples")))
        {
            File.Copy(file, inputs.GetFilePath(Path.GetFileName(file)));
        }

        using (var document = PdfDocument.Create())
        {
            document.Info.Title = "User Manual";
            document.AddPage(PdfPageSize.A4)
                .BeginContent()
                    .BeginText()
                    .SetFont(PdfStandardFont.Helvetica, 12)
                    .MoveText(25, 700)
                    .ShowText("Installation")
                    .EndText()
                    .Finish();
            document.AddPage(PdfPageSize.A4)
                .BeginContent()
                    .BeginText()
                    .SetFont(PdfStandardFont.Helvetica, 12)
                    .MoveText(25, 700)
                    .ShowText("Troubleshooting")
                    .EndText()
                    .Finish();
            File.WriteAllBytes(inputs.GetFilePath("manual.pdf"), document.ToArray());
        }

        using (var zip = ZipFile.Open(inputs.GetFilePath("package.zip"), ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(inputs.GetFilePath("report.md"), "docs/report.md");
            zip.CreateEntryFromFile(inputs.GetFilePath("app.json"), "app.json");
        }

        var exampleFiles = Directory.GetFiles(inputs.DirectoryPath);

        // Act: run every command example against the built tool in the runner's scratch folder; the runner
        // compares the exit codes and the 'expect' fragments. The input files are copied in before every
        // command, so that a command that overwrites a file cannot affect the next one.
        var report = HelpExampleRunner.Run(catalog, invocation =>
        {
            foreach (var file in exampleFiles)
            {
                File.Copy(file, PathHelpers.SafePathCombine(invocation.WorkingDirectory, Path.GetFileName(file)), true);
            }

            var exitCode = Runner.RunInDirectory(
                out var output,
                invocation.WorkingDirectory,
                "dotnet",
                [_dllPath, .. invocation.Arguments]);
            return new HelpExampleOutcome(exitCode, output);
        });

        // Assert: the cards hold command examples, and every one gave the result its card states
        Assert.True(report.CommandsRun > 0, "The help cards contain no command examples.");
        report.AssertSucceeded();
    }
}
