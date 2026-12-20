### FileAssertPdfSignatureChecks Verification

This document describes the unit-level verification design for the `FileAssertPdfSignatureChecks` unit.
It defines the test scenarios, dependency usage, and requirement coverage for
`Modeling/FileAssertPdfSignatureChecks.cs`.

#### Verification Approach

`FileAssertPdfSignatureChecks` is verified with unit tests defined in `FileAssertPdfSignatureChecksTests.cs`.
Every document is generated in memory with PdfKit and signed with PdfKit.Signing, so no binary file is
checked in. The signing certificates are self-signed ECDSA certificates created in memory by the test with
`CertificateRequest`: each certificate signs only the documents of one test, no certificate is installed
into a machine or user store, and no key material is written to disk or checked in. The fixtures are a
signed document, a document with two signatures by different certificates, a signed document with one byte
changed inside the signed range, a signed document with an incremental update (one or two revisions), and a
signed document with bytes appended after the end.

The tests that need a trusted signer inject a chain policy with a custom root trust that holds only the
certificate of the test, without a revocation check and without downloads, through the `chainPolicyFactory`
parameter of `Create`; the tests that check the default behavior use the offline operating system policy,
under which a certificate that nobody installed is not trusted on any machine. An incomplete verification is
produced with real documents and the `limits` parameter of `Create` (a maximum of one signature or one
analyzed revision), because the result types of PdfKit cannot be built by a test. The bounded list and the escaping
of names are driven through `DescribeSignatureProblems` and `FormatFieldName`, and the bounded list of issues of one
signature through `Apply` with a signature that has many error issues, because a list of more than five damaged
signatures and a field name with control characters are not worth building as documents. A document timestamp is
produced without a network: an in-process time-stamping authority (a test helper that implements PdfKit's timestamp
client with a self-signed authority certificate created in memory) timestamps a document, so the count, trusted, and
untrusted-authority cases of a document timestamp run on real documents. The fixed order of the reports is verified
by reading the sequence of the error lines of one document that violates every configured check.

The tests verify the signatures through `Run` with a stream over the bytes, and read the error log of the
context, which is flushed when the context is disposed. The tests that carry `PdfKitSigning` in their name
also serve as the evidence for the PdfKit.Signing OTS requirements. The fixture helpers are internal members
of the test class so that the tests of `FileAssertPdfAssert`, the zip asserter, the subsystems, and the
system can sign documents the same way.

#### Test Environment

Tests execute in the standard CI pipeline environment using the xUnit test runner. No special hardware,
peripherals, network access, or environment configuration is required.

#### Acceptance Criteria

All listed unit test scenarios pass on every supported platform and runtime combination. No test
failures, unhandled exceptions, or assertion errors occur. Code coverage for
`FileAssertPdfSignatureChecks.cs` meets the project minimum threshold.

#### Dependencies

| Dependency | Usage in Tests |
| ------------ | ------------------------------------------------------------- |
| `Context` | Used directly (not mocked) — created with a log file. |
| PdfKit.Core, PdfKit.Signing | Used directly to create, sign, and verify the documents. |
| `TestTimestampAuthority` | In-process time-stamping authority (test helper) for document timestamps. |
| `X509ChainPolicy` | A custom root policy is injected where a certificate has to be trusted. |

#### Test Scenarios

##### FileAssertPdfSignatureChecks_Create_NullData_ThrowsArgumentNullException

**Scenario**: `Create` is called with `null` data.

**Expected**: An `ArgumentNullException` is thrown.

##### FileAssertPdfSignatureChecks_Create_NoKey_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a block that has no key.

**Expected**: An `InvalidOperationException` is thrown that says at least one of the keys is needed.

##### FileAssertPdfSignatureChecks_Create_CountNoBound_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a `count` that has neither `min` nor `max`.

**Expected**: An `InvalidOperationException` is thrown that names `signatures count`.

##### FileAssertPdfSignatureChecks_Create_CountNegative_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a negative `min`.

**Expected**: An `InvalidOperationException` is thrown that says the bound must not be negative.

##### FileAssertPdfSignatureChecks_Create_CountMinGreaterThanMax_ThrowsInvalidOperationException

**Scenario**: `Create` is called with a `min` of 2 and a `max` of 1.

**Expected**: An `InvalidOperationException` is thrown that says the minimum is greater than the maximum.

