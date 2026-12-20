### Validation Design

![SelfTest Structure](SelfTestView.svg)

#### Overview

`Validation` is a static class that implements the self-validation test runner for FileAssert.
It runs a series of built-in tests that exercise the tool's core functionality, prints a
structured report to the context output, and optionally writes results to a TRX or JUnit XML
file.

#### Class Structure

`Validation` is implemented as a `partial class` spread across 12 source files:
`Validation.cs`, `ValidationFile.cs`, `ValidationText.cs`, `ValidationHtml.cs`,
`ValidationXml.cs`, `ValidationYaml.cs`, `ValidationJson.cs`, `ValidationPdf.cs`,
`ValidationZip.cs`, `ValidationNothingChecked.cs`, `ValidationInvalidConfig.cs`, and `ValidationDescription.cs`. The
orchestrating
`Run()` method and shared utilities remain in `Validation.cs`; each per-type test method lives in its own
file, the five tests for runs that must fail because nothing was checked share
`ValidationNothingChecked.cs`, the three tests for configuration that must be rejected share
`ValidationInvalidConfig.cs`, and the test for the failure header and the description of a test is in
`ValidationDescription.cs`.

##### Run Method

```csharp
public static void Run(Context context)
```

Entry point for self-validation. Executes the following steps:

1. Prints a system information table (tool version, machine name, OS, .NET runtime, timestamp)
   with a markdown heading at the depth specified by `context.Depth` (see
   *PrintValidationHeader Method*).
2. Creates a `TestResults` collection.
3. Runs each built-in test, adding results to the collection.
4. Prints a pass/fail summary.
5. Writes the results file if `context.ResultsFile` is set.

##### Built-in Tests

| Test Name |
| :--- |
| `FileAssert_VersionDisplay` |
| `FileAssert_HelpDisplay` |
| `FileAssert_Results` |
| `FileAssert_File` |
| `FileAssert_Text` |
| `FileAssert_Html` |
| `FileAssert_Xml` |
| `FileAssert_Yaml` |
| `FileAssert_Json` |
| `FileAssert_Pdf` |
| `FileAssert_Zip` |
| `FileAssert_NoMatchingFiles` |
| `FileAssert_NoMatchingQuery` |
| `FileAssert_EmptySuite` |
| `FileAssert_NoMatchingTest` |
| `FileAssert_MissingConfig` |
| `FileAssert_UnknownKey` |
| `FileAssert_MultiKeyRule` |
| `FileAssert_EmptySection` |
| `FileAssert_TestDescription` |
The first eleven tests exercise success paths. The next five expect the run to fail with exit code 1 and to
write a specific message, which proves that a run that checks nothing is not reported as a pass:

- `FileAssert_NoMatchingFiles`: a pattern matching no file, and a zip entry pattern matching nothing
  (`matched no files in`), fail; the same pattern with `count: 0` passes.
- `FileAssert_NoMatchingQuery`: an XML query `//missing` with no `count`, `min`, or `max`, against `<root/>`,
  fails with `query '//missing' matched nothing`; the same query with `count: 0` passes.
- `FileAssert_EmptySuite`: `tests: []`, a test without `files`, and an empty mapping (`{}`, a file without
  a `tests` key) fail with `at least one`.
- `FileAssert_NoMatchingTest`: a filter that names no test fails with `no test matches 'nonexistent'`.
- `FileAssert_MissingConfig`: a run from an empty folder, with no `--config`, fails with
  `No configuration file found`. The current directory is process-wide, so the test restores it in a
  `finally` block before its temporary directory is removed.

The last three expect the run to fail for configuration that the tool would otherwise ignore:

- `FileAssert_UnknownKey`: a misspelled `szie` in a file entry fails with
  `Unknown key 'szie' in tests[0].files[0] (line 5, column 9) - did you mean 'min-size'?`, a file
  whose only key is the misspelled `teests` fails with
  `Unknown key 'teests' at the top level (line 1, column 1) - did you mean 'tests'?`, which proves that the
  unknown key is reported before the missing `tests` list, and a file entry with both `szie` and a
  `description` fails with two lines, `Error: ` before each, the second being
  `Unknown key 'description' in tests[0].files[0] (line 6, column 9) - remove it or turn it into a comment`, which
  proves that every problem is reported, in order, and the advice for a key with no close match.
