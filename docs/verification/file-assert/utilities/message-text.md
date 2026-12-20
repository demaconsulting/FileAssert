### MessageText Verification

This document describes the unit-level verification design for the `MessageText` unit. It defines the test scenarios
and dependency usage for `Utilities/MessageText.cs`.

#### Verification Approach

`MessageText` is verified with unit tests defined in `MessageTextTests.cs`. The unit is a set of pure functions over
strings, so the tests call it directly with inputs that cover every character class it escapes (controls, separators,
bidirectional controls, the other invisible format characters of the basic plane, the supplementary tag characters, and
the lone surrogates), the characters beside those ranges, the boundaries of the length bound (at, one over, inside an
escape, inside a surrogate pair, inside a supplementary escape, and a text of a million characters), and every list size
around the limit. No mocking is needed because the unit depends only on the .NET BCL.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. The test collection is marked
`[Collection("Sequential")]` because one test changes the current culture. No special hardware, peripherals, or
environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No result of `Escape` or
`Sanitize` contains a line feed, a carriage return, a line or paragraph separator, or an invisible format character, and
no result of `Sanitize` is longer than its limit plus the three characters of the ellipsis.

#### Dependencies

`MessageText` depends only on the .NET BCL. No mocking is needed at this level.

#### Test Scenarios

##### MessageText_Escape_NullOrEmpty_ReturnsEmpty

**Scenario**: `Escape` is called with null and with an empty string.

**Expected**: An empty string for both.

##### MessageText_Escape_PlainTextAndSurrogatePair_IsUnchanged

**Scenario**: A text with a backslash, a non-ASCII letter, and an emoji (a valid surrogate pair) is escaped.

**Expected**: The text is returned unchanged; the backslash is not escaped.

##### MessageText_Escape_CarriageReturnLineFeedTab_UsesShortEscapes

**Scenario**: A text with a carriage return, line feeds, and a tab is escaped.

**Expected**: They are written as `\r`, `\n`, and `\t`.

##### MessageText_Escape_OtherControlCharacters_UsesUnicodeEscapes

**Scenario**: A text with U+0000, U+001B, U+007F, U+0085, and U+009F (one per case) is escaped.

**Expected**: Each is written as `\uXXXX` with four upper-case hexadecimal digits.

##### MessageText_Escape_SeparatorsAndBidiControls_UsesUnicodeEscapes

**Scenario**: A text with the line separator, the paragraph separator, the Arabic letter mark, the left-to-right and
right-to-left marks, the bidirectional embedding and isolate controls (the first and last of each range), and the byte
order mark (one per case) is escaped.

**Expected**: Each is written as `\uXXXX`.

##### MessageText_Escape_CharactersAdjacentToEscapedRanges_AreKept

**Scenario**: A text made of the space, U+00A0, U+2027, U+202F, and U+2065 (each just outside an escaped range and none
a format character) is escaped.

**Expected**: The text is returned unchanged.

##### MessageText_Escape_InvisibleFormatCharacters_UsesUnicodeEscapes

**Scenario**: A theory with the invisible format characters of the basic plane (the soft hyphen U+00AD, U+180E, the
zero-width space, non-joiner, and joiner U+200B to U+200D, the word joiner and the last invisible operator U+2060 and
U+2064, the deprecated format controls U+206A and U+206F, the byte order mark, the interlinear annotation characters
U+FFF9 and U+FFFB) and the noncharacters U+FFFE and U+FFFF, each in the middle of a word, is escaped.

**Expected**: Each is written as `\uXXXX` and no raw character is left in the result.

##### MessageText_Escape_TagCharacters_UsesSupplementaryEscape

**Scenario**: A theory with the tag characters U+E0001, U+E0041, and U+E007F (supplementary format characters, written
as surrogate pairs) between two letters is escaped.

**Expected**: Each is written as `\U` followed by eight upper-case hexadecimal digits (for example `\U000E0041`), so the
result is twelve characters long.

##### MessageText_Escape_EmojiWithoutFormatCharacters_IsUnchanged

**Scenario**: Two emoji side by side, and the same two joined by a zero-width joiner, are escaped.

**Expected**: The plain pair is unchanged; in the joined text only the joiner is written as `\u200D` and both emoji are
kept.

##### MessageText_Escape_LoneSurrogates_UsesUnicodeEscapes

**Scenario**: A text with a lone low surrogate at the start, a valid pair, a high surrogate before a letter, and a high
surrogate at the end is escaped.

**Expected**: The lone surrogates are written as `\uDC00`, `\uD83D`, and `\uD83D`; the pair is kept.

##### MessageText_Escape_LongText_IsNotShortened

**Scenario**: A text of 10,000 characters is escaped.

**Expected**: The result equals the text; `Escape` never shortens.

