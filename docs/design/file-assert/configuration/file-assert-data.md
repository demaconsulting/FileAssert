### FileAssertData Design

![Configuration Structure](ConfigurationView.svg)

#### Purpose

The `FileAssertData` file defines the complete set of YAML data transfer objects (DTOs) used
by `FileAssertConfig.LoadData` to deserialize the `.fileassert.yaml` configuration, and the two attributes
(`BlankValueAttribute`, `SingleLineValueAttribute`) that describe how the schema check judges a string value. Each
class carries no business logic and serves exclusively as a container for raw values produced by SharpYaml.

#### Overview

`FileAssertData` is the set of YAML data transfer objects (DTOs) used by SharpYaml to
deserialize the FileAssert configuration file. Each class maps directly to a YAML structure
and is intentionally free of business logic. Domain objects are constructed from these DTOs
by the Modeling subsystem.

#### Class Structure

##### BlankValuePolicy and BlankValueAttribute

`BlankValuePolicy` says how the schema walk judges a string value that is written as blank; `BlankValueAttribute`
(`[BlankValue(policy)]`, on a property, read through its `Policy` property) attaches a policy to a property.

| Policy | A blank value is... |
| :---------------- | :------------------------------------------------------------------------------ |
| `Reject` | An error when empty or whitespace-only. The default for a string property with no attribute. |
| `RejectEmptyOnly` | An error only when empty; a whitespace-only string is a value (a text to look for). |
| `Allow` | Accepted, including the empty string (the empty user password of a PDF). |

##### SingleLineValueAttribute

`[SingleLineValue("subject")]` marks a string property whose value must be one line without a control character; the
walk names the value by `Subject` in its finding (`Test name in <path> ... must be a single line without control
characters`).

##### Policy per string property

| Property | Policy |
| :---------------------------------------------------- | :------------------------ |
| `FileAssertRuleData`: the four rule keys | `RejectEmptyOnly` |
| `FileAssertPdfMetadataRuleData`: `Contains`, `Matches` | `RejectEmptyOnly` |
| `FileAssertPdfData.Password` | `Allow` |
| `FileAssertTestData.Name` | `Reject` and `[SingleLineValue("Test name")]` |
| every other string property | `Reject` (default) |

The four rule keys are `Contains`, `DoesNotContain`, `Matches`, and `DoesNotContainRegex`. The other string properties
are `Pattern`, `Query`, `Field`, `Description`, a tag, and the `Version` and `Pdfa` texts.

##### FileAssertRuleData

Represents a single content validation rule within a file assertion.

| Property | YAML alias | Type | Description |
| :-------------------- | :----------------------- | :-------- | :-------------------------------------------------- |
| `Contains` | `contains` | `string?` | Substring that file content must contain. |
| `DoesNotContain` | `does-not-contain` | `string?` | Substring that file content must NOT contain. |
| `Matches` | `matches` | `string?` | Regular expression the file content must match. |
| `DoesNotContainRegex` | `does-not-contain-regex` | `string?` | Regular expression the file content must NOT match. |

Exactly one property shall be set per rule. The `FileAssertRule.Create` factory enforces this.

##### FileAssertFileData

Represents a file pattern assertion within a test.

| Property | YAML alias | Type | Description |
| :--------- | :--------- | :-------------------------- | :----------------------------------------------------------- |
| `Pattern` | `pattern` | `string?` | Glob pattern used to locate files. |
| `Min` | `min` | `int?` | Minimum number of matching files; null means no lower bound. |
| `Max` | `max` | `int?` | Maximum number of matching files; null means no upper bound. |
| `Count` | `count` | `int?` | Exact number of matching files; null means no exact bound. |
| `MinSize` | `min-size` | `long?` | Minimum file size in bytes; null means no lower bound. |
| `MaxSize` | `max-size` | `long?` | Maximum file size in bytes; null means no upper bound. |
| `Text` | `text` | `List<FileAssertRuleData>?` | Text content rules (used by `FileAssertTextAssert`). |
| `Pdf` | `pdf` | `FileAssertPdfData?` | PDF document assertions. |
| `Xml` | `xml` | `List<FileAssertQueryData>?` | XML node count assertions using XPath. |
| `Html` | `html` | `List<FileAssertQueryData>?` | HTML node count assertions using XPath. |
| `Yaml` | `yaml` | `List<FileAssertQueryData>?` | YAML node count assertions using dot-notation. |
| `Json` | `json` | `List<FileAssertQueryData>?` | JSON node count assertions using dot-notation. |
| `Zip` | `zip` | `FileAssertZipData?` | Zip archive entry count assertions. |

