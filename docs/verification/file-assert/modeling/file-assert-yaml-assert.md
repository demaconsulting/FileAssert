### FileAssertYamlAssert Verification

This document describes the unit-level verification design for the `FileAssertYamlAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertYamlAssert.cs`.

#### Verification Approach

`FileAssertYamlAssert` is verified with unit tests defined in `FileAssertYamlAssertTests.cs`. Tests
create temporary YAML files with controlled content and assert on path query results and count
constraints. SharpYaml is used through `YamlLoader` and is never mocked; hostile documents (nesting, an alias
bomb) are built in the test. Four of the tests (`SequenceCount_Matches`, `ScalarValue_CountsAsOne`,
`MinMaxCount_WithinBounds`, and `InvalidFile_WritesError`) are also the pipeline evidence of the SharpYaml OTS item.

Several requirements are grouping nodes (`Creation`, `NoMatchingQuery`, `SafeParsing`, `FirstDocument`, `DuplicateKeys`,
and `TagsAreData`); their children are the independently verifiable criteria, and the scenarios below name the child
that each one evidences. `QueryValidation` is a child of `Creation`. `NoQueries` and `MalformedQueryRejected` are
separate requirements that cover the other rejections of `Create`.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertYamlAssert.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| -------------------------- | ---------------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |
| `CapturingContext` | Private double that records every error for assertions on the text. |
| `FaultingFileContainer` | Private double whose `OpenEntry` throws a chosen exception or returns a `FaultingStream`. |
| `FaultingStream` | Private double stream that throws `InvalidDataException` on its first read. |
| `DirectoryFileContainer` | Used directly to open temporary YAML files as container entries. |
| Temporary file system | Real temporary files written to disk provide controlled YAML inputs. |

#### Test Scenarios

##### FileAssertYamlAssert_Create_ValidData_CreatesYamlAssert

**Scenario**: `FileAssertYamlAssert.Create` is called with valid data.

**Expected**: A non-null `FileAssertYamlAssert` instance is returned.

##### FileAssertYamlAssert_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertYamlAssert.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertYamlAssert_Create_EmptyQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertYamlAssert.Create` is called with data whose query is empty.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Empty query validation.

##### FileAssertYamlAssert_Create_TrailingDotQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertYamlAssert.Create` is called with a query that ends with a dot.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Malformed query validation.

##### FileAssertYamlAssert_Create_LeadingDotQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertYamlAssert.Create` is called with a query that starts with a dot.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Malformed query validation.

##### FileAssertYamlAssert_Create_ConsecutiveDotsQuery_ThrowsInvalidOperationException

**Scenario**: `FileAssertYamlAssert.Create` is called with a query containing consecutive dots.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Malformed query validation.

##### FileAssertYamlAssert_Create_QueryMinGreaterThanMax_ThrowsInvalidOperationException

**Scenario**: `FileAssertYamlAssert.Create` is called with a query whose `min` is 3 and whose `max` is 2.

**Expected**: An `InvalidOperationException` is thrown whose message is `YAML query '<query>' has min greater than
max`, naming the query.

**Boundary / error path**: No count can satisfy the constraints.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-QueryValidation`.

##### FileAssertYamlAssert_Run_InvalidFile_WritesError

**Scenario**: `FileAssertYamlAssert.Run` is called with a path that is not valid YAML.

**Expected**: An error is written to the context; exit code is non-zero.

**Boundary / error path**: Invalid YAML file error path.

##### FileAssertYamlAssert_Run_InvalidFile_RemainingAssertionsSkipped

**Scenario**: `FileAssertYamlAssert.Run` is called on a malformed YAML file while two queries
are configured.

**Expected**: Exactly one error is written (the parse failure); the configured query
assertions are not evaluated.

**Boundary / error path**: Parse-error short-circuit — remaining assertions skipped.

##### FileAssertYamlAssert_Run_SequenceCount_Matches_NoError

**Scenario**: `FileAssertYamlAssert.Run` is called with an exact count assertion and the path
query returns a sequence with exactly the expected number of items.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertYamlAssert_Run_SequenceCount_Mismatch_WritesError

**Scenario**: `FileAssertYamlAssert.Run` is called with an exact count assertion and the path
query returns a different count.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertYamlAssert_Run_MinMaxCount_WithinBounds_NoError

**Scenario**: `FileAssertYamlAssert.Run` is called with min/max count constraints and the result
count is within bounds.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertYamlAssert_Run_ScalarValue_CountsAsOne_NoError

**Scenario**: `FileAssertYamlAssert.Run` is called on a path that resolves to a scalar value;
a count of 1 is asserted.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertYamlAssert_Run_EmptyDocument_ReportsZeroCount

**Scenario**: `FileAssertYamlAssert.Run` is called with an empty YAML file (a stream with no
documents), once with a query that declares `min: 1`, once with a query that declares no constraint, and once with a
query that declares `count: 0`.

**Expected**: The query counts 0 in each case. The `min: 1` query writes an error (`returned 0 result(s) which is below
the minimum of 1`); the query with no constraint writes the `matched nothing` error, because the implicit minimum of
one applies; the `count: 0` query writes no error.

**Boundary / error path**: Empty YAML document edge case.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-NoDocumentCountsZero`.

