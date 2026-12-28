### FileAssertConfigSchema Design

![Configuration Structure](ConfigurationView.svg)

#### Overview

The `FileAssertConfigSchema` class checks a YAML configuration document against the configuration
schema before the document is deserialized. It makes three kinds of mistake an error, each with the path
and position of the offending node: a key that the tool does not know (with a suggestion, or with advice on what to do
with it), so that a misspelled optional key cannot silently drop a check, a tag that the YAML 1.2 Core schema does not
know or that does not match the value it is written on, a number or flag that is not written plain in its Core
spelling, so that a
value is never read as something other than what was written, and a section, key, or list item that is written
with nothing in it, so that a check that is present in the file but empty cannot silently pass. It collects every
problem of the walk, so one run reports all of them (up to a cap, then a count).

#### Class Structure

`FileAssertConfigSchema` is an `internal static class` with no state, so it is safe for concurrent use.

##### Methods

| Method | Description |
| :----- | :---------- |
| `Validate(string yamlText)` | Loads the text; throws one error that lists every problem found. |
| `Suggest(string key, IReadOnlyList<string> known)` | Returns the closest known key, or `null`. |
| `EditDistance(string first, string second)` | Optimal string alignment distance of two strings. |
| `IsLineBreakOrControl(char character)` | True for a control character or a line or paragraph separator. |

Two private nested classes do the work: `TagScan` looks at every node of the document for an unsupported tag (see
*Tags*), and `FindingCollector` collects the findings of the tag scan and of the schema walk (see *Reporting Every
Problem*).

##### Message Format

`Validate` throws a `ConfigurationFindingsException` (an `InvalidOperationException`, see *Findings Carrier*) for the
problems of the schema, an expected error that `Program.Main` prints as one `Error: <finding>` line for each finding
with exit code 1 (see `Program.FormatError`). `InvalidOperationException` is the base rather than `YamlException`
because `Program.DescribeError` appends a line and column to a `YamlException`, and the message already carries them. A
problem of the YAML itself (a syntax error, a repeated key, a second document, nesting or alias expansion beyond the
fixed limits) is a `YamlException` from `YamlLoader`, which `Program.DescribeError` words as
`<reason> (line L, column C)`.

The report has one line for each problem, and each line has one of these forms:

```text
Unknown key 'szie' in tests[0].files[0] (line 7, column 9) - did you mean 'min-size'?
Unknown key 'mincount' in tests[0].files[0] (line 7, column 9) - remove it or turn it into a comment
Unknown key 'teests' at the top level (line 10, column 1) - did you mean 'tests'?
Unknown key '<non-scalar key>' in tests[0] (line 4, column 5) - remove it or turn it into a comment
Unknown tag '!custom' in tests[0].files[0] (line 6, column 19) - remove the tag
The tag 'tag:yaml.org,2002:int' in tests[0].files[0].pattern (line 4, column 18) does not match the value - a tag never converts a value; remove the tag or write a value of that type
Value of 'min' in tests[0].files[0] (line 5, column 14) must be a plain decimal integer, such as 3 - YAML 1.2 reads no quoted, tagged, or other spelling (such as yes, 0x10, or 1_000)
Empty section 'text' in tests[0].files[0] (line 5, column 9) - it would check nothing; add a check or remove it
Key 'min-size' in tests[0].files[0] has no value (line 5, column 9) - give it a value or remove it
Empty item in tests[0].files[0].text[1] (line 7, column 12) - add a check or remove it
Empty value for 'contains' in tests[0].files[0].text[0] (line 7, column 13) - give it a value or remove it
Test name in tests[0] (line 2, column 5) must be a single line without control characters
```