##### FileAssertTestData

Represents a named test within the configuration.

| Property | YAML alias | Type | Description |
| :------- | :--------- | :-------------------------- | :------------------------------------------- |
| `Name` | `name` | `string?` | Human-readable name for the test. |
| `Description` | `description` | `string?` | Optional description, shown when the test fails. |
| `Tags` | `tags` | `List<string>?` | Tags used for command-line filter selection. |
| `Files` | `files` | `List<FileAssertFileData>?` | File assertions belonging to this test. |

##### FileAssertConfigData

Represents the top-level configuration document.

| Property | YAML alias | Type | Description |
| :------- | :--------- | :-------------------------- | :---------------------------------------- |
| `Tests` | `tests` | `List<FileAssertTestData>?` | Tests defined in this configuration file. |

##### FileAssertPdfMetadataRuleData

Represents a single PDF metadata field assertion.

| Property | YAML alias | Type | Description |
| :--------- | :--------- | :-------- | :-------------------------------------------------- |
| `Field` | `field` | `string?` | PDF metadata field name (e.g. Title, Author). |
| `Contains` | `contains` | `string?` | Metadata value must contain this substring. |
| `Matches` | `matches` | `string?` | Metadata value must match this regular expression. |

##### FileAssertPdfPagesData

Represents PDF page count constraints.

| Property | YAML alias | Type | Description |
| :--- | :--- | :--- | :--- |
| `Min` | `min` | `int?` | Minimum number of pages. |
| `Max` | `max` | `int?` | Maximum number of pages. |

##### FileAssertPdfVersionData

Represents the PDF version constraints. The bounds are text (`major.minor`) so an unquoted `2.0` keeps
its trailing zero; the text is validated when `FileAssertPdfDocumentChecks.Create` runs.

| Property | YAML alias | Type | Description |
| :--- | :--- | :--- | :--- |
| `Min` | `min` | `string?` | Lowest PDF version allowed. |
| `Max` | `max` | `string?` | Highest PDF version allowed. |

##### FileAssertPdfConformanceData

Represents the PDF/A and PDF/UA conformance claims a document must make (read from its XMP metadata).

| Property | YAML alias | Type | Description |
| :--- | :--- | :--- | :--- |
| `Pdfa` | `pdfa` | `string?` | PDF/A part with an optional level, for example `3b` or `3`. |
| `Pdfua` | `pdfua` | `int?` | PDF/UA part, 1 or 2. |

##### FileAssertPdfCountData

Represents the count constraints of attachments, bookmarks, and form fields.

| Property | YAML alias | Type | Description |
| :--- | :--- | :--- | :--- |
| `Min` | `min` | `int?` | Minimum count. |
| `Max` | `max` | `int?` | Maximum count. |

##### FileAssertPdfSignaturesData

Represents the `signatures` block of the `pdf:` block: the digital signature checks.

| Property | YAML alias | Type | Description |
| :--- | :--- | :--- | :--- |
| `Count` | `count` | `FileAssertPdfCountData?` | Bounds of the number of signatures, including document timestamps. |
| `Valid` | `valid` | `bool?` | At least one signature, every one intact (only true is accepted). |
| `Trusted` | `trusted` | `bool?` | At least one signature, every one intact and trusted (only true is accepted). |
| `CoversWholeFile` | `covers-whole-file` | `bool?` | A signature covers the whole file (only true is accepted). |

##### FileAssertPdfData

Represents the `pdf:` assertion block for a file entry.

