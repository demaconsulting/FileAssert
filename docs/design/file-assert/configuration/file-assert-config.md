### FileAssertConfig Design

![Configuration Structure](ConfigurationView.svg)

#### Overview

The `FileAssertConfig` class is the top-level entry point for the FileAssert tool's
main execution path. It loads a YAML configuration file, builds the full hierarchy
of tests, files, and rules, and drives test execution with optional name or tag
filtering.

#### Class Structure

##### Properties

| Property | Type | Description |
| :------- | :------------------------------ | :--------------------------------------- |
| `Tests` | `IReadOnlyList<FileAssertTest>` | Tests defined in the configuration file. |

##### Factory Methods

```csharp
internal static FileAssertConfig ReadFromFile(string path)
internal static FileAssertConfig Parse(string text, string path, InputLimits? limits = null)
internal static FileAssertConfigData LoadData(string text)
```

`ReadFromFile` validates that `path` is not null, throws `FileNotFoundException` if the file does not exist (allowing
the caller to distinguish between a missing default configuration and a missing explicitly specified file), reads the
file, and calls `Parse` with its text and path. `Parse` is the load path after the file is read; it touches no file, so
a configuration text is accepted or rejected in exactly the same way from memory as from a file, and the fuzz harness
drives the real load path with in-memory text. `LoadData` is the single safe path from text to the data transfer
objects: `Parse` calls it, and so does the fuzz harness (`TargetSupport.LoadFileData`) for its fixed configurations, so
what is fuzzed is exactly what a user gets. It runs the schema check (step 2 below) and then the strict deserialization
(step 3), which is a private method of the class that nothing else can reach, so no caller can skip the single-document
rule, the repeated-key rule, or the refusal of a defect in a later document, which `YamlLoader` applies. The optional
`limits` are the fixed resource limits given to every test (null means `InputLimits.Default`; `ReadFromFile` never
passes a value, so a run always uses the defaults and no configuration can change them). The configuration text itself
is not subject to the content limits: it is written by the user, not read from the files under test. `Parse`:

1. Validates that `text` and `path` are not null.
2. Calls `LoadData`, which first calls `FileAssertConfigSchema.Validate` on the text. That loads it through `YamlLoader`
   (a `YamlException` for invalid YAML, a repeated key, a second document, nesting beyond 64 levels, or alias expansion
   beyond 100,000 nodes) and throws one `ConfigurationFindingsException` (an `InvalidOperationException`, whose
   `Findings` hold the lines separately) whose message lists every problem of the walk in
   document order, one line each (at most 20, then `... and N more`): an unknown
   tag (`Unknown tag '<tag>' in <path> (line N, column N) - remove the tag`), a Core tag that does not match its value
   (`The tag '<tag>' in <path> (line N, column N) does not match the value ...`), a number or flag that is not a plain
   Core value (`Value of '<key>' in <path> (line N, column N) must be a plain decimal integer` or `... plain true or
   false`), an unknown key
   (`Unknown key '<key>' in <path> (line N, column N)`, with a suggestion when a known key is close and the advice
   `- remove it or turn it into a comment` when none is), or a section, key,
   or list item written with nothing in it (`Empty section '<key>' in <path> ...`,
   `Key '<key>' in <path> has no value ...`, `Empty item in <path>[<i>] ...`), or a string written as a quoted empty or
   blank string where that could never be meaningful (`Empty value for '<key>' in <path> ...`, and
   `Empty item in <path>[<i>] ...` for a tag), or a test name that holds a line break or another control character
   (`Test name in <path> ... must be a single line without control characters`), or a blank `description` of a test
   (an empty value) or a `description` anywhere but on a test (an unknown key). Every key, tag, and path in these
   lines is escaped and bounded by `MessageText` (see `FileAssertConfigSchema Design`).
