### FileAssertConfigSchema Design

![Configuration Structure](ConfigurationView.svg)

#### Overview

The `FileAssertConfigSchema` class checks a YAML configuration document against the configuration
schema before the document is deserialized. Its one job is to make a key that the tool does not know an
error, with the path and position of the key and a suggestion, so that a misspelled optional key
cannot silently drop a check.

#### Class Structure

`FileAssertConfigSchema` is an `internal static class` with no state, so it is safe for concurrent use.

##### Methods

| Method | Description |
| :----- | :---------- |
| `Validate(string yamlText)` | Parses the text and throws for the first unknown key. |
| `Suggest(string key, IReadOnlyList<string> known)` | Returns the closest known key, or `null`. |
| `EditDistance(string first, string second)` | Optimal string alignment distance of two strings. |

##### Message Format

`Validate` throws an `InvalidOperationException`, an expected error that `Program.Main` prints as
`Error: <message>` with exit code 1. `InvalidOperationException` is used rather than `YamlException`
because `Program.DescribeError` appends a line and column to a `YamlException`, and the message
already carries them.

The message has one of these forms:

```text
Unknown key 'szie' in tests[0].files[0] (line 7, column 9) - did you mean 'min-size'?
Unknown key 'mincount' in tests[0].files[0] (line 7, column 9)
Unknown key 'teests' at the top level (line 10, column 1) - did you mean 'tests'?
Unknown key '<non-scalar key>' in tests[0] (line 4, column 5)
```

The first form has a close match, the second has none, the third is a top-level key, and the fourth is a
key that is not a plain scalar (which never gets a suggestion).

The path is the full path from the top of the document: `.` joins mapping keys and `[n]` is the
zero-based index of a list item, so a user can find the key even in a long file. Line and column are
one-based and are those of the key.

#### Algorithm

`Validate` works in these steps:

1. Loads the text into a `YamlDotNet.RepresentationModel.YamlStream` inside a `using` for the `StringReader`.
   Invalid YAML, and a key that repeats within one mapping, throw a `YamlException` here, which is
   propagated unchanged.
2. Returns when the stream has no document (empty or comment-only text). A root that is not a mapping is
   not walked either. The deserializer that runs afterwards decides what such a file means.
3. Walks the first document depth-first with `(node, schema type, path)`:
   - A sequence node for a `List<T>` property: each item is walked as `T` with the path `{path}[{index}]`.
   - A mapping node for a schema class: the schema of the mapping is built by reflection as the properties
     of the class that carry a `[YamlMember(Alias = ...)]`, in declaration order. Each key is checked in
     document order. A key that is not a scalar, or whose text is not an alias, is unknown; otherwise the
     value is walked with the type of the property and the path `{path}.{alias}`.
   - Anything else (a scalar where a mapping is expected, `files: foo`, a `List<string>`) ends the descent
     without an error. The deserializer reports the type error.
4. The first unknown key in document order is thrown. Nesting such as `zip.files[n].zip.files[m]` needs no
   special case because the recursion follows the nodes of the document.

##### Schema Source

A schema class is a class in the namespace of `FileAssertConfigData` other than `string`. The aliases
come from `FileAssertData.cs`, so the data transfer objects remain the single source of truth: a new key
is accepted as soon as its property declares an alias, and nothing in this class changes.

##### Suggestions

`Suggest` compares the keys in one normal form (lower case, `_` read as `-`) and uses two tiers:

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

The class has no instance data.

#### Key Methods

| Method | Preconditions | Postconditions |
| :----- | :------------ | :------------- |
| `Validate(yamlText)` | `yamlText` is not null. | Returns, or throws for the first unknown key. |
| `Suggest(key, known)` | Neither argument is null. | Returns a member of `known`, or `null`. |
| `EditDistance(first, second)` | Neither argument is null. | Returns `0` to the longer length. |

#### Error Handling

| Scenario | Handling |
| :------- | :------- |
| Null argument | `ArgumentNullException` propagated to the caller. |
| Invalid YAML or a repeated key | `YamlException` propagated to `Program.Main` (`Error:`, exit 1). |
| Unknown key | `InvalidOperationException` with the message above (`Error:`, exit 1). |
| Value of the wrong shape | Not reported here; the deserializer reports it. |

#### Design Decisions

- **Node walk instead of a strict deserializer alone**: YamlDotNet's strict deserializer throws only for
  the first problem, names a C# type instead of a path (`Property 'files' not found on type
  'FileAssertFileData'`), gives no suggestion, and its message would have to be parsed to find the key.
  The node graph keeps the position of each key. `FileAssertConfig` still deserializes strictly
  afterwards, as a second layer that fails closed.
- **Reflection over the DTO aliases**: The schema is not written a second time, so it cannot drift from
  the classes that the deserializer fills. A unit test checks that every property has an alias.
- **Full path in the message**: The path starts at the document root, so the message locates the key
  without the reader counting indentation.
- **Only the first unknown key**: One precise message is easier to act on than a list, and the next run
  reports the next key.
- **Known limitation**: YAML merge keys (`<<`) are not supported; they would be reported as an unknown key.

#### Dependencies

- **Uses**: `YamlDotNet.RepresentationModel` (`YamlStream`, `YamlMappingNode`, `YamlSequenceNode`,
  `YamlScalarNode`) to parse the document and read key positions; `YamlMemberAttribute` from
  `YamlDotNet.Serialization` to read the aliases.
- **Reads**: the classes of `FileAssertData.cs` (`FileAssertConfigData` and the classes below it) by reflection.

#### Callers

- **Caller**: `FileAssertConfig.ReadFromFile` calls `Validate` with the text of the file before it
  deserializes, so an unknown key is reported before a missing or empty `tests` list.
