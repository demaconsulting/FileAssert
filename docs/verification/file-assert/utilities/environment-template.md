### EnvironmentTemplate Verification

This document describes the unit-level verification design for the `EnvironmentTemplate` unit. It
defines the test scenarios, dependency usage, and requirement coverage for
`Utilities/EnvironmentTemplate.cs`.

#### Verification Approach

`EnvironmentTemplate` is verified with unit tests defined in `EnvironmentTemplateTests.cs`. The unit
reads no environment itself: every test supplies the variable lookup as a delegate over a fixed set
of variables, so the tests are deterministic and never change the process environment. A lookup that
throws is used where a test must prove that no variable is read. No other mocking is needed because
the class has no other dependencies.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. The test
collection is marked `[Collection("Sequential")]` like every test class of the project. No special
hardware, peripherals, or environment configuration is required beyond the standard build toolchain.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No test
failures, unhandled exceptions, or assertion errors occur.

#### Test Scenarios

##### Substitution

- **EnvironmentTemplate_TryResolve_LiteralText_ReturnsTextUnchanged**: text without a reference is
  returned unchanged and the lookup is never called.
- **EnvironmentTemplate_TryResolve_SingleReference_ReturnsValue**: a reference that is the whole text
  is replaced by the value.
- **EnvironmentTemplate_TryResolve_ReferenceInsideText_ReturnsSubstitutedText**: text before and
  after a reference is kept.
- **EnvironmentTemplate_TryResolve_MultipleReferences_ReturnsAllSubstituted**: every reference,
  including a repeated one, is replaced.
- **EnvironmentTemplate_TryResolve_ValueContainsReferenceSyntax_NotScannedAgain**: a value that looks
  like a reference is used as it is.
- **EnvironmentTemplate_TryResolve_EmptyValue_ReturnsEmpty**: a variable that is defined but empty
  is substituted as the empty string.
- **EnvironmentTemplate_TryResolve_EmptyText_ReturnsEmpty**: empty text resolves to an empty value.
- **EnvironmentTemplate_TryResolve_LoneDollarSigns_AreLiteral**: a dollar sign that does not start a
  reference (alone, doubled, or before a name without braces) is literal text.
- **EnvironmentTemplate_Parse_ValidNames_AreAccepted**: names with letters, digits, and underscores,
  including a leading underscore, are accepted.

##### Escape

- **EnvironmentTemplate_TryResolve_EscapedReference_ReturnsLiteralDollarBrace**: `$${NAME}` gives the
  literal text `${NAME}` and the lookup is never called.
- **EnvironmentTemplate_TryResolve_EscapedThenReference_ResolvesOnlyTheReference**: an escape followed
  by a real reference resolves only the reference.
- **EnvironmentTemplate_TryResolve_TripleDollarBrace_FirstDollarLiteralThenEscape**: the scan is left
  to right, so the first of three dollar signs is literal and the last two are the escape.

##### Malformed references

- **EnvironmentTemplate_Parse_MalformedReference_ThrowsFormatException**: an unterminated `${`, an
  empty name, a leading digit, a space, a dash, a dot, and a non-ASCII letter in a name are each
  rejected.
- **EnvironmentTemplate_Parse_MalformedReference_MessageOmitsText**: the exception message contains
  neither the text nor the offending name.

##### Undefined variables

- **EnvironmentTemplate_TryResolve_UndefinedVariable_ReturnsFalseNamingVariable**: resolution returns
  false, names the variable, and gives an empty value.
- **EnvironmentTemplate_TryResolve_FirstOfTwoUndefined_NamesFirst**: when two variables are not
  defined, the first is named.

##### Defensive checks

- **EnvironmentTemplate_Parse_NullText_ThrowsArgumentNullException**: null text is rejected.
- **EnvironmentTemplate_TryResolve_NullLookup_ThrowsArgumentNullException**: a null lookup is
  rejected.
- **EnvironmentTemplate_ToString_DoesNotRevealText**: `ToString` contains neither the text nor a
  variable name.
