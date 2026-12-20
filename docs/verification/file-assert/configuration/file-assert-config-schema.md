### FileAssertConfigSchema Verification

This document describes the unit-level verification design for the `FileAssertConfigSchema` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Configuration/FileAssertConfigSchema.cs`.

#### Verification Approach

`FileAssertConfigSchema` is verified with unit tests defined in `FileAssertConfigSchemaTests.cs`. The tests
pass YAML text directly to `Validate`, and plain strings to `Suggest` and `EditDistance`, and assert on the
thrown exception and its message. Nothing is mocked: the unit has no collaborators other than SharpYaml (through
`YamlLoader`). The
empty-section tests cover each way that YAML writes "nothing": a bare `key:`, `key: ~`, `key: null`, `Null`,
`NULL`, and `!!null x` (all reported), the quoted `""`, `''`, `"null"`, and `'~'` (values, not reported), and
`[]` and `{}` for lists and sections. The first tests of that group were written against the YAML library itself to
confirm how it represents each form (a plain scalar with the text `""`, `~`, or `null`, or a quoted scalar). The tag
tests cover a tag on a value, a mapping, a key, a list item, and a sequence, and the verbatim and non-core standard
forms; further tests cover a tag in a subtree of an unexpected shape, inside a complex (collection) key, at the bottom
of a deeply nested key and value, on an anchor that aliases repeat, and in a file with 50,000 tags. Hostile-input tests
(nesting, an alias bomb, a very long key or tag) are built in the test, so no large file is committed.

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
| SharpYaml | Used directly (not mocked) by the unit and by the tests that expect `YamlException`. |
| `YamlLoader` | Used directly (not mocked): the unit loads every text through it. |
| `FileAssertConfigData` | The data classes are read by reflection; a test checks that each property has a name. |

#### Test Scenarios

##### FileAssertConfigSchema_Validate_UnknownKey_ThrowsWithPathLineAndColumn

**Scenario**: `Validate` is called with a file entry that has the misspelled key `szie`.

**Expected**: An `InvalidOperationException` with the message `Unknown key 'szie' in tests[0].files[0] (line 5,
column 9) - did you mean 'min-size'?`. This also shows that the issue's example maps to `min-size`.

##### FileAssertConfigSchema_Validate_UnknownKeyWithoutCloseMatch_ThrowsWithHint

**Scenario**: `Validate` is called with the key `mincount`.

**Expected**: The message has the path and the position, no suggestion, and ends with ` - remove it or turn it into a
comment`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownKeyHint`.

##### FileAssertConfigSchema_Validate_UnknownKeyWithCloseMatch_HasSuggestionAndNoHint

**Scenario**: `Validate` is called with a file entry that has `szie` (close to `min-size`) and `description` (close to
no key of a file entry).