The first form has a close match, the second has none and gets the advice to remove the key or turn it into a
comment (the same ` - ... or ...` imperative style as the advice of the other forms), the third is a top-level key,
and the fourth is a
key that is not a plain scalar (which never gets a suggestion, so it gets the advice). The suggestion and the advice are
never both present. The fifth is a node that carries a tag other
than the seven of the YAML 1.2 Core schema (the tag is escaped and cut to 64 characters, and its position is that of the
tag). The sixth is a section (a schema class, or
a list of schema classes) written with no value, as `[]`, or as `{}`; the seventh is a scalar key written with
no value; the eighth is a list item that is null or `{}` (or, in a list of strings, a null or blank tag, with the
advice `give it a value or remove it`); the ninth is a string key written as a quoted empty or blank string; the tenth
is a test `name` that holds a line break or another control character (see *Single-Line Values*), written with no
advice because the message itself says what is wanted and does not echo the name. For the
empty-section, no-value, empty-value, and single-line forms the
position is that of the key, and for the empty item it is that of the item node. `at the top level`
replaces `in <path>` for a key of the document root, in the empty-section, no-value, and empty-value forms as well.

When there are more than `MaxReportedErrors` (20) problems, the report lists the first 20 in document order and ends
with one more line, `... and N more`, where N is the number of problems that are not listed. With 20 problems or fewer
there is no such line, and a single problem gives a one-line message with no summary.

The path is the full path from the top of the document: `.` joins mapping keys and `[n]` is the
zero-based index of a list item, so a user can find the key even in a long file. Line and column are
one-based (`YamlLoader.PositionOf` converts the zero-based marks of SharpYaml) and are those of the key. A node that
is reached through an alias reports the position of its anchor, because the content lives there and the path is
correct: `tags: [*n]` on line 4, with the anchor `&n` on line 1, reports line 1; two findings for an anchored node and
its alias are two findings at one position. The order of the findings follows that position.

##### Escaping Echoed Text

A finding echoes text that the configuration file controls: an unknown key (it can be any quoted string, so it can hold
a line break written as `"bad\nkey"`), a tag, and the segments of a path, which are keys. Such text is passed through
`MessageText.Sanitize(text, MaxSuggestKeyLength)` by one private helper, `Echo`: a carriage return, a line feed, and a
tab are written as `\r`, `\n`, and `\t`, any other control character, line or paragraph separator, bidirectional
control, or byte order mark as `\uXXXX`, and the escaped text is cut at 64 characters, followed by `...` (never inside
an escape sequence, because `MessageText` escapes before it cuts). `ChildPath` applies `Echo` to every key segment, so a
path is built from escaped text once and is reused as it is; the keys that the schema itself names (known keys, the
subject `Test name`) are literals and are not escaped. The suggestion of an unknown key is a known key, and passes
through `MessageText.Escape` as well (it is text of the schema, not of the file), so that no finding can hold a control
character whatever the walk echoes. The
result is that every finding is one line, and a key that holds a line break shows as `bad\nkey`.

##### Findings Carrier

`ConfigurationFindingsException` is a second `internal sealed class` of `FileAssertConfigSchema.cs`, in the way
`FileAssertData.cs` holds several types of the unit. It derives from `InvalidOperationException`, so a caller that
handles the schema error as an invalid operation keeps working (a test binds it with
`Assert.Throws<ConfigurationFindingsException>` or `Assert.ThrowsAny<InvalidOperationException>`).

- `ConfigurationFindingsException(IReadOnlyList<string> findings, int omittedCount)` throws `ArgumentNullException` for
  no list and `ArgumentOutOfRangeException` for a negative count.
- `Findings` holds the listed findings, in document order, each escaped by `MessageText.Escape` (a no-op for the text
  that the walk builds, so the escape is idempotent and the one-line invariant holds for any caller).
- `OmittedCount` is the number of findings that were counted and not listed.
- `Lines` is `Findings`, followed by `... and N more` when `OmittedCount` is more than zero.
- `Message` is `Lines` joined by `Environment.NewLine`, for a consumer that does not know the type.

A reporter that prints one line for each finding reads `Lines` and never splits `Message`: only the items are known to
be whole findings.

#### Algorithm

`Validate` works in these steps:

1. Loads the text through `YamlLoader.Load(text, singleDocument: true)`, which reads the whole text as events, refuses a
   second document, builds the node tree of the first with the fixed nesting and alias limits, and refuses a key that
   repeats within one mapping. Invalid YAML and each of those refusals throw a `YamlException`, propagated unchanged.
2. Returns when the loader returns `null` (empty or comment-only text). A root that is not a mapping is
   not walked either. The deserializer that runs afterwards decides what such a file means.
