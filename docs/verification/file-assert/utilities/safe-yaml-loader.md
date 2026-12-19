### SafeYamlLoader Verification

This document describes the unit-level verification design for the `SafeYamlLoader` unit. It defines the test scenarios,
dependency usage, and requirement coverage for `Utilities/SafeYamlLoader.cs`.

#### Verification Approach

`SafeYamlLoader` is verified with unit tests defined in `SafeYamlLoaderTests.cs`. The tests load YAML text from a
`StringReader` into a real `YamlStream` (YamlDotNet is used directly, not mocked). The two callers are verified in their
own unit tests (`FileAssertYamlAssert_Run_ForwardAliasKey_FailsFileCleanly`,
`FileAssertYamlAssert_Run_CollectionAliasKey_FailsFileCleanly`, and
`FileAssertConfigSchema_Validate_ForwardAliasKey_ThrowsYamlException`), and the subsystem and system levels have
their own tests.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No special hardware, peripherals, or
environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No scenario ends the test
process: the refused documents are rejected by an exception, never by a stack overflow.

#### Dependencies

`SafeYamlLoader` depends on YamlDotNet, which is used directly. No mocking is needed at this level.

#### Test Scenarios

##### SafeYamlLoader_Load_ForwardAliasKey_ThrowsYamlException

**Scenario**: Four documents, each with a mapping key that is an alias of an anchor defined later (block and flow
mappings, an explicit key, and an anchored mapping value) are loaded.

**Expected**: `YamlException` whose message names the alias `'*b'`.

**Boundary / error path**: The smallest document found by the fuzzer is among them.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_CollectionAliasInKey_ThrowsYamlException

**Scenario**: Six documents with an alias inside a key that refers to a collection: an alias key of a sequence and of a
mapping, a mapping that contains itself and is then used as a key, an alias of the enclosing mapping, an alias nested
in a collection key, and the smallest document found by the fuzzer (a mapping with null keys that contains itself).

**Expected**: `YamlException` for each: the documents that make YamlDotNet hash a collection that contains itself are
refused instead of overflowing the stack.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_BackwardAliasKey_Loads

**Scenario**: A document uses an alias key whose anchor is defined earlier on a scalar.

**Expected**: The document loads and the mapping holds all three entries.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_ScalarAliasInCollectionKey_Loads

**Scenario**: A document uses an alias of an earlier scalar inside a key that is a sequence.

**Expected**: The document loads.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_AnchorRedefinedOnCollection_IsNotAScalar

**Scenario**: An anchor is defined on a scalar, defined again on a sequence, and then used as a key alias.

**Expected**: `YamlException`: the latest definition decides.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_AliasValue_Loads

**Scenario**: Documents use an alias as a mapping value or a sequence item, one of them before its anchor.

**Expected**: Each document loads.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_AnchorFromPreviousDocument_IsNotDefined

**Scenario**: The first document of a stream defines an anchor and the second uses it as an alias key.

**Expected**: `YamlException`: an anchor does not carry over to the next document.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_InvalidYaml_ThrowsYamlException

**Scenario**: A document with a syntax error is loaded.

**Expected**: The parser's own `YamlException` passes through the guard.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.

##### SafeYamlLoader_Load_NullArguments_ThrowsArgumentNullException

**Scenario**: `Load` is called with a null stream and with a null reader.

**Expected**: `ArgumentNullException` each time.

**Requirement coverage**: `FileAssert-SafeYamlLoader-AliasInKey`.
