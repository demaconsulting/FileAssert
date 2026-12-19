### FileAssertRule Verification

This document describes the unit-level verification design for the `FileAssertRule` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertRule.cs`.

#### Verification Approach

`FileAssertRule` is verified with unit tests defined in `FileAssertRuleTests.cs`. Tests supply
controlled rule data objects and string content, asserting on rule type creation, application
results, and error reporting.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertRule.cs`
meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------ | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with controlled flags. |

#### Test Scenarios

##### FileAssertRule_Create_WithContains_ReturnsContainsRule

**Scenario**: `FileAssertRule.Create` is called with data specifying a `contains` rule.

**Expected**: A `ContainsRule` instance is returned.

##### FileAssertRule_Create_WithMatches_ReturnsMatchesRule

**Scenario**: `FileAssertRule.Create` is called with data specifying a `matches` regex rule.

**Expected**: A `MatchesRule` instance is returned.

##### FileAssertRule_Create_WithDoesNotContain_ReturnsDoesNotContainRule

**Scenario**: `FileAssertRule.Create` is called with data specifying a `does-not-contain` rule.

**Expected**: A `DoesNotContainRule` instance is returned.

##### FileAssertRule_Create_WithDoesNotContainRegex_ReturnsDoesNotMatchRule

**Scenario**: `FileAssertRule.Create` is called with data specifying a `does-not-match` regex rule.

**Expected**: A `DoesNotMatchRule` instance is returned.

##### FileAssertRule_Create_WithNoType_ThrowsInvalidOperationException

**Scenario**: `FileAssertRule.Create` is called with data that specifies no rule type.

**Expected**: An `InvalidOperationException` is thrown.

**Boundary / error path**: Unknown rule type validation.

##### FileAssertRule_Create_WithNullData_ThrowsArgumentNullException

**Scenario**: `FileAssertRule.Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

**Boundary / error path**: Null data guard.

##### FileAssertRule_Create_TwoKeys_ThrowsNamingKeys

**Scenario**: `FileAssertRule.Create` is called with data that sets exactly two rule keys, once for each of
the six pairs of `contains`, `does-not-contain`, `matches`, and `does-not-contain-regex`.

**Expected**: An `InvalidOperationException` is thrown for each pair with the message `Rule must specify only
one key, but specifies '<first>' and '<second>'`, naming both keys.

**Boundary / error path**: Two keys set; every pair is covered.

##### FileAssertRule_Create_ThreeKeys_ThrowsNamingAllKeys

**Scenario**: `FileAssertRule.Create` is called with data that sets `contains`, `matches`, and
`does-not-contain-regex`.

**Expected**: An `InvalidOperationException` is thrown with the message `Rule must specify only one key, but
specifies 'contains', 'matches' and 'does-not-contain-regex'`.

**Boundary / error path**: Three keys set; the list of keys is joined with commas and `and`.

##### FileAssertRule_Create_AllFourKeys_ThrowsNamingAllKeys

**Scenario**: `FileAssertRule.Create` is called with data that sets all four rule keys.

**Expected**: An `InvalidOperationException` is thrown with the message `Rule must specify only one key, but
specifies 'contains', 'does-not-contain', 'matches' and 'does-not-contain-regex'`.

**Boundary / error path**: All four keys set (upper bound).

##### FileAssertContainsRule_Apply_ContentContainsValue_NoError

**Scenario**: A `ContainsRule` is applied to content that contains the expected value.

**Expected**: No error is written to the context; exit code is 0.

##### FileAssertContainsRule_Apply_ContentMissingValue_WritesError

**Scenario**: A `ContainsRule` is applied to content that does not contain the expected value.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertMatchesRule_Apply_ContentMatchesPattern_NoError

**Scenario**: A `MatchesRule` is applied to content that matches the regex pattern.

**Expected**: No error is written to the context; exit code is 0.

##### FileAssertMatchesRule_Apply_ContentDoesNotMatchPattern_WritesError

**Scenario**: A `MatchesRule` is applied to content that does not match the regex pattern.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertDoesNotContainRule_Apply_ContentContainsValue_WritesError

**Scenario**: A `DoesNotContainRule` is applied to content that contains the forbidden value.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertDoesNotContainRule_Apply_ContentMissingValue_NoError

**Scenario**: A `DoesNotContainRule` is applied to content that does not contain the forbidden value.

**Expected**: No error is written to the context; exit code is 0.

##### FileAssertDoesNotMatchRule_Apply_ContentMatchesPattern_WritesError

**Scenario**: A `DoesNotMatchRule` is applied to content that matches the forbidden regex pattern.

**Expected**: An error is written to the context; exit code is non-zero.

##### FileAssertDoesNotMatchRule_Apply_ContentDoesNotMatchPattern_NoError

**Scenario**: A `DoesNotMatchRule` is applied to content that does not match the forbidden pattern.

**Expected**: No error is written to the context; exit code is 0.

##### FileAssertRule_Create_EmptyValue_ThrowsInvalidOperationException

**Scenario**: A theory with one row for each of the four rule keys, each set to an empty string and no other key.

**Expected**: An `InvalidOperationException` with the message `Rule '<key>' must not be empty`: an empty
`contains` or `matches` is always true and an empty `does-not-contain` or `does-not-contain-regex` is always false.
This is the backstop for programmatic construction; a value read from YAML is reported earlier, with its location,
by the schema walk.

##### FileAssertRule_Create_WhiteSpaceValue_ReturnsContainsRule

**Scenario**: `contains` is set to a single space.

**Expected**: A `FileAssertContainsRule` is returned; only the empty string is rejected.

**Boundary / error path**: The boundary between an empty and a white-space value.

##### FileAssertRule_Apply_MatchesRegexTimesOut_ReportsFailure

**Scenario**: A `matches` rule with the pattern `(a+)+$` and a timeout of 50 milliseconds is applied to 64 letters
`a` followed by `!`, which makes the expression backtrack without end.

**Expected**: `Apply` does not throw; one error that names the file and the pattern and says the expression timed out
after 0.05 s.

**Boundary / error path**: A timeout fails the rule instead of aborting the run.

##### FileAssertRule_Apply_DoesNotMatchRegexTimesOut_ReportsFailure

**Scenario**: The same, with a `does-not-contain-regex` rule.

**Expected**: One error naming the file and the pattern; a timeout cannot prove the absence of a match, so the rule
fails.

##### FileAssertRule_Create_NoTimeout_UsesDefaultAndStillMatches

**Scenario**: A `matches` rule is created without a timeout and applied to matching content.

**Expected**: No error; the optional timeout parameter does not change the default behavior.
