### FileAssertRule Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertRule` class hierarchy provides the content validation rules used by
`FileAssertTextAssert` to assert the textual content of matched files. Rules are created
from YAML configuration data using a factory method and are applied to file content
during test execution.

#### Class Structure

##### FileAssertRule (Abstract Base Class)

`FileAssertRule` is an abstract class that defines the common interface for all
content validation rules. It provides a static factory method that selects the
correct concrete implementation based on the deserialized YAML data.

##### Factory Method

```csharp
internal static FileAssertRule Create(FileAssertRuleData data)
```

The factory counts the non-null properties among `Contains`, `DoesNotContain`, `Matches`, and `DoesNotContainRegex`.
More than one is an error: it throws `InvalidOperationException` with
`Rule must specify only one key, but specifies 'contains' and 'matches'` (the keys in declaration order; three or more
are listed as `'a', 'b' and 'c'`), so a key is never dropped silently. Exactly one determines the concrete type
returned. If no property is set the factory throws `InvalidOperationException` with a descriptive message listing all
four supported rule types. When the single key holds an empty string the factory throws `InvalidOperationException` with
`Rule '<key>' must not be empty`: an empty `contains` or `matches` is always true and an empty `does-not-contain` or
`does-not-contain-regex` is always false, so such a rule would pass or fail whatever the file holds. The empty-value
check runs after the more-than-one-key check, and only the empty string is rejected (a value of white space is a real
value). The check is a backstop for objects that are built without a configuration file: a value read from YAML is
reported earlier, with its line and column, by `FileAssertConfigSchema`
(`Empty value for '<key>' in <path> (line N, column N) ...`). A rule can then be vacuous only through the content of a
regular expression, such as `.*`, which is not policed. The checks live here, and not in the YAML reading, so that they
cover every place that takes a text rule (`text`, `pdf.text`, and the entries of a `zip:` block) and can be tested
without YAML.

##### Abstract Method

```csharp
internal abstract void Apply(IContext context, string fileName, string content)
```

Each derived class implements `Apply` to perform its specific check against
`content`. When the check fails the rule calls `context.WriteError` to record the
failure; no exception is thrown, allowing all rules to be evaluated independently.

##### FileAssertContainsRule

Checks whether the file content contains a required substring using an ordinal
(byte-exact) string comparison. This is appropriate for license header checks,
copyright notices, and other exact-text requirements.

###### ContainsRule Error Message Format

```text
File '<fileName>' does not contain expected text '<Value>'
```

##### FileAssertDoesNotContainRule

Checks whether the file content does NOT contain a forbidden substring using an
ordinal (byte-exact) string comparison. This is appropriate for asserting that
sensitive strings such as hard-coded passwords or debug flags are absent.

###### DoesNotContainRule Error Message Format

```text
File '<fileName>' contains forbidden text '<Value>'
```

##### FileAssertMatchesRule

Checks whether the file content matches a regular expression. The regex is compiled
at construction time with a ten-second evaluation timeout to guard against
catastrophic backtracking on adversarial or malformed content.

###### MatchesRule Error Message Format

```text
File '<fileName>' does not match pattern '<Pattern>'
File '<fileName>' rule '<Pattern>' could not be evaluated: the regular expression timed out after <n> s
```

The timeout is the default (ten seconds) unless a caller injects another through the optional `regexTimeout`
parameter of `FileAssertRule.Create` and of the rule constructors; production code never does, so tests can use a
timeout of a few milliseconds. A timeout is caught in `Apply` and reported as a failure of that rule for that file
(a rule that could not be evaluated cannot be reported as satisfied); the remaining rules and files still run. The
message holds the pattern, never any of the file's content. The PDF unit passes its own timeout to the rules that
check the page text.

##### FileAssertDoesNotMatchRule

Checks whether the file content does NOT match a forbidden regular expression. The
regex is compiled at construction time with a ten-second evaluation timeout. This is
appropriate for asserting that log files contain no fatal errors or that source files
contain no debug-only patterns.

###### DoesNotMatchRule Error Message Format

```text
File '<fileName>' matches forbidden pattern '<Pattern>'
```

#### YAML Configuration

Rules are declared under the `text` key of a file entry. Each rule item specifies
exactly one of the supported rule types:

