### FileAssertTextAssert Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertTextAssert` class applies a collection of `FileAssertRule` instances to the
text content of a matched file. It is created from a list of `FileAssertRuleData` DTOs and
delegates rule application to `FileAssertRule.Apply`. Wrapping text rules in a dedicated
unit keeps `FileAssertFile` free of rule-application logic and makes the text assertion
pattern consistent with all other file-type assert units.

#### Class Structure

##### Properties

| Property | Type | Description |
| :------- | :------------------------------ | :-------------------------------------- |
| `Rules` | `IReadOnlyList<FileAssertRule>` | Content rules applied to the file text. |

##### Factory Method

```csharp
internal static FileAssertTextAssert Create(
    IEnumerable<FileAssertRuleData> data, TimeSpan? regexTimeout = null, InputLimits? limits = null)
```

Creates a `FileAssertRule` for each entry in the data list via `FileAssertRule.Create`.

| Parameter | Type | Description |
| :-------- | :--------------------------------- | :--------------------------------------------------- |
| `data` | `IEnumerable<FileAssertRuleData>` | List of rule data objects from YAML configuration. |
| `regexTimeout` | `TimeSpan?` | Regular expression timeout; null is the default. |
| `limits` | `InputLimits?` | Fixed limits for the content read; null is the default. |

`regexTimeout` and `limits` exist so that tests and the fuzz harness can use a short timeout and small limits;
production code never passes them (see *InputLimits Design*).

| Return / Exception | Description |
| :--- | :--- |
| Returns | A new `FileAssertTextAssert` instance. |
| `ArgumentNullException` | Thrown when `data` is null. |
| `InvalidOperationException` | Thrown when the list holds no rule, or when a rule is invalid. |

##### Run Method

```csharp
internal void Run(IContext context, IFileContainer container, string entryPath)
```

Reads the entire file content as a UTF-8 string and applies each rule via
`rule.Apply(context, displayPath, content)`, where `displayPath` is obtained from
`container.GetDisplayPath(entryPath)`.

Execution proceeds in the following steps:

1. Reads the file as UTF-8 text through `InputLimits.OpenReader` with `MaxContentBytes` (64 MiB by default). A file
   with more bytes fails the read with an `InputLimitException`; no rule is ever applied to a truncated text.
2. If an `InputLimitException` is thrown, writes `could not be read as text: {limit message}` and returns
   immediately. If an `IOException` or `UnauthorizedAccessException` is thrown, writes the error below
   and returns immediately.
3. Applies each configured rule to the file content.

###### Run Error Message

```text
File '<displayPath>' could not be read as text
```

| Parameter | Type | Description |
| :---------- | :--------------- | :------------------------------------------------------------------------ |
| `context` | `IContext` | Reporting sink used to record errors. Must not be null. |
| `container` | `IFileContainer` | Container used to open the entry. Must not be null. |
| `entryPath` | `string` | Path of the entry, **relative to** `container`. Must not be null. |

| Exception | Condition |
| :-------------------------- | :--------------------------------------------------------------------- |
| `ArgumentNullException` | Thrown when `context`, `container`, or `entryPath` is null. |

#### YAML Configuration

Text rules are declared under the `text:` key of a file entry:

```yaml
files:
  - pattern: "**/*.cs"
    text:
      - contains: "Copyright (c) DEMA Consulting"
      - does-not-contain: "password123"
      - matches: "Copyright \\(c\\) \\d{4}"
      - does-not-contain-regex: "FATAL|ERROR"
```

#### Design Decisions

- **Dedicated unit for text rules**: Wrapping text rules in `FileAssertTextAssert` keeps
  `FileAssertFile` free of rule-application logic and makes the text assertion pattern
  consistent with all other file-type assert units (`FileAssertPdfAssert`,
  `FileAssertXmlAssert`, etc.).
- **Delegates to `FileAssertRule.Apply`**: Each rule is applied independently via the
  abstract `Apply` method, so all rule violations in a single file are reported in one pass
  without short-circuiting on the first failure.

#### Purpose

`FileAssertTextAssert` wraps a list of `FileAssertRule` instances and applies them to the
UTF-8 text content of a matched file. It provides the same structural pattern as the other
file-type assert units, keeping `FileAssertFile` free of rule-application logic.

#### Data Model

| Property | Type | Description |
| :------- | :------------------------------ | :---------------------------------------- |
| `Rules` | `IReadOnlyList<FileAssertRule>` | Content rules applied to the file's text. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, regexTimeout, limits)` | Static factory: creates a `FileAssertRule` for each DTO entry. |
| `Run(IContext, IFileContainer, string)` | Reads the file as UTF-8 text (within the limit) and applies the rules. |

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| Null `data` passed to `Create` | `ArgumentNullException` thrown. |
| Empty rule list passed to `Create` | `InvalidOperationException` thrown before any file access. |
| Null `context`, `container`, or `entryPath` passed to `Run` | `ArgumentNullException` thrown. |
| `IOException` or `UnauthorizedAccessException` on read | Error via `context.WriteError`; `Run` returns. |
| More than `MaxContentBytes` bytes | `could not be read as text: {limit message}` error; `Run` returns. |
| `InvalidDataException` on read (corrupt archive data) | `could not be read as text: {reason}` error; `Run` returns. |
| A regular expression rule times out | Handled by the rule (see *FileAssertRule Design*); other rules run. |
| Individual rule check fails | Error via `context` in `Rule.Apply`; rules continue. |

#### Dependencies

- **Delegates to**: `FileAssertRule.Apply` for each content rule.
- **Configuration dependency**: `FileAssertRuleData` DTOs from the Configuration subsystem.
- **Utilities dependency**: `InputLimits` for the bounded read (see *InputLimits Design*).
- **Utilities dependency**: `MessageText.Sanitize` for every parser or archive reason echoed in an error, so a
  line feed in the reason cannot forge a further message line (see *MessageText Design*).

#### Callers

- **Caller**: `FileAssertFile.Run` calls `TextAssert.Run(context, container, entryPath)` when the `text:`
  assertion block is declared.
- **Created by**: `FileAssertFile.Create` via `FileAssertTextAssert.Create`.