##### MessageText_Sanitize_LineFeedInjection_StaysOneLine

**Scenario**: A name that ends the line and starts a forged `File 'safe.txt' passed` message, with a line separator and
a C1 next-line control, is sanitized with the default limit.

**Expected**: The result is `evil.txt\r\nFile 'safe.txt' passed\u2028and\u0085more` (all escapes), and contains no
carriage return, line feed, U+2028, or U+0085.

##### MessageText_Sanitize_Null_ReturnsEmpty

**Scenario**: `Sanitize` is called with null, with and without a limit.

**Expected**: An empty string.

##### MessageText_Sanitize_BoundaryAtMaxLength_CutsOnlyWhenOver

**Scenario**: A text of ten characters and a text of eleven characters are sanitized with a limit of ten.

**Expected**: The first is unchanged; the second is its first ten characters followed by `...`.

##### MessageText_Constants_HaveDocumentedValues

**Scenario**: The four bounds are read.

**Expected**: `MaxNameLength` is 80, `MaxTextLength` is 200, `MaxPathLength` is 512, and `MaxListedItems` is 5.

##### MessageText_Sanitize_DefaultLength_IsMaxTextLength

**Scenario**: A text of 201 characters is sanitized without a limit.

**Expected**: The result is the first 200 characters followed by `...`: the default bound is `MaxTextLength`.

##### MessageText_Sanitize_EscapeAtBoundary_IsNotSplit

**Scenario**: `ab`, a line feed, and `c` are sanitized with limits of three, four, and five.

**Expected**: `ab...` (the two-character escape does not fit and is dropped whole), `ab\n...` (the escape fits, `c`
does not), and `ab\nc` (everything fits).

##### MessageText_Sanitize_SurrogatePairAtBoundary_IsNotSplit

**Scenario**: `a`, an emoji (two characters), and `b` are sanitized with limits of two and three.

**Expected**: `a...` (the pair does not fit and is not split) and `a`, the emoji, and `...`.

##### MessageText_Sanitize_SupplementaryEscapeAtBoundary_IsNotSplit

**Scenario**: `a`, the tag character U+E0041 (escaped to ten characters), and `b` are sanitized with limits of ten and
eleven.

**Expected**: `a...` (the escape does not fit and is left out whole) and `a\U000E0041...` (the escape fits whole).

##### MessageText_Sanitize_ZeroLength_ReturnsEllipsisOnly

**Scenario**: A non-empty text and an empty text are sanitized with a limit of zero.

**Expected**: `...` for the first and an empty string for the second.

##### MessageText_Sanitize_HugeHostileText_OutputIsBounded

**Scenario**: A text of one million line feeds is sanitized with a limit of 50.

**Expected**: The result is 53 characters long, ends with `...`, and contains no line feed.

##### MessageText_Sanitize_NegativeLength_ThrowsArgumentOutOfRangeException

**Scenario**: `Sanitize` is called with a limit of minus one.

**Expected**: `ArgumentOutOfRangeException`.

##### MessageText_DescribeList_EmptyAndSingleItem_ListsWithoutSeparator

**Scenario**: An empty list and a list of one item are described.

**Expected**: An empty string, and the item.

##### MessageText_DescribeList_ExactlyMaxItems_ListsAllWithoutCount

**Scenario**: A list of five items is described with the default limits.

**Expected**: `a; b; c; d; e`, with no count.

##### MessageText_DescribeList_OneMoreThanMax_CountsTheRest

**Scenario**: A list of six items is described with the default limits.

**Expected**: `a; b; c; d; e; and 1 more`.

##### MessageText_DescribeList_ZeroMaxItems_ReturnsOnlyCount

**Scenario**: A list of three items and an empty list are described with a maximum of zero items.

**Expected**: `and 3 more` without a leading `; `, and an empty string.

##### MessageText_DescribeList_ManyItems_CountIsPlainDigitsInEveryCulture

**Scenario**: A list of 12,345 items is described while the current culture is French.

**Expected**: `i0; i1; i2; i3; i4; and 12340 more`, the count written as plain digits without grouping; the culture is
restored. The scenario does not discriminate between cultures (`int.ToString()` is culture-independent for a
non-negative count); it pins the observable format.

##### MessageText_DescribeList_HostileItemsAndCustomLimits_AreSanitizedAndBounded

**Scenario**: Three items, one holding a line feed, are described with a maximum of two items and a length of six.

**Expected**: `one\nf...; second...; and 1 more`: each listed item is escaped and cut, and the third is counted.

##### MessageText_DescribeList_InvalidArguments_Throw

**Scenario**: `DescribeList` is called with a null list, with a negative maximum number of items, and with a negative
length.

**Expected**: `ArgumentNullException`, then `ArgumentOutOfRangeException` twice.
