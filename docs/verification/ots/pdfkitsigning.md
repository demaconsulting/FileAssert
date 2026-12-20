## PdfKit.Signing Verification

This document provides the verification evidence for the PdfKit.Signing OTS software item.
Requirements for this OTS item are defined in the PdfKit.Signing OTS Software Requirements document.

### Required Functionality

PdfKit.Signing is the PDF digital signature library used by FileAssert to verify the signatures of PDF
documents under test for `pdf:` assertions, and by the test fixtures to sign documents. The verification of
the byte range, the digest, and the signature, the classification of the changes that follow a signature
(the modification level of each signature, with a permitted later change such as a second signature leaving
the earlier signature intact), the report of whether a signature covers the whole file, the listing of a
document timestamp among the signatures, the evaluation of the signer certificate chain under a policy of the
caller as given (no revocation check and no download), the judging of a time-stamping authority chain with the
signer policy at the time the token certifies (a document timestamp trusted only when that chain validates, an
untrusted authority of a signature timestamp a warning only), the report of an incomplete verification, the
verification of an encrypted document with a password and distinct failure codes for a missing and a wrong
password, the bound on the input size read from a stream, and the signing of a document with a local
certificate, also a document that is already signed, are required.

### Verification Approach

PdfKit.Signing is verified indirectly through FileAssert's own test suite and by pin tests that call the
library directly. The evidence is of three kinds: the tests of the `FileAssertPdfSignatureChecks` unit that
carry `PdfKitSigning` in their name and its other unit scenarios that exercise the library through the
signature checks; the `FileAssertPdfAssert` scenario that shows a password failure of the signature
verification in the log (`FileAssertPdfAssert_RunSignatureChecks_Failure_NoPasswordInLog`); and the pin tests
of the OTS test class (`PdfKitSigning_*`), which verify what the unit tests cannot show on their own with an
in-process time-stamping authority and certificate hierarchies created for the test. Each scenario names a
specific FileAssert test and records its result in a TRX file. Every certificate is created in memory by the
test and signs only that test's documents: no certificate is installed into a store, no key material is
written to disk or checked in, and no test uses the network (the test that proves that no download is made
listens on the loopback interface and observes that nothing connects). A passing CI run for all scenarios
constitutes evidence that the requirement is satisfied.

### Test Environment

The standard `dotnet test` runner on the supported .NET runtimes (net10.0, net11.0); no
additional environment setup is required.

### Acceptance Criteria

N/A - Acceptance criteria are managed at the system integration level. This OTS item is considered
verified when the test scenarios that exercise its functionality pass in the CI pipeline.

### Test Scenarios

#### FileAssertPdfSignatureChecks_PdfKitSigning_SignsAndVerifiesDocument

**Scenario**: FileAssert signs a one-page document with a self-signed certificate created for the test and
verifies the result with PdfKit.Signing; an unsigned document is verified as well.

**Expected**: The verification is complete and has one signature whose byte range, digest, and signature are
valid, which is intact and covers the whole file, and all signatures are intact; the unsigned document has
none. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_PdfKitSigning_ReportsTamperedAndLaterChanges

**Scenario**: PdfKit.Signing verifies a signed document with one byte changed inside the signed range, one with
an incremental update that changes the title, and one with bytes appended after the end.

**Expected**: The changed document is not intact, its digest is not valid, and it has a digest mismatch issue;
the document with the update is not intact, is not covered to the end, and has a disallowed-changes issue; the
document with trailing bytes is intact but not covered to the end. The test passes and the result appears in
the TRX output.

#### FileAssertPdfSignatureChecks_PdfKitSigning_WithoutChainPolicy_IsNeverTrusted

**Scenario**: PdfKit.Signing verifies a signed document once without a chain policy and once with a policy
that has a custom root trust holding the signer certificate, without a revocation check.

**Expected**: Without a policy the signature is intact, has no chain validation, and is not trusted; with the
policy it is trusted. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_PdfKitSigning_ReportsIncompleteVerification

**Scenario**: PdfKit.Signing verifies a document with two signatures with a limit of one signature, and a
signed document with two later revisions with a limit of one analyzed revision.

**Expected**: The first verification is not complete and has a malformed-signature issue; the signature of the
second has a change-analysis-incomplete issue. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_PdfKitSigning_EncryptedDocument_OpensWithPassword

