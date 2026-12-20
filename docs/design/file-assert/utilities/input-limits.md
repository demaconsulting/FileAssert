### InputLimits Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`InputLimits` holds the **fixed resource limits** of a run and the bounded-read helpers that enforce them. A file
under test can come from a source that is not trusted (a downloaded package, the build output of another party), and a
parser turns a small input into a very large in-memory structure: a few kilobytes of zip expand to gigabytes, a
document nested 100,000 levels deep takes the HTML or XML tree half a minute to build, and an endless file never
ends. The limits turn each of these into a clear failure of **one file** instead of an exhausted machine.

The limits are **fixed**: the defaults are constants of the tool, documented in the user guide, and no
configuration key or command-line option changes them, so a configuration cannot disable the protection. They are
properties with `init` setters only so that tests and the fuzz harness can inject small values and never need a
multi-gigabyte input; production code uses `InputLimits.Default` only (the `limits` parameter of every `Create`
method defaults to null, which means `Default`).

#### Data Model

##### InputLimits Record

```csharp
internal sealed record InputLimits
```

An immutable record: the properties have `init` setters and the instance is safe for concurrent use. Every value is a
count of bytes, entries, or levels that must not be negative; that precondition is not validated because the only
callers pass the constants below or a fixed test profile.

| Property | Default | Applies to |
| :------- | :------ | :--------- |
| `MaxContentBytes` | 64 MiB | Bytes read for `text:` and `json:` content. |
| `MaxDocumentBytes` | 16 MiB | Bytes read for `xml:`, `html:`, and `yaml:` content. |
| `MaxPdfBytes` | 256 MiB | Bytes buffered for a PDF file, on disk or an archive entry, each time it is read. |
| `MaxNestedArchiveBytes` | 256 MiB | Bytes buffered for a zip read from a stream that cannot seek. |
| `MaxArchiveExpandedBytes` | 8 GiB | Bytes read from all the entries of one archive. |
| `MaxArchiveEntries` | 500,000 | Entries an archive announces, checked before its directory is parsed. |
| `MaxArchiveDirectoryBytes` | 128 MiB | Central directory size an archive announces. |
| `MaxNestingDepth` | 1,000 | Element nesting of an XML or HTML document. |

The exact values are 67,108,864; 16,777,216; 268,435,456 (PDF file); 268,435,456 (nested archive); and 8,589,934,592
bytes, and 134,217,728 bytes for the
central directory. The document limit is lower
than the content limit because XML, HTML, and YAML parsers build trees 10 to 100 times the size of the input. The
budget of an archive is the zip-bomb budget, and a zip read from a stream that cannot seek is a zip inside a zip.

| Static property | Description |
| :-------------- | :---------- |
| `Default` | The fixed limits of a run. |
| `Small` | Profile for tests that exceed a limit without a large input. |
| `Fuzz` | Profile for the fuzz harness, which keeps a fuzzing run fast and its memory low. |

The `Small` profile is 1 KiB of text, JSON, XML, HTML, and YAML content, 8 KiB for a PDF file, 4 KiB for a nested
archive, 16 KiB expanded,
8 entries, 2 KiB of central directory, and a nesting depth of 5. The `Fuzz` profile is 1 MiB of content, document, and
nested archive, 4 MiB of PDF file, 16 MiB expanded, 10,000 entries, 4 MiB of central directory, and the default
nesting depth. The two
profiles exist only for tests and the fuzz harness; they are an implementation convenience, not a behavior of the
tool, and every size and count limit of both is below the default.

Limits that already exist elsewhere are not repeated here: JSON nesting is bounded by `System.Text.Json` (64 levels),
YAML nesting by `YamlLoader` (a fixed 64 levels, with a fixed alias expansion limit of 100,000 nodes; both fail the
file), and regular expressions by their 10-second timeout.

##### ReadBudget State

`ReadBudget(max, what)` is the running total of one limit.

| Member | Type | Description |
| :----- | :--- | :---------- |
| `max` | `long` | The largest total number of bytes accepted (primary constructor parameter). |
| `what` | `string` | What is counted; it starts the message of the exception (primary constructor parameter). |
| `_used` | `long` | Bytes charged so far. It only grows and is never reset. |
| `Remaining` | `long` | `max - _used`, never below zero. |

Invariant: once `_used` is greater than `max`, every later `Charge` throws as well, because the total is added before
the comparison. One budget serves every entry stream of one archive, so the limit holds for the archive as a whole; it
is not safe for concurrent use, because the entries of an archive are read one after the other.

##### BoundedReadStream State

`BoundedReadStream(inner, budget, leaveOpen, forwardOnly)` is a read-only `Stream` over another stream. It holds the
wrapped `inner` stream, the shared `budget`, the `leaveOpen` flag that decides whether disposing it disposes `inner`,
and the `forwardOnly` flag. It has no state of its own: its length and position are those of `inner`, unless it is
forward-only, in which case it has none (`CanSeek` is false and `Length`, `Position`, and `Seek` throw
`NotSupportedException`). The entry streams of a zip archive are forward-only, because the length and the position that
such a stream reports can come from the archive.

##### InputLimitException Class

```csharp
internal sealed class InputLimitException(string message) : IOException(message)
```

