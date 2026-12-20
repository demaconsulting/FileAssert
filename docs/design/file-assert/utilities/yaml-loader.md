### YamlLoader Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`YamlLoader` loads YAML text into the SharpYaml node tree (`YamlElement`) with fixed limits and its own validation
first, and refuses, as an ordinary `YamlException` with a position, every construct that cannot be loaded safely or
unambiguously: a document nested too deeply, a document whose aliases expand to too many nodes, an alias that cannot be
resolved, a collection that contains an alias of itself, a key that a mapping repeats in any document, a syntax error in
any document, and (when the caller asks) a second document.

FileAssert reads YAML that it does not control: the `.fileassert.yaml` configuration may be generated or damaged, and
the files under test are build outputs and downloaded packages. Two hazards end the run if the library is allowed to see
the document unbounded, so every load of untrusted YAML uses the options of this unit (`CreateOptions`) and, through
`Load`, passes its validation first:

- A document nested a few thousand levels deep overflows the stack, which ends the process and cannot be caught.
- A small document whose aliases fan out (alias expansion) exhausts memory and time. The model loader
  of SharpYaml (`YamlStream.Load`) has no limit on this expansion and is never used.

The configuration also makes one strict typed deserialization (`FileAssertConfig.LoadData`) and one bounded tag scan
(`FileAssertConfigSchema`); both use `CreateOptions` or the same nesting limit and run only after `Load` has accepted
the text.

#### Data Model

`YamlLoader` is an `internal static class`. It keeps no state between calls: everything below is local to one call of
`Load`.

| Member | Value or type | Meaning |
| :----- | :------------ | :------ |
| `MaxNestingDepth` | `const int` 64 | The fixed nesting limit: 64 levels of mappings and sequences. |
| `MaxAliasExpansion` | `const int` 100,000 | The fixed limit on the nodes that aliases expand to. |
| `KeyFrame` (private) | class | The state of one open mapping or sequence of the event stream. |
| `AnchorDefinition` (private) | class | The latest definition of an anchor name in the document. |

`KeyFrame` has `IsMapping`, `NextIsKey` (a mapping alternates key and value), `IsOpen` (it has started and not yet
ended), and `Keys` (the ordinal texts of the scalar keys seen so far; empty for a sequence). `AnchorDefinition` has
`Text` (the scalar text of an anchored scalar, otherwise null) and `Collection` (the `KeyFrame` of an anchored
collection, otherwise null).

Invariants of one events pass: the stack of `KeyFrame` has at most `MaxNestingDepth` entries (the parser enforces the
same limit); the anchor dictionary and the stack are cleared at every document start, because anchors belong to one
document; the key sets are bounded by the size of the text; no recursion is used.

A key or an alias name that a message echoes is escaped and cut to `MessageText.MaxNameLength` (80) characters by
`MessageText.Sanitize`; the reason that `Describe` returns is escaped and bounded by `MessageText.Sanitize` with its
default length.

#### Key Methods

##### Load

```csharp
internal static YamlElement? Load(string text, bool singleDocument)
```

- **Purpose**: load the first document of the text safely.
- **Algorithm**:
  1. A null `text` throws `ArgumentNullException`.
  2. `CheckEvents(text, singleDocument)` reads the whole text as events and validates it.
  3. `YamlSerializer.Deserialize<YamlElement>(text, CreateOptions())` builds the tree of the first document with the
     nesting limit, the alias expansion limit, and the library's own detection of a collection that contains itself. It
     reads only the first document, which is why step 2 reads the rest. A `YamlException` from it whose reason names the
     library option `MaxAliasExpansion` is rethrown with the same start and end marks and the reason
     `The aliases of the document expand to more than 100,000 nodes`, in the words of FileAssert; any other
     `YamlException` is not changed.
  4. The root is returned. An empty or comment-only text returns `null`; a document that holds only a marker (`---`)
     is an empty scalar.
- **Preconditions**: `text` is not null; `singleDocument` is true to refuse a stream of more than one document.
- **Postconditions**: the result is the root of the first document or null; every other outcome is a `YamlException`
  that carries the position of the problem (see *Error Handling*).

##### CheckEvents

```csharp
private static void CheckEvents(string text, bool singleDocument)
```

