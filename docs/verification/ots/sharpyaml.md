## SharpYaml Verification

This document provides the verification evidence for the `SharpYaml` OTS software item. Requirements for this OTS
item are defined in the SharpYaml OTS Software Requirements document.

### Required Functionality

SharpYaml parses the `.fileassert.yaml` configuration and the YAML documents under test. FileAssert requires a YAML 1.2
node tree with tags, styles, and positions, an event stream that reports every document, anchor, alias, and mapping
entry of a text without building a tree, nesting and alias expansion limits that fail a hostile document as an ordinary
error (the nesting limit in the event parser and in the deserializer), typed deserialization of the configuration with
the YAML 1.2 Core scalars, and the reading of the first document of a text.

### Verification Approach

The library has no self-validation mode. It is verified in two ways, and it is never mocked. First, FileAssert's own
tests run the real assertion pipeline and the real configuration load with the real library and check the outcome
(`FileAssertYamlAssert_Run_*`, `FileAssertConfig_Parse_*`). Second, a set of pin tests in the `Ots` folder of the test
project (`SharpYamlTests.cs`) call the public API of the library directly, with explicit options and never the unbounded
model loader, to record the behaviors that FileAssert depends on and the pipeline cannot show on its own: the fixed
limits of the deserializer and of the event parser, the events that the alias and repeated-key checks read, the places
where the library is lenient and FileAssert guards itself (a repeated key, an unknown alias, a tag it does not know, a
malformed later document, an invalid byte in a stream), and the YAML 1.2 scalar rules. The nesting inputs are modest
(one level past the limit): they prove that the limit refuses and are not stress inputs. A SharpYaml upgrade that
changes one of those behaviors fails the pin tests first.

The package-identity test (`SharpYaml_Assembly_IsTheSharpYamlPackage`) is identity evidence, not evidence for a
requirement: it checks that the assembly is the SharpYaml package and names no version, verifies no behavior of the
library, and is linked to no requirement. A version update is judged by the behavior tests, the fuzz campaigns of the
`yaml` and `config` targets, and the review of the OTS documents and the SBOM license conclusion. The tests run on every
operating system and .NET version in the CI matrix, and their TRX results are consumed by ReqStream.

### Test Environment

The standard `dotnet test` runner on the supported .NET runtimes (net10.0, net11.0); no additional environment setup
is required.

### Acceptance Criteria

- The named tests pass on every operating system and .NET version in the CI matrix.
- The requirements `FileAssert-OTS-SharpYaml-DocumentModel`, `FileAssert-OTS-SharpYaml-NodePositions`,
  `FileAssert-OTS-SharpYaml-RepeatedKeys`, `FileAssert-OTS-SharpYaml-ParseErrors`,
  `FileAssert-OTS-SharpYaml-Yaml12Text`, `FileAssert-OTS-SharpYaml-Limits`,
  `FileAssert-OTS-SharpYaml-AliasExpansionLimit`, `FileAssert-OTS-SharpYaml-TypedDeserialization`,
  `FileAssert-OTS-SharpYaml-EventStream`, `FileAssert-OTS-SharpYaml-FirstDocument`, and
  `FileAssert-OTS-SharpYaml-StrictStreamDecoding` are linked to their named tests in the ReqStream trace matrix.

### Test Scenarios

#### SharpYaml_Assembly_IsTheSharpYamlPackage

**Scenario**: The name and the informational version of the SharpYaml assembly are read.

**Expected**: The assembly is named `SharpYaml` and has a version stamp. No version is named.

**Requirement coverage**: none (identity evidence; see the verification approach).

#### SharpYaml_Deserialize_NodeTree_HasScalarSequenceMappingAndZeroBasedMarks

**Scenario**: A small document is deserialized into the node tree.

**Expected**: The nodes are a mapping, a sequence, and scalars with their text; the key `tests` is at line 0, column 0
and the sequence at line 1, column 9: the marks count from zero.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-DocumentModel`, `FileAssert-OTS-SharpYaml-NodePositions`.

#### SharpYaml_Deserialize_TaggedNodeAndAliasNode_StartAtTagAndAtAnchor

**Scenario**: A document with a tagged scalar, an anchored scalar, an alias of it, and a tagged flow mapping is
deserialized.

**Expected**: The tagged scalar and the tagged mapping start at their tag (line 0, column 3 and line 3, column 3); the
node produced from the alias starts where its anchor does (line 1, column 3), not at the alias (line 2).

**Requirement coverage**: `FileAssert-OTS-SharpYaml-NodePositions`.

#### SharpYaml_Deserialize_KeyWithNoValue_IsEmptyPlainScalar

**Scenario**: A key written with no value, an empty quoted string, and a tilde are deserialized.

**Expected**: The bare key is an empty plain scalar, which differs from the empty quoted string by its style; the tilde
is the plain text `~`.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-DocumentModel`.