##### FileAssertYamlAssert_Run_PathThroughSequence_CountsZero

**Scenario**: A document holds a mapping `app` with a key `servers` whose value is a sequence of mappings that each hold
a `name`. The queries `app.servers` (with `count: 2`) and `app.servers.name` (with `count: 0`) are evaluated.

**Expected**: `app.servers` counts the two items of the sequence; `app.servers.name` counts 0, because a sequence
reached
before the end of the path ends the match (there is no indexing and no fan-out), so neither query writes an error.

**Boundary / error path**: A path that passes through a sequence.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-QueryTraversal`.

##### FileAssertYamlAssert_Run_KeyContainingDot_CannotBeQueried

**Scenario**: A document holds only the key `a.b` with a scalar value. The query `a.b` is evaluated with `count: 0`.

**Expected**: The query counts 0 and no error is written: the path is split at every dot into `a` and `b`, so a key that
contains a dot cannot be addressed.

**Boundary / error path**: Documented limit of dot notation.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-QueryTraversal`.

##### FileAssertYamlAssert_Run_MinCount_BelowMinimum_WritesError

**Scenario**: `FileAssertYamlAssert.Run` is called with a minimum count constraint that is not
satisfied.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertYamlAssert_Run_MaxCount_ExceedsMaximum_WritesError

**Scenario**: `FileAssertYamlAssert.Run` is called with a maximum count constraint that is
exceeded.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertYamlAssert_Run_QueryWithoutConstraint_MatchesNothing_WritesError

**Scenario**: `FileAssertYamlAssert.Run` is called with a query for a missing path that declares none of `Count`, `Min`,
and `Max`, against a document that has no such path.

**Expected**: Exactly one error is written: `query '<query>' matched nothing` followed by `a query that declares
none of count, min, or max must match at least once`. This is the implicit minimum of one match.

##### FileAssertYamlAssert_Run_QueryWithoutConstraint_Matches_NoError

**Scenario**: `FileAssertYamlAssert.Run` is called with a query for a path that exists that declares no constraint.

**Expected**: No error is written to the context.

##### FileAssertYamlAssert_Run_CountZero_MatchesNothing_NoError

**Scenario**: `FileAssertYamlAssert.Run` is called with a query that matches nothing and declares `Count = 0`.

**Expected**: No error is written; a declared constraint replaces the implicit minimum.

##### FileAssertYamlAssert_Run_MinZero_MatchesNothing_NoError

**Scenario**: `FileAssertYamlAssert.Run` is called with a query that matches nothing and declares `Min = 0`.

**Expected**: No error is written; `min: 0` is the documented opt-out of the implicit minimum.

##### FileAssertYamlAssert_Run_MaxOnly_MatchesNothing_NoError

**Scenario**: `FileAssertYamlAssert.Run` is called with a query that matches nothing and declares only `Max = 5`.

**Expected**: No error is written; any declared constraint, including a lone maximum, replaces the default.

##### FileAssertYamlAssert_Create_QueryWithoutConstraint_CreatesYamlAssert

**Scenario**: `FileAssertYamlAssert.Create` is called with a valid path that declares none of `Count`, `Min`,
and `Max`.

**Expected**: An instance is created: a YAML query follows the same implicit minimum as the other query kinds.

