### FileAssertZipAssert Verification

This document describes the unit-level verification design for the `FileAssertZipAssert` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertZipAssert.cs`.

#### Verification Approach

`FileAssertZipAssert` is verified with unit tests defined in `FileAssertZipAssertTests.cs`. Tests
create actual zip archives in a temporary file using `System.IO.Compression.ZipFile`, then invoke
`FileAssertZipAssert.Run` and assert on the resulting context state.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertZipAssert.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------------------- | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |
| `System.IO.Compression` | Used directly to create real zip archives for each test. |

#### Test Scenarios

##### FileAssertZipAssert_Create_ValidData_CreatesZipAssert

**Scenario**: `FileAssertZipAssert.Create` is called with a valid `FileAssertZipData` containing
one entry.

**Expected**: A non-null instance is returned with the correct pattern, min, and max values.

##### FileAssertZipAssert_Create_NullData_ThrowsArgumentNullException

**Scenario**: `FileAssertZipAssert.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertZipAssert_Create_EntryMissingPattern_ThrowsInvalidOperationException

**Scenario**: `FileAssertZipAssert.Create` is called with an entry that has no pattern.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Missing pattern guard.

##### FileAssertZipAssert_Create_AbsoluteOrUncEntryPattern_ThrowsInvalidOperationException

**Scenario**: `FileAssertZipAssert.Create` is called with a test name and an entry whose pattern is `//a.txt`, an
entry whose pattern is `C:\a.txt`, and (as the accepted control) an entry whose pattern is `/a.txt`.

**Expected**: The first two raise an `InvalidOperationException` that names the pattern and the test and says
`absolute and UNC paths are not supported; patterns are relative to the configuration folder`; the third is
accepted, because a single leading slash is the base-anchored form. A zip entry pattern shares the normalization
and the rules of a file pattern.

**Requirement coverage**: `FileAssert-FileAssertFile-InvalidPattern`.

##### FileAssertZipAssert_Run_MatchingEntriesMeetConstraints_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive containing an entry that matches
the pattern, with both min and max set to 1.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_GlobPatternMatchesMultipleEntries_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive containing multiple entries that
match a wildcard glob pattern, with only a minimum count specified.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_TooFewMatchingEntries_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on an empty zip archive where the minimum count
constraint requires at least one matching entry.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_TooManyMatchingEntries_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive with two matching entries where
the maximum count is set to 1.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_EntryPatternMatchesNothing_WritesErrorNamingArchive

**Scenario**: `FileAssertZipAssert` is created with a test name and an entry pattern that declares no
`min`, `max`, or `count`; `Run` is called on an archive that has no matching entry.

**Expected**: One error, `Error: pattern '<pattern>' in test '<name>' matched no files in '<archive>'`,
is written to the context.

##### FileAssertZipAssert_Run_EntryCountZero_NoError

**Scenario**: The entry pattern declares `count: 0` and the archive has no matching entry.

**Expected**: No errors are written to the context.

##### FileAssertZipAssert_Run_InvalidZipFile_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a file that contains arbitrary bytes and
cannot be parsed as a zip archive.

**Expected**: A single error is written to the context; exit code is non-zero.

**Boundary / error path**: Invalid zip data parse error.

##### FileAssertZipAssert_Run_EntryContainsRequiredText_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains the
text required by a `text: contains:` rule.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryMissingRequiredText_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry does NOT
contain the text required by a `text: contains:` rule.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_EntryXmlMatchesXPath_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains
XML that satisfies the XPath count constraint.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryXmlFailsXPath_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains
XML that does not satisfy the XPath count constraint.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_EntryHtmlMatchesXPath_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains
HTML, validated through the `html:` asserter, that satisfies the XPath count constraint.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryPdfMatchesConstraint_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry is a PDF
document, validated through the `pdf:` asserter, that satisfies the page-count constraint and a
body-text `contains` rule. The PDF is generated in memory and stored as a binary zip entry.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryPdfSignature_ReReadsEntry_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry is a signed
PDF document, validated through a `pdf:` asserter with a `signatures` block (one signature, valid,
covering the whole file). The entry is read a second time for the signature verification.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryPasswordProtectedPdf_PasswordApplied_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry is an
AES-256 encrypted PDF, validated through a `pdf:` asserter whose password refers to a unique
environment variable that the test sets in the process environment and removes in a `finally`
block.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryYamlMatchesQuery_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains
YAML that satisfies the dot-notation query count constraint.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryYamlFailsQuery_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains
YAML that does not satisfy the dot-notation query count constraint.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_EntryJsonMatchesQuery_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains
JSON that satisfies the dot-notation query count constraint.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryJsonFailsQuery_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry contains
JSON that does not satisfy the dot-notation query count constraint.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_EntryMeetsMinSizeConstraint_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry has an
uncompressed size that satisfies the `min-size` constraint.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryBelowMinSizeConstraint_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry has an
uncompressed size below the `min-size` constraint.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_EntryMeetsMaxSizeConstraint_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry has an
uncompressed size within the `max-size` constraint.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_EntryExceedsMaxSizeConstraint_WritesError

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive whose matching entry has an
uncompressed size that exceeds the `max-size` constraint.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertZipAssert_Run_NestedZipTextContent_InnerEntryContentMatches_NoError

