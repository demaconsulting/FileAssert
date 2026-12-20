## Configuration Subsystem Design

![Configuration Structure](ConfigurationView.svg)

### Overview

The Configuration subsystem is responsible for reading the YAML test-suite configuration file
and constructing the domain object hierarchy that drives test execution. It owns the data
transfer objects used during deserialization and the top-level configuration class that loads
and runs the tests.

### Subsystem Contents

| Unit | File | Responsibility |
| :----------------- | :--------------------- | :---------------------------------------------------------- |
| `FileAssertConfig` | `FileAssertConfig.cs` | Loads the YAML file and runs the filtered test suite. |
| `FileAssertConfigSchema` | `FileAssertConfigSchema.cs` | Finds every schema problem of the file, with location. |
| `FileAssertData` | `FileAssertData.cs` | Data transfer objects for YAML deserialization. |

### Subsystem Responsibilities

- Read and deserialize a YAML configuration file using SharpYaml (through `YamlLoader`), as YAML 1.2, within the
  fixed limits (nesting of 64 levels, alias expansion of 100,000 nodes).
- Reject unknown YAML keys at any depth, with their path, position, and a suggestion or the advice to remove the
  key, instead of ignoring them, and reject a tag that the YAML 1.2 Core schema does not know.
- Reject a section, key, or list item that is written with no value, as `[]`, or as `{}`, or as a quoted empty or
  blank string, with its path and position, because it would check nothing; an empty `tests` or `files` list keeps
  its own message.
- Reject a test name that spans lines or holds a control character, a blank test `description`, and a
  `description` anywhere but on a test.
- Report every schema problem of one file together, in document order (at most 20, then a count), as one error; a
  YAML syntax error, a repeated key, a second document, or a limit violation stops the load and is reported alone.
- Echo every piece of file or command-line text that an error names (a key, a tag, a path, a filter) escaped
  and bounded through `MessageText`, so that each finding is one line.
- Construct the full `FileAssertTest → FileAssertFile → FileAssertRule` hierarchy from the
  deserialized data.
- Resolve the base directory for glob patterns from the configuration file path.
- Filter tests by name or tag before execution.
- Reject a configuration that defines no test, and report each filter that selects no test.
- Write the per-test outcome, with the failure header and the failure messages of a failed test, to a TRX or JUnit
  XML results file.

### Interfaces

#### Exposed

| Member / Class | Description |
| :--------------------------------------- | :------------------------------------------------------------------------ |
| `FileAssertConfig.ReadFromFile(path)` | Reads the file, then loads it like `Parse`; returns the config. |
| `FileAssertConfig.Parse(text, path)` | Loads text (no file access) with the same checks in the same order. |
| `FileAssertConfig.LoadData(text)` | The one safe path from text to DTOs (schema check, strict read). |
| `FileAssertConfig.Run(context, filters)` | Executes filtered tests; writes results if `ResultsFile` is set. |
| `FileAssertConfigSchema.Validate(yamlText)` | Throws one `ConfigurationFindingsException` listing every problem. |
| `ConfigurationFindingsException.Findings` | The findings of one load as separate one-line items. |
| `FileAssertData` DTO classes | Data holders produced during deserialization; consumed by Modeling. |

#### Consumed

| Dependency | Usage |
| :---------------------------------- | :---------------------------------------------------------------------- |
| `Context` (Cli subsystem) | Receives error and progress output; provides filter list and config path. |
| `FileAssertTest.Create` (Modeling) | Converts each `FileAssertTestData` DTO into a domain object. |
| `FileAssertTest.Run` (Modeling) | Executes each selected test. |
| SharpYaml | Deserializes the YAML into DTOs; its node tree gives each key's position. |
| `YamlLoader` (Utilities) | Loads the text with the fixed limits; refuses a repeated key and a second document. |
| `MessageText` (Utilities) | Escapes and bounds every echoed key, tag, path, filter, and results-write error. |
| `DemaConsulting.TestResults` | Serializes test outcomes to TRX or JUnit XML when results are requested. |
| `PathHelpers` (Utilities) | Writes the results file in one step, creating its missing folders. |

