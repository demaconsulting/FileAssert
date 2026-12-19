### YamlLoader Verification

This document describes the unit-level verification design for the `YamlLoader` unit. It defines the test scenarios,
dependency usage, and requirement coverage for `Utilities/YamlLoader.cs`.

#### Verification Approach

`YamlLoader` is verified with unit tests defined in `YamlLoaderTests.cs`. The tests load YAML text from strings and
inspect the returned SharpYaml node tree or the `YamlException` that is thrown (SharpYaml is used directly, not mocked).
Documents that are hostile by size (very deep nesting, an alias fan-out, a very long key) are built in the test, so no
large file is committed. The callers are verified in their own unit tests (`FileAssertYamlAssert_Run_*`,
`FileAssertConfigSchema_Validate_*`, and `FileAssertConfig_Parse_*`), the behavior of the library that the loader relies
on is pinned in `Ots/SharpYamlTests.cs`, and the subsystem and system levels have their own tests.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No special hardware, peripherals, or
environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No scenario ends the test
process: every refused document is rejected by an exception, never by a stack overflow, and the alias bomb fails
promptly instead of expanding.

#### Dependencies

`YamlLoader` depends on SharpYaml, which is used directly. No mocking is needed at this level.

#### Test Scenarios

##### YamlLoader_CreateOptions_FixedLimits_AreSixtyFourAndOneHundredThousand

**Scenario**: The constants and the options created by `CreateOptions` are read, with and without strict member
handling.

**Expected**: The nesting limit is 64, the alias expansion limit is 100,000, the schema is Core, and unmapped members
are skipped by default and refused when asked.

**Requirement coverage**: `FileAssert-YamlLoader-BoundedLoad`.

##### YamlLoader_Load_NullText_ThrowsArgumentNullException

**Scenario**: `Load` is called with a null text.

**Expected**: `ArgumentNullException`.

**Requirement coverage**: `FileAssert-YamlLoader-NullArguments`.

##### YamlLoader_Load_OrdinaryDocument_ReturnsNodeTree

**Scenario**: A mapping with a scalar and a sequence of two items is loaded.

**Expected**: A `YamlMapping` of two keys whose second value is a sequence of two items.

**Requirement coverage**: `FileAssert-YamlLoader-BoundedLoad`.

##### YamlLoader_Load_NestingAtLimit_Loads

**Scenario**: A document nested exactly 64 levels, as flow sequences and as block mappings.

**Expected**: Both load.

**Boundary / error path**: This is the largest depth that loads; the next scenario is the first that fails.

**Requirement coverage**: `FileAssert-YamlLoader-BoundedLoad`.

##### YamlLoader_Load_NestingBeyondLimit_ThrowsYamlException

**Scenario**: A document nested 65 levels (flow and block) and one nested 100,000 levels.

**Expected**: A `YamlException` whose reason names `maximum nesting depth of 64`; the flow failure is at line 1,
column 65. The process survives (no stack overflow).

**Requirement coverage**: `FileAssert-YamlLoader-BoundedLoad`.

##### YamlLoader_Load_AliasExpansionBomb_ThrowsYamlException

**Scenario**: A document of several levels, each a flow sequence of aliases of the level below, whose expansion is
far beyond the bound.

**Expected**: A `YamlException` whose reason names the bound of `100000`, without expanding the document.

**Requirement coverage**: `FileAssert-YamlLoader-BoundedLoad`.

##### YamlLoader_Load_AliasExpansionBelowBound_Loads

**Scenario**: A small document of aliases of aliases that expands to far fewer nodes than the bound.

**Expected**: The document loads.

**Requirement coverage**: `FileAssert-YamlLoader-BoundedLoad`.

##### YamlLoader_Load_SelfReferencingAlias_ThrowsYamlException

**Scenario**: A sequence and a mapping that contain an alias of themselves.

**Expected**: A `YamlException` for each.

**Requirement coverage**: `FileAssert-YamlLoader-AliasReferences`.

##### YamlLoader_Load_UnknownAndForwardAlias_ThrowsYamlException

**Scenario**: Six documents with an alias whose anchor is undefined or defined later: as a block key, a flow key, an
explicit key, a value, a sequence item, and an alias of a name that never appears.

**Expected**: A `YamlException` for each.

**Requirement coverage**: `FileAssert-YamlLoader-AliasReferences`.

##### YamlLoader_Load_AliasNameEndingInColon_IsSyntaxError

**Scenario**: An alias name directly followed by a colon, which the YAML 1.2 reading takes as part of the alias name.