- `FileAssert_MultiKeyRule`: a text rule with `contains` and `matches`, in either order, fails with
  `Rule must specify only one key, but specifies 'contains' and 'matches'`.
- `FileAssert_EmptySection`: `text:` with no value fails with
  `Empty section 'text' in tests[0].files[0] (line 5, column 9)`, and `pdf: {}` fails with
  `Empty section 'pdf' in tests[0].files[0] (line 5, column 9)`.

One more test checks the failure header of a test (`ValidationDescription.cs`):

- `FileAssert_TestDescription`: a failing test with a `description` fails with
  `Test 'FileAssert_TestDescription_Described' failed - description: The present file is at least 1000 bytes`, a failing
  test without one fails with `Test 'FileAssert_TestDescription_Plain' failed` on a line of its own, and a passing test
  writes no `failed` text and exits 0.

Each test is dispatched via `RunValidationTest`, which handles the common boilerplate:

1. Creates a `TestResult` and records the start time.
2. Invokes the test body (`Func<string?>`).
3. Interprets a `null` return as pass and a non-null string as a failure message.
4. Records the outcome in the `TestResults` collection.
5. Catches any unhandled exception and records it as a test failure.

Each test body:

1. Creates a temporary directory via `TemporaryDirectory`.
2. Writes any required fixture files and a `.fileassert.yaml` configuration.
3. Builds a `Context` with `--silent` and `--config` (and optionally `--log` or `--results`).
4. Calls `Program.Run` and checks the exit code and/or output files.
5. Returns `null` on success or an error message string on failure.

##### PrintValidationHeader Method

```csharp
private static void PrintValidationHeader(Context context)
```

Writes a heading at `context.Depth`, then a two-column Markdown table of the tool version,
machine name, OS version, .NET runtime, and UTC time stamp. The rows are collected first so both
columns can be sized to their content: the name column is as wide as the longest of the
`Information` header and the row names, and the value column is `MinimumValueWidth` (50)
characters wide, or as wide as the longest value when one is longer (for example a long Linux
OS description). The header, the separator, and every row are padded to these two widths, so
all lines of the table have the same width.

##### RunValidationTest Helper

```csharp
private static void RunValidationTest(
    Context context,
    TestResults testResults,
    string testName,
    Func<string?> testBody)
```

Central dispatcher for all built-in tests. Executes `testBody`, maps its return value to
a pass/fail outcome, logs the result to the context, handles unhandled exceptions, and adds
the `TestResult` to the collection.

##### RunCapturing and RunExpectingFailure Helpers

```csharp
private static (int ExitCode, string Text) RunCapturing(string[] args)
private static string? RunExpectingFailure(string[] args, string expectedText, string scenario)
```

`RunCapturing` runs `Program.Run` in-process with `--silent` and a log file, and returns the exit code and the
text that the run wrote. An expected failure that escapes `Program.Run` (see `Program.IsExpectedError`) is
mapped the way `Program.Main` maps it: exit code 1 and the `Error: ` lines of `Program.FormatError` (one for every
line of the message), so a
load-time error such as an empty suite is seen the way a user sees it. `RunExpectingFailure` returns `null`
when the run exits with code 1 and its text contains `expectedText`, and otherwise a message that starts
with `scenario`. The tests that expect a failure are built on it.

##### Results Serialization

```csharp
private static void WriteResultsFile(Context context, TestResults testResults)
```

Writes the collected results to the file specified by `context.ResultsFile`:

- `.trx` extension → TRX format via `TrxSerializer.Serialize`.
- `.xml` extension → JUnit XML format via `JUnitSerializer.Serialize`.
- Other extensions → error written to context.
- The results file is written with `PathHelpers.WriteOutputFile`, which creates the folders of the file when
  they do not exist and writes the file in one step (never partial; a link at the path is replaced).