3. Deserializes the text, still inside `LoadData`, with the private `Deserialize`: SharpYaml's typed deserializer with
   the options of `YamlLoader.CreateOptions(JsonUnmappedMemberHandling.Disallow)` (the YAML 1.2 Core schema, the fixed
   limits, and an unmapped key refused), so a key that the schema check did not catch would still fail the load instead
   of being dropped. The YAML key of each property is its `[JsonPropertyName]`. A value of the wrong type is a
   `YamlException` with a reason and a position (`Invalid boolean scalar 'yes'.`, because `yes` and `no` are text in
   YAML 1.2), and a decimal integer with a leading zero is read as decimal (`010` is 10).
4. Throws `InvalidOperationException` (`Configuration must specify at least one test under 'tests:'`)
   when the text has no `tests` key, an empty list, or no content, because such a configuration
   would run nothing and pass. Steps 2 to 4 are the documented precedence: an unknown key or an empty
   section is always reported before a missing or empty `tests` list, so a file whose only key is the
   misspelled `teests` reports the unknown key and not the missing list. An empty `tests` or `files` list is
   not reported by step 2; it keeps the message of step 4 or of `FileAssertTest.Create`.
5. Converts each `FileAssertTestData` entry to a `FileAssertTest` via
   `FileAssertTest.Create(data, limits)`. An invalid test (a rule with two keys, a PDF block that checks nothing, an
   invalid PDF value, a malformed password reference, a test with no `files` entry) throws an
   `InvalidOperationException` from `Create` that is not caught here; such an error has no position and is reported
   alone, after the schema check has passed.
6. Stores the config file path internally so the base directory can be resolved
   at run time.

##### Execution Method

```csharp
internal void Run(Context context, IEnumerable<string> filters)
```

Execution proceeds as follows:

0. Both `context` and `filters` are required parameters. Passing either as `null` throws
   `ArgumentNullException` before any test execution begins.
1. The base directory is derived from the absolute path of the configuration file
   using `Path.GetDirectoryName(Path.GetFullPath(_configPath))`. This ensures that
   glob patterns in file assertions are resolved relative to the configuration file
   location, not the working directory.
2. The `filters` collection is materialized to avoid multiple enumeration.
3. Each filter for which no test satisfies `MatchesFilter([filter])` is reported with
   `context.WriteError("Error: no test matches '<filter>'")`, where the filter (which comes from the command line) is
   escaped and bounded to 200 characters by `MessageText.Sanitize` so that the error is one bounded line (matching uses
   the full filter). This is checked per filter, so a misspelled name or tag is reported even when other filters select
   tests; the tests that other filters select still run and the results file is still written.
4. A `TestResults` collection is created when `context.ResultsFile` is set.
5. For each test that satisfies `MatchesFilter(filterList)`:
   a. The test's start time, the current `context.ErrorCount`, and the counts of
      `context.ErrorMessages` and `context.OutputLines` are recorded.
   b. The test is executed.
   c. If results serialization is active, a `TestResult` is appended, built by `CreateResult`, with outcome
      `Passed` when no new errors were recorded, or `Failed` when
      `context.ErrorCount` increased during the test's execution. Its `ErrorMessage` is
      the error messages recorded during the test joined with line breaks (the first of them is the failure header
      of the test, `Test '<name>' failed`, with ` - description: <description>` when the test has one, which
      `FileAssertTest.Run` records as an error note; a passing test records none), and its
      `SystemOutput` is the output lines recorded during the test joined the same way;
      each is empty when the test recorded none.
6. When results serialization is active, the results file is written in TRX format
   (`.trx` extension) or JUnit XML format (`.xml` extension) after all tests complete.

##### Results Serialization

When `context.ResultsFile` is non-null, `Run` collects one `TestResult` per executed
test (tests skipped by the filter are not recorded) and calls `WriteResultsFile` after
the test loop. `WriteResultsFile` serializes using `TrxSerializer.Serialize` or
`JUnitSerializer.Serialize` from `DemaConsulting.TestResults.IO`, selecting the format
from the file extension. It then writes the text through `PathHelpers.WriteOutputFile`, which creates the
folders of the results file when they do not exist and writes the file in one step, so a reader never sees a
partial file and a link at the path is replaced rather than written through. A folder or file that cannot be
created or written (`IOException`, `UnauthorizedAccessException`, a FileScope path exception, or any other
failure except resource exhaustion, `InputLimits.IsResourceFatal`, which is not caught here and reaches the
top-level handler of `Program`) is
reported as `Error: Failed to write results file: {detail}` through `context.WriteError`, which
sets exit code 1. The detail (the exception text, which can embed the results path from the command line) is
escaped and bounded to `MessageText.MaxPathLength` (512) characters by `MessageText.Sanitize`. A results file whose
extension is neither `.trx` nor `.xml` is reported as `Error: Unsupported results file format '{extension}'. Use .trx
or .xml extension.` with the extension escaped and bounded to `MessageText.MaxNameLength` (80) characters; no file
is written.