**Scenario**: PdfKit.Signing verifies an encrypted document without signatures with its password, and without a
password.

**Expected**: With the password the verification reports an encrypted document with no signature; without it a
`PdfPasswordException` is raised. The test passes and the result appears in the TRX output.

#### FileAssertPdfAssert_RunSignatureChecks_Failure_NoPasswordInLog

**Scenario**: FileAssert verifies an encrypted document with a wrong password, and PdfKit.Signing raises a
password exception.

**Expected**: The log describes the failure by its code, and neither the wrong password nor the right one is
in it. The test passes and the result appears in the TRX output.

#### PdfKitSigning_Sign_SecondSignature_BothSignaturesIntact

**Scenario**: The OTS pin test signs a document, signs the result with a second certificate, and verifies it.

**Expected**: The bytes of the document with two signatures start with the bytes of the document with one (an
incremental update), it has two signatures with different field names, both are intact, and all signatures are
intact. The test passes and the result appears in the TRX output.

#### PdfKitSigning_LaterChanges_ModificationLevelIsReportedPerSignature

**Scenario**: The OTS pin test verifies a document with one signature, a document with two signatures, and a
signed document whose title was changed by an incremental update.

**Expected**: The single signature has no later changes (the none level); of the two signatures the first has the
signatures level and the second the none level; the signature followed by the title change has the other level
and its changes are not permitted. The test passes and the result appears in the TRX output.

#### PdfKitSigning_LaterChanges_PermittedSecondSignature_KeepsFirstIntact

**Scenario**: The OTS pin test verifies a document with two signatures.

**Expected**: The first signature is intact with permitted changes and a level other than none, and does not
cover the whole file; the second covers the whole file; all signatures are intact. The test passes and the result
appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_TrustedSecondSignatureUntrusted_NamesOnlyThatSignature

**Scenario**: FileAssert verifies a document with two signatures whose policy trusts only the first signer.

**Expected**: Only the second signature is named as not trusted, so the first signature stayed intact and trusted
after the second was added. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_ValidLaterDisallowedChange_ReportsDisallowedChanges

**Scenario**: FileAssert verifies a signed document whose title was changed by an incremental update.

**Expected**: The signature is reported as not valid with a reason that names the changes. The test passes and the
result appears in the TRX output.

#### PdfKitSigning_DocumentTimestamp_IsListedAmongSignatures

**Scenario**: The OTS pin test adds a document timestamp, issued by an in-process time-stamping authority, to a
signed document and to a document without a signature, and verifies both.

**Expected**: The signed document lists two entries, the approval signature and then the document timestamp, both
intact, with a valid timestamp token for the second; the other document lists one entry, a document timestamp that
is intact and covers the whole file. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_DocumentTimestamp_IsCountedAsSignature

**Scenario**: FileAssert applies the `count` check to a document that holds one document timestamp.

**Expected**: A count of exactly one passes and a maximum of zero fails, so the timestamp counts as a signature. The
test passes and the result appears in the TRX output.

#### PdfKitSigning_Trust_DocumentTimestamp_TrustedOnlyWhenAuthorityChainValidates

**Scenario**: The OTS pin test verifies one document timestamp without a chain policy, with a custom root policy that
trusts its authority, and with one that trusts an unrelated authority.

**Expected**: The entry is intact in all three cases. Without a policy it has no chain and is not trusted; with the
authority trusted its chain is valid and it is trusted; with the other authority its chain is not valid, it is not
trusted, and it has an untrusted-certificate issue. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_TrustedDocumentTimestampWithTrustedAuthority_NoError

**Scenario**: FileAssert applies the `trusted` check to a document timestamp under a policy that trusts the authority.

**Expected**: No error is reported. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_TrustedDocumentTimestampWithUntrustedAuthority_NamesAuthority

**Scenario**: FileAssert applies the `trusted` check to a document timestamp under the offline operating system policy,
which does not trust the test authority.

**Expected**: The error names a time-stamping authority certificate that is not trusted, not a signer certificate. The
test passes and the result appears in the TRX output.

#### PdfKitSigning_Trust_DocumentTimestampAuthorityExpiredSinceToken_IsJudgedAtTokenTime

**Scenario**: The OTS pin test issues a document timestamp that certifies a time in 2020 from an authority whose
certificate was valid only in 2020 and has expired since, and verifies it with a custom root policy that trusts the
authority, once without a policy for authorities and once with that same policy given as the policy for authorities.

