### InputLimits Verification

This document describes the unit-level verification design for the `InputLimits` unit. It defines the test scenarios,
dependency usage, and requirement coverage for `Utilities/InputLimits.cs`.

#### Verification Approach

`InputLimits` is verified with unit tests defined in `InputLimitsTests.cs`. The tests read from in-memory streams
and from two small stream doubles defined in the test class: an endless, non-seekable stream that reports no length
(to show that only the bytes actually read are counted and that the read stops one byte beyond the limit), and a stream
that holds 100 bytes but claims a length of zero (to show that a reported length is never trusted). No mocking
framework is needed because the unit depends only on `System.IO`.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. The test collection is marked
`[Collection("Sequential")]`. No special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. Every exception that a limit
raises is an `InputLimitException` whose message names the limit and its value, and no scenario returns truncated
content.

#### Dependencies

`InputLimits` depends only on the .NET BCL. No mocking is needed at this level.

#### Test Scenarios

##### InputLimits_Default_HasDocumentedValues

**Scenario**: The default limits are read.

**Expected**: 64 MiB of content, 16 MiB of document, 256 MiB PDF file, 256 MiB nested archive, 8 GiB expanded,
500,000 entries,
128 MiB of central directory, and 1,000 levels of nesting: the values of the user guide.

**Requirement coverage**: `FileAssert-InputLimits-FixedLimits`.

##### InputLimits_IsResourceFatal_ClassifiesExceptions

**Scenario**: `IsResourceFatal` is asked about out-of-memory (and a derived type), insufficient-stack, stack-overflow,
and access-violation exceptions, and about an invalid-operation, an I/O, and a plain exception.

**Expected**: The first group is fatal; the second is not.

**Requirement coverage**: `FileAssert-InputLimits-ResourceFatal`.

##### InputLimits_SmallAndFuzzProfiles_HaveDocumentedValues

**Scenario**: The `Small` and `Fuzz` profiles are read.

**Expected**: All eight values of the `Small` profile and all seven explicit values of the `Fuzz` profile equal the
documented ones, the `Fuzz` nesting depth equals the default, and every size and count limit of both profiles is below
the default, so tests and the harness never need a large input.

**Requirement coverage**: None. The profiles are test and harness infrastructure described in the design, not a
behavior of the tool, so this is supplementary evidence of the values the other tests rely on.

##### InputLimits_ReadAllBytes_ExactlyAtLimit_Succeeds

**Scenario**: A stream of ten bytes is read with a limit of ten.

**Expected**: All ten bytes are returned (nothing is lost at the boundary).

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_ReadAllBytes_OneOverLimit_ThrowsInputLimitException

**Scenario**: A stream of eleven bytes is read with a limit of ten.

**Expected**: `InputLimitException` with the message `The test data exceeds the fixed limit of 10 bytes`.

**Boundary / error path**: One byte beyond the limit.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_ReadAllBytes_UnknownLengthStream_CountsActualBytes

**Scenario**: An endless non-seekable stream that reports no length is read with a limit of 1,000.

**Expected**: `InputLimitException`, and exactly 1,001 bytes were produced: the limit holds for any source, and the
detection costs one byte beyond the limit.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_ReadAllBytes_LyingLength_IsIgnored

**Scenario**: A stream that claims length zero but holds 100 bytes is read with a limit of 50.

**Expected**: `InputLimitException`: a reported length is never trusted.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_OpenReader_OverLimit_ThrowsDuringRead

**Scenario**: A reader is opened over 20 bytes with a limit of 10, and read to the end.

**Expected**: Opening succeeds; `ReadToEnd` throws `InputLimitException` naming the limit, and no truncated text is
returned.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_OpenReader_AtLimitWithByteOrderMark_ReturnsText

**Scenario**: A reader is opened over a UTF-8 byte order mark and `hello` (eight bytes) with a limit of eight.

**Expected**: The text is `hello`: the mark is consumed as a plain reader does, and the boundary is inclusive.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_OpenReader_Disposed_LeavesSourceStreamOpen

**Scenario**: A reader is read and disposed.

**Expected**: The source stream is still readable: the caller keeps ownership.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_OpenBounded_ForwardsSeeking

**Scenario**: A seekable stream of four bytes with a limit of six, and a non-seekable stream, are wrapped. The seekable
wrapper is sought with `Seek` and `Position`, read completely, sought back to the start, and read again.

**Expected**: The wrapper of the seekable stream seeks, reports its length, and forwards `Seek` and `Position` to the
source; the other does not seek; neither is writable. The second read of the four bytes is charged again and throws
`InputLimitException`, because the total of eight bytes passes the limit of six.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_BoundedReadStream_ForwardOnly_HidesSeekingLengthAndPosition

**Scenario**: A seekable source that claims a length of 4 GiB and holds four bytes is wrapped forward-only with a budget
of ten, and copied to a memory stream.

**Expected**: `CanSeek` is false and `Length`, `Position` (read and written), and `Seek` throw
`NotSupportedException`; the four bytes that exist are copied and charged to the budget; the length of the source is
never read.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_ReadBudget_SharedBetweenStreams_CountsTotal

**Scenario**: Two streams of six bytes share a budget of ten.

**Expected**: The first reads six bytes; the read of the second throws `InputLimitException`; the budget has
nothing remaining. The limit holds for the total.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_ReadBudget_LargeLimit_MessageUsesInvariantSeparators

**Scenario**: A budget of 67,108,864 bytes is exceeded.

**Expected**: The message reads `The text content exceeds the fixed limit of 67,108,864 bytes`, whatever the culture.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_BoundedReadStream_Dispose_FollowsLeaveOpen

**Scenario**: A bounded stream that owns its source and one that leaves it open are disposed.

**Expected**: The first source is disposed; the second is still readable.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.

##### InputLimits_NestingExceeded_MessageNamesLimit

**Scenario**: `NestingExceeded(1000, "The XML document")` is called.

**Expected**: The message is `The XML document is nested deeper than the fixed limit of 1,000 levels`.

**Requirement coverage**: `FileAssert-InputLimits-FixedLimits` (the nesting limit).

##### InputLimits_Helpers_NullArguments_ThrowArgumentNullException

**Scenario**: `ReadAllBytes` and `OpenReader` and `OpenBounded` are each called with a null stream, and again with a
null description.

**Expected**: `ArgumentNullException` for every call.

**Requirement coverage**: `FileAssert-InputLimits-BoundedRead`.