##### FileAssertPdfSignatureChecks_Create_ValidFalse_ThrowsInvalidOperationException

**Scenario**: `Create` is called with `valid: false`.

**Expected**: An `InvalidOperationException` is thrown that says `signatures valid` must be true.

##### FileAssertPdfSignatureChecks_Create_TrustedFalse_ThrowsInvalidOperationException

**Scenario**: `Create` is called with `trusted: false`.

**Expected**: An `InvalidOperationException` is thrown that says `signatures trusted` must be true.

##### FileAssertPdfSignatureChecks_Create_CoversWholeFileFalse_ThrowsInvalidOperationException

**Scenario**: `Create` is called with `covers-whole-file: false`.

**Expected**: An `InvalidOperationException` is thrown that says `signatures covers-whole-file` must be true.

##### FileAssertPdfSignatureChecks_Create_AllKeys_Creates

**Scenario**: `Create` is called with a count and all three checks.

**Expected**: The checks are created.

##### FileAssertPdfSignatureChecks_CreateOptions_NoTrustedCheck_HasNoChainPolicy

**Scenario**: The verification options are created for a configuration with `count` and `valid` but without
`trusted`, and the chain policy factory is one that fails when it is called.

**Expected**: The factory is never called and the options have no chain policy, so a configuration that does not ask
for trust does not depend on the machine.

##### FileAssertPdfSignatureChecks_Apply_CountMinOnUnsignedDocument_ReportsBelowMinimum

**Scenario**: An unsigned document is checked for a minimum of one signature.

**Expected**: The failure says the document has 0 signatures, below the minimum of 1.

##### FileAssertPdfSignatureChecks_Apply_CountMaxZeroOnUnsignedDocument_NoError

**Scenario**: An unsigned document is checked for a maximum of zero signatures.

**Expected**: No error.

##### FileAssertPdfSignatureChecks_Apply_CountTwoSignatures_WithinBounds_NoError

**Scenario**: A document with two signatures is checked for one to two signatures.

**Expected**: No error.

##### FileAssertPdfSignatureChecks_Apply_CountExceedsMax_ReportsExceeds

**Scenario**: A document with two signatures is checked for a maximum of one.

**Expected**: The failure says the document has 2 signatures, above the maximum of 1.

##### FileAssertPdfSignatureChecks_Apply_DocumentTimestamp_IsCountedAsSignature

**Scenario**: A document that carries one document timestamp, made by the in-process time-stamping authority, and no
signature is checked for a count of exactly one, and for a count of at most zero.

**Expected**: The first check reports nothing and the second reports that the document has 1 signature, above the
maximum of 0, so the document timestamp counts like a signature.

##### FileAssertPdfSignatureChecks_Apply_ValidSignedDocument_NoError

**Scenario**: A signed document is checked for `valid`.

**Expected**: No error.

##### FileAssertPdfSignatureChecks_Apply_ValidTamperedDocument_ReportsDigestMismatch

**Scenario**: A signed document with one byte changed inside the signed range is checked for `valid`.

**Expected**: The failure names `Signature1` as not intact and quotes the digest problem.

##### FileAssertPdfSignatureChecks_Apply_ValidLaterDisallowedChange_ReportsDisallowedChanges

**Scenario**: A signed document with an incremental update that changes the title is checked for `valid`.

**Expected**: The failure says the signatures are not valid and quotes the change problem.

##### FileAssertPdfSignatureChecks_Apply_ValidUnsignedDocument_ReportsNoSignatures

**Scenario**: An unsigned document is checked for `valid`.

**Expected**: The failure says the document has no digital signatures but valid signatures are required.

##### FileAssertPdfSignatureChecks_DescribeSignatureProblems_ManyProblems_BoundedAtFiveThenCount

**Scenario**: Eight signature messages are described.

**Expected**: The text quotes the first five and ends with `and 3 more`.

##### FileAssertPdfSignatureChecks_Apply_ManyErrorIssues_IntegrityMessageBounded

**Scenario**: A signature that is not intact and has eight error-severity issues, one of them very long and one with
a line break, is checked for `valid`.

**Expected**: The failure is one line that quotes the first five issues, ends with `and 3 more`, shows the line break
as an escape sequence, and cuts the long issue, so one hostile signature cannot produce an unbounded message.

##### FileAssertPdfSignatureChecks_FormatFieldName_ControlCharacters_Sanitized