**Scenario**: `FileAssertZipAssert.Run` is called on an outer zip that contains an inner zip,
which in turn contains a text file. The assertion chain traverses both archives and evaluates
a `text: contains:` rule on the innermost entry.

**Expected**: No errors are written to the context; exit code is 0.

##### FileAssertZipAssert_Run_ContentAssertionFails_ErrorContainsBreadcrumbs

**Scenario**: `FileAssertZipAssert.Run` is called on a zip archive and the text content assertion
on a matching entry fails. A `CapturingContext` collects the error message.

**Expected**: The captured error message contains both the zip file name and the failing entry path
as breadcrumb segments.

##### FileAssertZipAssert_Run_DuplicateIdenticalNames_BothCountedAndAsserted

**Scenario**: An archive stores `a.txt` twice (the first copy holds `good`, the second `bad`); the entry pattern
`a.txt` has `count: 2` and a text rule that requires `good`.

**Expected**: Both entries are counted (the count is met), the rule fails on the second copy only, so exactly
one error that names `<archive> > a.txt (occurrence 2 of 2)` is written, and exactly one warning names the
archive and `2 entries named 'a.txt'`.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNames`.

##### FileAssertZipAssert_Run_DuplicateIdenticalNames_CountOneFails

**Scenario**: The same archive shape with `count: 1`.

**Expected**: The error `matched 2 file(s), but expected exactly 1`: a duplicate cannot hide behind the first copy.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNames`.

##### FileAssertZipAssert_Run_SlashAndBackslashVariants_BothCountedAndAsserted

**Scenario**: An archive stores `a/b.txt` (`good`) and `a\b.txt` (`bad`); the pattern `a/b.txt` has `count: 2` and
a text rule that requires `good`.

