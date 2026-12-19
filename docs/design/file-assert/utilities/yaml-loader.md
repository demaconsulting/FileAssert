### YamlLoader Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`YamlLoader` loads YAML text into the SharpYaml node tree (`YamlElement`) through bounded APIs only, and refuses, as an
ordinary `YamlException` with a position, every construct that cannot be loaded safely or unambiguously: a document
nested too deeply, a document whose aliases expand to too many nodes, an alias that cannot be resolved, a key that a
mapping repeats, a syntax error in any document, and (when the caller asks) a second document.

FileAssert reads YAML that it does not control: the `.fileassert.yaml` configuration may be generated or damaged, and
the files under test are build outputs and downloaded packages. Two hazards end the run if the library is allowed to see
the document unbounded, so this unit is the only place YAML is loaded:

- A document nested a few thousand levels deep overflows the stack, which ends the process and cannot be caught.
- A document of a few kilobytes whose aliases fan out (a nine-way fan-out over six levels is over half a million nodes,
  and every further level multiplies it by nine) exhausts memory and time. The model loader of SharpYaml
  (`YamlStream.Load`) has no limit on this expansion and is never used.

#### Class Structure

```csharp
internal static class YamlLoader
{
    internal const int MaxNestingDepth = 64;
    internal const int MaxAliasExpansion = 100_000;
    internal const int MaxKeyEchoLength = 64;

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
| `MaxKeyEchoLength` | The longest key or alias text (64 characters) that a message echoes. |
| `CreateOptions(unmappedMembers)` | The options of every load: Core schema, the two limits, member handling. |
| `Load(text, singleDocument)` | Loads the first document; `null` for an empty or comment-only stream. |
| `Describe(exception)` | The reason of a `YamlException`, then `(line L, column C)` counted from one. |
| `PositionOf(node)` | The start of a node as a line and a column counted from one. |
| `CheckEvents` | Private: the events pass (syntax, document count, aliases per document). |
| `CheckDuplicateKeys` / `CheckMapping` | Private: the iterative walk that refuses a repeated key. |

#### Algorithm

`Load(text, singleDocument)`:

1. A null `text` throws `ArgumentNullException`.
2. **Events pass** (`CheckEvents`). A SharpYaml `Parser` created with `Parser.CreateParser(reader, MaxNestingDepth)`
   reads the whole text as events; no tree is built, so the pass is cheap and the same nesting limit applies. Each
   `DocumentStart` clears the set of anchors (anchors belong to one document) and counts the document; the second
   document throws a `YamlException` at its start when `singleDocument` is true ("The configuration holds more than one
   YAML document"). Every node event with an anchor adds it to the set; an `AnchorAlias` whose name is not in the set
   throws `YamlException` at the alias ("Alias '*name' references an unknown anchor"). A syntax error anywhere in the
   text is the parser's own `YamlException`, so a defect in a later document fails the load.
3. **First document.** `YamlSerializer.Deserialize<YamlElement>(text, CreateOptions())` builds the tree of the first
   document with the nesting limit, the alias expansion limit, and the library's detection of a collection that
   contains itself. It reads only the first document, which is why step 2 reads the rest.
4. **Duplicate keys** (`CheckDuplicateKeys`). An explicit stack walks the tree (no recursion, and the tree is bounded by
   the alias expansion limit). For each mapping a set of ordinal key texts is kept; a plain or quoted scalar key that is
   already in the set throws `YamlException` at the second key ("Duplicate key name", the key cut to 64 characters
   followed by `...` when longer). A key that is not a scalar is never compared. Keys and values are pushed by
   enumeration only.
5. The root is returned. An empty or comment-only text returns `null`; a document that holds only a marker (`---`) is an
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
- **Duplicate keys are refused here.** The node tree loads a mapping with a repeated key and then throws
  `ArgumentException` for every keyed lookup of it, even of a missing key. Refusing it once, with the position of the
  second key, means every reader enumerates mappings and never looks a key up. Later documents of a multi-document file
  are checked for syntax only; the duplicate check covers the first document, which is the one that is used.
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
| A mapping repeats a scalar key | `YamlException` at the second key: `Duplicate key <key>`. |
| A second document when `singleDocument` is true | `YamlException` at the start of the second document. |
| `node` of `PositionOf`, or `exception` of `Describe`, is null | `ArgumentNullException`. |

#### Dependencies

- SharpYaml (OTS): `Parser.CreateParser`, the parsing events, `YamlSerializer.Deserialize<YamlElement>`,
  `YamlSerializerOptions`, `YamlElement`/`YamlValue`/`YamlMapping`/`YamlSequence`, `YamlException`, and `Mark`. See the
  SharpYaml OTS design.
- `System.Text.Json.Serialization.JsonUnmappedMemberHandling`, the option type of SharpYaml for an unmapped key.

#### Callers

- `FileAssertYamlAssert.Run`: the YAML file under test (`singleDocument: false`).
- `FileAssertConfigSchema.Validate`: the configuration document (`singleDocument: true`), and `FileAssertConfig.Parse`
  through `CreateOptions` for the strict typed deserialization.
- `Program.DescribeError` and `FileAssertYamlAssert.Run` use `Describe` to word a `YamlException`.