**Expected**: The certified time is the time of the token. With no policy for authorities the entry is intact and
trusted (the chain is judged at the certified time); with the policy given for authorities, which is used as given
with its own time, the entry is intact and not trusted. The test passes and the result appears in the TRX output.

#### PdfKitSigning_Trust_SignatureTimestampWithUntrustedAuthority_IsWarningOnly

**Scenario**: The OTS pin test signs a document with a signature timestamp from an in-process authority, and verifies it
under a policy that trusts the signer only and under a policy that trusts the signer and the authority.

**Expected**: In both cases the signature is intact and trusted. With the authority untrusted the timestamp is valid
but its chain is not, and one untrusted-certificate issue of warning severity is added; with the authority trusted
its chain is valid and there is no such issue. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_TrustedSignatureWithUntrustedSignatureTimestamp_SignerTrustDecides

**Scenario**: FileAssert applies the `trusted` check to a signature whose signer the policy trusts and whose signature
timestamp is from an authority it does not trust.

**Expected**: No error is reported, because the trust of the signer decides. The test passes and the result appears in
the TRX output.

#### PdfKitSigning_Trust_CaIssuedLeafWithUnreachableCdpAndAia_OfflinePolicyIsHonored

**Scenario**: The OTS pin test creates a root, an intermediate, and a signer certificate whose extensions name a
revocation list, a status service, and an issuer download at a loopback address where a listener accepts no request. It
signs one document with the intermediate embedded and one without, and verifies both under a custom root policy with no
revocation check and downloads disabled.

**Expected**: The document with the intermediate is intact and trusted; the one without is intact and not trusted; and
the listener saw no connection, so nothing was checked or downloaded. The test passes and the result appears in the TRX
output.

#### PdfKitSigning_Password_MissingAndWrongPassword_RaiseDistinctPasswordFailures

**Scenario**: The OTS pin test verifies an encrypted document without a password and with a wrong password.

**Expected**: Both raise a `PdfPasswordException`, with the password-required code for the first and the
password-incorrect code for the second, and the message of the second does not hold the wrong password. The test passes
and the result appears in the TRX output.

#### PdfKitSigning_Verify_StreamLongerThanMaxInputSize_IsRefusedBeforeBufferingIt

**Scenario**: The OTS pin test verifies a signed document, longer than 1024 bytes, from a seekable stream and from a
stream that cannot seek, with the maximum input size set to 1024 bytes, and verifies the same document under the default
limit.

**Expected**: Both are refused with a format exception that names the maximum input size; the seekable stream was not
read at all, and at most 1025 bytes were read from the other; the default limit accepts the document. The test passes
and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_TrustedWithCustomRoot_NoError

**Scenario**: FileAssert passes a chain policy with a custom root trust holding the signer certificate and
checks that the signature is trusted.

**Expected**: The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_TrustedSelfSignedWithSystemPolicy_ReportsNotTrusted

**Scenario**: FileAssert verifies a self-signed signature under the offline operating system policy.

**Expected**: The signature is intact and not trusted. The test passes and the result appears in the TRX
output.

#### FileAssertPdfSignatureChecks_Apply_CoversWholeFileTrailingBytes_ReportsUnsignedData

**Scenario**: FileAssert verifies a signed document with bytes appended after the signature.

**Expected**: PdfKit.Signing reports that the signature does not cover the whole file. The test passes and the
result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_CoversWholeFileLaterRevision_ReportsLaterRevisions

**Scenario**: FileAssert verifies a signed document with an incremental update after the signature.

**Expected**: PdfKit.Signing reports that the signature does not cover the whole file and classifies the
change. The test passes and the result appears in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_MoreSignaturesThanLimit_ReportsCouldNotBeDetermined

**Scenario**: FileAssert verifies a document with two signatures with a limit of one signature.

**Expected**: PdfKit.Signing reports the verification as incomplete. The test passes and the result appears
in the TRX output.

#### FileAssertPdfSignatureChecks_Apply_ChangeAnalysisIncomplete_ReportsCouldNotBeDetermined

**Scenario**: FileAssert verifies a signed document with two later revisions with a limit of one analyzed
revision.

**Expected**: PdfKit.Signing reports that the analysis of the changes is incomplete. The test passes and the
result appears in the TRX output.