- Any I/O exception (`IOException`, `UnauthorizedAccessException`, a FileScope path exception) or other
  exception is
  caught and an error message (`Error: Failed to write results file: {detail}`) is written to context, which sets
  exit code 1.

#### Design Decisions

- **`RunValidationTest` dispatcher**: All built-in tests share a single helper that owns the
  try/catch, pass/fail recording, logging, and result finalization. Each test body only needs to
  return `null` (pass) or an error message string (fail), eliminating repeated boilerplate.
- **Separation of pass/fail summary**: The pass/fail counts are printed only after all tests
  complete, so the summary reflects the full run.
- **`Program.Run` as the test target**: Using the public `Run` method rather than the private
  `Main` method allows tests to capture the log output without spawning a subprocess.

#### Purpose

`Validation` is the self-validation test runner for FileAssert. Its single responsibility is
to exercise the tool's core functionality using built-in test scenarios, print a structured
pass/fail report, and optionally serialize the results to a TRX or JUnit XML file.

#### Data Model

N/A — `Validation` is a `static` class with no instance fields. All state is local to the
`Run` method call. Temporary directory management is delegated to the standalone
`TemporaryDirectory` utility class. **MinimumValueWidth**: `int` constant (50) — the minimum
width of the value column of the information table.

#### Key Methods

| Method |
| :--- |
| `Run(Context context)` *(public)* |
| `PrintValidationHeader(Context)` *(private)* |
| `RunVersionTest(Context, TestResults)` *(private)* |
| `RunHelpTest(Context, TestResults)` *(private)* |
| `RunResultsTest(Context, TestResults)` *(private)* |
| `RunFileTest(Context, TestResults)` *(private)* |
| `RunTextTest(Context, TestResults)` *(private)* |
| `RunHtmlTest(Context, TestResults)` *(private)* |
| `RunXmlTest(Context, TestResults)` *(private)* |
| `RunYamlTest(Context, TestResults)` *(private)* |
| `RunJsonTest(Context, TestResults)` *(private)* |
| `RunPdfTest(Context, TestResults)` *(private)* |
| `RunZipTest(Context, TestResults)` *(private)* |
| `RunNoMatchingFilesTest(Context, TestResults)` *(private)* |
| `RunNoMatchingQueryTest(Context, TestResults)` *(private)* |
| `RunEmptySuiteTest(Context, TestResults)` *(private)* |
| `RunNoMatchingTestTest(Context, TestResults)` *(private)* |
| `RunMissingConfigTest(Context, TestResults)` *(private)* |
| `RunUnknownKeyTest(Context, TestResults)` *(private)* |
| `RunMultiKeyRuleTest(Context, TestResults)` *(private)* |
| `RunEmptySectionTest(Context, TestResults)` *(private)* |
| `RunTestDescriptionTest(Context, TestResults)` *(private)* |
| `RunExpectingNoHeader(string, string)` *(private)* |
| `RunCapturing(string[])` *(private)* |
| `RunExpectingFailure(string[], string, string)` *(private)* |
| `RunValidationTest(Context, TestResults, string, Func<string?>)` *(private)* |
| `WriteResultsFile(Context, TestResults)` *(private)* |
| `CreateTestResult(string)` *(private)* |

#### Error Handling

| Scenario |
| :--- |
| Null `context` passed to `Run` |
| Test body throws an unhandled exception |
| Unsupported results file extension |
| Results file write failure |
| Results file folder cannot be created |
| Temporary directory creation failure |
| Temporary directory deletion failure |

#### Dependencies

- **Calls internally**:
  - `Program.Run(Context)` to execute each built-in test scenario in-process.
  - `Context.Create(string[])` to construct per-test contexts with `--silent` and `--config`.
  - `TemporaryDirectory.GetFilePath` to build all fixture and log file paths safely.
  - `PathHelpers.WriteOutputFile` to write the results file.
  - `DemaConsulting.TestResults.IO.TrxSerializer.Serialize` and `JUnitSerializer.Serialize` for
    results serialization.
- **OTS dependencies**: `DemaConsulting.TestResults` for TRX/JUnit serialization.

#### Callers

- **Caller**: `Program.Run` calls `Validation.Run(context)` when `context.Validate` is `true`.
