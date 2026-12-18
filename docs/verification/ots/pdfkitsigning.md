## PdfKit.Signing Verification

This document provides the verification evidence for the PdfKit.Signing OTS software item.
Requirements for this OTS item are defined in the PdfKit.Signing OTS Software Requirements document.

### Required Functionality

PdfKit.Signing is the PDF digital signature library used by FileAssert to verify the signatures of PDF
documents under test for `pdf:` assertions, and by the test fixtures to sign documents. The verification of
the byte range, the digest, and the signature, the classification of the changes that follow a signature,
the report of whether a signature covers the whole file, the evaluation of the signer certificate chain
under a policy of the caller, the report of an incomplete verification, the verification of an encrypted
document with a password, and the signing of a document with a local certificate are required.

### Verification Approach

PdfKit.Signing is verified indirectly through FileAssert's own test suite, in the tests of the
`FileAssertPdfSignatureChecks` unit that carry `PdfKitSigning` in their name, and in the unit scenarios that
exercise it through the signature checks. Each scenario names a specific FileAssert test and records its
result in a TRX file. Every certificate is created in memory by the test and signs only that test's
documents: no certificate is installed into a store and no key material is written to disk or checked in. A
passing CI run for all scenarios constitutes evidence that the requirement is satisfied.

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

#### FileAssertPdfSignatureChecks_Apply_CountTwoSignatures_WithinBounds_NoError

**Scenario**: FileAssert signs a document with a second certificate after the first signature, which the test
fixture needs to check counts and the coverage of the file.

**Expected**: The test passes and the result appears in the TRX output.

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
