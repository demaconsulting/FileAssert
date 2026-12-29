## SharpYaml OTS Design

SharpYaml is the YAML 1.2 parsing and deserialization library used by FileAssert.

### Purpose

SharpYaml is chosen to read the `.fileassert.yaml` configuration (as a node tree for the schema check and into the
Configuration DTOs) and to parse arbitrary YAML documents under test for the `yaml:` dot-notation path assertions. It
is a managed, dependency-free library for the supported runtimes with a YAML 1.2 Core schema, a bounded
deserializer, and a node tree whose nodes carry their positions, which removes the need for a hand-written parser.

### Classification

SharpYaml is produced by another project with its own release lifecycle and FileAssert does not change it. It is linked
into the tool and ships in its package, so it is classified as a runtime OTS software item.

### Features Used

| Feature | Usage in FileAssert |
| :--- | :--- |
| `YamlSerializer.Deserialize<YamlElement>(string, options)` | The node tree of the first document, within the limits |
| `YamlValue`, `YamlMapping`, `YamlSequence` | The nodes: text, tag, style, start mark; pairs; enumeration |
| `Parser.CreateParser(TextReader, int)` | Whole-text pass without a tree, with the depth limit |
| `DocumentStart`, `AnchorAlias`, `NodeEvent.Anchor`, `Scalar` | Events: documents, aliases, repeated keys |
| `MappingStart`/`MappingEnd`, `SequenceStart`/`SequenceEnd` | Events: the nesting that tells a key from a value |
| `YamlSerializer.Deserialize<T>(string, options)` | Reads the configuration into the DTOs; unmapped keys refused |
| `[JsonPropertyName]` on DTO properties | The YAML key of each property (the schema of the file) |
| `YamlSerializerOptions` | `MaxDepth`, `MaxAliasExpansion`, `Schema`, `UnmappedMemberHandling` |
| `YamlException` (`Reason`, `Start`) and `Mark` | Every failure; the zero-based mark becomes a message position |

### Integration Pattern

SharpYaml is a NuGet package reference of the main `DemaConsulting.FileAssert` project, at a plain (minimum) version.
Every YAML text that FileAssert reads (a file under test, and the configuration) is first loaded by the `YamlLoader`
unit, which applies the fixed limits and every safety rule. Every `YamlSerializerOptions` instance comes from
`YamlLoader.CreateOptions`, so no other unit states a limit of its own. Only two kinds of call reach the library:

- the node-tree loads and the events pass of `YamlLoader` (`Deserialize<YamlElement>` and `Parser.CreateParser`), for
  every file under test and for the schema check of the configuration; and
- one typed deserialization of the configuration into the Configuration DTOs
  (`YamlSerializer.Deserialize<FileAssertConfigData>` in `FileAssertConfig`), which uses `YamlLoader.CreateOptions` and
  is reached only after `YamlLoader.Load` (through the schema check) has accepted the same text.

The behaviors of the library that this design relies on are the following.

- **The node tree, not the model API.** Untrusted YAML is loaded as a node tree only with
  `YamlSerializer.Deserialize<YamlElement>`. The model loader (`YamlStream`, `YamlNode`, `YamlDocument`) has no limit on
  alias expansion, so it is never used. The one typed call above is not an untrusted entry point: it deserializes text
  that has already passed the limits and the rules of `YamlLoader`, with the same limits.
- **Fixed limits, stated explicitly.** `MaxDepth` is 64 and `MaxAliasExpansion` is 100,000, set on every
  `YamlSerializerOptions` by `YamlLoader.CreateOptions`; the schema is `Core`. A fresh `YamlSerializerOptions` reports
  zero for both limits, which means "the default of the library", so the constants are stated rather than inherited.
  The depth is the only protection between a hostile document and a stack overflow, which ends the process and cannot
  be caught. The nesting limit is held in two places: the event parser, which `YamlLoader` runs over the whole text
  first (`Parser.CreateParser(reader, 64)`), and the deserializer. For a deeply nested file the event parser is
  therefore the refusal that is reached first: a document nested beyond 64 levels is refused as a `YamlException`
  ("The maximum nesting depth of 64 has been exceeded"). The pin tests drive both with a modest input that is one level
  past the limit.