| Property | YAML alias | Type | Description |
| :--------- | :--------- | :-------------------------------------- | :--------------------------------------- |
| `Metadata` | `metadata` | `List<FileAssertPdfMetadataRuleData>?` | Metadata field assertions. |
| `Pages` | `pages` | `FileAssertPdfPagesData?` | Page count constraints. |
| `Text` | `text` | `List<FileAssertRuleData>?` | Body text assertions (contains/matches). |
| `Password` | `password` | `string?` | Password for a PDF that needs one; may hold `${NAME}` references; a secret. |
| `Version` | `version` | `FileAssertPdfVersionData?` | PDF version constraints. |
| `Tagged` | `tagged` | `bool?` | The document is (true) or is not (false) a tagged PDF. |
| `Encrypted` | `encrypted` | `bool?` | The document is (true) or is not (false) encrypted. |
| `Conformance` | `conformance` | `FileAssertPdfConformanceData?` | Claimed PDF/A and PDF/UA conformance. |
| `PdfaClean` | `pdfa-clean` | `bool?` | The PDF/A-3 problem check finds no problem (true) or at least one (false). |
| `PdfuaClean` | `pdfua-clean` | `bool?` | The PDF/UA problem check finds no error (true) or at least one (false). |
| `Attachments` | `attachments` | `FileAssertPdfCountData?` | Embedded file count constraints. |
| `Bookmarks` | `bookmarks` | `FileAssertPdfCountData?` | Bookmark (outline item) count constraints. |
| `FormFields` | `form-fields` | `FileAssertPdfCountData?` | Terminal form field count constraints. |
| `WellFormed` | `well-formed` | `bool?` | The document must be well formed (only true is accepted). |
| `TextComplete` | `text-complete` | `bool?` | The text must be completely readable (only true is accepted). |
| `HiddenText` | `hidden-text` | `bool?` | The document does (true) or does not (false) contain hidden text. |
| `Signatures` | `signatures` | `FileAssertPdfSignaturesData?` | Digital signature checks. |

The `password` value is kept as written. Environment variable references in it are parsed when
`FileAssertPdfAssert.Create` runs and resolved when the assertions run, so the Configuration
subsystem never reads the environment and the loader never prints a scalar value.

##### FileAssertQueryData

Represents a single structured-document query assertion, shared by XML, HTML, YAML, and JSON
assertion blocks.

| Property | YAML alias | Type | Description |
| :------- | :--------- | :-------- | :---------------------------------------- |
| `Query` | `query` | `string?` | XPath expression or dot-notation path. |
| `Count` | `count` | `int?` | Exact number of matched nodes. |
| `Min` | `min` | `int?` | Minimum number of matched nodes. |
| `Max` | `max` | `int?` | Maximum number of matched nodes. |

##### FileAssertZipData

Represents the `zip:` assertion block for a file entry.

| Property | YAML alias | Type | Description |
| :--------- | :---------- | :---------------------------- | :-------------------------------------------------------- |
| `Files` | `files` | `List<FileAssertFileData>?` | Full file assertions applied to the zip archive contents. |

The `Files` property maps to the `files:` YAML key inside a `zip:` block. Each entry uses the
same `FileAssertFileData` schema as top-level file assertions.

#### Design Decisions

The following decisions were made to keep the DTO layer simple and decoupled:

- **Nullable reference type properties**: All properties are nullable to correctly represent
  absent YAML keys without throwing during deserialization.
- **No validation logic in DTOs**: Validation and construction of domain objects is the
  responsibility of the factory methods in the Modeling subsystem, keeping DTOs simple.
- **JsonPropertyName names**: Explicit `[JsonPropertyName("...")]` attributes (from `System.Text.Json.Serialization`,
  which SharpYaml reads) tie each property to its YAML key, decoupling C# naming conventions from the YAML schema.
  No naming policy is used, so the key of a property is always visible on the property.

#### Design Constraints

The `FileAssertData` classes contain no validation or business logic, delegating all
validation to the factory methods in the Modeling subsystem. This maintains a clean
separation between deserialization and domain object construction.

#### Data Model

| DTO Class | Fields |
| :------------------------------ | :-------------------------------------------------------------------------- |
| `FileAssertConfigData` | `Tests: List<FileAssertTestData>?` |
| `FileAssertTestData` | `Name?, Description?, Tags (list)?, Files (list)?` |
| `FileAssertFileData` | Pattern, Min, Max, Count, MinSize, MaxSize; Text/Pdf/Xml/Html/Yaml/Json/Zip |
| `FileAssertRuleData` | `Contains?, DoesNotContain?, Matches?, DoesNotContainRegex?` |
| `FileAssertPdfData` | `Metadata (list)?, Pages?, Text (list)?, Password?`, and the document-check properties above |
| `FileAssertPdfMetadataRuleData` | `Field?, Contains?, Matches?` |
| `FileAssertPdfPagesData` | `Min: int?`, `Max: int?` |
| `FileAssertPdfVersionData` | `Min: string?`, `Max: string?` |
| `FileAssertPdfConformanceData` | `Pdfa: string?`, `Pdfua: int?` |
| `FileAssertPdfCountData` | `Min: int?`, `Max: int?` |
| `FileAssertPdfSignaturesData` | `Count?, Valid?, Trusted?, CoversWholeFile?` |
| `FileAssertQueryData` | `Query?, Count?, Min?, Max?` (none of `Count`, `Min`, `Max` means at least one match) |
| `FileAssertZipData` | `Files: List<FileAssertFileData>?` (deserialized from the YAML `files:` key) |
| `BlankValuePolicy`, `BlankValueAttribute`, `SingleLineValueAttribute` | Schema metadata (see above) |

