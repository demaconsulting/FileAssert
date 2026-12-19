## YamlDotNet OTS Design

YamlDotNet is the YAML parsing and deserialization library used by FileAssert.

### Purpose

YamlDotNet is chosen to deserialize the `.fileassert.yaml` configuration into the Configuration
DTOs and to parse arbitrary YAML documents under test for `yaml:` dot-notation path assertions. It
provides a mature, well-supported YAML 1.1/1.2 implementation for .NET, removing the need for a
hand-written parser.

### Features Used

- Object deserialization of YAML into strongly-typed DTOs via the deserializer with member aliasing,
  without `IgnoreUnmatchedProperties()`, so an unknown key is an error.
- Parsing of arbitrary YAML documents into a node graph for dot-notation path evaluation, and of the
  configuration file into a node graph whose key nodes carry their line and column, which the schema
  check (`FileAssertConfigSchema`) walks to report an unknown key, or a section, key, or list item written with
  nothing in it, with its path and position. The node graph keeps the difference between an absent key and a
  bare `key:`, which the deserializer maps to the same null.
- Detection of malformed YAML and of a key that repeats within a mapping, surfaced as parse exceptions that
  FileAssert converts into errors.

### Integration Pattern

YamlDotNet is referenced as a NuGet package by the main `DemaConsulting.FileAssert` project. The
Configuration subsystem constructs a deserializer to map YAML onto DTO types, and the YAML asserter
loads documents under test through the same library. Parse exceptions are caught at the asserter
boundary and reported through the context rather than propagating to the caller.

The YAML asserter reads each document through `InputLimits.OpenReader` (at most 16 MiB), so the parser never sees
more than the fixed limit. YamlDotNet bounds the nesting of a document itself and raises an
`InvalidOperationException` (not a `YamlException`) when it is exceeded; the asserter catches it and fails the file. A
regression test of a 100,000-level document pins this behavior against a library upgrade.

The fuzz campaign found more defects of the library that FileAssert contains (see the third-party findings of
`fuzz/README.md`): the parser throws `InvalidOperationException` for some malformed scalars, the node loader throws
`ArgumentException` for an alias after a NUL character in a plain scalar (the asserter fails the file for both), and
the node loader recurses without end, and so overflows the stack and ends the process, for an alias inside a mapping key
that refers to an anchor defined later or to a collection that contains itself. `SafeYamlLoader` refuses an alias
inside a mapping key unless it refers to an earlier scalar, before the node loader sees the document, in the asserter
and in the configuration check.