**Scenario**: A field name with a line break and more than 80 characters, and a missing name, are formatted.

**Expected**: The control characters appear as escape sequences, the long name is cut and ends in three dots, and
the missing name reads `(unnamed)`.

##### FileAssertPdfSignatureChecks_Apply_TrustedSelfSignedWithSystemPolicy_ReportsNotTrusted

**Scenario**: A self-signed document is checked for `valid` and `trusted` under the default policy.

**Expected**: Only the trust check fails; its message names the signature and the chain status.

##### FileAssertPdfSignatureChecks_Apply_TrustedWithCustomRoot_NoError

**Scenario**: A signed document is checked for `valid`, `trusted`, and `covers-whole-file` with a policy whose
custom root trust holds the certificate of the test.

**Expected**: No error.

##### FileAssertPdfSignatureChecks_Apply_TrustedSecondSignatureUntrusted_NamesOnlyThatSignature

**Scenario**: A document with two signatures is checked for `trusted` with a policy that trusts only the first
signer.

**Expected**: The failure names `Signature2` and does not name `Signature1`.

##### FileAssertPdfSignatureChecks_Apply_TrustedTamperedDocument_ReportsNotIntact

**Scenario**: A changed document that was signed with a trusted certificate is checked for `trusted`.

**Expected**: The failure reports the signature as not intact, not as untrusted.

##### FileAssertPdfSignatureChecks_Apply_TrustedUnsignedDocument_ReportsNoSignatures

**Scenario**: An unsigned document is checked for `trusted`.

**Expected**: The failure says the document has no digital signatures but trusted signatures are required.

##### FileAssertPdfSignatureChecks_Apply_TrustedDocumentTimestampWithTrustedAuthority_NoError

**Scenario**: A document with one document timestamp from the in-process time-stamping authority is checked for
`trusted` with a policy whose custom root trust holds the certificate of that authority.

**Expected**: No error: the document timestamp counts as a signature and is trusted because the chain of its
time-stamping authority validates.

##### FileAssertPdfSignatureChecks_Apply_TrustedDocumentTimestampWithUntrustedAuthority_NamesAuthority

**Scenario**: The same document is checked for `trusted` under the default offline policy, under which the
authority certificate that nobody installed is not trusted.

**Expected**: The failure names the entry and says that it has a time-stamping authority certificate that is not
trusted, with the chain status, and it does not say `signer certificate`.

##### FileAssertPdfSignatureChecks_Apply_TrustedSignatureWithUntrustedSignatureTimestamp_SignerTrustDecides

**Scenario**: A document is signed by a certificate that the policy trusts, and the signature embeds a signature
timestamp from the in-process authority whose certificate the policy does not trust. It is checked for `valid` and
`trusted`.

**Expected**: No error: the verdict of `trusted` follows the signer certificate, and an untrusted authority of a
signature timestamp does not change it.

##### FileAssertPdfSignatureChecks_Apply_CoversWholeFileSignedLast_NoError

**Scenario**: A signed document is checked for `covers-whole-file`.

**Expected**: No error.

##### FileAssertPdfSignatureChecks_Apply_CoversWholeFileTrailingBytes_ReportsUnsignedData

**Scenario**: A signed document with bytes appended is checked for `covers-whole-file`.

**Expected**: The failure says that bytes that no signature covers follow the last signature.

##### FileAssertPdfSignatureChecks_Apply_CoversWholeFileLaterRevision_ReportsLaterRevisions

**Scenario**: A signed document with an incremental update is checked for `covers-whole-file`.

**Expected**: The failure says that later revisions with changes follow the last signature.

##### FileAssertPdfSignatureChecks_Apply_CoversWholeFileSecondSignatureCoversFile_NoError

**Scenario**: A document with two signatures, of which only the second covers the whole file, is checked for
`covers-whole-file`.

**Expected**: No error.

##### FileAssertPdfSignatureChecks_Apply_CoversWholeFileUnsignedDocument_ReportsNoSignatures

**Scenario**: An unsigned document is checked for `covers-whole-file`.

**Expected**: The failure says the document has no digital signatures but one that covers the whole file is
required.

##### FileAssertPdfSignatureChecks_CreateOfflineChainPolicy_IsOfflineSystemTrust

**Scenario**: The default chain policy is created.

**Expected**: Its trust mode is the system store, its revocation mode is no check, and certificate downloads
are disabled.