All properties are nullable so that absent YAML keys deserialize cleanly to `null`. Every property
carries a `[JsonPropertyName("...")]`: the names are the YAML keys and also the schema of
the configuration file. `FileAssertConfigSchema` reads them by reflection to reject an unknown key,
so a new key needs only a property with a name here. The same walk reports a property written with no
value, as `[]`, or as `{}`, because the deserializer cannot tell that from an absent key, and a string written as a
quoted empty or blank string. A string property may carry `[BlankValue(BlankValuePolicy)]` to change how a blank
value is judged: `RejectEmptyOnly` for the text rule keys and the PDF metadata `contains` and `matches` (a
whitespace-only text is a value), and `Allow` for `password`; the default rejects empty and whitespace-only values.
A string property may also carry `[SingleLineValue("subject")]` (today only the test `Name`, with the subject
`Test name`), which makes the walk reject a value that holds a line break or another control character. Both attributes
only describe the schema and are read by the walk, so the DTOs still hold no validation logic.

#### Key Methods

The DTO classes define no methods; all their properties are public `get`/`set`. The only constructors are those of the
two attributes:

| Constructor | Purpose |
| :--- | :--- |
| `BlankValueAttribute(BlankValuePolicy policy)` | Stores the policy that the walk applies (`Policy`). |
| `SingleLineValueAttribute(string subject)` | Stores the name of the value for the finding (`Subject`). |

#### Error Handling

DTOs contain no validation logic and catch nothing. Any malformed YAML, or a value of the wrong type, causes SharpYaml
to throw a `YamlException` that propagates directly to `FileAssertConfig.LoadData`. Constraint validation (e.g. exactly
one rule type per `FileAssertRuleData`) is the responsibility of the Modeling subsystem factory methods. An unknown key
is reported before deserialization by `FileAssertConfigSchema`, and the strict deserializer rejects one that slipped
past it.

#### Dependencies

- **SharpYaml**: the typed deserializer fills the DTOs (the SysML2 model records this dependency).
- **`System.Text.Json.Serialization`**: the `[JsonPropertyName]` attribute, which SharpYaml reads, names the YAML key
  of each property.

#### Callers

- **Populated by**: `SharpYaml.YamlSerializer.Deserialize<FileAssertConfigData>`, reached only through
  `FileAssertConfig.LoadData` (after the schema check), called by `FileAssertConfig.Parse` (strict: unmapped keys are
  errors).
- **Read by reflection**: `FileAssertConfigSchema` reads the `[JsonPropertyName]` names of these classes.
- **Consumed by**:
  - `FileAssertTest.Create(FileAssertTestData)` in the Modeling subsystem.
  - `FileAssertFile.Create(FileAssertFileData)` in the Modeling subsystem.
  - `FileAssertRule.Create(FileAssertRuleData)` in the Modeling subsystem.
  - `FileAssertTextAssert.Create(IEnumerable<FileAssertRuleData>)` in the Modeling subsystem.
  - `FileAssertPdfAssert.Create(FileAssertPdfData)` in the Modeling subsystem.
  - `FileAssertHtmlAssert.Create(IEnumerable<FileAssertQueryData>)` in the Modeling subsystem.
  - `FileAssertJsonAssert.Create(IEnumerable<FileAssertQueryData>)` in the Modeling subsystem.
  - `FileAssertXmlAssert.Create(IEnumerable<FileAssertQueryData>)` in the Modeling subsystem.
  - `FileAssertYamlAssert.Create(IEnumerable<FileAssertQueryData>)` in the Modeling subsystem.
  - `FileAssertZipAssert.Create(FileAssertZipData)` in the Modeling subsystem.