**Expected**: Two lines. The first ends with ` - did you mean 'min-size'?` and has no advice; the second ends with `

- remove it or turn it into a comment` and has no suggestion.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownKeyHint`.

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

##### FileAssertConfigSchema_Validate_EveryUnknownKey_ReportedInDocumentOrder

**Scenario**: A document has two unknown keys in the first file entry and one in a second test.

**Expected**: Three lines, in document order: `first` (line 5), `second` (line 6), and `third` in `tests[1]` (line 8).

##### FileAssertConfigSchema_Validate_MultipleUnknownKeys_AllReported

**Scenario**: A file entry has three unknown keys, `alpha`, `beta`, and `gamma`, on consecutive lines.

**Expected**: Three lines, each with its own path and position, in the order of the file.

##### FileAssertConfigSchema_Validate_EmptySection_ThrowsWithPathLineAndColumn

**Scenario**: A theory with one row for every section of the schema written with nothing in it: `text:`,
`text: []`, `text: ~`, `xml: []`, `html: []`, `yaml: []`, `json: []`, `json:`, `pdf:`, `pdf: {}`, and in `pdf`
the `metadata: []`, `text: []`, `pages: {}`, `version: {}`, `conformance: {}`, `signatures: {}`,
`signatures.count: {}`, `attachments: {}`, `bookmarks:`, and `form-fields: {}` sections, then `zip:`, `zip: {}`,
and a `zip: {}` nested in a zip entry.

**Expected**: The message is `Empty section '<key>' in <path> (line L, column C) - it would check nothing; add
a check or remove it`, with the path, line, and column of the key in every row.

**Boundary / error path**: Lists (`[]`), mappings (`{}`), and null spellings are all rejected for a section;
the nested rows prove that the path follows the document.

##### FileAssertConfigSchema_Validate_EmptyKey_ThrowsNoValue

**Scenario**: A theory with scalar keys written with no value or a null: `min-size:`, `max-size: ~`,
`count: null`, `min: Null`, `max: NULL`, `min-size: !!null x`, and in the nested blocks `tagged:`,
`password: ~`, `pages.min:`, `version.max:`, `signatures.valid:`, `metadata[].field:`, `text[].contains:`,
`xml[].query:`, and `xml[].min:`.

**Expected**: `Key '<key>' in <path> has no value (line L, column C) - give it a value or remove it`.

##### FileAssertConfigSchema_Validate_TestNameWithoutValue_ThrowsNoValue

**Scenario**: A test written as `- name:` with no value.

**Expected**: `Key 'name' in tests[0] has no value (line 2, column 5) - give it a value or remove it`.

##### FileAssertConfigSchema_Validate_EmptyItem_ThrowsWithPathAndLine

**Scenario**: A theory of list items that are null or `{}`: in `tests`, in `files`, in `text` (second item null,
first item `{}`), in `pdf.metadata`, in `xml` (`~`), and in `zip.files`.

**Expected**: The message starts with `Empty item in <path>[<i>] (line L, column ` and ends with `- add a check or
remove it`; the path ends in the index of the item.

##### FileAssertConfigSchema_Validate_NullTag_ThrowsEmptyItem

**Scenario**: A theory of null items in the `tags` list of a test, a list of plain strings: `[null]`, `[~]`,
`[Null]`, `[NULL]`, `[!!null x]`, `[a, ~]`, `[a, b, null]`, and the block forms with a bare `-` item.

**Expected**: The message starts with `Empty item in tests[0].tags[<i>] (line L, column ` and ends with `- give it
a value or remove it`.

**Boundary / error path**: A list of plain strings is not exempt, so a null tag never deserializes.

##### FileAssertConfigSchema_Validate_NullTagInSecondTest_ReportsSecondTestPath

**Scenario**: `Validate` is called with a valid first test and a second test with `tags: [~]`.

**Expected**: The message starts with `Empty item in tests[1].tags[0] (line 7, column `.

##### FileAssertConfigSchema_Validate_NullForEveryDtoProperty_ReportedOrExempt

**Scenario**: For every property of every data class, found by reflection over `FileAssertData.cs`, a one-line
document reaches the class through the shortest path of keys and writes `~` as the value of the property.

**Expected**: A scalar property (text, number, or flag) is reported as `Key '<alias>' ... has no value`; a section
and a list of sections as `Empty section '<alias>' ...`; only the `tests` and `files` container lists (also in
`zip`) and the list of strings (`tags`) are accepted. A property of any other type fails the test.

**Boundary / error path**: This is the guard that no scalar or section that can be null is missed, now or when a
key is added.

##### FileAssertConfigSchema_Validate_NullItemInEveryDtoList_ThrowsEmptyItem

**Scenario**: For every list property of every data class (`tests`, `files`, `text`, `xml`, `html`, `yaml`, `json`,
`metadata`, the `files` of `zip`, and `tags`), a one-line document writes `[~]` as its value.

**Expected**: Each is reported as `Empty item in <path>[0] (line L, column C)` with the advice `add a check or
remove it` for a list of sections and `give it a value or remove it` for the list of strings.

##### FileAssertConfigSchema_Validate_NullThroughAlias_ThrowsNoValue

**Scenario**: `Validate` is called with a document that anchors a null (`tags: &none ~`) and reads it through an
alias (`pattern: *none`).

**Expected**: The aliased null is a null scalar at the alias: `Key 'pattern' in tests[0].files[0] has no value
(line 5`.

##### FileAssertConfigSchema_Validate_EveryDtoPropertyTypeIsKnown

**Scenario**: The property types of all data classes are collected by reflection.

**Expected**: Each is a string, a nullable number or flag, a data class, or a list of strings or of data classes.
A new kind of property (a dictionary, a list of numbers) fails this test until the walk and its null tests cover
it.

##### FileAssertConfigSchema_Validate_ContainerAndTagLists_NotReported

**Scenario**: Documents with `tests:`, `tests: []`, a test with `files:` or `files: []`, `tags:` and `tags: []`,
and a zip block with `files:` and `files: []`.

**Expected**: The walk raises nothing for any of them, so the existing messages for an empty `tests` or `files`
list keep applying, and an absent or empty `tags` list, which holds no check, is allowed.

**Boundary / error path**: The exemption is the one place where the walk deliberately leaves an empty value
alone.

##### FileAssertConfigSchema_Validate_LegitimateQuotedValue_IsAccepted

**Scenario**: A theory with `contains: "null"`, `contains: '~'`, whitespace-only `contains`, `does-not-contain`,
`matches`, and `does-not-contain-regex` values, `pdf.password` as `""` and as `' '`, and whitespace-only `contains`
and `matches` of a `pdf.metadata[]` rule.

**Expected**: The walk raises nothing: a quoted spelling of null is a string, a whitespace-only text is something
to look for, and a blank password is the empty user password.

**Boundary / error path**: These are the documented blank values that stay valid.

##### FileAssertConfigSchema_Validate_BlankString_ThrowsEmptyValueWithLocation

**Scenario**: A theory with a quoted empty or blank string for each key that cannot be blank: the four text rule
keys (`""` and `''`, also as the second item of a list), `query` of `xml`, `html`, `yaml`, and `json` entries,
`field`, `contains`, and `matches` of a `pdf.metadata[]` rule, `contains` of a `pdf.text[]` rule, `pdf.version.max`,
`pdf.conformance.pdfa`, and `pattern` of a `zip.files[]` entry, also in a nested `zip`.

**Expected**: Exactly `Empty value for '<key>' in <path> (line L, column C) - give it a value or remove it`, with the
line and column of the key.

##### FileAssertConfigSchema_Validate_BlankNameOrPattern_ThrowsEmptyValueWithLocation

**Scenario**: A theory with `name: ""` and `name: '   '` of a test, `pattern: ""` and `pattern: '  '` of a file
entry, and an empty `pattern` in the second test.

**Expected**: `Empty value for 'name' in tests[0] (line 2, column 5) - ...` and `Empty value for 'pattern' in
tests[<n>].files[0] (line L, column 9) - ...`, each ending in `give it a value or remove it`.

##### FileAssertConfigSchema_Validate_BlankTag_ThrowsEmptyItem

**Scenario**: A theory with `tags: ['']`, `tags: [""]`, `tags: [a, ' ']`, and a block list whose second item is
`'  '`.

**Expected**: `Empty item in tests[0].tags[<i>] (line L, column C) - give it a value or remove it`, the message that
a null tag gets.

##### FileAssertConfigSchema_Validate_BlankForEveryStringProperty_ReportedOrExempt

**Scenario**: For every string property of every data class, found by reflection, a one-line document reaches the
class through the shortest path of keys and writes first `""` and then `"   "` as the value.

**Expected**: Each is reported as `Empty value for '<alias>' in <path> (line ` except the documented exemptions: the
empty string is accepted only for `pdf.password`, and the whitespace-only string for `pdf.password`, the four text
rule keys, and `contains` and `matches` of a `pdf.metadata[]` rule.

**Boundary / error path**: This is the guard that a new string property must decide its blank policy.

##### FileAssertConfigSchema_Validate_MixedProblems_AllReportedInDocumentOrder

**Scenario**: A theory with an unknown key before an empty section, an empty section before an unknown key, and
a key with no value before an empty section.

**Expected**: Both problems are reported, one line each, in document order, whichever kind comes first.

##### FileAssertConfigSchema_Validate_NonScalarKey_HasHint

**Scenario**: A mapping uses a sequence as a key.

**Expected**: The error is an unknown key (`<non-scalar key>`) that ends with the advice to remove it or turn it into a
comment, because no known key can be close to it.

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

**Scenario**: `Validate` is called with a document that uses every key of the schema in its block, including the
`description` of a test.

**Expected**: Nothing is thrown, so the check never rejects a key that the format defines, and `description` is a
known key of a test.

##### FileAssertConfigSchema_Validate_EveryDtoPropertyHasAlias

**Scenario**: The data classes of the configuration namespace are inspected for properties without a
`[JsonPropertyName]`.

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

##### FileAssertConfigSchema_Validate_ExcessiveNesting_ThrowsConfigurationError

**Scenario**: `Validate` is called with 100,000 nested flow sequences, far beyond the fixed nesting limit of 64 levels.

**Expected**: A `YamlException` whose reason holds `maximum nesting depth of 64` and whose position is line 1, column
65, as `Program.DescribeError` words it.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ExcessiveNesting`.

##### FileAssertConfigSchema_Validate_ZipNestedNineteenLevels_Loads

**Scenario**: `Validate` is called with a configuration whose file entry nests 19 `zip` blocks, each with a `files`
list and one entry. Each block costs 3 levels of the document on top of 5 for the file entry, so the document is 62
levels deep.

**Expected**: No exception: 19 nested `zip` blocks is the deepest configuration that fits the fixed limit of 64 levels.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ExcessiveNesting`.

##### FileAssertConfigSchema_Validate_ZipNestedTwentyLevels_ThrowsYamlException

**Scenario**: `Validate` is called with 20 nested `zip` blocks, a document of 65 levels.

**Expected**: A `YamlException` whose reason holds `maximum nesting depth of 64`.

**Boundary / error path**: One block more than the previous scenario; together they pin the arithmetic behind the nested
archive limit that the user guide states.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ExcessiveNesting`.

##### FileAssertConfigSchema_Validate_AliasExpansionBomb_ThrowsYamlException

**Scenario**: `Validate` is called with a configuration whose aliases fan out over six levels of nine.

**Expected**: A `YamlException` whose reason names the bound of 100,000 nodes, promptly.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-AliasExpansionBound`.

##### FileAssertConfigSchema_Validate_ForwardAliasKey_ThrowsYamlException

**Scenario**: `Validate` is called with a configuration whose mapping key is an alias of an anchor that is defined
later.

**Expected**: A `YamlException` (the alias cannot be resolved).

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-AliasExpansionBound`,
`FileAssert-YamlLoader-AliasReferences`.

##### FileAssertConfigSchema_Validate_UnknownTag_ThrowsWithPathLineAndColumn

**Scenario**: A theory with one row for each place a tag can be written: a scalar value, a mapping (a list item), a
top-level key, a tags list item, a verbatim tag, `!!binary`, `!!timestamp`, and a sequence.

**Expected**: An `InvalidOperationException` that starts with `Unknown tag '<tag>' in <path> (line L, column C)` and
ends with ` - remove the tag`; the position is that of the tag.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_CoreTags_AreAccepted

**Scenario**: A theory with `!!str`, `!!int`, `!!seq`, `!!bool`, and `!!map`, and `!!null` on a value.

**Expected**: No error, except that `!!null` still makes an empty value: `Key 'min-size' ... has no value`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_LongTag_MessageIsTruncated

**Scenario**: A verbatim tag of 100,000 characters.

**Expected**: The message holds the first 64 characters of the tag followed by `...` and is shorter than 200 characters.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_UnknownTagAndUnknownKey_ReportsBoth

**Scenario**: An unknown tag before an unknown key, and the reverse.

**Expected**: Both are reported, one line each, in the order of the file.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_UnknownKeyWithTaggedValue_ReportsKeyAndEveryTag

**Scenario**: A theory of an unknown key whose value is a tagged scalar, a tagged mapping, a nested structure with
tagged values at two depths (one in a list), and a mapping with a tagged key.

**Expected**: One line for the unknown key and one line for each tag below it, in the order of the file, with the path
`<path>.<key>...` and the position of each tag, and no other line.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_UnknownKeyWithUntaggedValue_ReportsOnlyTheKey

**Scenario**: An unknown key whose value holds an unknown key, an empty section, a blank string, and an empty list.

**Expected**: One line, for the unknown key only; no schema rule is applied below it.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_HugeKeyBelowUnknownKey_PathIsTruncated

**Scenario**: A tagged value below a key of 10,000 characters that is itself below an unknown key.

**Expected**: Two lines; the tag line names the first 64 characters of the long key followed by `...` in its path, and
the message is shorter than 400 characters.

**Boundary / error path**: A hostile key length.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_TagInMismatchedShape_IsReported

**Scenario**: A theory of one unsupported tag in a subtree whose shape the schema does not expect: a sequence inside the
`tags` list (`tags: [[!custom x]]`), a mapping in place of the `tags` list, a sequence in place of the `pattern` scalar
and of the test `name`, and a sequence of sequences in place of the `tests` list.

**Expected**: Exactly one `Unknown tag` line, with the path of the nested node (for example `tests[0].tags[0][0]`) and
the position of the tag; the shape error itself is left to the deserializer.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_TagInComplexKey_IsReported

**Scenario**: A theory of a tag inside a mapping key that is a collection (`? [!custom a]`, `? {k: !custom a}`), at the
top level and below a test, and a tag on the key collection itself (`? !custom [a]`).

**Expected**: The `Unknown key '<non-scalar key>'` line and the `Unknown tag` line, each once, the tag with the path
`<non-scalar key>[0]` (or `.k`) below the mapping path, and the position of the tag.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_DeeplyNestedKeyAndValue_ReportsTagsWithFullPath

**Scenario**: A complex key of 30 nested sequences and an unknown key whose value is 30 nested mappings, each with a tag
at the bottom.

**Expected**: One `Unknown tag` line for each, with the full path of every level (`<non-scalar key>[0][0]...` and
`bogus.n.n...`).

**Boundary / error path**: Deep nesting inside the limit of the loader.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_KeyNestedBeyondTheLimit_ThrowsYamlException

**Scenario**: A complex key nested one level beyond `YamlLoader.MaxNestingDepth`.

**Expected**: A `YamlException` from the loader, before the tag scan or the walk descends into it.

**Boundary / error path**: Nesting beyond the limit inside a key.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_TagOnAliasTarget_IsReportedOnce

**Scenario**: A tagged anchor that is repeated by an alias as a value, twice in a list, and as a mapping key.

**Expected**: One `Unknown tag` line, at the anchor.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_TagsEverywhere_EachReportedOnceInDocumentOrder

**Scenario**: A document with twelve tags: on known and unknown keys, values, list items, a mapping item, a nested list,
a flow mapping, a complex key, and an entry key.

**Expected**: The twelve tags, each once, in the order of their positions.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownTags`.

##### FileAssertConfigSchema_Validate_ManyTags_ListsFirstTwentyAndCountsTheRest

**Scenario**: An unknown key with a list of 50,000 tagged items.

**Expected**: 21 lines: the unknown key, 19 tags in order, and `... and 49981 more`, because the tag scan feeds the same
capped collector as the walk.

**Boundary / error path**: A huge number of findings from the tag scan.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ErrorCap`.

##### FileAssertConfigSchema_Validate_KeyFindingAndValueTag_ReportedInDocumentOrder

**Scenario**: A theory of `pdf:` with the value `!custom {}`, `!custom` (no value), and the same on the following line.

**Expected**: Two lines: the `Empty section 'pdf'` line (the key, which comes first in the file) and then the
`Unknown tag '!custom'` line at its own later position.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-AllErrors`.

##### FileAssertConfigSchema_Validate_BlankValueWithTag_ReportsValueBeforeTag

**Scenario**: `pattern: !custom ""` in a file entry.

**Expected**: The `Empty value for 'pattern'` line first (the key), then the `Unknown tag` line.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-AllErrors`.

##### FileAssertConfigSchema_Validate_KeyBeforeTagAtTheCap_ListsKeyAndCountsTag

**Scenario**: 19 unknown keys followed by `pdf: !custom {}`, which makes 21 findings; the walk finds the tag of `pdf`
before its empty-section finding (the tag scan runs first).

**Expected**: 21 lines: the 19 unknown keys, then `Empty section 'pdf'` as the 20th line (it comes first in the file),
and `... and 1 more` (the tag is the one that is counted, not the key).

**Boundary / error path**: The cap boundary with out-of-order discovery.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ErrorCap`.

##### FileAssertConfigSchema_Validate_ManyKeyAndTagPairs_ListsFirstTwentyInDocumentOrder

**Scenario**: Eleven file entries, each with `pdf: !custom {}` (22 findings).

**Expected**: 21 lines: ten pairs, each an `Empty section 'pdf'` line followed by its `Unknown tag` line, and
`... and 2 more`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ErrorCap`.

##### FileAssertConfigSchema_Validate_MergeKey_IsUnknownKey

**Scenario**: A configuration that uses a merge key (`<<: *b`) and an anchor.

**Expected**: The first key that is not known is reported as an unknown key; merge keys are not supported.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-UnknownKeys`.

##### FileAssertConfigSchema_Validate_UnknownKeyWithControlCharacters_IsEscapedInOneFinding

**Scenario**: A theory over a top-level key written as a double-quoted scalar with an escape for a line feed, a
carriage return, a tab, an escape character (`\u001B`), a right-to-left override (`\u202E`), a line separator
(`\u2028`), next to a valid test.

**Expected**: Exactly one finding,
`Unknown key '<key>' at the top level (line 1, column 1) - remove it or turn it into a comment`, with the key written as
escape sequences (`bad\nkey`, `esc\u001B-key`, ...); the finding holds no control character and the message is one line.

**Boundary / error path**: Every kind of character that `MessageText` escapes, as a key.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### FileAssertConfigSchema_Validate_UnknownKeyWithControlCharacterAndTaggedValue_PathIsEscaped

**Scenario**: The unknown key `"x\ny"` with the value `!custom 1`.

**Expected**: Two findings, each one line without a control character: the unknown key `x\ny`, and the unknown tag
`!custom` in the path `x\ny`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### FileAssertConfigSchema_Validate_UnknownKeyOfLineBreaks_EscapedTextIsBounded

**Scenario**: An unknown key made of 400 line feeds, written with escapes.

**Expected**: The finding shows the first 32 escapes (64 characters) and `...`: the escaped text is cut at the bound and
never inside an escape sequence.

**Boundary / error path**: The length bound applies to the escaped text, not to the key as written.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### FileAssertConfigSchema_Validate_TwentyFiveErrors_CarriesTwentyItemsAndCountOfRest

**Scenario**: A file entry with 25 unknown keys.

**Expected**: `Findings` holds 20 items (`bogus1` first), `OmittedCount` is 5, `Lines` holds 21 lines ending with
`... and 5 more`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### ConfigurationFindingsException_Constructor_CarriesFindingsAndCount

**Scenario**: The exception is built with two findings and a count of three.

**Expected**: It is an `InvalidOperationException`; `Findings` holds the two items, `OmittedCount` is 3, `Lines` adds
`... and 3 more`, and `Message` joins the lines with the platform line break.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### ConfigurationFindingsException_Constructor_NothingOmitted_HasNoCountLine

**Scenario**: The exception is built with one finding and a count of zero.

**Expected**: `Lines` and `Message` hold the finding only.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### ConfigurationFindingsException_Constructor_ItemWithControlCharacters_IsEscaped

**Scenario**: The exception is built with one item that holds a line feed, an escape character, and a right-to-left
override.

**Expected**: The item and the message are one line, with the characters written as `\n`, `\u001B`, and `\u202E`.

**Boundary / error path**: The one-line invariant holds for any caller of the constructor.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### ConfigurationFindingsException_Constructor_InvalidArguments_Throws

**Scenario**: The exception is built with no list of findings, and with a negative count.

**Expected**: `ArgumentNullException` and `ArgumentOutOfRangeException`.

**Boundary / error path**: Invalid arguments of the carrier.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-EscapedFindings`.

##### FileAssertConfigSchema_Validate_MultipleDocuments_ThrowsAtSecondDocument

**Scenario**: A configuration with a second document after `---`.

**Expected**: `The configuration holds more than one YAML document (line 2, column 1)`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-SingleDocument`.

##### FileAssertConfigSchema_Validate_DuplicateKey_ThrowsWithPosition

**Scenario**: A mapping of the configuration that repeats a key.

**Expected**: `Duplicate key <key>` with the line and column of the second occurrence.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-DuplicateKeys`.

##### FileAssertConfigSchema_Suggest_KeyLongerThanCap_ReturnsNull

**Scenario**: `Suggest` is called with a key of one million characters.

**Expected**: It returns `null` at once, without allocating a table of that size.

##### FileAssertConfigSchema_Suggest_KeyAtCap_StillCompared

**Scenario**: `Suggest` is called with a key of exactly `MaxSuggestKeyLength` characters that is not near any
known key.

**Expected**: It returns `null` without throwing, showing that a key at the cap is still compared.

##### FileAssertConfigSchema_Validate_HugeUnknownKey_ReportsTruncatedKeyWithHint

**Scenario**: `Validate` is called with an explicit key of 200,000 characters that is not a known key.

**Expected**: An `InvalidOperationException` whose message starts with `Unknown key '` followed by the first 64
characters and `...`, has no suggestion, ends with the advice to remove it or turn it into a comment, and is shorter
than 250 characters.

##### FileAssertConfigSchema_Validate_TwentyFiveErrors_ReportsTwentyAndRemainder

**Scenario**: `Validate` is called with a file entry that has 25 unknown keys (`bogus1` to `bogus25`).

**Expected**: 21 lines: the first 20 findings in document order (`bogus1` first, `bogus20` last) and `... and 5 more`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ErrorCap`.

##### FileAssertConfigSchema_Validate_ExactlyTwentyErrors_NoRemainderLine

**Scenario**: `Validate` is called with exactly 20 unknown keys.

**Expected**: 20 lines, each an unknown key, and no `... and N more` line.

**Boundary / error path**: The cap boundary.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ErrorCap`.

##### FileAssertConfigSchema_Validate_TwentyOneErrors_ReportsOneMore

**Scenario**: `Validate` is called with 21 unknown keys.

**Expected**: 21 lines: 20 findings and `... and 1 more`.

**Boundary / error path**: The cap boundary.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ErrorCap`.

##### FileAssertConfigSchema_Validate_ManyErrors_ReportsFirstTwentyAndCount

**Scenario**: `Validate` is called with a file entry that has 50,000 unknown keys.

**Expected**: The message has 20 findings and `... and 49980 more`, which shows that the count of the findings that
are not listed is exact and that the message stays bounded. The test asserts the output only and states no time
budget, because a wall-clock limit would make it depend on the machine.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-ErrorCap`.

##### FileAssertConfigSchema_Validate_SyntaxErrorAfterSchemaProblem_ReportsOnlyTheYamlError

**Scenario**: `Validate` is called with an unknown key followed by a flow sequence that is never closed.

**Expected**: A `YamlException` (not an `InvalidOperationException`), so the syntax error is reported alone, because
the loader fails before the walk starts.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-AllErrors`.

##### FileAssertConfigSchema_Validate_SingleError_MessageHasNoSummaryLine

**Scenario**: `Validate` is called with one unknown key.

**Expected**: A message of exactly one line, with no `... and N more` line.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-AllErrors`.

##### FileAssertConfigSchema_Validate_TestDescription_IsAccepted

**Scenario**: `Validate` is called with a test whose `description` is a plain string, a double-quoted string, a
double-quoted string folded over two lines, a plain multi-line string, a `|` block scalar, and a `>` block scalar.

**Expected**: No exception is thrown for any form.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestDescription`.

##### FileAssertConfigSchema_Validate_DescriptionOnFileEntry_IsUnknownKey

**Scenario**: `Validate` is called with a `description` key inside a file entry.

**Expected**: An `InvalidOperationException` whose message starts with `Unknown key 'description' in
tests[0].files[0] (line 5, column 9)`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestDescription`.

##### FileAssertConfigSchema_Validate_BlankDescription_ThrowsEmptyValueWithLocation

**Scenario**: `Validate` is called with `description: ""` and with a description of only blanks on a test.

**Expected**: An `InvalidOperationException` with `Empty value for 'description' in tests[0] (line 3, column 5) - give
it a value or remove it`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestDescription`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestDescription`.

##### FileAssertConfigSchema_Validate_DescriptionWithoutValue_ThrowsNoValue

**Scenario**: `Validate` is called with `description:` and with `description: ~` on a test.

**Expected**: An `InvalidOperationException` with `Key 'description' in tests[0] has no value (line 3, column 5) - give
it a value or remove it`.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestDescription`.

##### FileAssertConfigSchema_Validate_TestNameWithLineBreakOrControl_ThrowsWithLocation

**Scenario**: A theory of test names that hold a line feed, a carriage return and line feed, a tab, a null character,
an escape character, the next-line character, the line and paragraph separators, a `|` block scalar of two lines, a `|`
and a `>` block scalar of one line (which keep their final line break), and a double-quoted string folded over several
lines with a blank line.

**Expected**: An `InvalidOperationException` whose message is exactly
`Test name in tests[0] (line 2, column 5) must be a single line without control characters`; the name is not echoed.

**Boundary / error path**: Every kind of control character and line break that YAML can write.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestName`.

##### FileAssertConfigSchema_Validate_SingleLineTestName_IsAccepted

**Scenario**: A theory of names written on one line: a plain string, a quoted string with punctuation and non-ASCII
letters, `|-` and `>-` block scalars (one line with no final line break, and folded to one line), and a name with a
no-break space.

**Expected**: No exception is thrown.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestName`.

##### FileAssertConfigSchema_Validate_TestNameWithLineBreak_ReportedWithOtherFindingsInOrder

**Scenario**: Two tests; the second has a name with a line feed and, after it, an unknown key.

**Expected**: Two lines: the name problem at `tests[1]` (line 5, column 5), then the unknown key at line 6.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestName`.

##### FileAssertConfigSchema_Validate_BlankNameWithLineBreak_ReportsEmptyValue_OtherStringsAreFree

**Scenario**: A name of only a line break (`"\n"`), and a test whose `description` is a two-line block scalar.

**Expected**: The blank name is reported as `Empty value for 'name'` (the blank rule comes first); the multi-line
description is accepted, so the single-line rule applies to the name only.

**Requirement coverage**: `FileAssert-FileAssertConfigSchema-TestName`.
