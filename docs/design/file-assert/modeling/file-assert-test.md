### FileAssertTest Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertTest` class represents a named, tagged test within a FileAssert
configuration. It groups a collection of `FileAssertFile` assertions and supports
filter-based selection so that users can run targeted subsets of the test suite
from the command line.

#### Class Structure

##### Properties

| Property | Type | Description |
| :------- | :------------------------------ | :----------------------------------------- |
| `Name` | `string` | Unique human-readable name for the test. |
| `Tags` | `IReadOnlyList<string>` | Tags used for filter-based test selection. |
| `Files` | `IReadOnlyList<FileAssertFile>` | File assertions belonging to this test. |

##### Factory Method

```csharp
internal static FileAssertTest Create(FileAssertTestData data, InputLimits? limits = null)
```

The factory validates that `Name` is not null or whitespace, and that `Files` holds at least one entry: a missing or
empty `Files` list throws `InvalidOperationException` with
`Test '<name>' must specify at least one entry under 'files:'`, because a test without files would pass without checking
anything. A `Files` list that holds a null entry throws `InvalidOperationException` with
`Test '<name>' has an empty entry under 'files:' - add a pattern or remove it`. An empty or null `Tags` list is treated
as an empty collection, but a tag that is null, empty, or whitespace throws `InvalidOperationException` with
`Test '<name>' has an empty tag at index <i> of 'tags:' - give it a value or remove it`, because no filter can select it
and a filtered run would otherwise dereference a null tag. Each file assertion is created with the test name
(`FileAssertFile.Create(data, name, limits)`) so that its messages can name the test, and with the fixed limits
(`limits`: null means `InputLimits.Default`; only tests pass a value). Passing a null `data` argument throws
`ArgumentNullException`. The blank name and blank tag checks are a backstop for objects that are built without a
configuration file: a value read from YAML is reported earlier, with its line and column, by `FileAssertConfigSchema`.

##### Filter Method

```csharp
internal bool MatchesFilter(IEnumerable<string> filters)
```

Returns `true` when:

- The `filters` collection is empty (run-all default), or
- Any filter string matches `Name` using `OrdinalIgnoreCase` comparison, or
- Any filter string matches any element of `Tags` using `OrdinalIgnoreCase` comparison.

The comparison uses the static `string.Equals`, so a null filter entry selects nothing and never throws.

##### Execution Method

```csharp
internal void Run(IContext context, string basePath)
```

Creates a `DirectoryFileContainer(basePath)` and then iterates `Files`, calling
`Run(context, container)` on each entry inside a guard. Errors reported by individual file assertions
accumulate in the context and do not stop subsequent assertions from running. An exception that escapes the
checks of one file entry is the outermost tier of the failure containment: it is caught and written as
`Test '<name>' pattern '<pattern>' failed unexpectedly: <Type>: <Message>` (the text is
`FileAssertFile.UnexpectedFailureMarker`), which fails the test, and the next file entry still runs. Passing a null
`context` or null `basePath` throws `ArgumentNullException`.

#### YAML Configuration

```yaml
tests:
  - name: "License Headers"
    tags:
      - license
      - smoke
    files:
      - pattern: "**/*.cs"
        min: 1
        text:
          - contains: "Copyright (c) DEMA Consulting"
```

#### Design Decisions

- **Non-empty name required**: A name is required so that errors and run logs
  identify which test failed without ambiguity.
- **At least one files entry required**: A test with no files would pass vacuously, so it is rejected when it
  is created, with a message that names the test (the same rule as the `zip:` block).
- **Case-insensitive filter matching**: Users should not need to know the exact
  casing of test names or tags when running from the command line.
- **Empty filter runs all tests**: Following the principle of least surprise, omitting
  filters from the command line executes the full suite rather than nothing.

#### Purpose

`FileAssertTest` represents a single named, tagged test within a FileAssert configuration.
Its single responsibility is to group a set of `FileAssertFile` assertions, evaluate
filter criteria for selective execution, and drive execution of its assertions.

#### Data Model

| Property | Type | Description |
| :------- | :------------------------------ | :---------------------------------------------- |
| `Name` | `string` | Required human-readable test identifier. |
| `Tags` | `IReadOnlyList<string>` | Tags used for command-line filter selection. |
| `Files` | `IReadOnlyList<FileAssertFile>` | Ordered file assertions belonging to this test. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, limits)` | Validates `Name` and `Files`; builds the `FileAssertFile` list. |
| `MatchesFilter(IEnumerable<string> filters)` | Returns `true` if filters empty or any matches name or tag. |
| `Run(IContext context, string basePath)` | Wraps basePath in `DirectoryFileContainer`; runs each file. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| Null `data` passed to `Create` | `ArgumentNullException` thrown. |
| Null or whitespace `Name` in data | `InvalidOperationException` thrown by `Create`. |
| Null or empty `Files` in data | `InvalidOperationException` thrown by `Create`. |
| Null entry in `Files` or a null, empty, or whitespace tag | `InvalidOperationException` thrown by `Create`. |
| Null `filters` passed to `MatchesFilter` | `ArgumentNullException` thrown. |
| Null `context` or `basePath` in `Run` | `ArgumentNullException` thrown. |
| An exception escapes one file entry in `Run` | `failed unexpectedly` error naming test and pattern; next entry runs. |
| Individual file assertion failures | Accumulated in `context`; subsequent files continue. |

#### Dependencies

- **Creates and owns**: `FileAssertFile` instances via `FileAssertFile.Create`.
- **Calls**: `FileAssertFile.Run(context, container)` for each file assertion, where `container`
  is a `DirectoryFileContainer` wrapping `basePath`.
- **OTS dependency**: `DirectoryFileContainer` (Utilities subsystem) for wrapping the base path.

#### Callers

- **Created by**: `FileAssertConfig.ReadFromFile` via `FileAssertTest.Create` for each
  `FileAssertTestData` entry.
- **Called by**: `FileAssertConfig.Run` — calls `MatchesFilter(filterList)` then
  `Run(context, basePath)` for each qualifying test.