##### FileAssertYamlAssert_Run_QueryWithoutConstraint_EmptyDocument_WritesError

**Scenario**: `FileAssertYamlAssert.Run` is called with a query that declares no constraint against an empty file.

**Expected**: The `matched nothing` error is written, because an empty document counts 0 matches.

**Boundary / error path**: No document at all against the implicit minimum.

##### FileAssertYamlAssert_Create_EmptyQueryList_ThrowsInvalidOperationException

**Scenario**: `FileAssertYamlAssert.Create` is called with an empty list of queries.

**Expected**: An `InvalidOperationException` with the message `YAML assertion must specify at least one query`.

**Boundary / error path**: A YAML block with no query would check nothing.

##### FileAssertYamlAssert_Run_ExcessiveNesting_FailsFileCleanly

**Scenario**: A file of 100,000 nested flow sequences is checked.

**Expected**: One error, `could not be parsed as a YAML document: ` followed by the reason
(`maximum nesting depth of 64`) and the position; nothing is thrown to the caller. The test also pins the fixed nesting
limit.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`, `FileAssert-OTS-SharpYaml-Limits`.

##### FileAssertYamlAssert_Run_AliasExpansionBomb_FailsFileCleanly

**Scenario**: A file whose nested flow sequences hold aliases of the level below, expanding far beyond the bound, is
checked.

**Expected**: One error that starts with `could not be parsed as a YAML document: ` and names the bound of `100000`.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`, `FileAssert-OTS-SharpYaml-Limits`.

##### FileAssertYamlAssert_Run_MalformedPlainScalar_FailsFileCleanly

**Scenario**: The five-character document `: [` newline `e`, reduced from an input found by fuzzing, is checked.

**Expected**: One error, `could not be parsed as a YAML document`.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`.

##### FileAssertYamlAssert_Run_AliasAfterNulInScalar_FailsFileCleanly

**Scenario**: A document with an alias after a NUL character in a plain scalar (found by fuzzing) is checked.

**Expected**: One error with a reason; the NUL character is not allowed in YAML 1.2.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`.

##### FileAssertYamlAssert_Run_ForwardAliasKey_FailsFileCleanly

**Scenario**: A theory of documents whose mapping key is an alias of an anchor defined later, in the block, flow, and
explicit-key forms (with the alias written `*b :`).

**Expected**: One error `could not be parsed as a YAML document` for each; nothing is thrown.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`.

##### FileAssertYamlAssert_Run_CollectionAliasKey_FailsFileCleanly

**Scenario**: Documents with an alias inside a key that refers to a collection that contains it.

**Expected**: One error `could not be parsed as a YAML document` for each.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`.

##### FileAssertYamlAssert_Run_CollectionAliasKeyThatLoads_IsQueriedWithoutCrash

**Scenario**: A document whose key is an alias of an earlier sequence (which SharpYaml loads) is queried.

**Expected**: No crash; the queries count as for any other document.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-KeysMatchedByText`.

##### FileAssertYamlAssert_Run_NulAndControlCharacters_FailFileCleanly

**Scenario**: Documents with a NUL character and with a C0 control character in a scalar.

**Expected**: One error each, `could not be parsed as a YAML document: ` and a reason.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`.

##### FileAssertYamlAssert_Run_MalformedTag_FailsFileCleanly

**Scenario**: The document `a: !! x`, a tag with no name.

**Expected**: One clean parse failure with a reason.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YamlFailureReported`.

##### FileAssertYamlAssert_Run_InvalidUtf8Bytes_LoadsWithReplacementCharacters

**Scenario**: The bytes `61 3A 20 FF 0A` (`a: ` and an invalid byte) are checked with a query for `a`.

**Expected**: No error: the byte becomes U+FFFD and the document is queried.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-TextDecoding`, `FileAssert-OTS-SharpYaml-FirstDocument`.

##### FileAssertYamlAssert_Run_Utf16Bom_IsDecoded

**Scenario**: A UTF-16 document with a byte order mark is checked.

**Expected**: No error: the byte order mark is honored.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-TextDecoding`.

##### FileAssertYamlAssert_Run_DuplicateKey_FailsFileCleanly

**Scenario**: A document with the key `a` written twice.

**Expected**: One error that ends with `could not be parsed as a YAML document: Duplicate key a (line 3, column 1)`.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-DuplicateKeys`.

