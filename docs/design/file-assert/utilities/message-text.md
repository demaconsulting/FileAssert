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

#### Data Model

`MessageText` is an `internal static class` of pure functions. It holds no state, so it is safe for concurrent use and
has no invariants beyond its constants.

| Constant | Value | Meaning |
| :------- | :---- | :------ |
| `MaxNameLength` | 80 | Length bound for names echoed in a message: a field name, a key, an entry name. |
| `MaxTextLength` | 200 | Length bound for exception or issue text echoed in a message; the default bound. |
| `MaxPathLength` | 512 | Length bound for a file path echoed in a message. |
| `MaxListedItems` | 5 | Number of items a message lists before it summarizes the rest as `and N more`. |
| `Ellipsis` (private) | `...` | The text that marks a shortened value. |

The escaped characters are fixed by these rules, which `Escape` and `Sanitize` apply and `DescribeList` inherits:

| Character class | Written as |
| :-------------- | :--------- |
| Carriage return, line feed, tab | `\r`, `\n`, `\t` |
| Every other control character (C0, DEL, C1, NUL) | `\uXXXX` (four upper-case hex digits) |
| The line and paragraph separators U+2028 and U+2029 | `\uXXXX` |
| A format character (Unicode category Cf) of the basic plane | `\uXXXX` |
| The noncharacters U+FFFE and U+FFFF | `\uXXXX` |
| A surrogate that is not part of a valid pair | `\uXXXX` |
| A valid surrogate pair that is a format character (a tag character) | `\U` and eight upper-case hex digits |
| Every other character, including every other valid surrogate pair | kept as it is |

The format characters of the basic plane include the bidirectional controls (U+061C, U+200E, U+200F, U+202A to U+202E,
U+2066 to U+2069), the zero-width characters (U+200B to U+200D), the word joiner and the invisible operators (U+2060 to
U+2064), the deprecated format controls (U+206A to U+206F), the soft hyphen (U+00AD), the byte order mark (U+FEFF), and
the interlinear annotation characters (U+FFF9 to U+FFFB). The supplementary format characters are the tag characters
U+E0001 and U+E0020 to U+E007F.

#### Key Methods

##### Escape

```csharp
internal static string Escape(string? text)
```

- **Purpose**: write the characters of the table above as escapes, so the text cannot forge or disguise a message line.
- **Algorithm**: `Render(text, int.MaxValue)`: one unit at a time (see *Render*).
- **Preconditions**: none; a null text is allowed.
- **Postconditions**: the result holds none of the escaped characters, is never shortened, and is an empty string for a
  null or empty text.

##### Sanitize

```csharp
internal static string Sanitize(string? text, int maxLength = MaxTextLength)
```

- **Purpose**: escape the text as `Escape` does and bound the **escaped** result, for text of unknown length.
- **Algorithm**: `Render(text, maxLength)`. When the escaped text is longer than `maxLength`, the result is the longest
  prefix of whole units (characters, surrogate pairs, and escape sequences) that fits in `maxLength` characters,
  followed by `...`. `ab` + line feed + `c` with a limit of 3 gives `ab...`, because the two-character escape of the
  line feed does not fit and is dropped whole.
- **Preconditions**: `maxLength` is not negative.
- **Postconditions**: the result is at most `maxLength + 3` characters long, whatever the input; a text that fits is
  returned unchanged (escaped); a zero `maxLength` gives `...` for a non-empty text.

##### DescribeList

```csharp
internal static string DescribeList(IReadOnlyList<string> items, int maxItems = MaxListedItems, int maxLength = MaxTextLength)
```

- **Purpose**: describe a list of texts in one line.
- **Algorithm**: list the first `maxItems` items, each through `Sanitize(item, maxLength)`, joined by `; `; when the
  list holds more items, add `and N more` as the last part, with N written as plain decimal digits without grouping
  (the invariant culture), so it reads the same on every machine. Only `min(count, maxItems)` items are read.
- **Preconditions**: `items` is not null; `maxItems` and `maxLength` are not negative.
- **Postconditions**: an empty list gives an empty string; with a `maxItems` of zero nothing is listed and the result is
  `and N more` alone, without a leading `; `.

##### Render (private)

