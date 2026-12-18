### FileAssertPdfSignatureChecks Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertPdfSignatureChecks` class validates and applies the optional `signatures` block of the
`pdf:` block: the number of signatures of a PDF file, whether they are valid, whether they are trusted, and
whether one of them covers the whole file. It verifies the raw file with PdfKit.Signing.

It is a separate unit, and not more code in `FileAssertPdfDocumentChecks`, because it needs the raw bytes
and the password of the file, a different OTS dependency, and an environment-dependent trust policy, while
`FileAssertPdfDocumentChecks` works on an opened document. `FileAssertPdfAssert` creates it only when a
`signatures` block is written, and calls it after the document checks, so a configuration without the block
does exactly what it did before and does not read the file twice.

#### YAML Schema

```yaml
pdf:
  signatures:
    count: { min: 1, max: 2 }
    valid: true
    trusted: true
    covers-whole-file: true
```

| Key | Value | Meaning |
| :--- | :--- | :--- |
| `count` | `{ min: 1, max: 2 }` | Number of signature fields with a value, including document timestamps. |
| `valid` | `true` | At least one signature, and every signature is intact. Only `true`. |
| `trusted` | `true` | At least one signature, all intact with a trusted signer chain. Only `true`. |
| `covers-whole-file` | `true` | A signature covers the final bytes of the file. Only `true`. |

Configuration is validated when the unit is created: a block without any key, a `count` without a bound or
with a negative bound or a minimum greater than its maximum, and `false` for `valid`, `trusted`, or
`covers-whole-file` are `InvalidOperationException`s, which reach the user as configuration errors.

#### Data Model

| Field | Type | Description |
| :--- | :--- | :--- |
| `_count` | `CountConstraint?` | Bounds of the number of signatures; null when not checked. |
| `_valid` | `bool` | Whether every signature must be intact. |
| `_trusted` | `bool` | Whether every signature must be trusted. |
| `_coversWholeFile` | `bool` | Whether a signature must cover the whole file. |
| `_chainPolicyFactory` | `Func<X509ChainPolicy>?` | Test seam: creates the chain policy (null: offline). |
| `_limits` | `PdfVerificationOptions?` | Test seam: the verification limits (null: defaults). |

