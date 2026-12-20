## PdfKit.Signing OTS Design

PdfKit.Signing (`DemaConsulting.PdfKit.Signing`) is the PDF digital signature library used by FileAssert
to verify the signatures of a PDF document and, in the tests, to sign documents.

### Purpose

A PDF can carry cryptographic signatures that bind a signer to the bytes of the document. Checking a
signature means checking its byte range, its digest, and its CMS signature, deciding whether the changes
that follow it are permitted, and building the certificate chain of the signer. PdfKit.Signing does all
of that for the `signatures` block of the `pdf:` assertion and reports problems as issues instead of
throwing. It is a managed, MIT-licensed library from the same organization as FileAssert and depends on
PdfKit.Core and on the Microsoft `System.Security.Cryptography.Pkcs` package.

### Features Used

- Verification of a whole file (`PdfSignatureVerifier.Verify` with a stream), giving per signature: the
  field name, the kind (an approval or certification signature, or a document timestamp), the validity of the
  byte range, the digest, and the signature (`IsIntact`, which also needs only permitted later changes), whether
  the signature covers the whole file (`CoversWholeFile`) and the revision it covers (`CoveredRevisionIndex`),
  the classification of the later changes (`Modifications`: none, or the highest kind of a later change, so a
  later signature is a permitted kind and an edit of the document information is the other kind), the chain
  validation of the signer certificate (`Chain`, its status flags `Chain.Status` that name why a chain failed,
  and `IsTrusted`), and the issues with a kind, a severity, and a message (FileAssert shows the messages of
  the error-severity issues and reads the kind of the incomplete change analysis,
  `PdfSignatureIssueKind.ChangeAnalysisIncomplete`).
- The list of signatures includes a document timestamp (`PdfSignatureKind.DocumentTimestamp`) as an entry of
  its own, with the same fields; the `count`, `valid`, and `covers-whole-file` checks therefore treat it as a
  signature.
- The completeness of the result (`PdfSignatureVerification.IsComplete`), and the incomplete-analysis
  issue of a signature (`PdfSignatureIssueKind.ChangeAnalysisIncomplete`), which FileAssert reports as "could
  not be fully determined" instead of a verdict.
- The verification options, stated explicitly in `FileAssertPdfSignatureChecks`: the analysis of the later
  changes is on, a new signature field is not allowed under form-fill certification, the password of the
  `pdf:` block opens an encrypted document, and the chain policy is the explicit policy of FileAssert, which
  is passed only when the `trusted` check is configured (without it no chain policy is created and no chain is
  evaluated). The limits keep PdfKit's defaults, among them the maximum input size of 1,073,741,824 bytes that
  bounds the read of the stream: a stream that tells its length and is longer is refused before anything is
  read, and a stream that does not is read for at most one byte more than the limit, in both cases with a
  format exception. No separate chain policy for time-stamping authorities is given (`TimestampChainPolicy` is
  null), so PdfKit judges the chain of every time-stamping authority with the signer chain policy (see
  Timestamp Trust below).
- Signing a document with a local certificate (`PdfDocumentSigner.SignAsync` with
  `PdfCertificateSigner`), used by the test fixtures only: they create a self-signed certificate in
  memory for the test and sign documents with it, so no signed file and no private key is checked in. Signing
  a document that is already signed appends an incremental update and leaves the bytes of the signed document
  as they were, which is how a second signature keeps the first intact. The fixtures also create document
  timestamps and signature timestamps with an in-process time-stamping authority
  (`PdfDocumentSigner.AddDocumentTimestampAsync` and `PdfSignatureOptions.TimestampClient` with an
  `IPdfTimestampClient` that signs its tokens with a certificate created for the test), so no network is used.
- The exception types of the PdfKit.Core family that the verification raises when the file cannot be
  opened at all (`PdfFormatException`, `PdfPasswordException`, `PdfUnsupportedFeatureException`).

### Integration Pattern