- **Purpose**: validate every document of the text without building a tree.
- **Algorithm**: a SharpYaml `Parser` created with `Parser.CreateParser(reader, MaxNestingDepth)` reads the text as
  events, so the same nesting limit applies and the pass is cheap. Each `DocumentStart` clears the anchors and the frame
  stack and counts the document; the second document throws a `YamlException` at its start when `singleDocument` is true
  (`The configuration holds more than one YAML document`). Every node event with an anchor records the anchor with its
  scalar text. An `AnchorAlias` goes to `CheckAlias`. Every event then goes to `TrackKeys`. A syntax error anywhere in
  the text is the parser's own `YamlException`, so a defect in a later document fails the load.
- **Preconditions**: `text` is not null.
- **Postconditions**: returns when every document is valid; otherwise throws `YamlException`.

##### CheckAlias

```csharp
private static void CheckAlias(Dictionary<string, AnchorDefinition> anchors, AnchorAlias alias)
```

- **Purpose**: refuse an alias that cannot be resolved or that names the collection that contains it.
- **Algorithm**: an alias whose name is not in the anchors of the document throws `YamlException` at the alias
  (`Alias '*name' references an unknown anchor`). An alias whose latest definition is a collection that is still open
  (`IsOpen`) is a self-reference and throws `YamlException` at the alias
  (`Alias '*name' refers to the collection that contains it`), in **every** document. The latest definition is the one
  that counts, so `&a [&a x, *a]`, whose inner anchor is a scalar, is not a self-reference, and an alias of a collection
  that has ended is not either. The name echoed is escaped and cut to 80 characters.
- **Preconditions**: the anchors of the current document; the alias event.
- **Postconditions**: returns, or throws `YamlException`.

##### TrackKeys, ReadNode, PushFrame, and CloseFrame

```csharp
private static void TrackKeys(Stack<KeyFrame> frames, Dictionary<string, AnchorDefinition> anchors, ParsingEvent? current)
private static void ReadNode(Stack<KeyFrame> frames, ParsingEvent node, string? scalarText)
```

- **Purpose**: find a scalar key that a mapping repeats.
- **Algorithm**: the stack holds one `KeyFrame` per open mapping or sequence. `MappingStart` and `SequenceStart` read
  the collection as a node of the enclosing collection (`ReadNode`) and then push a frame (`PushFrame`, which also links
  the collection to its anchor, so `CheckAlias` can tell that it is open); `MappingEnd` and `SequenceEnd` pop the frame
  and mark it closed (`CloseFrame`). Every node event (a scalar, an alias, or the start of a collection) is read as an
  item of the innermost open collection: in a mapping the items alternate key and value, and a scalar key whose text is
  already in the set of its mapping throws `YamlException` at that key (`Duplicate key name`, the key escaped and cut to
  80 characters, followed by `...` when longer). A key that is an alias of an anchored scalar is compared as that
  scalar. A key that is a collection is never compared. A new mapping has a new set, so a key that another mapping or
  another document also holds is not a repeat.
- **Preconditions**: the events arrive in document order.
- **Postconditions**: returns, or throws `YamlException`; the stack depth equals the number of open collections.

##### CreateOptions

```csharp
internal static YamlSerializerOptions CreateOptions(JsonUnmappedMemberHandling unmappedMembers = JsonUnmappedMemberHandling.Skip)
```

- **Purpose**: the options of every load.
- **Algorithm**: a new `YamlSerializerOptions` with `MaxDepth = MaxNestingDepth`,
  `MaxAliasExpansion = MaxAliasExpansion`, the Core schema (YAML 1.2), and the given handling of a key that maps to no
  member (the options are init-only, so the one setting that callers differ in is a parameter).
- **Preconditions**: none.
- **Postconditions**: a new instance on every call.

##### Describe

```csharp
internal static string Describe(YamlException exception)
```

- **Purpose**: word a YAML failure for a message.
- **Algorithm**: the reason (escaped and bounded by `MessageText.Sanitize`) followed by `(line L, column C)` with the
  one-based start of the failure; for a failure without a reason, the sanitized message alone, because the message of
  SharpYaml starts with its own zero-based position.
- **Preconditions**: `exception` is not null (`ArgumentNullException` otherwise).
- **Postconditions**: one line of text.

##### PositionOf

```csharp
internal static (int Line, int Column) PositionOf(YamlElement node)
```

- **Purpose**: the position where a node starts, as the user reads it.
- **Algorithm**: the start mark of the scalar, mapping start, or sequence start of the node, plus one for the line and
  the column; `(1, 1)` for a node of an unknown kind.
- **Preconditions**: `node` is not null (`ArgumentNullException` otherwise).
- **Postconditions**: both numbers count from one. A node produced from an alias keeps the position of the anchor it
  copies.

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
- **A self-referencing alias is refused by the events pass, in every document.** The deserializer refuses it for the
  first document only, with a message that tells the user to set a library option that a FileAssert user cannot set.
  Refusing it in the events pass, which runs first, gives the same behavior and the same message for every document; the
  message of the deserializer for the first document is therefore never seen.