##### FileAssertYamlAssert_Run_DuplicateKeyInLaterDocument_FailsFile

**Scenario**: A valid first document followed by a second document whose mapping repeats a key.

**Expected**: One error that starts with `could not be parsed as a YAML document: Duplicate key` and names the position
of the second occurrence in the second document; no query is evaluated, although only the first document would be
queried.

**Boundary / error path**: The repeated key is in a document that is not queried.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-DuplicateKeys`.

##### FileAssertYamlAssert_Run_DuplicateKeyWithEscapedLineFeed_ErrorIsOneLine

**Scenario**: A quoted key whose text holds an escaped line feed and carriage return, and a forged `ERROR:` text, is
written twice.

**Expected**: One error that holds no line feed or carriage return: both appear as `\n` and `\r`, so the text of a file
cannot forge a line of the log.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-DuplicateKeys`.

##### FileAssertYamlAssert_Run_NumericAndNullKeys_AreQueriedByText

**Scenario**: A document with the keys `1` and `null` and a nested numeric key, queried by `1`, `null`, and `x.2`.

**Expected**: Each query counts one match.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-KeysMatchedByText`.

##### FileAssertYamlAssert_Run_MultiDocument_QueriesFirstDocumentOnly

**Scenario**: A stream of two documents is queried for the key of the first and for the key of the second.

**Expected**: The first is found (count 1) and the second is not (count 0).

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-FirstDocument`, `FileAssert-OTS-SharpYaml-FirstDocument`.

##### FileAssertYamlAssert_Run_MalformedSecondDocument_FailsFile

**Scenario**: A valid first document followed by a malformed second document.

**Expected**: One error, `could not be parsed as a YAML document: ` and a reason.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-LaterDocumentMalformed`,
`FileAssert-OTS-SharpYaml-FirstDocument`.

##### FileAssertYamlAssert_Run_TagsAreData_CountLikeUntaggedNodes

**Scenario**: A tagged scalar, a custom-tagged mapping, a tagged sequence, and a tagged empty mapping are queried.

**Expected**: Each counts as it does without the tag (1, 1, 2, and 1), with no error.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-TagsAreData`.

##### FileAssertYamlAssert_Run_YesNoOnOff_AreStrings

**Scenario**: A document with the values `yes`, `no`, `on`, and `off` is queried for each key.

**Expected**: Each counts one scalar.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-YesNoOnOffAreText`.

##### FileAssertYamlAssert_Run_MergeKey_IsNotExpanded

**Scenario**: A mapping that uses a merge key (`<<: *b`) is queried for `d.<<` and for `d.x`.

**Expected**: `d.<<` counts 1 and `d.x` counts 0: the merge key is an ordinary key.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-MergeKeyNotExpanded`.

##### FileAssertYamlAssert_Run_CorruptEntryStream_FailsFileWithReason

**Scenario**: The entry stream throws an `InvalidDataException` on its first read.

**Expected**: One error, `File 'data' could not be parsed as a YAML document: A local file header is corrupt.`

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-ReadFailureReported`.

##### FileAssertYamlAssert_Run_ReadFailure_ReportsCouldNotBeRead

**Scenario**: A theory in which the stream of the container's entry throws an `IOException`, and then an
`UnauthorizedAccessException`, on its first read; the message holds an absolute path.

**Expected**: One error in each case, `File 'data' could not be read as a YAML document`, with no reason, no position,
and no text of the exception (so the path is not disclosed); nothing is thrown and no query is evaluated.

**Boundary / error path**: A read failure is not a parse failure.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-ReadFailureReported`.

##### FileAssertYamlAssert_Run_OverDocumentLimit_FailsFileNamingLimit

**Scenario**: A valid YAML document of more than 1,024 bytes is checked with the small limits (1 KiB of content).

**Expected**: One error, `File '<file>' could not be parsed as a YAML document: The YAML document exceeds the fixed
limit of 1,024 bytes`; no query is evaluated.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-DocumentLimit`.

##### FileAssertYamlAssert_Run_WithinDocumentLimit_IsChecked

**Scenario**: A small valid YAML document is checked with the small limits.

**Expected**: No error; the query is evaluated.

**Requirement coverage**: `FileAssert-FileAssertYamlAssert-DocumentLimit`.
