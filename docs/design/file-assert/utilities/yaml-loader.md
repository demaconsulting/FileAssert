### YamlLoader Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`YamlLoader` loads YAML text into the SharpYaml node tree (`YamlElement`) through bounded APIs only, and refuses, as an
ordinary `YamlException` with a position, every construct that cannot be loaded safely or unambiguously: a document
nested too deeply, a document whose aliases expand to too many nodes, an alias that cannot be resolved, a key that a
mapping repeats in any document, a syntax error in any document, and (when the caller asks) a second document.

FileAssert reads YAML that it does not control: the `.fileassert.yaml` configuration may be generated or damaged, and
the files under test are build outputs and downloaded packages. Two hazards end the run if the library is allowed to see
the document unbounded, so this unit is the only place YAML is loaded:

- A document nested a few thousand levels deep overflows the stack, which ends the process and cannot be caught.
- A small document whose aliases fan out (alias expansion) exhausts memory and time. The model loader
  of SharpYaml (`YamlStream.Load`) has no limit on this expansion and is never used.

#### Class Structure

```csharp
internal static class YamlLoader
{
    internal const int MaxNestingDepth = 64;
    internal const int MaxAliasExpansion = 100_000;

    internal static YamlSerializerOptions CreateOptions(
        JsonUnmappedMemberHandling unmappedMembers = JsonUnmappedMemberHandling.Skip);
    internal static YamlElement? Load(string text, bool singleDocument);
    internal static string Describe(YamlException exception);
    internal static (int Line, int Column) PositionOf(YamlElement node);
}
```

| Member | Description |
| :----- | :---------- |
| `MaxNestingDepth` | The fixed nesting limit: 64 levels of mappings and sequences. |
| `MaxAliasExpansion` | The fixed limit on the nodes that aliases expand to: 100,000. |
| `CreateOptions(unmappedMembers)` | The options of every load: Core schema, the two limits, member handling. |
| `Load(text, singleDocument)` | Loads the first document; `null` for an empty or comment-only stream. |
| `Describe(exception)` | The reason of a `YamlException` (control characters escaped), then the position. |
| `PositionOf(node)` | The start of a node as a line and a column counted from one. |
| `CheckEvents` | Private: the events pass (syntax, documents, aliases, repeated keys). |

A key or an alias name that a message echoes is escaped and cut to `MessageText.MaxNameLength` (80) characters by
`MessageText.Sanitize`; the reason that `Describe` returns is escaped and bounded by `MessageText.Sanitize` with its
default length.

#### Algorithm

`Load(text, singleDocument)`:

