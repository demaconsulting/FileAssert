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
| `Description` | `string?` | Optional description, trimmed; `null` when the test has none. |
| `Tags` | `IReadOnlyList<string>` | Tags used for filter-based test selection. |
| `Files` | `IReadOnlyList<FileAssertFile>` | File assertions belonging to this test. |

##### Factory Method

```csharp
internal static FileAssertTest Create(FileAssertTestData data, InputLimits? limits = null)
```

The factory validates that `Name` is not null or whitespace and is a single line without control characters (a name
with a line break, tab, or another control character, or a Unicode line or paragraph separator, throws
`InvalidOperationException` with `Test name must be a single line without control characters`, which does not echo the
name), that `Description` is either null (absent) or has text,
and that `Files` holds at least one entry: a description that is empty or whitespace throws
`InvalidOperationException` with `Test '<name>' has an empty description - give it a value or remove it`, and a
missing or
empty `Files` list throws `InvalidOperationException` with
`Test '<name>' must specify at least one entry under 'files:'`, because a test without files would pass without checking
anything. A `Files` list that holds a null entry throws `InvalidOperationException` with
`Test '<name>' has an empty entry under 'files:' - add a pattern or remove it`. An empty or null `Tags` list is treated
as an empty collection, but a tag that is null, empty, or whitespace throws `InvalidOperationException` with
`Test '<name>' has an empty tag at index <i> of 'tags:' - give it a value or remove it`, because no filter can select it
and a filtered run would otherwise dereference a null tag. Each file assertion is created with the test name
(`FileAssertFile.Create(data, name, limits)`) so that its messages can name the test, and with the fixed limits
(`limits`: null means `InputLimits.Default`; only tests pass a value). Passing a null `data` argument throws
`ArgumentNullException`. The blank name, blank description, and blank tag checks are a backstop for objects that are
built without a configuration file: a value read from YAML is reported earlier, with its line and column, by
`FileAssertConfigSchema`. The stored `Description` is the value trimmed at both ends.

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

Creates a `DirectoryFileContainer(basePath)` and then iterates `Files`, calling `Run(context, container)` on each entry
inside a guard. The entries report through a private wrapper context (`FailureHeaderContext`) that forwards everything
to `context` and, on the first `WriteError` or `WriteUnexpectedError` of this run, first calls `context.WriteErrorNote`
once with the failure header: `Test '<name>' failed` when `Description` is null, and
`Test '<name>' failed - description: <description>` when it is not, where every run of whitespace in the description,
including line breaks, is collapsed to one space (split on whitespace and joined with single spaces, with no regular
expression). The name and the collapsed description are then passed through `MessageText.Sanitize`, each bounded to 200
characters after the fold (so the bound counts the one-line text that is shown, and a longer text ends with `...`).
Whitespace (`char.IsWhiteSpace`, which includes the line and paragraph separators U+2028 and U+2029 and the next-line
character U+0085) has already folded, so what remains to escape are the other control characters (an ANSI escape
sequence, a null) and the format characters (the bidirectional controls and the zero-width characters), each written as
`\uXXXX`. The header is therefore always one line that is safe for a terminal and a log. The fold is **lazy and
bounded**: the header is built only when the first error arrives (a passing test never pays for it), and `FoldPrefix`
reads at most 202 characters of the description (the 200-character bound plus two, so that a surrogate pair at the cut
is never half-read), which gives exactly the text that folding the whole description and then bounding it would give, at
a cost that does not grow with the length of the description. (The name check of the configuration refuses line breaks
and control characters of the C0 and C1 ranges but not bidirectional controls, so the name is escaped as well.) The
messages that name the test or its entries (`Test '<name>' pattern '<pattern>' failed unexpectedly` and the messages of
`Create`) escape and bound the name and the pattern in the same way; the name, the description, and the pattern keep
their full value for filtering and matching, and only what is displayed is bounded. The wrapper is needed
because the test cannot know that it has failed before its first error is reported. A passing test writes no header, the
header does not depend on the description (only its text does), and every error message is forwarded unchanged. Errors
reported by individual file assertions accumulate in the context and do not stop subsequent assertions from running. An
exception that escapes the checks of one file entry is the outermost tier of the failure containment: it is caught and
written as `Test '<name>' pattern '<pattern>' failed unexpectedly: <Type>: <Message>` (the text is
`FileAssertFile.UnexpectedFailureMarker`), which fails the test, and the next file entry still runs. Passing a null
`context` or null `basePath` throws `ArgumentNullException`.