**Expected**: A `YamlException` (the mapping has no colon); the migration advice is to separate the colon from the alias
name with a space.

**Requirement coverage**: `FileAssert-YamlLoader-AliasReferences`.

##### YamlLoader_Load_CollectionAliasKey_Loads

**Scenario**: A key that is an alias of an earlier sequence (`*a : 1`).

**Expected**: The document loads; no query can use such a key.

**Requirement coverage**: `FileAssert-YamlLoader-AliasReferences`.

##### YamlLoader_Load_DuplicateKey_ThrowsYamlExceptionAtSecondKey

**Scenario**: A repeated key at the top level, nested, in a flow mapping, in a mapping inside a sequence, and as plain
then quoted.

**Expected**: A `YamlException` with the reason `Duplicate key a`, at the position of the second key counted from one.

**Requirement coverage**: `FileAssert-YamlLoader-DuplicateKeys`.

##### YamlLoader_Load_DistinctKeys_AreNotDuplicates

**Scenario**: The keys `1` and `01`, and two keys that are the same sequence.

**Expected**: The mapping loads with four entries; a text that differs is not a duplicate and a non-scalar key is never
compared.

**Requirement coverage**: `FileAssert-YamlLoader-DuplicateKeys`.

##### YamlLoader_Load_LongDuplicateKey_MessageIsTruncated

**Scenario**: A key of 100,000 characters written twice.

**Expected**: The reason holds the first 64 characters of the key followed by `...`.

**Requirement coverage**: `FileAssert-YamlLoader-DuplicateKeys`.

##### YamlLoader_Load_MultipleDocuments_ReturnsFirst

**Scenario**: Two documents with more than one allowed.

**Expected**: The first document's mapping is returned.

**Requirement coverage**: `FileAssert-YamlLoader-DocumentHandling`.

##### YamlLoader_Load_SingleDocumentRequired_ThrowsAtSecondDocumentStart

**Scenario**: Two documents with only one allowed.

**Expected**: `The configuration holds more than one YAML document (line 3, column 1)`.

**Requirement coverage**: `FileAssert-YamlLoader-DocumentHandling`.

##### YamlLoader_Load_MalformedLaterDocument_ThrowsYamlException

**Scenario**: A valid first document followed by a document with an unclosed flow sequence.

**Expected**: A `YamlException`, although only the first document would be returned.

**Requirement coverage**: `FileAssert-YamlLoader-DocumentHandling`.

##### YamlLoader_Load_UndefinedAliasInLaterDocument_ThrowsYamlException

**Scenario**: An anchor in the first document and an alias of it in the second (anchors belong to one document).

**Expected**: A `YamlException`.

**Requirement coverage**: `FileAssert-YamlLoader-AliasReferences`, `FileAssert-YamlLoader-DocumentHandling`.

##### YamlLoader_Load_EmptyAndCommentOnly_ReturnNull

**Scenario**: An empty text, a comment, and blank lines.

**Expected**: `null`.

**Requirement coverage**: `FileAssert-YamlLoader-DocumentHandling`.

##### YamlLoader_Load_DocumentMarkerOnly_ReturnsEmptyScalar

**Scenario**: The text `---`.

**Expected**: An empty scalar.

**Requirement coverage**: `FileAssert-YamlLoader-DocumentHandling`.

##### YamlLoader_Load_ControlCharacters_ThrowsYamlException

**Scenario**: Documents with a NUL character and with another control character.

**Expected**: A `YamlException` for each.

**Requirement coverage**: `FileAssert-YamlLoader-BoundedLoad`.

##### YamlLoader_PositionOf_ScalarMappingSequence_IsOneBased

**Scenario**: The position of a mapping, a key, a scalar value, and a sequence of a small document is read.

**Expected**: The positions are (1, 1), (1, 1), (1, 7), and (3, 3): counted from one.

**Requirement coverage**: `FileAssert-YamlLoader-Positions`.

##### YamlLoader_PositionOf_NullNode_ThrowsArgumentNullException

**Scenario**: `PositionOf` is called with a null node.

**Expected**: `ArgumentNullException`.

**Requirement coverage**: `FileAssert-YamlLoader-NullArguments`.

##### YamlLoader_Describe_ReasonAndPosition_FormatsLineAndColumn

**Scenario**: A failure with a start mark at zero-based line 2, column 4, a failure built from a message only, and a
null failure.

**Expected**: `Something is wrong (line 3, column 5)`, `Only a message (line 1, column 1)`, and an
`ArgumentNullException`.

**Requirement coverage**: `FileAssert-YamlLoader-Positions`, `FileAssert-YamlLoader-NullArguments`.
