### YamlLoader Verification

This document describes the unit-level verification design for the `YamlLoader` unit. It defines the test scenarios
and dependency usage for `Utilities/YamlLoader.cs`.

#### Verification Approach

`YamlLoader` is verified with unit tests defined in `YamlLoaderTests.cs`. The tests load YAML text from strings and
inspect the returned SharpYaml node tree or the `YamlException` that is thrown (SharpYaml is used directly, not mocked).
Documents that are hostile by size (very deep nesting, an alias fan-out, a very long key) are built in the test, so no
large file is committed. The callers are verified in their own unit tests (`FileAssertYamlAssert_Run_*`,
`FileAssertConfigSchema_Validate_*`, and `Program_DescribeError_*`), the behavior of the library that the loader relies
on is pinned in `Ots/SharpYamlTests.cs`, and the subsystem and system levels have their own tests.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No special hardware, peripherals, or
environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No scenario ends the test
process: every refused document is rejected by an exception, never by a stack overflow, and the alias bomb fails
promptly instead of expanding. A self-referencing alias is refused in every document, not only the first.

#### Dependencies

`YamlLoader` depends on SharpYaml, which is used directly, and on `MessageText` (escaping and bounding of the echoed
text), which is also used directly. No mocking is needed at this level.

#### Test Scenarios

##### YamlLoader_CreateOptions_FixedLimits_AreSixtyFourAndOneHundredThousand

**Scenario**: The constants and the options created by `CreateOptions` are read, with and without strict member
handling.

**Expected**: The nesting limit is 64, the alias expansion limit is 100,000, the schema is Core, and unmapped members
are skipped by default and refused when asked.

##### YamlLoader_Load_NullText_ThrowsArgumentNullException

**Scenario**: `Load` is called with a null text.

**Expected**: `ArgumentNullException`.

##### YamlLoader_Load_OrdinaryDocument_ReturnsNodeTree

**Scenario**: A mapping with a scalar and a sequence of two items is loaded.

**Expected**: A `YamlMapping` of two keys whose second value is a sequence of two items.

##### YamlLoader_Load_NestingAtLimit_Loads

**Scenario**: A document nested exactly 64 levels, as flow sequences and as block mappings.

**Expected**: Both load.

**Boundary / error path**: This is the largest depth that loads; the next scenario is the first that fails.

##### YamlLoader_Load_NestingBeyondLimit_ThrowsYamlException

**Scenario**: A document nested 65 levels (flow and block) and one nested 100,000 levels.

**Expected**: A `YamlException` whose reason names `maximum nesting depth of 64`; the flow failure is at line 1,
column 65. The process survives (no stack overflow).

##### YamlLoader_Load_AliasExpansionBomb_ThrowsYamlException

**Scenario**: A document of several levels, each a flow sequence of aliases of the level below, whose expansion is
far beyond the bound.

**Expected**: A `YamlException` whose reason names the bound of `100,000`, without expanding the document.

##### YamlLoader_Load_AliasExpansionBeyondLimit_ReasonDoesNotNameSerializerOptions

**Scenario**: The same kind of alias bomb is loaded, and the failure is read with `Reason` and with `Describe`.

**Expected**: The reason is exactly `The aliases of the document expand to more than 100,000 nodes` and contains neither
`YamlSerializerOptions` nor `MaxAliasExpansion`; `Describe` starts with that text followed by `(line`.

##### YamlLoader_Load_AliasExpansionBelowBound_Loads

**Scenario**: A small document of aliases of aliases that expands to far fewer nodes than the bound.

**Expected**: The document loads.

##### YamlLoader_Load_SelfReferencingAlias_ThrowsYamlException

**Scenario**: A sequence and a mapping that contain an alias of themselves, in the first document.

**Expected**: A `YamlException` for each.

##### YamlLoader_Load_SelfReferencingAliasInLaterDocument_ThrowsYamlException

**Scenario**: A theory of three streams whose first document is valid and whose second document holds a sequence, a flow
mapping, and a nested block mapping that contain an alias of themselves.

**Expected**: A `YamlException` whose reason starts with `Alias '*` and ends with
`refers to the collection that contains it`, and whose description ends with the position of the alias counted from one
(line 3, column 5; line 3, column 8; line 5, column 10).

**Boundary / error path**: The deserializer reads only the first document, so this is the case that the events pass
alone refuses.

##### YamlLoader_Load_AnchorShadowedByInnerScalar_IsNotSelfReference

**Scenario**: `&a [&a x, *a]`, a sequence whose anchor name is defined again by an inner scalar before the alias.

**Expected**: The document loads with two items: the alias names the scalar, the latest definition.

##### YamlLoader_Load_AliasOfClosedCollection_IsNotSelfReference

**Scenario**: `[&a [1], [*a], {k: *a}]`, aliases of a collection that has ended, inside other collections.

**Expected**: The document loads with three items.

##### YamlLoader_Load_UnknownAndForwardAlias_ThrowsYamlException

**Scenario**: Six documents with an alias whose anchor is undefined or defined later: as a block key, a flow key, an
explicit key, a value, a sequence item, and an alias of a name that never appears.

**Expected**: A `YamlException` for each.

##### YamlLoader_Load_AliasNameEndingInColon_IsSyntaxError

**Scenario**: An alias name directly followed by a colon, which the YAML 1.2 reading takes as part of the alias name.

**Expected**: A `YamlException` (the mapping has no colon); the migration advice is to separate the colon from the alias
name with a space.

##### YamlLoader_Load_CollectionAliasKey_Loads

**Scenario**: A key that is an alias of an earlier sequence (`*a : 1`).

**Expected**: The document loads; no query can use such a key.