### Design

`FileAssertConfig.ReadFromFile` (or `Parse`, for text) and `FileAssertConfig.Run` collaborate as follows:

1. `ReadFromFile` reads the YAML text and calls `Parse`, which calls `LoadData`. `LoadData` checks the text with
   `FileAssertConfigSchema.Validate` (unknown keys and tags, empty sections and values, test names, descriptions) and
   then deserializes it strictly via SharpYaml into `FileAssertConfigData` (the top-level DTO). `Parse` rejects a file
   with no test, then calls `FileAssertTest.Create` for each `FileAssertTestData` entry to produce the domain-object
   list (a test with no `files` entry is rejected there).
2. `Run` materializes the filter list, reports each filter that selects no test, derives the base
   directory from the config file path,
   and iterates the test list — calling `FileAssertTest.MatchesFilter` to skip non-matching
   tests and `FileAssertTest.Run` to execute each selected test. For each selected test it records the outcome and,
   when a results file is requested, the failure messages (the first one is the failure header of the test, with
   its description when it has one); the results file is written after the last test.
3. `FileAssertData` classes are pure data holders: they carry no logic and are used only during
   deserialization. Once `Parse` returns, the DTOs are discarded.

#### Failure Classes of a Load

The failures of a load fall into four classes:

- **Schema problems**: an unknown key or tag, an empty section, key, item, or value, a bad test name, or a description
  rule. These throw `ConfigurationFindingsException` (an `InvalidOperationException`), accumulated in document order,
  at most 20 and a count.
- **YAML failures**: a syntax error, a repeated key, a second document, the nesting or alias limit, or a value of the
  wrong type. These throw `YamlException`, alone, with the reason and the position.
- **Invalid tests**: no test, a test with no `files`, or an invalid value of a test (PDF keys, password reference).
  These throw `InvalidOperationException`, one message, after the schema check passed.
- **Missing file**: `FileNotFoundException`, one message, with the path escaped and bounded.

### Dependencies

| Dependency | Usage |
| :------------------------- | :--------------------------------------------------------------- |
| Cli | Receives a `Context` to report errors and write progress output. |
| Modeling | Delegates test construction to `FileAssertTest.Create` and |
| | execution to `FileAssertTest.Run`. |
| DemaConsulting.TestResults | Aggregates per-test results into TRX/JUnit output documents. |
| Utilities | `YamlLoader` (fixed limits), `MessageText` (echoed text), `PathHelpers.WriteOutputFile`. |
| SharpYaml | Parses and deserializes the YAML. |

### Callers

- `Program` — reads the configuration file and invokes
  `FileAssertConfig.ReadFromFile` followed by `FileAssertConfig.Run`.
- The fuzz harness (`ConfigTarget`, `TargetSupport`) — drives `FileAssertConfig.Parse` and `LoadData` with in-memory
  text.

### YAML Configuration Format

The top-level YAML structure is:

```yaml
tests:
  - name: "Test Name"
    description: "What the test shows"
    tags:
      - tag1
    files:
      - pattern: "**/*.cs"
        min: 1
        text:
          - contains: "Copyright"
```

### Design Decisions

- **Separation of data and domain objects**: The `FileAssertData` classes are pure data holders
  with no logic. The Modeling subsystem owns the domain objects built from them.
- **Strict deserialization**: Unknown keys are errors, not ignored, because an ignored key drops
  the check that it names. `FileAssertConfigSchema` derives the schema from the `JsonPropertyName` names of the
  `FileAssertData` properties (SharpYaml reads the same names) and reports every unknown key with its path,
  position, and a suggestion or advice (at most 20, then a
  count); the strict
  deserializer that follows is a second layer. The schema check runs first, so it takes
  precedence over the empty-suite error.
- **Base directory from config path**: Resolving glob patterns relative to the configuration
  file location is more intuitive than the working directory, especially when the tool is
  invoked from a build script in a different directory.
