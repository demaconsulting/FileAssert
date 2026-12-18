### EnvironmentTemplate Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`EnvironmentTemplate` lets a text value that may be a secret, such as a PDF password, be supplied by
the environment instead of being written in a configuration file. It parses text that may contain
`${NAME}` environment variable references once, and resolves it against a variable lookup on demand.
Its single responsibility is the substitution syntax: it knows nothing about PDF documents,
configuration files, or where the text comes from.

Parsing and resolving are separate because they answer different questions. Whether the syntax is
valid is a property of the text and is known when the configuration is loaded. Whether a variable is
defined is a property of the environment and is known only when the value is needed.

The grammar is applied in one pass from left to right:

| Text | Meaning |
| :--- | :--- |
| `$${` | The literal text `${`; the braces are not interpreted. |
| `${NAME}` | The value of variable `NAME` (letters, digits, and `_`; no leading digit). |
| any other `$` | A literal dollar sign. |

A substituted value is never scanned again. As a consequence `$${NAME}` is always the literal text
`${NAME}`, and the text `$$${NAME}` is a dollar sign, then `$${`, then `NAME}`: the result is
`$${NAME}`. A variable that is defined but empty is substituted as the empty string.

#### Data Model

| Member | Type | Description |
| :--- | :--- | :--- |
| `_segments` | `List<Segment>` | The parsed pieces of the text, in order: literal text or a variable name. Private. |

The class is `internal sealed` and immutable after parsing, so an instance is safe for concurrent
use. It is a class, not a record, so that no compiler-generated `ToString` prints its content.

#### Key Methods

##### Parse

```csharp
internal static EnvironmentTemplate Parse(string text)
```

Scans `text` from left to right. Text other than `$` is copied into the current literal run. `$${`
appends `${` to the run. A `$` that is not followed by `{` is appended as a dollar sign. `${` opens a
reference: the name is read up to the first character that is not allowed in a name, which must be a
closing `}`; the literal run is closed and a variable segment is added. No variable is read.

**Preconditions**: `text` is not null (it may be empty).

**Postconditions**: the returned instance holds the segments of the text.

##### TryResolve

```csharp
internal bool TryResolve(Func<string, string?> lookup, out string value, out string? undefinedName)
```

Builds the value from the segments in order, calling `lookup` once for each variable segment. A
lookup result of null means the variable is not defined: resolution stops, `value` is the empty
string, and `undefinedName` names that variable. Otherwise `value` is the resolved text and
`undefinedName` is null.

**Preconditions**: `lookup` is not null.

**Postconditions**: `value` is never partially filled; it is either the complete text or empty.

##### ToString

Returns the fixed text `[environment template]`, so the template text is not exposed by logging or
string interpolation.

#### Error Handling

- **`Parse` is given null**: `ArgumentNullException` (programming error).
- **A malformed reference** (`${` without a closing `}`, an empty name, or a character that is not
  allowed in a name): `FormatException`. The message names the kind of problem only (unterminated,
  empty name, invalid character) and never contains the text or the offending characters, because
  the text may be a secret. The caller decides how to report it.
- **`TryResolve` is given a null lookup**: `ArgumentNullException` (programming error).
- **A referenced variable is not defined**: not an exception. `TryResolve` returns false and names
  the first such variable, so the caller reports it in the form that suits its context.

#### Dependencies

- None. The class uses only .NET BCL types (`StringBuilder`, `List<T>`) and reads no environment
  itself: the variable lookup is supplied by the caller, which keeps the unit deterministic and
  testable without changing the process environment.

#### Callers

- `FileAssertPdfAssert` (Modeling) parses the `password` option of a `pdf:` block with `Parse` when it
  is created, and resolves it with `TryResolve` over the process environment when the assertions run.