`Render(text, maxLength)` appends one unit at a time to a builder through `AppendUnit` (a character, a valid surrogate
pair, or one escape sequence) and stops at the first unit that makes the builder longer than `maxLength`; that unit is
dropped whole and the ellipsis is appended. The work and the allocation are therefore bounded by `maxLength`, not by the
size of the text. `AppendUnit` decodes a valid surrogate pair as a `Rune`, and the two predicates `NeedsCodeEscape` and
`IsInvisibleFormatting` decide which single characters are written as codes.

#### Design Decisions

- **Escape, never strip.** A removed character hides what the file contained; an escape shows it. `\n` in a name tells
  the reader exactly what the file did.
- **The backslash is not escaped.** Windows paths stay readable. The output is therefore not a reversible encoding: a
  literal `\n` in the text and an escaped line feed look the same. The goal is that no text can forge a line or
  disguise itself, not that the original can be recovered.
- **Truncate after escaping.** The bound applies to what is written, so an input made of a million line feeds cannot
  produce more than `maxLength + 3` characters, and the work stops at the first unit that does not fit.
- **A cut never splits a unit.** The text is processed one unit at a time (a character, a surrogate pair, or one
  escape sequence); a unit that does not fit is dropped whole, so the output never ends in half an escape or half a
  pair.
- **Every format character (Cf) is escaped, not only line breaks.** U+2028 and U+2029 are line separators for many
  viewers, and the format characters (the bidirectional controls, the zero-width characters, the soft hyphen, the byte
  order mark, the tag characters) change how the line is displayed or hide text without being visible, so all of them
  are written as codes, and a supplementary format character (a tag character, found by decoding the surrogate pair as
  a `Rune`) is written as `\U` with eight digits. The noncharacters U+FFFE and U+FFFF are written as codes too.
  Ordinary non-ASCII text is kept readable.
- **The residue that is kept.** Characters that are not format characters but are invisible or nearly so (the space
  separators such as U+00A0 and U+3000, combining marks, variation selectors, the Hangul filler) are kept: they do not
  hide or reorder text, and escaping them would escape ordinary non-Latin names. The price of the Cf rule is that a
  legitimate zero-width joiner, as in an emoji sequence or a Persian name, is shown as `\u200D`; it is never stripped.
- **Applied at the source.** The unit that builds a message sanitizes the text it echoes; the message sinks are not
  changed, so no consumer needs to know which messages carry file-controlled text.
- **Internal and static.** There is no state and no configuration; a limit is an argument of the call, with the
  constants as the conventional values.
- **`Escape` is unbounded by design.** It can grow a text up to six times (a control character becomes `\uXXXX`), so a
  caller that echoes text of unknown length uses `Sanitize`; `Escape` is for text that is already bounded, such as the
  findings and the suggestion of the schema check.

#### Error Handling

| Scenario | Handling |
| :------- | :------- |
| Null `text` | Treated as empty; returns an empty string. |
| Null `items` | `ArgumentNullException`. |
| Negative `maxLength` or `maxItems` | `ArgumentOutOfRangeException`. |

#### Dependencies

- .NET BCL (`System.Text` for `StringBuilder` and `Rune`, `System.Globalization` for the Unicode category and the
  invariant culture).

#### Callers

- `Program` sanitizes the unexpected-error text and the configuration file path it echoes; the Cli unit `Context`
  sanitizes the log file path, the exception text of a failed open, and the unsupported argument.
- The Configuration units `FileAssertConfig` (the configuration path, the unmatched filter, the results extension, and
  the exception text of a failed results write) and `FileAssertConfigSchema` (the echoed keys, tags, and values, through
  `Sanitize`; the findings and the suggestion through `Escape`, which it applies to text that it has already bounded).
- The Modeling units sanitize the pattern, the test name, and the parser, query, or value text they echo:
  `FileAssertTest`, `FileAssertFile`, `FileAssertRule`, `FileAssertTextAssert`, `FileAssertJsonAssert`,
  `FileAssertXmlAssert`, `FileAssertHtmlAssert`, `FileAssertYamlAssert`, `FileAssertZipAssert`, `FileAssertPdfAssert`,
  `FileAssertPdfDocumentChecks`, and `FileAssertPdfSignatureChecks` (the last two also call `DescribeList`).
- The Utilities units `DirectoryFileContainer` (the display path of an entry), `ZipFileContainer` (the entry names and
  the display path, bounded to `MaxPathLength`), and `YamlLoader` (the key, alias name, and reason it echoes).
- The SelfTest unit `Validation` sanitizes the results path and extension and the exception text of a failed results
  write that it echoes.