```yaml
text:
  - contains: "Copyright (c) DEMA Consulting"
  - does-not-contain: "password123"
  - matches: "Copyright \\(c\\) \\d{4}"
  - does-not-contain-regex: "FATAL|ERROR"
```

The `FileAssertRuleData` data transfer object is deserialized by YamlDotNet and
passed to `FileAssertRule.Create` to produce the concrete rule instance.

#### Design Decisions

- **Abstract base class over interface**: The base class provides the factory
  method alongside the abstract `Apply` method, keeping rule creation and
  execution logic in one cohesive type.
- **Ordinal comparison in ContainsRule and DoesNotContainRule**: Locale-independent
  comparison avoids subtle failures when CI runners have different cultural settings.
- **Regex timeout**: A ten-second timeout prevents a single malformed pattern from
  blocking the entire test run indefinitely.
- **One key per rule**: An item that states several checks is rejected instead of keeping the first
  key, because a dropped check can never fail. This applies to the text rules only. The other items
  that combine keys apply all of them and drop none: a `pdf.metadata` rule with `contains` and `matches`
  checks both, a query with `count`, `min`, and `max` checks each, and the keys of a file entry or of
  the other `pdf` blocks are independent checks. Those need no error.
- **No exception on failure**: Rules report failures via `context.WriteError` rather
  than throwing, so all rules are applied to all files and all failures are reported
  in a single run.

#### Purpose

`FileAssertRule` defines the abstract rule interface and provides the static factory that
creates the correct concrete implementation from a YAML DTO. Concrete subclasses perform
specific content checks (substring presence/absence and regex match/non-match) against
a file's text content.

#### Data Model

| Class | Field | Type | Description |
| :---------------------------- | :-------- | :------ | :------------------------------------------------------------- |
| `FileAssertContainsRule` | `Value` | `string` | Substring the file content must contain. |
| `FileAssertDoesNotContainRule` | `Value` | `string` | Substring the file content must NOT contain. |
| `FileAssertMatchesRule` | `Pattern` | `string` | Raw pattern string; used in error messages. |
| `FileAssertMatchesRule` | `_regex` | `Regex` | Compiled regex (private) the file content must match. |
| `FileAssertDoesNotMatchRule` | `Pattern` | `string` | Raw pattern string; used in error messages. |
| `FileAssertDoesNotMatchRule` | `_regex` | `Regex` | Compiled regex (private) the file content must NOT match. |

Regex objects are compiled at construction with a ten-second evaluation timeout.

#### Key Methods

| Method | Purpose |
| :--------------------------------------------------------------------- | :----------------------------------------- |
| `Create(FileAssertRuleData data)` *(static on base)* | Returns concrete rule subclass for `data`. |
| `Apply(IContext context, string fileName, string content)` *(abstract)* | Runs rule-specific check on file content. |

#### Error Handling

| Scenario | Handling |
| :-------------------------------------------- | :------------------------------------------------------------------- |
| No rule type set in `FileAssertRuleData` | `InvalidOperationException` thrown by `Create`. |
| More than one rule type set in `FileAssertRuleData` | `InvalidOperationException` from `Create`, naming the keys. |
| Empty string as the value of a rule key | `InvalidOperationException` from `Create`, naming the key. |
| Invalid regex pattern in `FileAssertRuleData` | `ArgumentException` from `Regex` constructor in `Create`. |
| Regex evaluation timeout (10 s default) | `Apply` reports `could not be evaluated ... timed out`; other rules run. |
| Rule check fails at `Apply` time | Error written via `context.WriteError`; no exception thrown. |

#### Dependencies

- **Cli dependency**: `IContext` from the Cli subsystem (used by `Apply` to report failures).
- **Configuration dependency**: `FileAssertRuleData` DTOs from the Configuration subsystem.

#### Callers

- **Created by**:
  - `FileAssertTextAssert.Create` for text content rules.
  - `FileAssertPdfAssert.Create` for PDF body text rules.
- **Called by**:
  - `FileAssertTextAssert.Run` — iterates rules and calls `Apply(context, fileName, content)`.
  - `FileAssertPdfAssert.Run` — iterates `_text` rules and calls `Apply(context, fileName, pdfText)`.