3. Runs the tag scan over the text (see *Tags*), which reports every unsupported tag of the document to the collector,
   then walks the first document depth-first with `(node, schema type, path)`. The walk reports no tag finding of its
   own (a tag on a typed value only makes the value not plain, see below):
   - A sequence node for a `List<T>` property: each item is walked as `T` with the path `{path}[{index}]`.
     Before an item is walked, a null scalar item of any list (a list of schema classes or of plain strings
     such as `tags`), and an empty mapping item of a list of schema classes, is reported as an empty item and not
     walked further.
   - A scalar that is the value of a `bool?`, `int?`, or `long?` property: it must be plain (a quoted scalar is text),
     carry no tag or only the matching `!!bool` or `!!int`, and be exactly `[-+]?[0-9]+` or one of the six Core
     booleans; otherwise `Value of '<key>' in <path> (line L, column C) must be a plain decimal integer` (or
     `plain true or false`) is reported at the value. The text is matched with a pattern, never with `TryParse`, so
     `yes`, `0x10`, `0o7`, `1_000`, `1:30`, and `3.0` are not numbers or flags.
   - A mapping node for a schema class: the schema of the mapping is built by reflection as the properties of the class
     that carry a `[JsonPropertyName("...")]`, in declaration order. The pairs are enumerated, never looked up, in
     document order. A key that is not a scalar, or whose text is not a property name, is unknown and its value is not
     checked against a schema (its tags are found by the tag scan). For a known key
     the value is tested for emptiness (see *Empty Values*) and, when it is empty, reported; otherwise the value is
     walked with the type of the property and the path `{path}.{name}`.
   - Anything else (a scalar where a mapping is expected, `files: foo`, a scalar where a list is expected)
     ends the descent without an error. The deserializer reports the type error.
4. Each problem is reported to the collector and the walk goes on with the next key or item. After the walk, when the
   collector holds a problem, one `ConfigurationFindingsException` is thrown with the listed findings (see
   *Reporting Every Problem*). Nesting such as
   `zip.files[n].zip.files[m]` needs no special case because the recursion follows the nodes of the document. The
   recursion is as deep as the document, which the loader has already limited to 64 levels. The tag scan is iterative
   and has no recursion.

##### Reporting Every Problem

Neither pass throws. Each finding is handed to a private `FindingCollector` as the position that places it in the
document (the node, or the line and column) and a `Func<string>` that builds its message: `Report` counts the finding
and keeps it only when it is among the first `MaxReportedErrors` (20) findings by (line, column). Both passes feed the
same collector, the tag scan first, so findings at one position list the tag before the finding of the walk. The
collector keeps at most 20 `Finding` values (line, column, delegate) in a list ordered by position; a new finding is
inserted after every kept finding that is not later than it (so findings at one position keep the order in which they
were found), and the finding that falls beyond the 20th place is dropped. The two passes find findings out of document
order (every tag is found before the first finding of the walk, and the key of an empty section is found after the tag
of its value), so ordering by position, and not by arrival, is what makes the report read like the file. A file with a
huge number of problems costs a counter increment and a bounded insertion for each problem beyond the cap, keeps at most
20 findings in memory, and never builds a message (and never runs the edit-distance search of `Suggest`) for a finding
that is not listed. `ThrowIfAny()` ends the walk: with no finding it returns; otherwise it builds the message of each
kept finding and throws one `ConfigurationFindingsException` that carries those messages as its items and the count of
the findings that were only counted (`... and N more` is a line of `Lines`, not a part of an item). The exception
derives from `InvalidOperationException`, so every caller that binds `InvalidOperationException` still works.

What either pass reports about a node does not depend on the other findings, so the lines are exactly the findings of
each node taken alone, in document order. A YAML syntax error is the exception: it is thrown by
`YamlLoader.Load` in step 1, before any walk, because the parser cannot continue past it, so it is reported alone.

The value of an unknown key has no schema, so no key, section, or value rule applies to it, but a tag is wrong wherever
it stands. The tag scan does not depend on the schema, so one run reports both the unknown key and every tag below it,
and a tag in a subtree of an unexpected shape (`tags: [[!custom x]]`) or in a mapping key that is a collection
(`? [!custom a]`) is not lost.