- **Text only, no `Stream` overloads.** The stream overloads decode strictly and throw `DecoderFallbackException` for
  an invalid byte. FileAssert decodes the bytes itself through `InputLimits.OpenReader` (byte order mark detection, an
  invalid byte becomes U+FFFD, a size limit), then calls the library with a string. The configuration text is read with
  `File.ReadAllText`.
- **First document only, and the event stream.** `Deserialize` reads the first document and ignores the rest, even a
  malformed one, and it checks the aliases of the first document only. `YamlLoader` therefore reads the whole text as
  events first, without building a tree: a `DocumentStart` event for each document (an implicit first document
  included), the `Anchor` of each node event, the name of each `AnchorAlias`, the start and end events of each mapping
  and sequence, and the text and the zero-based start of each scalar. The parser itself accepts an alias of an unknown
  anchor and a repeated key and reports them as ordinary events, so the checks are FileAssert's: a defect in any later
  document fails the load, and a configuration refuses a second document. The configuration reaches the typed
  deserializer only through `FileAssertConfig.LoadData`, after `FileAssertConfigSchema.Validate` has applied these
  rules; the typed deserializer is private to that class, so no entry point (including the fuzz harness) can bypass
  them.
- **Enumeration, never keyed lookup.** A mapping with a repeated key loads (its `Count` includes both), and every
  keyed lookup of it (`TryGetValue`, `ContainsKey`, the indexer), even of a missing key, throws `ArgumentException`.
  `YamlLoader` refuses a repeated key with its position; readers enumerate the key and value pairs.
- **Positions.** Marks count from zero. A node of a tagged scalar starts at its tag, and a node produced from an alias
  keeps the position of its anchor. `YamlLoader.PositionOf` and `YamlLoader.Describe` convert to the one-based
  position of every message.
- **Tags.** An unknown tag (`!custom`, a verbatim tag, `!!binary`) is accepted silently and exposed on the node. The
  configuration schema check rejects every tag except the seven of the YAML 1.2 Core schema, and a Core tag that does
  not match its value (`!!int abc`); for a file under test a tag is data and does not change a count.
- **Typed configuration.** Before the typed deserializer runs, the schema walk reads every `bool?`, `int?`, and `long?`
  key itself, as a plain Core value with no tag or the matching one, because the deserializer also reads quoted, tagged,
  hexadecimal, octal, and underscored values. `FileAssertConfig.LoadData` (after the schema check) calls
  `YamlSerializer.Deserialize<FileAssertConfigData>` with
  `UnmappedMemberHandling.Disallow` (the second safety layer; the schema walk reports unknown keys first, with its own
  messages and suggestions). A value of the wrong shape is a `YamlException` with a reason and a position; `yes` for a
  boolean never gets here, because `yes`, `no`, `on`, and `off` are text in YAML 1.2 and the walk refuses them at the
  value; a leading zero does not make an integer octal (`010` is 10).
- **YAML 1.2 semantics.** The Core schema applies to the configuration and to the files under test: the changes from
  earlier releases (booleans, octal, tags, control characters, `*a:` read as an alias named `a:`, one document per
  configuration, duplicate keys) are listed in the user guide.

The package version is a plain (minimum) version in the project file, kept current by Dependabot. SharpYaml 3.x changes
behavior between minor releases (nesting limit, merge keys, flow indentation), so an update is accepted on the evidence
and not on the version number: the pin tests in `Ots/SharpYamlTests.cs` (which fail when a behavior that FileAssert
relies on changes; `SharpYaml_Assembly_IsTheSharpYamlPackage` only checks the package identity), the `yaml` and `config`
fuzz targets (see `fuzz/README.md`), the SBOM license conclusion in the project file (its Declared guard ends it if the
declared license changes), and, when the update changes behavior, this design and the OTS requirements.