##### YamlLoader_Load_DuplicateKey_ThrowsYamlExceptionAtSecondKey

**Scenario**: A repeated key at the top level, nested, in a flow mapping, in a mapping inside a sequence, and as plain
then quoted.

**Expected**: A `YamlException` with the reason `Duplicate key a`, at the position of the second key counted from one.

##### YamlLoader_Load_DuplicateKeyInLaterDocument_ThrowsYamlException

**Scenario**: A valid first document followed by a second document whose top-level mapping repeats a key.

**Expected**: A `YamlException` with the reason `Duplicate key <key>`, at the position of the second occurrence in the
second document (a line after the document marker), although only the first document would be returned.

##### YamlLoader_Load_DuplicateKeyInNestedMappingOfLaterDocument_ThrowsYamlException

**Scenario**: A valid first document followed by a document with a nested mapping, inside a sequence, that repeats a
key.

**Expected**: A `YamlException` with the reason `Duplicate key <key>` at the second occurrence.

##### YamlLoader_Load_SameKeyInDifferentDocuments_Loads

**Scenario**: Two documents that each hold the key `a` once.

**Expected**: The text loads and returns the first document: a key that another document holds is not a repeat.

##### YamlLoader_Load_SameKeyInDifferentMappings_Loads

**Scenario**: A document in which the key `a` appears once in each of a mapping, a nested mapping, and two mappings that
are items of a sequence.

**Expected**: The document loads: a key that another mapping holds is not a repeat.

##### YamlLoader_Load_DistinctKeys_AreNotDuplicates

**Scenario**: The keys `1` and `01`, and two keys that are the same sequence.

**Expected**: The mapping loads with four entries; a text that differs is not a duplicate and a non-scalar key is never
compared.

##### YamlLoader_Load_AliasOfScalarAsKey_IsComparedByText

**Scenario**: A key that is an alias of an anchored scalar, followed by a plain key with the text of that scalar.

**Expected**: A `YamlException` with the reason `Duplicate key k` at the position of the second key.

##### YamlLoader_Load_RepeatedNullKey_ThrowsYamlException

**Scenario**: A theory of documents that write the key `~`, the key `null`, or a key with no text twice.

**Expected**: A `YamlException` whose reason starts with `Duplicate key`: a null key is compared by its text like any
other.

##### YamlLoader_Load_DifferentNullSpellingsAsKeys_AreNotDuplicates

**Scenario**: The keys `~` and `null` in one mapping.

**Expected**: The mapping loads with two entries.

##### YamlLoader_Load_LongDuplicateKey_MessageIsTruncated

**Scenario**: A key of 100,000 characters written twice.

**Expected**: The reason holds the first 80 characters of the key (`MessageText.MaxNameLength`) followed by `...`.

##### YamlLoader_Load_DuplicateKeyWithEscapedLineFeed_MessageIsEscaped

**Scenario**: A quoted key written twice whose text holds an escaped line feed and a forged second line of text.

**Expected**: The reason is one line: the line feed appears as the two characters `\n`, so the key cannot forge a line
of a message.

##### YamlLoader_Load_UnknownAliasWithLongName_MessageIsBounded

**Scenario**: An alias of an anchor that is not defined, whose name is 100,000 characters long.

**Expected**: The reason holds at most the first 80 characters of the alias name followed by `...`.

##### YamlLoader_Load_MultipleDocuments_ReturnsFirst

**Scenario**: Two documents with more than one allowed.

**Expected**: The first document's mapping is returned.

##### YamlLoader_Load_SingleDocumentRequired_ThrowsAtSecondDocumentStart

**Scenario**: Two documents with only one allowed.

**Expected**: `The configuration holds more than one YAML document (line 3, column 1)`.

##### YamlLoader_Load_MalformedLaterDocument_ThrowsYamlException

**Scenario**: A valid first document followed by a document with an unclosed flow sequence.

**Expected**: A `YamlException`, although only the first document would be returned.

##### YamlLoader_Load_UndefinedAliasInLaterDocument_ThrowsYamlException

**Scenario**: An anchor in the first document and an alias of it in the second (anchors belong to one document).

**Expected**: A `YamlException`.

##### YamlLoader_Load_EmptyAndCommentOnly_ReturnNull

**Scenario**: An empty text, a comment, and blank lines.

**Expected**: `null`.

##### YamlLoader_Load_DocumentMarkerOnly_ReturnsEmptyScalar

**Scenario**: The text `---`.

**Expected**: An empty scalar.

##### YamlLoader_Load_ControlCharacters_ThrowsYamlException

**Scenario**: Documents with a NUL character and with another control character.

**Expected**: A `YamlException` for each.

##### YamlLoader_PositionOf_ScalarMappingSequence_IsOneBased

**Scenario**: The position of a mapping, a key, a scalar value, and a sequence of a small document is read.

**Expected**: The positions are (1, 1), (1, 1), (1, 7), and (3, 3): counted from one.

##### YamlLoader_PositionOf_NullNode_ThrowsArgumentNullException

**Scenario**: `PositionOf` is called with a null node.

**Expected**: `ArgumentNullException`.

##### YamlLoader_Describe_ReasonAndPosition_FormatsLineAndColumn

**Scenario**: A failure with a start mark at zero-based line 2, column 4, a failure built from a message only, and a
null failure.

**Expected**: `Something is wrong (line 3, column 5)`, `Only a message (line 1, column 1)`, and an
`ArgumentNullException`.

##### YamlLoader_Describe_ReasonWithControlCharacters_IsEscaped

**Scenario**: A failure built from a message that holds a line feed and a NUL character, with a start mark.

**Expected**: The returned text is one line: the characters appear as `\n` and `\u0000`, followed by the position.