##### Tags

A node (a key, a value, a list item, a mapping, a sequence) may carry a tag only when `Tag` is empty or one of the seven
tags of the YAML 1.2 Core schema: `tag:yaml.org,2002:` followed by `null`, `bool`, `int`, `float`, `str`, `seq`, or
`map` (written `!!null`, `!!bool`, and so on). SharpYaml accepts every other tag silently and the typed deserializer
ignores it, so a file written with `!custom`, a verbatim tag, `!!binary`, or `!!timestamp` would be read as something
other than what its author wrote. `!!null` stays valid because it marks an empty value (see *Empty Values*).

The tags are found by **one independent pass over every node of the document**, `TagScan`, not by the schema walk. The
scan reads the parser events of the text (`Parser.CreateParser` with `YamlLoader.MaxNestingDepth`), one for each node as
it is written: every mapping start, sequence start, and scalar, so every mapping key at any depth (a key that is a
collection included) and every node below an unknown key or of a shape that the schema does not expect. An alias is
an event of its own with no tag, so a tagged anchor is reported once, where it is defined, however many aliases repeat
it. The scan keeps one small frame for each open collection (is it a mapping, the path of the collection, whether the
next node of a mapping is a key, the text of the key just read, the number of items read) and a table of the scalar text
of the anchors (the text of a key that is an alias). It is iterative, so it has no recursion to guard; the parser itself
refuses a document nested beyond `YamlLoader.MaxNestingDepth` levels, the limit that `YamlLoader.Load` has already
applied to the same text. The path of a node is built only for a collection or a node that carries an unsupported tag:
a key is named by its mapping (`in {path}`), a value by its key (`in {path}.{key}`), an item by its index
(`in {path}[{n}]`), and the children of a key that is a collection are under the segment `<non-scalar key>`. Each
unsupported tag goes straight to the capped `FindingCollector`, so the memory of a file with any number of tags is
bounded. The message is the unknown-tag form above, with the tag escaped and cut to `MaxSuggestKeyLength` characters.
The schema walk reports no tag of its own, so no tag is reported twice.

A tag of the Core schema must also fit the node it is written on, so that a tag never converts a value. The scan tests
the text of a scalar against the Core schema patterns of its tag: `!!null` fits empty text, `~`, `null`, `Null`, and
`NULL`; `!!bool` fits the six spellings `true`, `True`, `TRUE`, `false`, `False`, `FALSE`; `!!int` fits `[-+]?[0-9]+`,
`0o[0-7]+`, and `0x[0-9a-fA-F]+`; `!!float` fits the Core float forms (`.inf` and `.nan` included); `!!str` fits any
scalar. `!!seq` fits only a sequence and `!!map` only a mapping. A tag that does not fit is reported as
`The tag '<tag>' in <path> (line L, column C) does not match the value - ...` at the node, and `!!int abc`,
`!!bool yes`, `!!int 1_000`, `!!null x`, and `!!seq` on a mapping are examples. The tag is the resolved form
(`tag:yaml.org,2002:int`), as in the unknown-tag form.

##### Single-Line Values

The name of a test is echoed on one line in the failure header, the error lines, the results files, and the test
filters, so a name with a line break or another control character would break them, and a block scalar (`name: |`) or an
escape in a quoted string (`"a\nb"`) can write one without the author noticing. A string property that carries
`[SingleLineValue("Test name")]` in `FileAssertData.cs` (today only `FileAssertTestData.Name`) is checked after the
blank test: when its scalar text holds a character for which `IsLineBreakOrControl` is true, the walk reports
`Test name in tests[N] (line L, column C) must be a single line without control characters` at the key and does not
descend. A character is rejected when `char.IsControl` is true (the Unicode category Cc: carriage return, line feed,
tab, next line, and the other C0 and C1 controls) or its category is a line or paragraph separator (U+2028, U+2029). The
name is not echoed, so the message stays on one line whatever the name holds. A blank name (including `"\n"`) is still
an `Empty value`, because the blank test runs first. A block scalar with the clip chomping (`|`, `>`) keeps its final
line break and so is rejected; `|-` and `>-` write the same one-line name without it. `FileAssertTest.Create` applies
the same rule with `IsLineBreakOrControl` and a message without the name, as the backstop for objects built without a
configuration file.