PdfKit.Signing is referenced as a NuGet package by the main `DemaConsulting.FileAssert` project and is used
only by the `FileAssertPdfSignatureChecks` unit. The unit reads the file from its container a second time,
only when a `signatures` key is configured, because the verification needs the raw bytes that PdfKit.Core
does not keep once a document is open.

Trust is evaluated under an explicit chain policy that FileAssert creates: the trust mode is the operating
system store, the revocation mode is no check, and certificate downloads are disabled. The verification
therefore needs no network and gives the same answer for the same file on a machine with the same trust
store and the same time. Three consequences follow, and the user guide states them:

- Revocation is not checked.
- An intermediate certificate must be embedded in the signature or present in the operating system store.
- The chain of a signer certificate is evaluated at the time of the check, so an archived document whose
  signer certificate has expired is not trusted.

The trust roots are those of the operating system (the Windows certificate store, the OpenSSL trust
directories on Linux, and the keychains on macOS) and so can differ between machines. FileAssert never
installs a certificate into any store. The tests pass a policy with a custom root trust through an
injectable factory, which is how a test trusts a certificate without touching a store.

#### Timestamp Trust

FileAssert gives PdfKit no chain policy of its own for time-stamping authorities
(`PdfVerificationOptions.TimestampChainPolicy` is null on purpose). PdfKit then evaluates the chain of every
time-stamping authority with the signer chain policy, for the purpose of time stamping, with its verification
time set to the time that the timestamp token certifies, not to the time of the check. An authority
certificate that was valid when the token was issued therefore still validates after it has expired. The
consequences, which are those that the unit design of `FileAssertPdfSignatureChecks` states and the user guide
describes, are:

- A signature timestamp whose authority chain does not validate adds a warning-severity issue to the
  signature, which affects neither `IsIntact` nor `IsTrusted`; the verdict of `trusted` is about the signer
  certificate.
- A document timestamp is an entry of its own whose chain is the authority chain, and PdfKit sets its trust to
  intact and chain valid. With `trusted` configured, such an entry is trusted only when its authority chain
  validates under the offline operating system policy at the certified time. Without a chain policy it is never
  trusted.

#### Pin Tests

Most of the evidence comes from FileAssert's own tests of the signature checks. The behaviors that those tests
cannot show on their own are pinned directly against the library in
`test/DemaConsulting.FileAssert.Tests/Ots/PdfKitSigningTests.cs`, with certificates created in memory and an
in-process time-stamping authority (`Ots/TestTimestampAuthority.cs`) that never uses the network: a document
timestamp is listed among the signatures, a document timestamp is trusted only when its authority chain
validates and is judged at the token time, an untrusted authority of a signature timestamp is a warning only,
the chain policy of the caller is honored without revocation check or download (with a signer certificate that
names a revocation list, a status service, and an issuer download at a loopback address where nothing answers,
and the test observes that no connection is made), the later changes are classified per signature, a second
signature keeps the first intact, a missing and a wrong password have different failure codes, and the input
size bound refuses a long stream. A PdfKit upgrade that changes one of them fails there first.

#### Traceability

The composite requirement `FileAssert-OTS-PdfKitSigning` is a child of `FileAssert-System-PdfSignatureChecks`,
and all the other requirements of this item are reached through it. Two of them are derived rather than
stated by that system requirement. The password requirements exist because the signature verification reads
the file with the password of the `pdf:` block, which is the subject of `FileAssert-System-PdfPassword`; they
are reached through the signature checks, not through that password requirement, whose OTS evidence for the
password is that of PdfKit.Core. The signing requirement exists because the tests need signed documents, so it
is test-fixture use only and is reached through the signature checks, whose justification does not drive
signing.

PdfKit is pre-1.0 and its API can change in any pre-release. The package reference names one fixed version
with no floating range, the same version as PdfKit.Core and PdfKit.Layout, with a comment in the project file;
the version is a NuGet minimum version that resolves to exactly that version unless another package raises it.
The three packages are bumped together.

### Licensing

The library is MIT licensed and its package carries no third-party data. It depends on the Microsoft
`System.Security.Cryptography.Pkcs` package, which is declared MIT and ships in the tool package as a
transitive dependency.