#### YAML Configuration

```yaml
tests:
  - name: "License Headers"
    description: "Every source file carries the license header"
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
- **Header for every failed test, lazily and once**: A failed test is introduced by one header line, written before
  its first error. The header names the test, and carries the description when there is one, so the failure output
  explains itself; it is written for every failed test, with no placeholder when the description is absent, so the
  output is uniform. It is written through `IContext.WriteErrorNote`, not `WriteError`, so it is not an error and
  cannot change the exit code or the per-test outcome. A private wrapper context writes it lazily because the first
  error is the first moment the test is known to have failed; the wrapper holds no resource and is not a software item.
- **Whitespace collapsed in the header**: A description may be a block scalar with line breaks; collapsing every run
  of whitespace keeps the header to one line, so it is one line in the console, the log, and a results file.
- **A name is rejected, not collapsed**: The name is also the key of the test filters and of the results files, so
  changing it silently would make the output disagree with the file; a name with a line break or control character is
  rejected instead, by the schema walk with its position and by `Create` as a backstop.

#### Purpose

`FileAssertTest` represents a single named, tagged test within a FileAssert configuration.
Its single responsibility is to group a set of `FileAssertFile` assertions, evaluate
filter criteria for selective execution, and drive execution of its assertions.

#### Data Model

| Property | Type | Description |
| :------- | :------------------------------ | :---------------------------------------------- |
| `Name` | `string` | Required human-readable test identifier. |
| `Description` | `string?` | Optional description, shown in the failure header. |
| `Tags` | `IReadOnlyList<string>` | Tags used for command-line filter selection. |
| `Files` | `IReadOnlyList<FileAssertFile>` | Ordered file assertions belonging to this test. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, limits)` | Validates `Name`, `Description`, and `Files`; builds the `FileAssertFile` list. |
| `MatchesFilter(IEnumerable<string> filters)` | Returns `true` if filters empty or any matches name or tag. |
| `Run(IContext context, string basePath)` | Runs each file; writes the failure header before the first error. |
| `FormatFailureHeader()` (private) | Builds the one-line, escaped, bounded header; called once, by the first error. |
| `FoldPrefix(text, limit)` (private) | Collapses whitespace runs to one space and stops after `limit + 2` characters. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| Null `data` passed to `Create` | `ArgumentNullException` thrown. |
| Null or whitespace `Name` in data | `InvalidOperationException` thrown by `Create`. |
| Empty or whitespace `Description` in data | `InvalidOperationException` thrown by `Create`. |
| Null or empty `Files` in data | `InvalidOperationException` thrown by `Create`. |
| Null entry in `Files` or a null, empty, or whitespace tag | `InvalidOperationException` thrown by `Create`. |
| Null `filters` passed to `MatchesFilter` | `ArgumentNullException` thrown. |
| Null `context` or `basePath` in `Run` | `ArgumentNullException` thrown. |
| An exception escapes one file entry in `Run` | `failed unexpectedly` error naming test and pattern; next entry runs. |
| Individual file assertion failures | Accumulated in `context`, after one failure header; subsequent files continue. |

#### Dependencies

- **Creates and owns**: `FileAssertFile` instances via `FileAssertFile.Create`.
- **Calls**: `FileAssertFile.Run(context, container)` for each file assertion, where `container`
  is a `DirectoryFileContainer` wrapping `basePath`; `FileAssertFile.Describe` and
  `FileAssertFile.UnexpectedFailureMarker` to word the unexpected-failure line.
- **Utilities units**: `DirectoryFileContainer` for wrapping the base path, `MessageText` to escape and bound the name,
  the description, and the pattern that a message echoes, and `InputLimits` (the fixed limits passed to the file
  entries).
- **Configuration unit**: `FileAssertConfigSchema.IsLineBreakOrControl`, the one definition of a line break or control
  character that the name check shares with the schema walk.
- **Cli interface**: `IContext` (`WriteError`, `WriteUnexpectedError`, `WriteErrorNote`) for every report, through the
  private `FailureHeaderContext` wrapper.

#### Callers

- **Created by**: `FileAssertConfig.ReadFromFile` via `FileAssertTest.Create` for each
  `FileAssertTestData` entry.
- **Called by**: `FileAssertConfig.Run` — calls `MatchesFilter(filterList)` then
  `Run(context, basePath)` for each qualifying test.