#### SharpYaml_Deserialize_CustomTag_IsAcceptedAndExposedOnTheNode

**Scenario**: Scalars and a mapping with `!custom`, `!!str`, and a verbatim tag, and one without a tag, are
deserialized.

**Expected**: The text loads and each tag is on the node as the parser resolved it, which is why the configuration walk
rejects unknown tags itself.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-DocumentModel`.

#### SharpYaml_Deserialize_MergeKey_IsAnOrdinaryKey

**Scenario**: A mapping with a merge key (`<<: *b`) and an anchor is deserialized.

**Expected**: The mapping has one key named `<<` that is not expanded.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-Yaml12Text`.

#### SharpYaml_Deserialize_YesNoOnOff_AreTextAndNotBooleans

**Scenario**: `yes`, `no`, `on`, and `off` are read as scalars of the node tree, and `yes` is read into a typed boolean
property.

**Expected**: In the tree they are text; typed, `yes` is a `YamlException` with a position.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-Yaml12Text`, `FileAssert-OTS-SharpYaml-TypedDeserialization`.

#### SharpYaml_YamlMapping_DuplicateKey_LoadsButLookupThrowsArgumentException

**Scenario**: A mapping with a repeated key is deserialized and then searched with `ContainsKey`, `TryGetValue`, and
the indexer, for a missing key and for the repeated key.

**Expected**: The mapping loads with all three entries; every keyed lookup throws `ArgumentException`, which is why
FileAssert refuses a repeated key itself and enumerates mappings.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-RepeatedKeys`.

#### SharpYaml_Deserialize_MalformedText_ThrowsYamlExceptionWithReasonAndPosition

**Scenario**: A document with an unclosed flow sequence is deserialized.

**Expected**: A `YamlException` whose reason names the flow sequence and whose start is line 2, column 0 (zero-based).

**Requirement coverage**: `FileAssert-OTS-SharpYaml-ParseErrors`.

#### SharpYaml_Parser_MalformedLaterDocument_ThrowsYamlException

**Scenario**: A valid first document followed by a second document with an unclosed flow sequence is read with the
event parser.

**Expected**: A `YamlException` with the reason and the position of the problem (line 3, column 0, zero-based), so the
event pass finds the defect that the deserializer never looks at.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-ParseErrors`.

#### SharpYaml_Parser_NestingBeyondLimit_ThrowsYamlException

**Scenario**: Documents nested 64 and 65 levels in flow form, and 65 levels in block form, are read with the event
parser created with the depth limit of 64.

**Expected**: 64 levels give 64 sequence events; 65 levels, in either form, fail with a `YamlException` that names the
limit. This is the refusal that production reaches first for a deeply nested file.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-Limits`.

#### SharpYaml_Parser_EventStream_ReportsDocumentsAnchorsAndAliases

**Scenario**: A text with an implicit first document (an anchored mapping, an anchored sequence that holds an alias, an
anchored scalar) and a second document that holds an alias is read with the event parser.

**Expected**: The events are, in order, a document start per document, the mapping and sequence start and end events,
the scalar text, the anchor on each node that has one, and the alias name.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-EventStream`.

#### SharpYaml_Parser_MappingKeysAndValues_AreDistinguishableByPosition

**Scenario**: A mapping with a repeated key and a sequence value is read with the event parser, with positions.

**Expected**: The entries arrive as a key and then its value in the order of the text (the sequence is one value); the
repeated key arrives twice; each document start, mapping start, sequence start, and scalar carries its zero-based start.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-EventStream`.

#### SharpYaml_Parser_UnknownAliasAndRepeatedKey_AreReportedAsEventsNotRefused

**Scenario**: A text whose alias names no anchor, and a mapping with a repeated key, are read with the event parser.

**Expected**: No exception; the alias and both entries of the repeated key are ordinary events, which is why FileAssert
checks aliases and repeated keys itself on the event stream.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-EventStream`.

#### SharpYaml_Deserialize_AliasFanOut_IsBoundedByMaxAliasExpansion

**Scenario**: A document whose aliases fan out (several levels, each multiplying the one below) is deserialized with the
alias expansion limit of 100,000.

**Expected**: A `YamlException` naming the bound, promptly.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-AliasExpansionLimit`.

#### SharpYaml_Deserialize_NestingBeyondSixtyFour_ThrowsYamlException

**Scenario**: Documents nested 64 and 65 levels are deserialized with the depth limit of 64.