The serializers write `ErrorMessage` and `SystemOutput` into the results: the TRX `<Output>` element
(its `<ErrorInfo><Message>` and `<StdOut>` children) and the JUnit `<failure message="...">`
attribute and text. A failed test therefore shows the reason for the failure in a CI test report
without opening the log. The messages are recorded whether or not `--silent` is set, because
`--silent` only hides the console. They are the messages the assertion units report, which never
contain a secret such as a PDF password, so the results file holds none. The failure header is the first line of a
failed test's message, so a CI test report shows the name and the description of the test without a change to the
format of either file; the header is an error note, not an error, so the outcome and the exit code are unaffected.

#### YAML Configuration Format

The top-level YAML structure is:

```yaml
tests:
  - name: "Test Name"
    description: "What the test shows"
    tags:
      - tag1
      - tag2
    files:
      - pattern: "**/*.cs"
        min: 1
        text:
          - contains: "Copyright"
```

#### Integration with Program

`Program.RunToolLogic` loads the configuration from the path stored in
`context.ConfigFile` (defaulting to `.fileassert.yaml`) and passes
`context.Filters` to `Run`. When the default configuration file is absent,
the tool writes `No configuration file found at '<file>'. Create a configuration file or
specify one with '--config <file>'.` and exits with a non-zero code, so a CI step run from the wrong
folder cannot pass without checking anything. When an explicitly specified
file is absent, the tool reports `Configuration file not found: '<file>'` and exits with a non-zero code. The path
comes from the command line, so every one of these messages (and the one of `ReadFromFile`) echoes it through
`MessageText.Sanitize` bounded to `MessageText.MaxPathLength` (512) characters.

#### Design Decisions

- **Static factory with stored path**: Storing the configuration file path in the
  object avoids threading the path through every method signature while still
  allowing the base directory to be resolved correctly at run time.
- **Strict reading**: Unknown keys are errors. A tolerant deserializer
  (`IgnoreUnmatchedProperties()`) would drop a misspelled optional key and the check that it names,
  so the factory first runs the schema walk of `FileAssertConfigSchema`, which reports the key with its
  path, position, and a suggestion, and then deserializes strictly as a fail-closed second layer.
  There is no option to read leniently. Because the schema check runs first, it takes precedence over
  the empty-suite error. The same walk reports a section, key, or list item that is written with nothing in
  it, because the deserializer reads it as an absent key and the check would silently not run.
- **Base directory from config path**: Resolving glob patterns relative to the
  configuration file location is more intuitive than using the working directory,
  particularly when the tool is invoked from a build script in a different directory.
- **Nothing to run is an error**: An empty suite and a filter that selects no test would otherwise exit 0
  without checking anything. The empty-suite check throws at load time (an expected error, always printed);
  the filter check uses `context.WriteError` so it follows `--silent` and `--log` and does not stop the tests
  that other filters select.
- **Per-test pass/fail via ErrorCount snapshot**: Rather than routing errors through
  a per-test sub-context, `Run` snapshots `context.ErrorCount` before each test and
  compares after. This reuses the existing error-reporting path without additional
  abstraction. Tests that were skipped by the filter are not recorded in the results.
- **Messages as a slice of the context record**: `Run` snapshots the counts of `ErrorMessages` and
  `OutputLines` next to the `ErrorCount` snapshot and takes what came after, so the failure reason
  of each test is the text the context already collected, with no second reporting path.

#### Purpose