##### Empty Values

The deserializer maps a bare `key:` to null, the same as an absent key, so only the node graph can tell the
two apart. `IsEmptyValue` decides by the type of the property that the key names:

| Property type | Reported when the value is | Message |
| :------------ | :------------------------- | :------ |
| A schema class (`pdf`, `pages`, `version`, `zip`, ...) | null or `{}` | `Empty section` |
| A list of schema classes (`text`, `xml`, `metadata`, ...) | null or `[]` | `Empty section` |
| `tests` and `files` lists (also in `zip`) | never | none; their own messages stay |
| `List<string>` (`tags`) | never (absent, null, or `[]` is allowed) | none; tags are not checks |
| Any scalar property (`min-size`, `tagged`, `query`, `name`, ...) | null | `Key ... has no value` |
| A `string` property (`name`, `query`, `contains`, ...) | blank, by policy | `Empty value for ...` |

The blank-string rule is the last row and runs after the null test, so a null is still `has no value`. The policy
of a string property is declared with `[BlankValue(...)]` in `FileAssertData.cs` and read by reflection, so the data
classes stay the single source of truth:

| Policy | Rejected | Properties |
| :----- | :------- | :--------- |
| `Reject` (default) | empty and whitespace-only | all other strings: `name`, `pattern`, `query`, `field`, ... |
| `RejectEmptyOnly` | the empty string only | the four text rule keys; `contains` and `matches` of PDF metadata |
| `Allow` | nothing | `pdf.password` (an empty password is the empty user password) |

`RejectEmptyOnly` is for values where a whitespace-only text is something a file can contain. A blank item of a list
of strings (a tag) is an empty item, like a null one. A unit test probes every string property
of every data class, so a new one must decide its policy. The modeling factories keep their own blank checks as a
backstop for objects that are built without a configuration file.

A list item that is null is an empty item in every list: the message is
`Empty item in <path>[<i>] (line L, column C) - add a check or remove it` for a list of schema classes (including
`tests` and `files`, where an `{}` item is also empty) and `... - give it a value or remove it` for a list of plain
strings, so `tags: [null]` never deserializes a null tag. `IsEmptyItem` makes that decision and `IsNullScalar`
recognizes the YAML null forms: a plain scalar whose text is empty (the bare `key:`), `~`, `null`, `Null`, or `NULL`
(`NullSpellings`), and a scalar explicitly tagged `!!null`. The test is made on the scalar style as well as the text:
the quoted `""`, `''`, `"null"`, and `'~'` are strings, not nulls, so they are values; a blank one is then judged by its
blank policy (above). SharpYaml represents the bare `key:`, `key: ~`, and `key: null` as plain scalars (`YamlValue`)
with the text `""`, `~`, and `null`, and `key: ""` and `key: ''` as double and single quoted scalars with the text `""`;
the tests cover each form. A value that is absent as a node (a null element) is a null too.

##### Schema Source

A schema class is a class in the namespace of `FileAssertConfigData` other than `string`. The key names
come from the `[JsonPropertyName]` attributes in `FileAssertData.cs`, so the data transfer objects remain the single
source of truth: a new key is accepted as soon as its property declares a name, and nothing in this class changes.

##### Suggestions

`Suggest` returns `null` at once for a key longer than `MaxSuggestKeyLength` (64 characters): no known key is within two
edits of such a key, and the distance table grows with the product of the two lengths, so the cap keeps the memory of a
suggestion bounded however long the unknown key is. Otherwise it compares the keys in one normal form (lower case, `_`
read as `-`) and uses two tiers:

1. **Whole key.** The known key with the smallest optimal string alignment distance (insertion, deletion,
   substitution, and transposition of adjacent characters each cost one) is chosen when that distance is
   at most 1 for a key of up to four characters, and at most 2 for a longer key. A tie goes to the key
   declared first.
2. **Hyphen segment.** When tier 1 finds nothing and the key has at least three characters, the first
   known key that has a hyphen-separated segment within one edit of the whole key is chosen.