- **The alias expansion reason is reworded.** The library names its own option
  (`YamlSerializerOptions.MaxAliasExpansion`), which implies that the limit is configurable. `Load` rethrows that one
  failure with the same marks and the reason `The aliases of the document expand to more than 100,000 nodes`.
- **Duplicate keys are refused here, in every document.** The node tree loads a mapping with a repeated key and then
  throws `ArgumentException` for every keyed lookup of it, even of a missing key. Refusing it once, with the position of
  the second key, means every reader enumerates mappings and never looks a key up. A mapping that repeats a key is not
  valid YAML, so the check covers every document, in the same pass that already parses every document, as a syntax
  error in a later document does. One mechanism (the events pass) does the check, so a document is not walked twice.
- **Keys are compared by their text.** Plain `true` and quoted `'true'` are distinct keys under the Core schema but
  repeat each other here; this is the documented choice, kept because it needs no knowledge of how a key was resolved.
  The alias expansion bound applies to the first document only, because later documents are parsed to events but never
  built, so no hazard results.
- **Echoed text is escaped and bounded.** A key or an alias name comes from the file and can be very long or contain an
  escaped control character, so a message echoes it only through `MessageText.Sanitize`. The reason of a
  `YamlException` can quote text of the input too, so `Describe` escapes its control characters.
- **Positions count from one.** SharpYaml counts lines and columns from zero and prefixes its messages with its own
  position; `Describe` and `PositionOf` convert in one place, so every position a user sees counts from one and an
  off-by-one is a single defect.
- **A `YamlException`.** Both callers already treat it as a document that is not valid YAML: the YAML asserter fails the
  file with the reason and position, and the configuration load reports the same text as a configuration error.
- **The single-document message names the configuration.** The only caller that passes `singleDocument: true` is the
  configuration check, and the text (`The configuration holds more than one YAML document`) is part of the guide, the
  requirements, and the tests, so the wording is kept for the configuration rather than made generic.

#### Error Handling

All failures are `YamlException` with the start mark of the problem, except a null argument.

| Scenario | Handling |
| :------- | :------- |
| `text` is null | `ArgumentNullException`. |
| The text is not valid YAML (or holds a control character) | The parser's `YamlException`, with the start mark. |
| Nesting beyond 64 levels | `YamlException`: "The maximum nesting depth of 64 has been exceeded." |
| Aliases expand beyond the bound | `YamlException`: "The aliases of the document expand to more than 100,000 nodes" |
| An alias names no earlier anchor | `YamlException` at the alias: "Alias '\*name' references an unknown anchor" |
| A collection contains its own alias | `YamlException` at the alias: "...refers to the collection that contains it" |
| A mapping repeats a scalar key, in any document | `YamlException` at the second key: `Duplicate key <key>`. |
| A second document when `singleDocument` is true | `YamlException` at the start of the second document. |
| `node` of `PositionOf`, or `exception` of `Describe`, is null | `ArgumentNullException`. |

An unknown anchor and a self-reference are refused in every document, not only the first. The second-document message is
"The configuration holds more than one YAML document" (see the last design decision).

#### Dependencies

- SharpYaml (OTS): `Parser.CreateParser`, the parsing events (`DocumentStart`, `Scalar`, `AnchorAlias`,
  `MappingStart`/`MappingEnd`, `SequenceStart`/`SequenceEnd`), `YamlSerializer.Deserialize<YamlElement>`,
  `YamlSerializerOptions`, `YamlElement`/`YamlValue`/`YamlMapping`/`YamlSequence`, `YamlException`, and `Mark`. See the
  SharpYaml OTS design.
- `MessageText` (escapes and bounds the key, alias name, and reason that a message echoes).
- `System.Text.Json.Serialization.JsonUnmappedMemberHandling`, the option type of SharpYaml for an unmapped key.

#### Callers

- `FileAssertYamlAssert.Run`: the YAML file under test (`singleDocument: false`), and `Describe` to word a
  `YamlException`.
- `FileAssertConfigSchema.Validate`: the configuration document (`singleDocument: true`), and
  `FileAssertConfig.LoadData` through `CreateOptions` for the strict typed deserialization, which it runs only after
  `Validate` has accepted the text.
- `Program.DescribeError` uses `Describe` to word a `YamlException` for the `Error:` line.