1. A null `text` throws `ArgumentNullException`.
2. **Events pass** (`CheckEvents`). A SharpYaml `Parser` created with `Parser.CreateParser(reader, MaxNestingDepth)`
   reads the whole text as events; no tree is built, so the pass is cheap and the same nesting limit applies. Each
   `DocumentStart` clears the set of anchors (anchors belong to one document) and counts the document; the second
   document throws a `YamlException` at its start when `singleDocument` is true ("The configuration holds more than one
   YAML document"). Every node event with an anchor adds it to the set; an `AnchorAlias` whose name is not in the set
   throws `YamlException` at the alias ("Alias '*name' references an unknown anchor"). A syntax error anywhere in the
   text is the parser's own `YamlException`, so a defect in a later document fails the load. The same pass finds
   **repeated keys** in every document. It keeps a stack with one frame per open mapping or sequence: a frame records
   whether the next node of a mapping is a key or a value, and a mapping frame holds the set of the ordinal key texts
   seen so far. A `MappingStart` or `SequenceStart` pushes a frame, `MappingEnd` and `SequenceEnd` pop it, and every
   node event (a scalar, an alias, or the start of a collection) in key position is a key. A scalar key whose text is
   already in the set of its mapping throws `YamlException` at that key ("Duplicate key name", the key escaped and cut
   to 80 characters followed by `...` when longer). A key that is an alias of an anchored scalar is compared as that
   scalar (the pass keeps the text of each anchored scalar). A key that is a collection is never compared. The stack is
   bounded by the nesting limit and the sets by the size of the text, and no recursion is used. A new mapping has a new
   set, so a key that another mapping or another document also holds is not a repeat.
3. **First document.** `YamlSerializer.Deserialize<YamlElement>(text, CreateOptions())` builds the tree of the first
   document with the nesting limit, the alias expansion limit, and the library's detection of a collection that
   contains itself. It reads only the first document, which is why step 2 reads the rest.
4. The root is returned. An empty or comment-only text returns `null`; a document that holds only a marker (`---`) is an
   empty scalar.

#### Design Decisions

- **One loader for both callers.** The configuration check and the YAML asserter both load through `Load`, so the rules
  (limits, aliases, duplicate keys, documents) are guaranteed in one place and a later edit cannot reach an unbounded
  API from either. The model loader `YamlStream.Load` is never used, and neither are the `Stream` overloads.
- **Explicit options, never the defaults.** A new `YamlSerializerOptions` reports `MaxDepth` and `MaxAliasExpansion` of
  zero, which means "the default of the library". The limits are constants stated here, so the effective limit is
  visible and survives a change of the library defaults. They are fixed, not configuration.
- **A depth of 64.** Raising it overflows the stack of the process at a few thousand levels; 64 is the limit of the
  library and far beyond any real file. It is the only protection between a hostile document and a stack overflow, so
  it is pinned by tests and by the OTS pin tests. A configuration can nest about 19 `zip` blocks, because each costs
  three levels (the `zip` mapping, its `files` list, and the entry) on top of five for the file entry.
- **Text, not streams.** The `Stream` overloads of the library decode strictly and throw for an invalid byte. Callers
  decode the bytes themselves (`InputLimits.OpenReader`: byte order mark detection, an invalid byte becomes U+FFFD,
  a size limit) and pass a string.
- **Events first, then the tree.** The deserializer reads only the first document and ignores the rest, even a
  malformed one, and it checks aliases of the first document only. Reading the whole text as events first keeps the
  behavior that a defect in any document fails the file, and counts documents for the configuration.
- **Duplicate keys are refused here, in every document.** The node tree loads a mapping with a repeated key and then
  throws `ArgumentException` for every keyed lookup of it, even of a missing key. Refusing it once, with the position of
  the second key, means every reader enumerates mappings and never looks a key up. A mapping that repeats a key is not
  valid YAML, so the check covers every document, in the same pass that already parses every document, as a syntax
  error in a later document does. One mechanism (the events pass) does the check, so a document is not walked twice.
- **Echoed text is escaped and bounded.** A key or an alias name comes from the file and can be very long or contain an
  escaped control character, so a message echoes it only through `MessageText.Sanitize`. The reason of a
  `YamlException` can quote text of the input too, so `Describe` escapes its control characters.
- **Positions count from one.** SharpYaml counts lines and columns from zero and prefixes its messages with its own
  position; `Describe` and `PositionOf` convert in one place, so every position a user sees counts from one and an
  off-by-one is a single defect. A node produced from an alias keeps the position of the anchor it copies.
- **A `YamlException`.** Both callers already treat it as a document that is not valid YAML: the YAML asserter fails the
  file with the reason and position, and the configuration load reports the same text as a configuration error.

#### Error Handling

| Scenario | Handling |
| :------- | :------- |
| `text` is null | `ArgumentNullException`. |
| The text is not valid YAML (or holds a control character) | The parser's `YamlException`, with the start mark. |
| Nesting beyond 64 levels | `YamlException`: "The maximum nesting depth of 64 has been exceeded." |
| Aliases expand beyond 100,000 nodes | `YamlException`: "Aliases expand to more than 100000 nodes." |
| An alias has no anchor in its document, or contains itself | `YamlException` at the alias. |
| A mapping repeats a scalar key, in any document | `YamlException` at the second key: `Duplicate key <key>`. |
| A second document when `singleDocument` is true | `YamlException` at the start of the second document. |
| `node` of `PositionOf`, or `exception` of `Describe`, is null | `ArgumentNullException`. |

#### Dependencies

- SharpYaml (OTS): `Parser.CreateParser`, the parsing events (`DocumentStart`, `Scalar`, `AnchorAlias`,
  `MappingStart`/`MappingEnd`, `SequenceStart`/`SequenceEnd`), `YamlSerializer.Deserialize<YamlElement>`,
  `YamlSerializerOptions`, `YamlElement`/`YamlValue`/`YamlMapping`/`YamlSequence`, `YamlException`, and `Mark`. See the
  SharpYaml OTS design.
- `MessageText` (escapes and bounds the key, alias name, and reason that a message echoes).
- `System.Text.Json.Serialization.JsonUnmappedMemberHandling`, the option type of SharpYaml for an unmapped key.

#### Callers

- `FileAssertYamlAssert.Run`: the YAML file under test (`singleDocument: false`).
- `FileAssertConfigSchema.Validate`: the configuration document (`singleDocument: true`), and
  `FileAssertConfig.LoadData` through `CreateOptions` for the strict typed deserialization, which it runs only after
  `Validate` has accepted the text.
- `Program.DescribeError` and `FileAssertYamlAssert.Run` use `Describe` to word a `YamlException`.
