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
| `FileAssertConfigSchema` | `FileAssertConfigSchema.cs` | Rejects unknown keys and empty sections, with location. |
| `FileAssertData` | `FileAssertData.cs` | Data transfer objects for YAML deserialization. |

### Subsystem Responsibilities

- Read and deserialize a YAML configuration file using SharpYaml (through `YamlLoader`), as YAML 1.2.
- Reject unknown YAML keys at any depth, with their path, position, and a suggestion, instead of
  ignoring them, and reject a tag that the YAML 1.2 Core schema does not know.
- Reject a section, key, or list item that is written with no value, as `[]`, or as `{}`, with its path
  and position, because it would check nothing; an empty `tests` or `files` list keeps its own message.
- Construct the full `FileAssertTest → FileAssertFile → FileAssertRule` hierarchy from the
  deserialized data.
- Resolve the base directory for glob patterns from the configuration file path.
- Filter tests by name or tag before execution.
- Reject a configuration that defines no test, and report each filter that selects no test.

### Interfaces

#### Exposed

| Member / Class | Description |
| :--------------------------------------- | :------------------------------------------------------------------------ |
| `FileAssertConfig.ReadFromFile(path)` | Reads the file, rejects unknown keys, deserializes it; returns the config. |
| `FileAssertConfig.LoadData(text)` | The one safe path from text to DTOs (schema check, then strict deserialization). |
| `FileAssertConfig.Run(context, filters)` | Executes filtered tests; writes results if `context.ResultsFile` is set. |
| `FileAssertConfigSchema.Validate(yamlText)` | Throws one error that lists every unknown key and empty section. |
| `FileAssertData` DTO classes | Intermediate data holders produced during deserialization; consumed by Modeling. |

#### Consumed

| Dependency | Usage |
| :---------------------------------- | :---------------------------------------------------------------------- |
| `Context` (Cli subsystem) | Receives error and progress output; provides filter list and config path. |
| `FileAssertTest.Create` (Modeling) | Converts each `FileAssertTestData` DTO into a domain object. |
| `FileAssertTest.Run` (Modeling) | Executes each selected test. |
| SharpYaml | Deserializes the YAML file into DTOs; its node tree gives the schema check each key's position. |
| `YamlLoader` (Utilities) | Loads the text with the fixed limits, refuses a repeated key and a second document. |
| `DemaConsulting.TestResults` | Serializes test outcomes to TRX or JUnit XML when results are requested. |
| `PathHelpers` (Utilities) | Writes the results file in one step, creating its missing folders. |

### Design

`FileAssertConfig.ReadFromFile` and `FileAssertConfig.Run` collaborate as follows:

1. `ReadFromFile` reads the YAML text, checks it for unknown keys with
   `FileAssertConfigSchema.Validate`, deserializes it strictly via SharpYaml into
   `FileAssertConfigData` (the top-level DTO), rejects a file with no test, then calls
   `FileAssertTest.Create` for each `FileAssertTestData` entry to produce the domain-object list
   (a test with no `files` entry is rejected there).
2. `Run` materializes the filter list, reports each filter that selects no test, derives the base
   directory from the config file path,
   and iterates the test list — calling `FileAssertTest.MatchesFilter` to skip non-matching
   tests and `FileAssertTest.Run` to execute each selected test.
3. `FileAssertData` classes are pure data holders: they carry no logic and are used only during
   deserialization. Once `ReadFromFile` returns, the DTOs are discarded.

### Dependencies

| Dependency | Usage |
| :------------------------- | :--------------------------------------------------------------- |
| Cli | Receives a `Context` to report errors and write progress output. |
| Modeling | Delegates test construction to `FileAssertTest.Create` and |
| | execution to `FileAssertTest.Run`. |
| DemaConsulting.TestResults | Aggregates per-test results into TRX/JUnit output documents. |
| Utilities | `PathHelpers.WriteOutputFile` writes the results file in one step. |

### Callers

- `Program` — reads the configuration file and invokes
  `FileAssertConfig.ReadFromFile` followed by `FileAssertConfig.Run`.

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
  the check that it names. `FileAssertConfigSchema` derives the schema from the `FileAssertData`
  aliases and reports every unknown key with its path, position, and a suggestion or advice (at most 20, then a
  count); the strict
  deserializer that follows is a second layer. The schema check runs first, so it takes
  precedence over the empty-suite error.
- **Base directory from config path**: Resolving glob patterns relative to the configuration
  file location is more intuitive than the working directory, especially when the tool is
  invoked from a build script in a different directory.