Tier 2 is what turns `szie` into `min-size`: no whole key is close, but the segment `size` of `min-size`
is one transposition away. `size`, written correctly but without its prefix, gets the same suggestion, and
`min-size` is preferred to `max-size` because it is declared first. The limits are small on purpose: a
wrong suggestion misleads more than none does, so `mincount` gets no suggestion.

#### Data Model

| Member | Type | Description |
| :----- | :--- | :---------- |
| `ShortKeyLength` | `const int` (4) | Longest key for which a whole-key suggestion may be at most one edit away. |
| `MinSegmentKeyLength` | `const int` (3) | Shortest key for which a hyphen-segment suggestion is attempted. |
| `MaxSuggestKeyLength` | `const int` (64) | Longest unknown key compared or echoed in a message. |
| `MaxReportedErrors` | `const int` (20) | Most problems that a message lists; the rest are counted. |
| `UnknownKeyHint` | `const string` | The advice ` - remove it or turn it into a comment`. |
| `NullTag` | `const string` | The YAML tag `tag:yaml.org,2002:null` that marks a scalar as null whatever its text. |
| `NullSpellings` | `string[]` | The plain scalar texts that mean null: empty, `~`, `null`, `Null`, `NULL`. |

The class has no instance data.

#### Key Methods

| Method | Preconditions | Postconditions |
| :----- | :------------ | :------------- |
| `Validate(yamlText)` | `yamlText` is not null. | Returns, or throws once with every problem (max 20 lines). |
| `Suggest(key, known)` | Neither argument is null. | Returns a member of `known`, or `null`. |
| `EditDistance(first, second)` | Neither argument is null. | Returns `0` to the longer length. |
| `IsLineBreakOrControl(character)` | None. | True for a control character or a line or paragraph separator. |

#### Error Handling

| Scenario | Handling |
| :------- | :------- |
| Null argument | `ArgumentNullException` propagated to the caller. |
| Invalid YAML, a repeated key, a second document | `YamlException` from `YamlLoader` (`Error:`, exit 1); alone. |
| Nesting beyond 64 levels, alias expansion beyond 100,000 nodes | `YamlException` with the reason and position. |
| An alias with no anchor, or a collection that contains itself | `YamlException` from `YamlLoader`, with position. |
| A tag other than the seven Core schema tags | A line `Unknown tag '<tag>' in <path> ...` in the exception. |
| A Core tag that does not fit its value (`!!int abc`) | A line `The tag '<tag>' in <path> ... does not match`. |
| A number or flag that is not a plain Core value | A line `Value of '<key>' in <path> ... must be a plain ...`. |
| A `<<` merge key | An unknown key; never expanded. |
| Unknown key longer than `MaxSuggestKeyLength` | No suggestion, so the advice; shows 64 characters and `...`. |
| Unknown key | A line with the suggestion or the advice in the `InvalidOperationException`. |
| Tag below an unknown key | A tag line for each, after the line of the key; nothing else below it is checked. |
| Test name with a line break or control character | A `Test name in ... must be a single line ...` line. |
| Empty section, key with no value, empty value, or item | A line as above in the `InvalidOperationException`. |
| More than 20 problems | The first 20 lines, then `... and N more`; later messages are never built. |
| Value of the wrong shape (for example `text: foo`) | Not reported here; the deserializer reports it. |
| Empty `tests` or `files` list, empty `tags` | Not reported here; their own messages apply. |

#### Design Decisions

- **The fixed nesting limit is the guard**: `YamlLoader` refuses a document nested beyond 64 levels, or whose aliases
  expand beyond 100,000 nodes, as a `YamlException` with a reason and a position, so the `Error:` line makes sense on
  its own and the schema walk recurses at most 64 levels deep. An unknown key of any length is handled in constant space
  because `Suggest` skips keys longer than `MaxSuggestKeyLength`.
- **Node walk instead of a strict deserializer alone**: SharpYaml's strict deserializer throws only for
  the first problem, names a C# type instead of a path, gives a suggestion of its own with a different rule and
  message, and does not know about empty sections or blank values. The node tree keeps the position of each key.
  `FileAssertConfig` still deserializes strictly afterwards, as a second layer that fails closed.