##### FileAssertPdfSignatureChecks_CreateOptions_PinsAnalyzeChangesAndPassword

**Scenario**: The verification options are created with a trust check and a password, and without either.

**Expected**: In both option sets the analysis of later changes is on, a new signature field is not allowed under
form-fill certification, and the password is the one that was passed (null when none), so the password does not
depend on `trusted`. Only the option set with the trust check has an offline chain policy, and neither has a
timestamp chain policy.

##### FileAssertPdfSignatureChecks_CreateOptions_NoTimestampChainPolicy_FallsBackToSignerPolicy

**Scenario**: The verification options are created with a trust check, and a signed document with a signature
timestamp is verified with them.

**Expected**: The options have no timestamp chain policy, so PdfKit judges the timestamp authority with the signer
policy at the time the timestamp certifies; the test pins the null `TimestampChainPolicy` and the resulting
behavior that the design documents.

##### FileAssertPdfSignatureChecks_Apply_MoreSignaturesThanLimit_ReportsCouldNotBeDetermined

**Scenario**: A document with two signatures is checked for a count of two and `valid` with a limit of one
signature.

**Expected**: One failure says the signatures could not be fully determined; no count or validity message
appears.

##### FileAssertPdfSignatureChecks_Apply_Incomplete_MessageIsNeutral

**Scenario**: A document with two signatures is checked for `valid` with a limit of one signature.

**Expected**: The failure says that the signatures could not be fully determined and does not claim that PdfKit could
not read all signature fields, because the result does not tell which reason applied.

##### FileAssertPdfSignatureChecks_Apply_AllChecksFail_ReportInFixedOrder

**Scenario**: A document with a tampered signature and trailing bytes is checked with a count that it violates,
`valid`, `trusted` under the default policy, and `covers-whole-file`, and the error lines of the log are read in the
order they were written.

**Expected**: Exactly four errors appear, in the order count, valid, trusted, and covers-whole-file, each once.

##### FileAssertPdfSignatureChecks_Apply_ChangeAnalysisIncomplete_ReportsCouldNotBeDetermined

**Scenario**: A signed document with two later revisions is checked for `valid` with a limit of one analyzed
revision.

**Expected**: The failure says the validity could not be fully determined and names `Signature1`; it does not say
the signatures are not valid.

##### FileAssertPdfSignatureChecks_Run_EntryOpenFails_Propagates

**Scenario**: `Run` is called with a function that throws an `IOException`.

**Expected**: The exception propagates to the caller.

##### FileAssertPdfSignatureChecks_Apply_FailureMessages_ContainNoPassword

**Scenario**: An encrypted document without signatures is checked with every check and its password.

**Expected**: The failures say that there are no digital signatures and none contains the password.

##### FileAssertPdfSignatureChecks_PdfKitSigning_SignsAndVerifiesDocument

**Scenario**: A document is signed and verified with PdfKit.Signing (PdfKit.Signing evidence).

**Expected**: The verification is complete with one intact signature that covers the whole file; an unsigned
document has none.

##### FileAssertPdfSignatureChecks_PdfKitSigning_ReportsTamperedAndLaterChanges

**Scenario**: PdfKit.Signing verifies a changed document, a document with an incremental update, and a
document with trailing bytes (PdfKit.Signing evidence).

**Expected**: The results are not intact with a digest mismatch, not intact and not covered with disallowed
changes, and intact but not covered.

##### FileAssertPdfSignatureChecks_PdfKitSigning_WithoutChainPolicy_IsNeverTrusted

**Scenario**: PdfKit.Signing verifies a signed document without and with a custom root policy (PdfKit.Signing
evidence).

**Expected**: Without a policy the signature is never trusted; with the policy it is.

##### FileAssertPdfSignatureChecks_PdfKitSigning_ReportsIncompleteVerification

**Scenario**: PdfKit.Signing verifies documents with a limit of one signature and of one analyzed revision
(PdfKit.Signing evidence).

**Expected**: The first result is incomplete; the signature of the second has an incomplete-analysis issue.

##### FileAssertPdfSignatureChecks_PdfKitSigning_EncryptedDocument_OpensWithPassword

**Scenario**: PdfKit.Signing verifies an encrypted document with and without its password (PdfKit.Signing
evidence).

**Expected**: With the password the result is encrypted without signatures; without it a password exception
is raised.