`FileAssertConfig` is the top-level configuration object for a FileAssert execution. Its single
responsibility is to load a YAML configuration file, materialize the full test/file/rule
hierarchy, and drive test execution with optional name or tag filtering and results
serialization.

#### Data Model

| Field / Property | Type | Description |
| :--------------- | :------------------------------ | :----------------------------------------------------- |
| `_configPath` | `string` | Path to the YAML config file; base for glob patterns. |
| `Tests` | `IReadOnlyList<FileAssertTest>` | Ordered list of tests loaded from the configuration. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `ReadFromFile(string path)` | Reads YAML; validates path; returns new `FileAssertConfig`. |
| `Parse(string text, string path, InputLimits? limits)` | Loads YAML text like `ReadFromFile`, no file. |
| `LoadData(string text)` | The one safe path from text to `FileAssertConfigData`. |
| `Run(Context context, IEnumerable<string> filters)` | Runs matching tests; writes the results file. |
| `CreateResult(Context, string, TimeSpan, int, int, int)` | Builds the `TestResult` of one test. |
| `Deserialize(string text)` *(private)* | Strict SharpYaml deserialization of validated text. |
| `WriteResultsFile(Context, TestResults)` *(private)* | Serializes results to TRX or JUnit by extension. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| Null `path` passed to `ReadFromFile` | `ArgumentNullException` propagated to caller. |
| Configuration file does not exist | `FileNotFoundException` (path escaped, bounded) to `Program`. |
| Invalid YAML in configuration file | `YamlException` propagated to `Program.Main` (`Error:`, exit 1). |
| Repeated key, second document, nesting or alias limit | `YamlException` from `YamlLoader` (`Error:`, exit 1). |
| Value of the wrong shape (a scalar for a list) | `YamlException` from the typed deserialization, with position. |
| Number or flag not a plain Core value (`yes`, `0x10`, quoted) | `ConfigurationFindingsException`; one line. |
| Unknown tag, or Core tag not matching its value | `ConfigurationFindingsException`; one line of the list. |
| Unknown key anywhere in the file | `ConfigurationFindingsException`; one line of the list. |
| Empty section, key, item, or value; bad test name; blank description | `ConfigurationFindingsException`; one line. |
| No `tests` key, empty list, or empty file | `InvalidOperationException` from `Parse` (`Error:`, exit 1). |
| Invalid test (two-key rule, empty PDF block, bad PDF value, no `files`) | `InvalidOperationException` from `Create`. |
| Filter that selects no test | Error via `context.WriteError` for each such filter; run continues. |
| Null `context` or `filters` passed to `Run` | `ArgumentNullException` propagated to caller. |
| Unsupported results file extension | Error via `context.WriteError` (extension escaped, 80 characters). |
| Results folder or file cannot be written | Caught; error via `context.WriteError` (escaped, 512 characters). |
| Resource exhaustion while writing the results | Not caught (`InputLimits.IsResourceFatal`); reaches `Program`. |
| Individual test assertion failures | Accumulated in `context` via `WriteError`; run continues. |

#### Dependencies

- **Creates**: `FileAssertTest` instances via `FileAssertTest.Create` during `Parse`.
- **Calls**: `FileAssertConfigSchema.Validate` before deserializing; `FileAssertTest.MatchesFilter` and
  `FileAssertTest.Run` for each qualifying test.
- **Uses**: `Context` for output and error reporting; `DemaConsulting.TestResults.IO.TrxSerializer` and
  `JUnitSerializer` for results serialization; `SharpYaml.YamlSerializer` for configuration parsing (through
  `YamlLoader.CreateOptions`); `PathHelpers.WriteOutputFile` to write the results file; `MessageText.Sanitize` to
  escape and bound echoed filters, paths, extensions, and exception text; `InputLimits` for the default limits of the
  tests and `InputLimits.IsResourceFatal` for the results-write catch.

#### Callers

- **Caller**: `Program.RunToolLogic` calls `ReadFromFile` with `context.ConfigFile`, then calls
  `Run(context, context.Filters)`.
- **Caller**: the fuzz harness (`ConfigTarget`, `TargetSupport.LoadFileData`) calls `Parse` and `LoadData` with
  in-memory text.