- **Reflection over the DTO property names**: The schema is not written a second time, so it cannot drift from
  the classes that the deserializer fills. A unit test checks that every property has a name.
- **Unknown tags are refused here**: The library accepts any tag, so the schema walk is the only place that can tell the
  author that a tag is not understood; the seven Core tags stay valid so that `!!null` keeps marking an empty value.
- **A Core tag must fit its node**: `TagScan` tests the text of a tagged scalar against the Core schema patterns of its
  tag (null: empty, `~`, `null`, `Null`, `NULL`; bool: the six spellings; int: decimal, `0o`, or `0x`; float: the Core
  float forms) and a collection against `!!seq` or `!!map`; `!!str` fits any scalar. A tag therefore never converts a
  value, and `!!null x` is no longer an empty value.
- **Typed keys are matched exactly**: The walk reads a `bool?`, `int?`, or `long?` property only as a plain scalar
  with no tag or the matching `!!bool` or `!!int` tag, whose text is `[-+]?[0-9]+` or one of the six Core booleans. It
  does not use `TryParse`, so `0x10`, `0o7`, `1_000`, `yes`, a quoted value, and `!!str true` are findings at the value
  before the strict deserializer, which would have read some of them, runs.
- **Full path in the message**: The path starts at the document root, so the message locates the key
  without the reader counting indentation.
- **All problems, capped**: A file that is wrong in several places should show all of them in one run, so the user does
  not fix one mistake and run again for each. The walk is driven by the node graph, which is intact whatever the
  schema problems are, so it simply goes on after a finding. The report is capped at 20 lines, with a count of the
  rest, because a file written for another tool can be wrong in hundreds of places, and the messages are built lazily
  so a hostile file stays cheap. A YAML syntax error cannot be reported with the others, because the parser stops there.
  The exception type is an `InvalidOperationException` (the callers bind it), and
  the lines are in document order, so the report is predictable.
- **Advice for a key with no close match**: A key without a suggestion would end the message with nothing to act on.
  ` - remove it or turn it into a comment` names the two ways out; it has the same ` - ... or ...` imperative form as
  ` - give it a value or remove it`, and a key with a close match keeps the suggestion instead, never both.
- **The walk owns what is explicit and syntactic**: A key with no value, `[]`, `{}`, or a blank string can be seen only
  in the node graph, which also has the position, so that every error from a value in the file carries a line and
  column. What is semantic and visible in the data objects (a `pdf` block with only a `password`, a `pages` block with
  no bound) is left to the `Create` methods of the modeling classes. A custom type converter or a "was set" flag on
  every data object was rejected as invasive and because it loses the line and column.
- **`tests`, `files`, and an absent `tags` are exempt**: An absent or empty `tests` or `files` list already has a
  message (`Configuration must specify at least one test`, `Test '...' must specify at least one entry under
  'files:'`), so reporting it here would change a message that users and tests rely on. An absent or empty
  `tags` list holds no check and is allowed, but a null item of it is reported, because a null tag has no
  meaning and a filtered run would have to dereference it (`FileAssertTest.Create` also rejects a blank tag, and
  `MatchesFilter` compares with the static, null-tolerant `string.Equals`). A null or `{}` item of any list of
  schema classes, including `files`, is still an empty item,
  because it would otherwise crash the deserializer with a null reference.
- **Known limitation**: YAML merge keys (`<<`) are not supported; they would be reported as an unknown key.

#### Dependencies

- **Uses**: `YamlLoader` to load the text; the SharpYaml node tree (`YamlElement`, `YamlValue`, `YamlMapping`,
  `YamlSequence`) to read key positions, tags, and styles; `JsonPropertyNameAttribute` from
  `System.Text.Json.Serialization` to read the key names.
- **Reads**: the classes of `FileAssertData.cs` (`FileAssertConfigData` and the classes below it) by reflection.

#### Callers

- **Caller**: `FileAssertConfig.LoadData` (reached from `ReadFromFile` and `Parse`) calls `Validate` with the text of
  the file before it deserializes, so every unknown key and empty section is reported before a missing or empty
  `tests` list.