**Expected**: Both entries are counted and asserted: one error names `<archive> > a/b.txt (occurrence 2 of 2)`,
and one warning names `2 entries named 'a/b.txt'`.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNames`.

##### FileAssertZipAssert_Run_DistinctNames_NoWarning

**Scenario**: An archive stores `a.txt` and `b.txt`, and the text rule fails on `b.txt`.

**Expected**: The error names `<archive> > b.txt` with no occurrence suffix, and no warning is written.

**Requirement coverage**: `FileAssert-ZipFileContainer-DuplicateNames`.

#### End-to-End Test Scenarios

##### IntegrationTest_ZipAssert_TextAssertionPassing_ReturnsZero

**Scenario**: End-to-end run via `dotnet` with a YAML config declaring a `text: contains:` rule
on a zip entry whose content satisfies the rule.

**Expected**: Exit code is 0.

##### IntegrationTest_ZipAssert_TextAssertionFailing_ReturnsNonZero

**Scenario**: End-to-end run via `dotnet` with a YAML config declaring a `text: contains:` rule
on a zip entry whose content does not satisfy the rule.

**Expected**: Exit code is non-zero.

##### IntegrationTest_ZipAssert_XmlAssertionPassing_ReturnsZero

**Scenario**: End-to-end run via `dotnet` with a YAML config declaring an `xml: query:` assertion
on a zip entry whose XML content satisfies the count constraint.

**Expected**: Exit code is 0.

##### IntegrationTest_ZipAssert_NestedZipTextContent_ReturnsZero

**Scenario**: End-to-end run via `dotnet` with a YAML config that asserts on a text entry inside
an inner zip that is itself an entry in an outer zip.

**Expected**: Exit code is 0.

##### IntegrationTest_ZipAssert_FailingContentAssertion_ErrorContainsEntryPath

**Scenario**: End-to-end run via `dotnet` (without `--silent`) with a YAML config that declares a
failing `text: contains:` rule on a zip entry. The combined stdout/stderr output is captured.

**Expected**: Exit code is non-zero and the output contains both the zip filename and the entry
name as breadcrumbs.

##### FileAssertZipAssert_Run_NotAZipArchive_FailsFileWithReason

**Scenario**: The target file holds plain text, not an archive.

**Expected**: One error, `could not be read as a zip archive: ` followed by the reason; nothing is thrown.

##### FileAssertZipAssert_Run_CorruptEntryData_FailsThatEntryOnly

**Scenario**: An archive of two text entries whose first local file header is damaged (the central directory is
intact), checked with a `text:` rule over `*.txt` (an input class found by fuzzing).

**Expected**: Two errors: the first entry could not be read as text (with the reason), and the second entry's own
rule failure, proving the rest of the archive was still checked.

##### FileAssertZipAssert_Run_AppendedZeroEntryEndRecord_RefusedAndZeroCountDoesNotPass

**Scenario**: A two-entry archive with a whole zero-entry end record appended is checked with a `count: 0` pattern over
`*`.

**Expected**: One error, `could not be read as a zip archive: The zip archive is ambiguous`: the archive does not pass
as an empty one.

##### FileAssertZipAssert_Run_TwoValidEndRecords_RefusedAndZeroCountDoesNotPass

**Scenario**: A two-entry archive whose comment is exactly a fake end record that announces no entries is checked with
a `count: 0` pattern over `*`.

**Expected**: One error, `could not be read as a zip archive: The zip archive is ambiguous`, so the archive does not
pass as an empty one.

##### FileAssertZipAssert_Run_TooManyEntries_FailsArchiveNamingLimit

**Scenario**: An archive of nine entries is checked with the small limits (eight entries).

**Expected**: One error, `File '<archive>' could not be read as a zip archive: The zip archive holds 9 entries, more
than the fixed limit of 8 entries`; no entry is read, so no rule failure is reported.

**Requirement coverage**: `FileAssert-FileAssertZipAssert-ArchiveLimits`.

##### FileAssertZipAssert_Run_ZipBomb_FailsEntriesAfterBudgetAndContinues

**Scenario**: An archive of three text entries of about 10 KiB each (a few hundred bytes compressed) is checked with
a 16 KiB expanded-bytes budget.

**Expected**: The first entry passes. The second and third each fail with `... could not be read as text: The expanded
content of one zip archive exceeds the fixed limit of 16,384 bytes`; nothing is thrown and no message carries the
unexpected-failure marker.

**Requirement coverage**: `FileAssert-FileAssertZipAssert-ArchiveLimits`.

##### FileAssertZipAssert_Run_NestedArchiveTooLarge_FailsArchiveNamingLimit

**Scenario**: An archive holds a nested archive of about 5 KiB of incompressible data in a compressed entry (so its
stream cannot seek and must be buffered), checked with a 4 KiB nested-archive limit.

**Expected**: One error, `File '<outer> > inner.zip' could not be read as a zip archive: A nested zip archive exceeds
the fixed limit of 4,096 bytes`.

**Requirement coverage**: `FileAssert-FileAssertZipAssert-ArchiveLimits`.

##### FileAssertZipAssert_Run_NestedArchiveWithinLimits_IsChecked

**Scenario**: A small nested archive in an outer archive is checked with the small limits.

**Expected**: No error; the entries of the nested archive are checked.

**Requirement coverage**: `FileAssert-FileAssertZipAssert-ArchiveLimits`.

##### FileAssertZipAssert_Run_PdfEntryOverBudget_FailsNamingLimit

**Scenario**: A 20 KiB entry that a `pdf:` block checks is read from an archive with a 16 KiB budget.

**Expected**: One error, `File '<archive> > doc.pdf' could not be read: ` followed by the expanded-content limit
message, not a "could not be parsed as a PDF document" message.

**Requirement coverage**: `FileAssert-FileAssertZipAssert-ArchiveLimits`.
