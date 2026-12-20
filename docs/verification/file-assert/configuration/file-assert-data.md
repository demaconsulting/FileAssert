### FileAssertData Verification

This document describes the unit-level verification design for the `FileAssertData` unit. It
defines the verification approach for `Configuration/FileAssertData.cs`.

#### Verification Approach

`FileAssertData` consists of data-transfer objects used exclusively for YAML deserialization. They
carry no logic and are exercised indirectly through `FileAssertConfig.ReadFromFile` in
`FileAssertConfigTests.cs`. No dedicated test file exists; all coverage is inherited from the
`FileAssertConfig` tests.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No
special hardware, peripherals, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No
test failures, unhandled exceptions, or assertion errors occur. Code coverage for `FileAssertData.cs`
meets the project minimum threshold.

#### Dependencies

`FileAssertData` depends only on the `System.Text.Json` naming attribute that SharpYaml reads. No mocking is needed.

#### Test Scenarios

The following named scenarios exercise the `FileAssertData` schema indirectly via
`FileAssertConfig.ReadFromFile`:

- **Valid minimal YAML schema deserializes correctly** — A YAML file containing a single
  `tests` entry with a `name` and a `files` list with one `pattern` is parsed without error
  and the resulting domain object reflects the expected values.
  Covered by: `FileAssertConfig_ReadFromFile_ValidFile_ReturnsConfig`.

- **PDF assertion block deserializes correctly** — A YAML file containing a `pdf:` block
  with `metadata`, `pages`, and `text` sub-keys is parsed without error and the resulting
  domain object contains a non-null PDF assertion.
  Covered by: `FileAssertConfig_ReadFromFile_PdfAssertConfig_ParsesCorrectly`.

- **PDF password key deserializes and is used** — A YAML file with two tests, one with a quoted
  literal `password` and one with an unquoted `${NAME}` reference, is loaded and run against an
  encrypted PDF; both open the document. The unquoted form confirms that YAML keeps the braces.
  Covered by: `FileAssertConfig_ReadFromFile_PdfPassword_OpensProtectedPdf_NoError`.

- **Malformed password reference is rejected on load** — A YAML file whose `password` has an
  unterminated `${` makes `FileAssertConfig.ReadFromFile` throw `InvalidOperationException`, whose
  message does not contain the password.
  Covered by:
  `FileAssertConfig_ReadFromFile_PdfPasswordMalformedReference_ThrowsInvalidOperationException`.

- **Document-level PDF keys deserialize** — A YAML file with `version` (an unquoted `2.0`), `tagged`,
  `encrypted`, `conformance` (an unquoted `3b`), `attachments`, `bookmarks`, `form-fields`,
  `well-formed`, `text-complete`, and `hidden-text` is loaded and run against a generated document that
  satisfies them. Every key reaches its typed property.
  Covered by: `FileAssertConfig_ReadFromFile_PdfDocumentChecks_ParsesAllKeys_NoError`.

- **Invalid document-check values are rejected on load** — A malformed `version` bound and an invalid
  `pdfa` text each make `FileAssertConfig.ReadFromFile` throw `InvalidOperationException`.
  Covered by:
  `FileAssertConfig_ReadFromFile_PdfDocumentChecksInvalidVersion_ThrowsInvalidOperationException` and
  `FileAssertConfig_ReadFromFile_PdfDocumentChecksInvalidPdfa_ThrowsInvalidOperationException`.

- **PDF problem check keys deserialize** — A YAML file with `pdfa-clean: true` and `pdfua-clean: false` is
  loaded and run against a generated PDF/A-3B document that satisfies both. Both keys reach their nullable
  boolean properties.
  Covered by: `FileAssertConfig_ReadFromFile_PdfConformanceChecks_ParsesKeys_NoError`.

- **Signature check keys deserialize** — A YAML file with a `signatures` block that has `count` (`min` and
  `max`), `valid`, `trusted`, and `covers-whole-file` is loaded and run against a generated signed document
  that satisfies every key but trust. Every key reaches its typed property: the satisfied keys pass and the
  self-signed signature is reported as not trusted.
  Covered by: `FileAssertConfig_ReadFromFile_PdfSignatureChecks_ParsesAllKeys_ReportsOnlyUntrusted`.

- **An empty `signatures` block is rejected on load** — A `signatures` block without any key makes
  `FileAssertConfig.ReadFromFile` throw `InvalidOperationException`.
  Covered by: `FileAssertConfig_ReadFromFile_PdfSignatureChecksEmpty_ThrowsInvalidOperationException`.

- **A test description is mapped** — The `description` key of a test maps to `FileAssertTestData.Description`, absent
  when not written, and a folded or block scalar arrives as one text.
  Covered by: `FileAssertConfig_ReadFromFile_TestDescription_ParsesFoldedMultiLineText` and
  `FileAssertConfig_ReadFromFile_NoDescription_DescriptionIsNull`.

#### Coverage

`FileAssertData` objects are verified indirectly by every `FileAssertConfig_ReadFromFile_*` test
scenario in `FileAssertConfigTests.cs` that supplies YAML content. Correct population of all
fields confirms the data-transfer objects are correctly annotated and deserialized.
