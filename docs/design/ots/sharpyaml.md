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
| `YamlValue`, `YamlMapping`, `YamlSequence` | The nodes: text, tag, style, start mark; pairs and `Count` |
| `Parser.CreateParser(TextReader, int)` and events | Whole-text pass: documents, aliases, syntax, depth limit |
| `YamlSerializer.Deserialize<T>(string, options)` | Reads the configuration into the DTOs; unmapped keys refused |
| `[JsonPropertyName]` on DTO properties | The YAML key of each property (the schema of the file) |
| `YamlSerializerOptions` | `MaxDepth`, `MaxAliasExpansion`, `Schema`, `UnmappedMemberHandling` |
| `YamlException` (`Reason`, `Start`) and `Mark` | Every failure; the zero-based mark becomes a message position |

### Integration Pattern

SharpYaml is an exact-pin NuGet package reference of the main `DemaConsulting.FileAssert` project. All loading goes
through the `YamlLoader` unit; no other unit calls the library to read YAML text.

- **The node tree, not the model API.** Untrusted YAML is loaded only with `YamlSerializer.Deserialize<YamlElement>`.
  The model loader (`YamlStream`, `YamlNode`, `YamlDocument`) has no limit on alias expansion: a small
  document with nested aliases can exhaust time and memory, so it is never used.
- **Fixed limits, stated explicitly.** `MaxDepth` is 64 and `MaxAliasExpansion` is 100,000, set on every
  `YamlSerializerOptions` by `YamlLoader.CreateOptions`; the schema is `Core`. A fresh `YamlSerializerOptions` reports
  zero for both limits, which means "the default of the library", so the constants are stated rather than inherited.
  The depth is the only protection between a hostile document and a stack overflow, which ends the process and cannot
  be caught; a document nested 100,000 levels deep is refused as a `YamlException` ("The maximum nesting depth of 64
  has been exceeded"), and the same limit applies to the events pass.
- **Text only, no `Stream` overloads.** The stream overloads decode strictly and throw `DecoderFallbackException` for
  an invalid byte. FileAssert decodes the bytes itself through `InputLimits.OpenReader` (byte order mark detection, an
  invalid byte becomes U+FFFD, a size limit), then calls the library with a string. The configuration text is read with
  `File.ReadAllText`.
- **First document only.** `Deserialize` reads the first document and ignores the rest, even a malformed one, so
  `YamlLoader` reads the whole text as events first; a defect in any later document fails the load, and a
  configuration refuses a second document. The configuration reaches `Deserialize` only through
  `FileAssertConfig.LoadData`, after `FileAssertConfigSchema.Validate` has applied these rules; the typed
  deserializer is private to that class, so no entry point (including the fuzz harness) can bypass them.
- **Enumeration, never keyed lookup.** A mapping with a repeated key loads (its `Count` includes both), and every
  keyed lookup of it (`TryGetValue`, `ContainsKey`, the indexer), even of a missing key, throws `ArgumentException`.
  `YamlLoader` refuses a repeated key with its position; readers enumerate the key and value pairs.
- **Positions.** Marks count from zero. A node of a tagged scalar starts at its tag, and a node produced from an alias
  keeps the position of its anchor. `YamlLoader.PositionOf` and `YamlLoader.Describe` convert to the one-based
  position of every message.
- **Tags.** An unknown tag (`!custom`, a verbatim tag, `!!binary`) is accepted silently and exposed on the node. The
  configuration schema check rejects every tag except the seven of the YAML 1.2 Core schema; for a file under test a
  tag is data and does not change a count.
- **Typed configuration.** `FileAssertConfig.LoadData` (after the schema check) calls
  `YamlSerializer.Deserialize<FileAssertConfigData>` with
  `UnmappedMemberHandling.Disallow` (the second safety layer; the schema walk reports unknown keys first, with its own
  messages and suggestions). A value of the wrong type is a `YamlException` with a reason and a position: `yes` for a
  boolean is `Invalid boolean scalar 'yes'.`, because `yes`, `no`, `on`, and `off` are text in YAML 1.2; a leading zero
  does not make an integer octal (`010` is 10).
- **YAML 1.2 semantics.** The Core schema applies to the configuration and to the files under test: the changes from
  earlier releases (booleans, octal, tags, control characters, `*a:` read as an alias named `a:`, one document per
  configuration, duplicate keys) are listed in the user guide.

The package version is an exact pin in the project file because SharpYaml 3.x changes behavior between minor releases
(nesting limit, merge keys, flow indentation). Upgrading it is a deliberate change that requires, in the same change:
re-running the pin tests (`Ots/SharpYamlTests.cs`, whose `SharpYaml_Assembly_IsTheReviewedVersion` fails on the first
bump), re-running the `yaml` and `config` fuzz targets (see `fuzz/README.md`), reviewing the SBOM license conclusion in
the project file, and updating this design and the OTS requirements.
