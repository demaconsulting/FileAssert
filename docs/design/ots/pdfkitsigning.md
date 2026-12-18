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
  field name, the validity of the byte range, the digest, and the signature (`IsIntact`, which also needs
  only permitted later changes), whether the signature covers the whole file (`CoversWholeFile`), the
  classification of the later changes (`Modifications`), the chain validation of the signer certificate
  (`Chain`, and `IsTrusted`), and the issues with a severity and a message.
- The completeness of the result (`PdfSignatureVerification.IsComplete`), and the incomplete-analysis
  issue of a signature, which FileAssert reports as "could not be fully determined" instead of a verdict.
- The verification options, stated explicitly in `FileAssertPdfSignatureChecks`: the analysis of the later
  changes is on, a new signature field is not allowed under form-fill certification, the password of the
  `pdf:` block opens an encrypted document, and the chain policy is the explicit policy of FileAssert.
  The limits keep PdfKit's defaults. No timestamp chain policy is given, so the trust of a timestamp
  authority is not evaluated.
- Signing a document with a local certificate (`PdfDocumentSigner.SignAsync` with
  `PdfCertificateSigner`), used by the test fixtures only: they create a self-signed certificate in
  memory for the test and sign documents with it, so no signed file and no private key is checked in.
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
- A certificate chain is evaluated at the time of the check, so an archived document whose signer
  certificate has expired is not trusted.

The trust roots are those of the operating system (the Windows certificate store, the OpenSSL trust
directories on Linux, and the keychains on macOS) and so can differ between machines. FileAssert never
installs a certificate into any store. The tests pass a policy with a custom root trust through an
injectable factory, which is how a test trusts a certificate without touching a store.

PdfKit is pre-1.0 and its API can change in any pre-release. The package reference is pinned to the same
exact version as PdfKit.Core and PdfKit.Layout, with a comment in the project file, so the three are
bumped together.

### Licensing

The library is MIT licensed and its package carries no third-party data. It depends on the Microsoft
`System.Security.Cryptography.Pkcs` package, which is declared MIT and ships in the tool package as a
transitive dependency.
