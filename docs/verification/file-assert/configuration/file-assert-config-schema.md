### FileAssertConfigSchema Verification

This document describes the unit-level verification design for the `FileAssertConfigSchema` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Configuration/FileAssertConfigSchema.cs`.

#### Verification Approach

`FileAssertConfigSchema` is verified with unit tests defined in `FileAssertConfigSchemaTests.cs`. The tests
pass YAML text directly to `Validate`, and plain strings to `Suggest` and `EditDistance`, and assert on the
thrown exception and its message. Nothing is mocked: the unit has no collaborators other than YamlDotNet.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No special hardware,
peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No test failures,
unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertConfigSchema.cs` meets the
project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| :--------- | :------------- |
| YamlDotNet | Used directly (not mocked) by the unit and by the tests that expect `YamlException`. |
| `FileAssertConfigData` | The data classes are read by reflection; a test checks that each property has an alias. |

#### Test Scenarios

##### FileAssertConfigSchema_Validate_UnknownKey_ThrowsWithPathLineAndColumn

**Scenario**: `Validate` is called with a file entry that has the misspelled key `szie`.

**Expected**: An `InvalidOperationException` with the message `Unknown key 'szie' in tests[0].files[0] (line 5,
column 9) - did you mean 'min-size'?`. This also shows that the issue's example maps to `min-size`.

##### FileAssertConfigSchema_Validate_UnknownKeyWithoutCloseMatch_ThrowsWithoutSuggestion

**Scenario**: `Validate` is called with the key `mincount`.

**Expected**: The message has the path and the position but no suggestion.

##### FileAssertConfigSchema_Validate_TopLevelUnknownKey_ThrowsAtTheTopLevel

**Scenario**: `Validate` is called with a valid `tests` list followed by the key `teests` on line 4.

**Expected**: `Unknown key 'teests' at the top level (line 4, column 1) - did you mean 'tests'?`.

##### FileAssertConfigSchema_Validate_UnknownKeyInEveryBlock_ReportsPath

**Scenario**: A theory with one row for every block of the schema: the file entry, `text`, `pdf` and its
`metadata`, `pages`, `text`, `version`, `conformance`, `signatures` (and its `count`), `attachments`,
`bookmarks`, and `form-fields` blocks, `xml`, `html`, `yaml`, `json`, `zip`, a second item of `zip.files`,
and a zip block nested in a zip block. Each row has the key `bogus` in that block.

**Expected**: The message names `bogus` and the full path of the block.

**Boundary / error path**: Nested zip blocks prove that the recursion follows the document to any depth.

##### FileAssertConfigSchema_Validate_UnknownKeyInTest_ReportsTestPath

**Scenario**: `Validate` is called with `tag` in a test entry.

**Expected**: The path is `tests[0]` and the suggestion is `tags`.

##### FileAssertConfigSchema_Validate_FirstUnknownKeyInDocumentOrder_Reported

**Scenario**: A document has two unknown keys in the first file entry and one in a second test.

**Expected**: Only the first key in document order is reported.

##### FileAssertConfigSchema_Validate_NonScalarKey_ThrowsUnknownKey

**Scenario**: A mapping uses a sequence as a key.

**Expected**: The error is an unknown key (`<non-scalar key>`).

##### FileAssertConfigSchema_Validate_ShapeMismatch_DoesNotThrow

**Scenario**: Values of the wrong shape (`tests: foo`, `files: foo`, a list of scalars for `files`, a list for
`pdf`), an empty document, a comment-only document, a list root, and a scalar root.

**Expected**: `Validate` does not throw; the deserializer owns those errors.

**Boundary / error path**: Shapes that the schema walk must not misreport.

##### FileAssertConfigSchema_Validate_InvalidYaml_ThrowsYamlException

**Scenario**: An unbalanced bracket, and a key that repeats within one mapping.

**Expected**: A `YamlException` from the parser.

##### FileAssertConfigSchema_Validate_NullText_ThrowsArgumentNullException

**Scenario**: `Validate` is called with `null`.

**Expected**: An `ArgumentNullException` is thrown.

##### FileAssertConfigSchema_Validate_AllKnownKeys_NoError

**Scenario**: `Validate` is called with a document that uses every key of the schema in its block.

**Expected**: Nothing is thrown, so the check never rejects a key that the format defines.

##### FileAssertConfigSchema_Validate_EveryDtoPropertyHasAlias

**Scenario**: The data classes of the configuration namespace are inspected for properties without a
`[YamlMember(Alias)]`.

**Expected**: None is found, so the reflection-derived schema cannot miss a key that a property reads.

##### FileAssertConfigSchema_Suggest_CloseFileKey_ReturnsKnownKey

**Scenario**: A theory with the keys of a file entry: `szie`, `size`, `txt`, `counts`, `patern`, `min-sise`,
`PATTERN`, `Pattern`, and `min_size`.

**Expected**: The suggestions are `min-size`, `min-size`, `text`, `count`, `pattern`, `min-size`, `pattern`,
`pattern`, and `min-size`.

##### FileAssertConfigSchema_Suggest_CloseKeyOfOtherLevel_ReturnsKnownKey

**Scenario**: `tag` among the keys of a test, `teests` among the top-level keys, and `contain` and `match` among
the keys of a text rule.

**Expected**: `tags`, `tests`, `contains`, and `matches`; `contains` wins over `does-not-contain` in tier 1.

##### FileAssertConfigSchema_Suggest_NoCloseKey_ReturnsNull

**Scenario**: `mincount`, `tag` (among file keys), `bogus`, a two-character key, and an empty key.

**Expected**: No suggestion.

##### FileAssertConfigSchema_Suggest_WholeKeyAndSegmentMatch_PrefersWholeKey

**Scenario**: The known keys include `max` and `max-size`, and the key is `max`.

**Expected**: `max`; a whole-key match is preferred to a segment match.

##### FileAssertConfigSchema_Suggest_Tie_ReturnsFirstDeclaredKey

**Scenario**: Two known keys are equally close.

**Expected**: The key declared first is suggested.

##### FileAssertConfigSchema_Suggest_NullArguments_ThrowArgumentNullException

**Scenario**: `Suggest` is called with a null key, and with null known keys.

**Expected**: An `ArgumentNullException` is thrown for each.

##### FileAssertConfigSchema_EditDistance_Pair_ReturnsDistance

**Scenario**: A theory of pairs: equal strings, an empty string, a substitution, a transposition, the
`kitten`/`sitting` pair, and `ca`/`abc`, each checked in both orders.

**Expected**: The expected distances (0, 3, 1, 1, 3, 3), which are symmetric.

##### FileAssertConfigSchema_EditDistance_NullArguments_ThrowArgumentNullException

**Scenario**: `EditDistance` is called with a null argument in each position.

**Expected**: An `ArgumentNullException` is thrown for each.