Thrown when a limit is exceeded; the message names the limit and its value and never contains file content. It derives
from `IOException` (the framework's `InvalidDataException` is sealed) so that the generic handlers that keep a failed
read to one file (`FileAssertFile`'s safety net, `Program.IsExpectedError`) treat it as an expected failure; every
file-type assert unit catches it **before** its plain I/O handler so that the message reaches the user.

#### Key Methods

##### IsResourceFatal Method

```csharp
public static bool IsResourceFatal(Exception ex)
```

Returns true for `OutOfMemoryException` (and its derived types), `InsufficientExecutionStackException`,
`StackOverflowException`, and `AccessViolationException`, and false for every other exception. The last two cannot
normally be caught and are listed so that a type raised explicitly is treated alike. A parser-specific broad catch
excludes them with `when (!InputLimits.IsResourceFatal(ex))`, so that resource exhaustion reaches the safety net of the
file and is reported as an unexpected failure instead of an ordinary parse error. Pure function; `ex` must not be null.

##### ReadAllBytes Method

```csharp
public static byte[] ReadAllBytes(Stream stream, long max, string what)
```

Copies the stream into memory through a bounded stream and returns the bytes. Used where the content must be read
twice (the XML nesting scan and the parse). The caller keeps ownership of `stream`. Throws `ArgumentNullException`
for a null `stream` or `what`, and `InputLimitException` when the stream holds more than `max` bytes.

##### OpenReader Method

```csharp
public static StreamReader OpenReader(Stream stream, long max, string what, Encoding? encoding = null)
```

Returns a `StreamReader` (UTF-8 with byte order mark detection, as a plain reader does) over a bounded stream. The
limit is enforced while the reader consumes the stream: the read that passes it throws. Disposing the reader leaves
the source stream open for its owner. Throws `ArgumentNullException` for a null `stream` or `what`.

##### OpenBounded Method

```csharp
public static Stream OpenBounded(Stream stream, long max, string what)
```

Wraps a stream so that reading more than `max` bytes throws. Used for HTML, where the parser reads the stream itself.
Disposing the wrapper leaves `stream` open. Throws `ArgumentNullException` for a null `stream` or `what`.

##### NestingExceeded Method

```csharp
public static InputLimitException NestingExceeded(int max, string what)
```

Creates the exception for an element nesting deeper than the limit: `{what} is nested deeper than the fixed limit of
{max} levels`, with the number formatted with thousands separators in the invariant culture.

##### ReadBudget.Charge Method

```csharp
public void Charge(int count)
```

Adds `count` to the running total and throws `InputLimitException`
(`{what} exceeds the fixed limit of {max} bytes`, with thousands separators in the invariant culture) when the total
passes the limit. `Remaining` tells how many bytes may still be read.

##### BoundedReadStream.Read Method

```csharp
public override int Read(Span<byte> buffer)
```

Asks the source for at most **one byte beyond** the remaining budget, then charges the bytes it got. The stream
therefore never hands a caller more than the limit allows, and it detects an over-long source with a single extra byte
instead of reading it all. Seeking (`Seek`, `Position`) is forwarded when the source can seek (a re-read is charged
again, which keeps the budget a bound on the work done); a source that cannot seek stays non-seekable, so a consumer
that must buffer it (the zip reader) buffers through this wrapper and is bounded. A forward-only wrapper never seeks
and never reports a length or position, whatever its source does. The wrapper is never writable.

#### Design Decisions

- **Count the bytes actually read, never a size a header claims.** A zip header, a file length, and a stream length
  can be wrong or hostile. `ZipFileContainer.GetEntrySize` still reports the header size (it is only used for the
  size constraints of a file entry), but no limit relies on it.
- **Fail loudly, never truncate.** A limit that cut the content short would let a check pass on part of a file.
- **One byte beyond the limit.** Reading `max + 1` bytes is enough to know the source is too long, so the cost of
  the detection is bounded by the limit, not by the source.
- **Fixed, not configurable.** A limit that a configuration can raise or remove protects nothing against a
  configuration written by someone who did not write the files under test. The values live in this one place.
- **A nested archive on a seekable stream is not buffered.** Wrapping a seekable stream would force the zip reader
  to copy it into memory; the wrapper keeps `CanSeek` of its source, and `ZipFileContainer` bounds only a stream
  that cannot seek. The entry streams of an archive are the exception: they are forward-only (they never seek and
  report no length), so a nested archive is always buffered and counted on the bytes read, never sized from a length
  that the archive claims.
- **Values.** 64 MiB of text and 16 MiB of a parsed document are far above any configuration, log, or report that
  is asserted in practice; 1,000 levels of nesting is far deeper than any real document and costs 40 to 80 ms to
  parse (the cost is quadratic, 100,000 levels takes half a minute); 8 GiB and 500,000 entries bound a zip bomb. The
  memory and time these values cost at the production limits are measured in *Memory and time at the production
  limits* of `fuzz/README.md`.

#### Error Handling

| Scenario | Handling |
| :------- | :------- |
| A stream holds more than `max` bytes | `InputLimitException` from the read that passes the limit. |
| A budget is charged beyond its limit | `InputLimitException`; every later read of the same budget fails as well. |
| Null `stream` or `what` | `ArgumentNullException`. |

#### Dependencies

- .NET BCL (`System.IO`, `System.Text`, `System.Globalization`).

#### Callers

- `ZipFileContainer`: the nested-archive bound, the entry-count check, and the expanded-bytes budget of every
  entry stream.
- `FileAssertTextAssert`, `FileAssertJsonAssert` (`OpenReader`, `MaxContentBytes`); `FileAssertYamlAssert`
  (`OpenReader`, `MaxDocumentBytes`); `FileAssertXmlAssert` (`ReadAllBytes`, `MaxDocumentBytes`, `MaxNestingDepth`);
  `FileAssertHtmlAssert` (`OpenBounded`, `MaxDocumentBytes`, `MaxNestingDepth`).
- `FileAssertFile.Create`, `FileAssertTest.Create`, `FileAssertConfig.Parse`, and `FileAssertZipAssert.Create` pass
  the limits down (null means `Default`).
- The fuzz harness passes `InputLimits.Fuzz`; tests pass `InputLimits.Small` or their own values.
