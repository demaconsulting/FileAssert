### IContext Design

![Cli Structure](CliView.svg)

#### Overview

`IContext` is the output contract interface for reporting assertion results, warnings, and errors within
FileAssert. It is implemented by `Context` and accepted by all asserters so that their reporting
logic is decoupled from the concrete `Context` implementation.

#### Purpose

`IContext` exists to decouple the asserters from the concrete output and error-tracking
implementation. By depending only on this interface, each asserter can write informational
output and errors without knowing the concrete implementation it holds (console, log file, or a
future alternative). A warning is a notice that does not fail the run, such as a PDF page with too
much text to analyze fully.

#### Interface Members

```csharp
internal interface IContext
{
    void WriteLine(string message);
    void WriteError(string message);
    void WriteWarning(string message);
    void WriteUnexpectedError(string message) => WriteError(message);
    void WriteErrorNote(string message) => WriteLine(message);
}
```

| Member | Description |
| :------------------------------ | :-------------------------------------------------------------------------------- |
| `WriteLine(string message)` | Writes an informational output line. Does not affect the error state. |
| `WriteError(string message)` | Writes an error message and marks the context as having errors. |
| `WriteWarning(string message)` | Writes a warning message. Does not affect the error state or the exit code. |
| `WriteUnexpectedError(string)` | Writes an error for a contained surprise; defaults to `WriteError`. |
| `WriteErrorNote(string)` | Writes failure output that is not an error; defaults to `WriteLine`. |

`WriteUnexpectedError` is a typed signal that the safety net of the failure containment uses. Its default
implementation makes the output, the exit code, and the results identical to those of `WriteError`, so `Context` and
the test doubles need no code; the fuzz harness overrides it to record that a defect was contained.

`WriteErrorNote` carries a line that belongs to the report of a failure but is not an error, which today is the
header that introduces a failed test (`FileAssertTest.Run`). `Context` overrides it to emit the line like an error
(error console unless silent, log file, recorded messages) without marking an error or counting one. Its default
implementation writes an ordinary line, so the test doubles and the fuzz harness need no code and no stub changes.

#### Design Rationale

- **Interface not abstract class**: Using an interface rather than a base class avoids inheritance
  hierarchies and keeps the contract minimal.

#### Data Model

`IContext` carries no instance data.

#### Dependencies

- No external dependencies. `IContext` is self-contained within the `Cli` namespace.

#### Callers

- `FileAssertFile.Run` — accepts `IContext` instead of `Context`.
- All 7 asserters (`FileAssertTextAssert`, `FileAssertXmlAssert`, `FileAssertHtmlAssert`,
  `FileAssertYamlAssert`, `FileAssertJsonAssert`, `FileAssertPdfAssert`,
  `FileAssertZipAssert`) — each `Run` method accepts `IContext`.
- `FileAssertTest.Run` — accepts `IContext` and passes it down the assertion chain.