The count constraint is the `CountConstraint` of `FileAssertPdfDocumentChecks`, and the comparison is its
`ApplyCount` method, so the bounds behave like the other counts.

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, chainPolicyFactory, limits)` | Validates the data and builds the checks. |
| `CreateOfflineChainPolicy()` | The chain policy: system trust, no revocation check, no downloads. |
| `CreateOptions(string?)` | The verification options of one file, with the pinned options and the password. |
| `Run(IContext, string, Func<Stream>, string?)` | Opens the file, verifies the signatures, and applies the checks. |
| `Apply(IContext, string, PdfSignatureVerification)` | Applies the configured checks to a verification result. |
| `DescribeSignatureProblems(IReadOnlyList<string>)` | Builds the bounded, sanitized list of messages. |
| `FormatFieldName(string?)` | Names a signature by its sanitized, shortened field name. |

#### Evaluation

`Apply` evaluates in this order: completeness, count, valid, trusted, and covers-whole-file. Each violated
check reports one failure through `IContext.WriteError`, and the signatures are those of the file in field
order.

- **completeness**: when `PdfSignatureVerification.IsComplete` is false (PdfKit read the field tree in part,
  or the file has more signatures than the limit), one failure says the signatures could not be fully
  determined and quotes at most the first document issue message; no other check is compared.
- **count**: the number of entries of `Signatures`, which includes document timestamps, compared with the
  bounds. It is never truncated here, because an incomplete result was handled first.
- **valid**: fails when the file has no signature, and names each signature whose `IsIntact` is false with
  the error-severity issue messages of PdfKit. `IsIntact` covers the byte range, the digest, the signature,
  and only permitted later changes. It says nothing about who signed.
- **trusted**: fails when the file has no signature. A signature that is not intact is reported as not
  intact; an intact signature whose `IsTrusted` is false is reported with the names of the status flags of
  its chain, or with a note that the chain was not evaluated. Only the signer chain counts.
- **covers-whole-file**: fails when the file has no signature and when no signature has `CoversWholeFile`.
  The message says whether later revisions (and their change level) or other bytes follow the last
  signature. It does not depend on the signature being valid, so it is combined with `valid`.

A signature whose later changes PdfKit could not analyze completely (a `ChangeAnalysisIncomplete` issue)
makes `valid`, `trusted`, and `covers-whole-file` report that the result could not be fully determined for
that signature, instead of a verdict.

##### Messages

```text
File '<path>' PDF has 0 signature(s) which is below the minimum of 1
File '<path>' PDF has no digital signatures but valid signatures are required
File '<path>' PDF signatures are not valid: signature 'Signature1' is not intact: <issue message>
File '<path>' PDF signatures are not trusted: signature 'Signature1' has a signer certificate that is not trusted: PartialChain
File '<path>' PDF no signature covers the whole file: bytes that no signature covers follow the last signature
File '<path>' PDF signature validity could not be fully determined because PdfKit could not analyze all later changes: signature 'Signature1'
File '<path>' PDF signatures could not be fully determined because PdfKit could not read all signature fields
```

#### Error Handling

| Scenario | Handling |
| :--- | :--- |
| `data` is null | `ArgumentNullException`. |
| A check has an invalid value | `InvalidOperationException` from `Create`, naming the key. |
| A check is violated | One failure per check through `IContext.WriteError`; the other checks still run. |
| The verification is incomplete | One "could not be fully determined" failure; nothing is compared. |
| The file cannot be read or opened | The caller (`RunSignatureChecks`) reports it for that file. |

#### Design Decisions

- **No signature fails**: `valid`, `trusted`, and `covers-whole-file` on a document without a signature
  fail, as `AreAllIntact` of PdfKit does. A vacuous pass would give false assurance; `count: { max: 0 }`
  asserts that a document is unsigned. Because "no signature" is never a pass, a check that is `true`
  only is also a requirement that a signature exists.
- **`valid` is integrity**: It is the cryptographic integrity of every signature plus permitted changes only.
  It does not say whose key signed; `trusted` does, and `trusted` implies `valid`.
- **`covers-whole-file` is "some signature"**: The signatures are in field order, which is not the revision
  order (in a file with two signatures only the later one covers the file), so "the last signature" is
  wrong. The check passes when any signature covers the final bytes, the strict policy of PdfKit.
- **Offline and deterministic**: The chain policy has system trust, no revocation check, and no downloads,
  so no network is needed and the answer is repeatable. Revocation is therefore not checked; an
  intermediate certificate must be embedded or in the store; the validity period is evaluated at the time
  of the check. Custom trust roots and an online revocation mode are future work.
- **Operating system trust store**: The roots are those of the machine, which can differ between machines.
  FileAssert never installs a certificate; the tests inject a custom root policy instead.
- **Count includes timestamps**: PdfKit lists document timestamps with the signatures, so the count does too.
- **Incomplete is never compared**: A partial result could pass or fail wrongly, so the unit reports that it
  could not be determined.
- **Hostile text**: Field names and issue messages derive from the document, so their control characters
  are replaced and long names are cut at 80 characters.
- **Pinned options**: The analysis of the later changes, the form-fill option, the chain policy, and the
  password are stated explicitly, so a PdfKit update cannot change them silently. The limits keep the
  PdfKit defaults, and a limit that is reached is visible as an incomplete result.
- **No exception handling**: The caller reports a failure for the one file; handling it here would make this
  unit depend on `FileAssertPdfAssert`.

#### Dependencies

- **Modeling dependency**: `FileAssertPdfDocumentChecks` for `CountConstraint`, `ApplyCount`, `RequireTrue`,
  and `Sanitize`.
- **OTS dependency**: PdfKit.Signing (`PdfSignatureVerifier`, `PdfVerificationOptions`,
  `PdfSignatureVerification`, `PdfSignatureInfo`, `PdfSignatureIssue`) for the verification, and PdfKit.Core
  (`PdfIssueSeverity`) for the severity of an issue. The chain policy is the .NET `X509ChainPolicy`.
- **Configuration dependency**: `FileAssertPdfSignaturesData` and `FileAssertPdfCountData` from the
  Configuration subsystem.
- **Cli dependency**: `IContext` to report failures.

#### Callers

- **Caller**: `FileAssertPdfAssert.Create` calls `FileAssertPdfSignatureChecks.Create` when the `pdf:` block
  has a `signatures` block, and `FileAssertPdfAssert.Run` calls `Run` through `RunSignatureChecks` after the
  document assertions.
