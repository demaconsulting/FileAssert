### MessageText Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`MessageText` makes **text that comes from a file under test** safe to echo in a one-line message. The log, the
console, and the CI annotations treat a line as a message, and the tool echoes text it does not control: the name of an
entry in a downloaded archive, the message of a third-party parser that quotes the document, a field of a PDF. A line
feed in such text would let the file under test write a message of its own (`File 'safe.txt' passed`), a bidirectional
control would reorder what the reader sees, and a very long value would bury the message. Every message that echoes
such text passes it through this unit, at the place where the message is built, so every sink is covered without
changing the sinks.

#### Class Structure

##### MessageText Class

```csharp
internal static class MessageText
```

A static class of pure functions; it holds no state and is safe for concurrent use.

| Constant | Value | Meaning |
| :------- | :---- | :------ |
| `MaxNameLength` | 80 | Length bound for names echoed in a message: a field name, a key, an entry name. |
| `MaxTextLength` | 200 | Length bound for exception or issue text echoed in a message. |
| `MaxPathLength` | 512 | Length bound for a file path echoed in a message. |
| `MaxListedItems` | 5 | Number of items a message lists before it summarizes the rest as `and N more`. |

##### Escape Method

```csharp
internal static string Escape(string? text)
```

Returns the text with these characters written as escapes: the carriage return, line feed, and tab as `\r`, `\n`, and
`\t`; every other control character (`char.IsControl`: C0, DEL, and C1, including NUL), the line and paragraph
separators U+2028 and U+2029, the bidirectional controls (U+061C, U+200E, U+200F, U+202A to U+202E, U+2066 to U+2069),
the byte order mark U+FEFF, and a surrogate that is not part of a valid pair as `\uXXXX` (four upper-case hexadecimal
digits). A valid surrogate pair and every other character are kept. The text is never shortened. A null text returns an
empty string.

##### Sanitize Method

```csharp
internal static string Sanitize(string? text, int maxLength = MaxTextLength)
```

Escapes the text as `Escape` does and bounds the **escaped** result: when it is longer than `maxLength`, the result is
the longest prefix of the escaped text that fits in `maxLength` characters followed by `...`. The output length is
therefore at most `maxLength + 3`, whatever the input. A null text returns an empty string; a negative `maxLength`
throws `ArgumentOutOfRangeException`.

##### DescribeList Method

```csharp
internal static string DescribeList(IReadOnlyList<string> items, int maxItems = MaxListedItems, int maxLength = MaxTextLength)
```

Returns the first `maxItems` items, each passed through `Sanitize(item, maxLength)`, joined by `; `, followed by
`; and N more` (N written in the invariant culture) when the list holds more items. An empty list returns an empty
string. A null list throws `ArgumentNullException`, a negative `maxItems` or `maxLength` throws
`ArgumentOutOfRangeException`.

#### Design Decisions

- **Escape, never strip.** A removed character hides what the file contained; an escape shows it. `\n` in a name tells
  the reader exactly what the file did.
- **Truncate after escaping.** The bound applies to what is written, so an input made of a million line feeds cannot
  produce more than `maxLength + 3` characters, and the work stops at the first unit that does not fit.
- **A cut never splits a unit.** The text is processed one unit at a time (a character, a surrogate pair, or one
  escape sequence); a unit that does not fit is dropped whole, so the output never ends in half an escape or half a
  pair.
- **Unicode formatting characters are escaped, not only line breaks.** U+2028 and U+2029 are line separators for many
  viewers, and the bidirectional controls and the byte order mark change how the line is displayed without being
  visible, so all of them are written as codes. Ordinary non-ASCII text is kept readable.
- **Applied at the source.** The unit that builds a message sanitizes the text it echoes; the message sinks are not
  changed, so no consumer needs to know which messages carry file-controlled text.
- **Internal and static.** There is no state and no configuration; a limit is an argument of the call, with the
  constants as the conventional values.

#### Error Handling

| Scenario | Handling |
| :------- | :------- |
| Null `text` | Treated as empty; returns an empty string. |
| Null `items` | `ArgumentNullException`. |
| Negative `maxLength` or `maxItems` | `ArgumentOutOfRangeException`. |

#### Dependencies

- .NET BCL (`System.Text`, `System.Globalization`).

#### Callers

- `FileAssertTextAssert`, `FileAssertJsonAssert`, `FileAssertXmlAssert`, and `FileAssertHtmlAssert` sanitize the
  parser or archive reason they echo in an error.
- The other units that echo text from a file under test (the zip, PDF, and YAML units and `FileAssertFile`) use the
  same methods; see the design documents of those units.