**Expected**: 64 levels load; 65 levels fail with a `YamlException` that names the limit.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-Limits`.

#### SharpYaml_Deserialize_NestingOneHundredThousand_FailsWithoutStackOverflow

**Scenario**: A document nested far beyond the limit is deserialized.

**Expected**: A `YamlException`; the test process survives, which shows that the limit is the protection of the process.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-Limits`.

#### SharpYaml_Deserialize_TypedProperties_MapByNameAndReadCoreScalars

**Scenario**: A document is deserialized into a class whose properties carry `[JsonPropertyName]`: a boolean in three
spellings of `true`, a number with a leading zero, and a text.

**Expected**: Keys are mapped by the declared name, `true` in three spellings is a boolean, and `010` is 10.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-TypedDeserialization`.

#### SharpYaml_Deserialize_WrongTypeAndUnmappedKey_ThrowYamlException

**Scenario**: A value of the wrong type is deserialized, and a key that maps to no property is deserialized with the
unmapped member handling set to `Disallow`.

**Expected**: A `YamlException` with a position for each.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-TypedDeserialization`.

#### SharpYaml_Deserialize_MalformedSecondDocument_IsIgnored

**Scenario**: A valid first document followed by a malformed second document is deserialized.

**Expected**: The first document loads and the malformed one is not examined, which is why FileAssert parses the whole
text to events first.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-FirstDocument`.

#### SharpYaml_DeserializeStream_InvalidUtf8_ThrowsDecoderFallbackException

**Scenario**: The stream overload is called with the byte `0xFF`.

**Expected**: A `DecoderFallbackException`, which is why FileAssert decodes the bytes itself and passes text.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-StrictStreamDecoding`.

#### FileAssertYamlAssert_Run_SequenceCount_Matches_NoError

**Scenario**: FileAssert parses a YAML document with SharpYaml and asserts a sequence's element count, which matches the
constraint.

**Expected**: The test passes and the result appears in the TRX output.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-DocumentModel`.

#### FileAssertYamlAssert_Run_ScalarValue_CountsAsOne_NoError

**Scenario**: FileAssert parses a YAML document and treats a scalar value at a path as a single match.

**Expected**: The test passes and the result appears in the TRX output.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-DocumentModel`.

#### FileAssertYamlAssert_Run_MinMaxCount_WithinBounds_NoError

**Scenario**: FileAssert parses a YAML document and asserts a match count within min/max bounds.

**Expected**: The test passes and the result appears in the TRX output.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-DocumentModel`.

#### FileAssertYamlAssert_Run_InvalidFile_WritesError

**Scenario**: FileAssert attempts to parse a malformed YAML document; SharpYaml raises a parse error that FileAssert
reports.

**Expected**: The test passes and the result appears in the TRX output.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-ParseErrors`.

#### FileAssertYamlAssert_Run_ExcessiveNesting_FailsFileCleanly

**Scenario**: FileAssert checks a file nested far beyond the depth limit.

**Expected**: The file fails with the reason of the library; nothing is thrown to the caller.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-Limits`.

#### FileAssertYamlAssert_Run_AliasExpansionBomb_FailsFileCleanly

**Scenario**: FileAssert checks a file whose aliases expand beyond the bound.

**Expected**: The file fails with the reason of the library; nothing is thrown to the caller.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-AliasExpansionLimit`.

#### FileAssertConfig_Parse_BooleanSpelledYes_ThrowsFindingWithLocation, FileAssertConfig_Parse_BooleanTrueSpellings_AreAccepted, FileAssertConfig_LoadData_LeadingZeroInteger_IsDecimal, and FileAssertConfig_Parse_WrongTypeValue_ThrowsFindingWithLocation

**Scenario**: FileAssert deserializes configurations with `yes`, `TRUE`, `010`, and a word where a number is expected.

**Expected**: `yes` and the word are errors with a reason and a position; `true` in any spelling and `010` (as 10) load.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-TypedDeserialization`.

#### FileAssertYamlAssert_Run_MultiDocument_QueriesFirstDocumentOnly and FileAssertYamlAssert_Run_MalformedSecondDocument_FailsFile

**Scenario**: FileAssert checks a two-document file, and a file with a malformed second document.

**Expected**: Only the first document is queried; the malformed later document fails the file.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-FirstDocument`.

#### FileAssertYamlAssert_Run_InvalidUtf8Bytes_LoadsWithReplacementCharacters

**Scenario**: FileAssert checks a file with an invalid byte.

**Expected**: The invalid byte becomes U+FFFD and the file is checked.

**Requirement coverage**: `FileAssert-OTS-SharpYaml-StrictStreamDecoding`.
