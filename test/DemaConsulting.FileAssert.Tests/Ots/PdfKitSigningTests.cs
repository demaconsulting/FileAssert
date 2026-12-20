// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

namespace DemaConsulting.FileAssert.Tests.Ots;

/// <summary>
///     Verification of the PdfKit.Signing behaviors that FileAssert relies on.
/// </summary>
/// <remarks>
///     PdfKit.Signing is a runtime OTS item. FileAssert's own tests show it working through the signature checks;
///     these tests pin, directly against the library, the behaviors that those checks rely on and cannot show on their
///     own: that a document timestamp is listed among the signatures, how the chain of a time-stamping authority is
///     judged, that the chain policy of the caller is honored without a revocation check and without a download,
///     the classification of the changes that follow a signature, the second signature of a signed document, and the
///     bounded read of a stream. A PdfKit upgrade that changes one of them fails here first. Every certificate is
///     created in memory by the test and signs only that test's documents: no certificate is installed into a store,
///     no key material is written to disk, and nothing uses the network.
/// </remarks>
[Collection("Sequential")]
public sealed class PdfKitSigningTests
{
    // ----- fixtures -----

    /// <summary>
    ///     Creates a self-signed certificate with an ECDSA P-256 key that can sign a document.
    /// </summary>
    /// <param name="commonName">The common name of the certificate.</param>
    /// <returns>The certificate with its private key; the caller disposes it.</returns>
    private static X509Certificate2 CreateSignerCertificate(string commonName)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
    }

    /// <summary>
    ///     Creates a certificate authority certificate with an ECDSA P-256 key.
    /// </summary>
    /// <param name="commonName">The common name of the certificate.</param>
    /// <param name="issuer">The issuing authority, or null for a self-signed root.</param>
    /// <returns>The certificate with its private key; the caller disposes it.</returns>
    private static X509Certificate2 CreateAuthorityCertificate(string commonName, X509Certificate2? issuer)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        return Issue(request, key, issuer);
    }

    /// <summary>
    ///     Creates a signer certificate issued by an authority, whose extensions name a revocation list, an online
    ///     status service, and an issuer download at the given base address.
    /// </summary>
    /// <param name="commonName">The common name of the certificate.</param>
    /// <param name="issuer">The issuing authority.</param>
    /// <param name="baseUrl">The base address that the revocation and issuer extensions point to.</param>
    /// <returns>The certificate with its private key; the caller disposes it.</returns>
    private static X509Certificate2 CreateIssuedSignerCertificate(string commonName, X509Certificate2 issuer, string baseUrl)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));

        // The addresses are where a validator that did not honor the offline policy would go
        string[] revocationLists = [$"{baseUrl}/revocation.crl"];
        string[] statusServices = [$"{baseUrl}/status"];
        string[] issuerDownloads = [$"{baseUrl}/issuer.cer"];
        request.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension(revocationLists));
        request.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension(statusServices, issuerDownloads));
        return Issue(request, key, issuer);
    }

    /// <summary>
    ///     Issues a certificate from a request, signed by an authority, or self-signed when there is none.
    /// </summary>
    /// <param name="request">The certificate request.</param>
    /// <param name="key">The private key of the request.</param>
    /// <param name="issuer">The issuing authority, or null for a self-signed certificate.</param>
    /// <returns>The certificate with its private key.</returns>
    private static X509Certificate2 Issue(CertificateRequest request, ECDsa key, X509Certificate2? issuer)
    {
        var notBefore = DateTimeOffset.UtcNow.AddDays(-1);
        if (issuer is null)
        {
            return request.CreateSelfSigned(notBefore, DateTimeOffset.UtcNow.AddYears(1));
        }

        // An issued certificate cannot outlive its issuer
        var serialNumber = RandomNumberGenerator.GetBytes(8);
        serialNumber[0] = (byte)((serialNumber[0] & 0x7F) | 0x01);
        using var issued = request.Create(issuer, notBefore, new DateTimeOffset(issuer.NotAfter), serialNumber);
        return issued.CopyWithPrivateKey(key);
    }

    /// <summary>
    ///     Builds a one-page PDF document that is not signed.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    private static byte[] BuildPdf()
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Contract";
        document.AddPage(PdfPageSize.A4);
        return document.ToArray();
    }

    /// <summary>
    ///     Signs a document with a certificate.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF document, signed or not.</param>
    /// <param name="certificate">The certificate that holds the private key.</param>
    /// <param name="options">The signature options, or null for the defaults.</param>
    /// <param name="chain">The intermediate certificates to embed, or null for none.</param>
    /// <returns>The bytes of the signed document.</returns>
    private static byte[] Sign(
        byte[] pdf,
        X509Certificate2 certificate,
        PdfSignatureOptions? options = null,
        IEnumerable<X509Certificate2>? chain = null)
    {
        var signer = new PdfCertificateSigner(certificate, chain);
        return PdfDocumentSigner.SignAsync(pdf, signer, options).GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Appends an incremental update that changes the title of a document.
    /// </summary>
    /// <param name="pdf">The bytes of a document.</param>
    /// <param name="title">The new title.</param>
    /// <returns>The bytes of the document with the update.</returns>
    private static byte[] AppendIncrementalTitleChange(byte[] pdf, string title)
    {
        using var input = new MemoryStream(pdf);
        using var document = PdfDocument.Open(input);
        document.Info.Title = title;
        using var output = new MemoryStream();
        document.Save(output, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        return output.ToArray();
    }

    /// <summary>
    ///     Creates a chain policy that trusts only the given certificates as roots, without a revocation check and
    ///     without downloads, so no certificate has to be installed into a store.
    /// </summary>
    /// <param name="certificates">The certificates to trust as roots.</param>
    /// <returns>The chain policy.</returns>
    private static X509ChainPolicy CreateCustomRootPolicy(params X509Certificate2[] certificates)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
            DisableCertificateDownloads = true
        };
        policy.CustomTrustStore.AddRange(
            certificates.Select(certificate => X509CertificateLoader.LoadCertificate(certificate.RawData)).ToArray());
        return policy;
    }

    /// <summary>
    ///     Verifies the signatures of a document under a chain policy.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF document.</param>
    /// <param name="policy">The chain policy, or null for none.</param>
    /// <param name="timestampPolicy">The chain policy for time-stamping authorities, or null for none.</param>
    /// <returns>The verification result.</returns>
    private static PdfSignatureVerification Verify(
        byte[] pdf,
        X509ChainPolicy? policy = null,
        X509ChainPolicy? timestampPolicy = null)
    {
        return PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions { ChainPolicy = policy, TimestampChainPolicy = timestampPolicy });
    }

    /// <summary>
    ///     A readable stream that cannot seek, tells no length, and counts the bytes that were read from it.
    /// </summary>
    /// <param name="data">The bytes that the stream provides.</param>
    private sealed class CountingStream(byte[] data) : Stream
    {
        /// <summary>The bytes that the stream provides.</summary>
        private readonly MemoryStream _inner = new(data);

        /// <summary>Gets the number of bytes that were read from the stream.</summary>
        public long BytesRead { get; private set; }

        /// <inheritdoc />
        public override bool CanRead => true;

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override long Length => throw new NotSupportedException();

        /// <inheritdoc />
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void Flush()
        {
            // Nothing is buffered for writing
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = _inner.Read(buffer, offset, count);
            BytesRead += read;
            return read;
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    // ----- document timestamps -----

    /// <summary>
    ///     Verifies that PdfKit lists a document timestamp among the signatures of a document, as an entry of its own
    ///     kind that is intact, both after a signature and as the only entry of a document.
    /// </summary>
    [Fact]
    public void PdfKitSigning_DocumentTimestamp_IsListedAmongSignatures()
    {
        // Arrange
        using var certificate = CreateSignerCertificate("Signer");
        using var authority = new TestTimestampAuthority();
        var stamped = authority.AddDocumentTimestamp(Sign(BuildPdf(), certificate));
        var stampOnly = authority.AddDocumentTimestamp(BuildPdf());

        // Act
        var afterSignature = PdfSignatureVerifier.Verify(stamped);
        var alone = PdfSignatureVerifier.Verify(stampOnly);

        // Assert
        Assert.Equal(2, afterSignature.Signatures.Count);
        Assert.Equal(PdfSignatureKind.Approval, afterSignature.Signatures[0].Kind);
        Assert.Equal(PdfSignatureKind.DocumentTimestamp, afterSignature.Signatures[1].Kind);
        Assert.All(afterSignature.Signatures, signature => Assert.True(signature.IsIntact));
        Assert.True(afterSignature.Signatures[1].Timestamp?.IsValid);
        var entry = Assert.Single(alone.Signatures);
        Assert.Equal(PdfSignatureKind.DocumentTimestamp, entry.Kind);
        Assert.True(entry.IsIntact);
        Assert.True(entry.CoversWholeFile);
    }

    // ----- trust -----

    /// <summary>
    ///     Verifies that a document timestamp is trusted only when it is intact and the chain of its time-stamping
    ///     authority validates under the chain policy, and is never trusted without a chain policy.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Trust_DocumentTimestamp_TrustedOnlyWhenAuthorityChainValidates()
    {
        // Arrange
        using var authority = new TestTimestampAuthority();
        using var stranger = new TestTimestampAuthority();
        var stamped = authority.AddDocumentTimestamp(BuildPdf());

        // Act
        var withoutPolicy = Assert.Single(Verify(stamped).Signatures);
        var trustingAuthority = Assert.Single(Verify(stamped, CreateCustomRootPolicy(authority.Certificate)).Signatures);
        var trustingStranger = Assert.Single(Verify(stamped, CreateCustomRootPolicy(stranger.Certificate)).Signatures);

        // Assert - the entry is intact in every case, and only the authority chain decides the trust
        Assert.All(
            [withoutPolicy, trustingAuthority, trustingStranger],
            entry =>
            {
                Assert.Equal(PdfSignatureKind.DocumentTimestamp, entry.Kind);
                Assert.True(entry.IsIntact);
            });
        Assert.Null(withoutPolicy.Chain);
        Assert.False(withoutPolicy.IsTrusted);
        Assert.True(trustingAuthority.Chain?.IsValid);
        Assert.True(trustingAuthority.IsTrusted);
        Assert.False(trustingStranger.Chain?.IsValid);
        Assert.False(trustingStranger.IsTrusted);
        Assert.Contains(trustingStranger.Issues, issue => issue.Kind == PdfSignatureIssueKind.UntrustedCertificate);
    }

    /// <summary>
    ///     Verifies that, without a chain policy of its own for time-stamping authorities, PdfKit judges the chain of
    ///     an authority at the time that the token certifies: an authority certificate that expired after the token
    ///     was issued still validates, whereas a policy given for authorities is used as given, with its own time.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Trust_DocumentTimestampAuthorityExpiredSinceToken_IsJudgedAtTokenTime()
    {
        // Arrange - the token certifies a time inside the validity of the authority certificate, which has expired since
        var tokenTime = new DateTimeOffset(2020, 6, 1, 12, 0, 0, TimeSpan.Zero);
        using var authority = new TestTimestampAuthority(
            tokenTime,
            new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var stamped = authority.AddDocumentTimestamp(BuildPdf());

        // Act - the signer policy is used for the authority, and then a policy that is given for authorities
        var judgedAtTokenTime = Assert.Single(Verify(stamped, CreateCustomRootPolicy(authority.Certificate)).Signatures);
        var judgedNow = Assert.Single(Verify(
            stamped,
            CreateCustomRootPolicy(authority.Certificate),
            CreateCustomRootPolicy(authority.Certificate)).Signatures);

        // Assert
        Assert.Equal(tokenTime, judgedAtTokenTime.Timestamp?.Time);
        Assert.True(judgedAtTokenTime.IsIntact);
        Assert.True(judgedAtTokenTime.IsTrusted);
        Assert.True(judgedNow.IsIntact);
        Assert.False(judgedNow.IsTrusted);
    }

    /// <summary>
    ///     Verifies that an authority of a signature timestamp that is not trusted adds a warning-severity issue and
    ///     changes neither the integrity nor the trust of the signature, which is about the signer certificate.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Trust_SignatureTimestampWithUntrustedAuthority_IsWarningOnly()
    {
        // Arrange
        using var certificate = CreateSignerCertificate("Signer");
        using var authority = new TestTimestampAuthority();
        var signed = Sign(BuildPdf(), certificate, new PdfSignatureOptions { TimestampClient = authority });

        // Act
        var authorityNotTrusted = Assert.Single(Verify(signed, CreateCustomRootPolicy(certificate)).Signatures);
        var authorityTrusted = Assert.Single(
            Verify(signed, CreateCustomRootPolicy(certificate, authority.Certificate)).Signatures);

        // Assert
        Assert.True(authorityNotTrusted.IsIntact);
        Assert.True(authorityNotTrusted.IsTrusted);
        Assert.True(authorityNotTrusted.Timestamp?.IsValid);
        Assert.False(authorityNotTrusted.Timestamp?.Chain?.IsValid);
        var issue = Assert.Single(authorityNotTrusted.Issues, i => i.Kind == PdfSignatureIssueKind.UntrustedCertificate);
        Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
        Assert.True(authorityTrusted.IsTrusted);
        Assert.True(authorityTrusted.Timestamp?.Chain?.IsValid);
        Assert.DoesNotContain(authorityTrusted.Issues, i => i.Kind == PdfSignatureIssueKind.UntrustedCertificate);
    }

    /// <summary>
    ///     Verifies that PdfKit evaluates the chain of a signer certificate under the policy of the caller as given: a
    ///     certificate that names a revocation list, a status service, and an issuer download is trusted without any
    ///     request to those addresses when the intermediate certificate is embedded, and is not trusted when it is
    ///     absent, because nothing is downloaded. The addresses are on the loopback interface, where nothing answers, so
    ///     a request would be a connection that the test observes.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Trust_CaIssuedLeafWithUnreachableCdpAndAia_OfflinePolicyIsHonored()
    {
        // Arrange - a root, an intermediate, and a signer with extensions that point to a listener that is never answered
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var baseUrl = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
        using var root = CreateAuthorityCertificate("Offline Test Root", null);
        using var intermediate = CreateAuthorityCertificate("Offline Test Intermediate", root);
        using var signer = CreateIssuedSignerCertificate("Offline Test Signer", intermediate, baseUrl);
        var withIntermediate = Sign(BuildPdf(), signer, chain: [intermediate]);
        var withoutIntermediate = Sign(BuildPdf(), signer);

        // Act
        var complete = Assert.Single(Verify(withIntermediate, CreateCustomRootPolicy(root)).Signatures);
        var incomplete = Assert.Single(Verify(withoutIntermediate, CreateCustomRootPolicy(root)).Signatures);

        // Assert
        Assert.Multiple(
            () => Assert.True(complete.IsIntact),
            () => Assert.True(complete.IsTrusted),
            () => Assert.True(incomplete.IsIntact),
            () => Assert.False(incomplete.IsTrusted),
            () => Assert.False(listener.Pending()));
    }

    // ----- later changes -----

    /// <summary>
    ///     Verifies that PdfKit reports, for each signature, the highest kind of change that follows it: none for the
    ///     last signature, the signatures kind for a signature followed by another signature, and the other kind for a
    ///     change of the document information.
    /// </summary>
    [Fact]
    public void PdfKitSigning_LaterChanges_ModificationLevelIsReportedPerSignature()
    {
        // Arrange
        using var first = CreateSignerCertificate("First");
        using var second = CreateSignerCertificate("Second");
        var once = Sign(BuildPdf(), first);
        var twice = Sign(once, second);
        var edited = AppendIncrementalTitleChange(once, "Changed");

        // Act
        var single = Assert.Single(PdfSignatureVerifier.Verify(once).Signatures);
        var both = PdfSignatureVerifier.Verify(twice).Signatures;
        var changed = Assert.Single(PdfSignatureVerifier.Verify(edited).Signatures);

        // Assert
        Assert.Equal(PdfModificationLevel.None, single.Modifications);
        Assert.Equal(2, both.Count);
        Assert.Equal(PdfModificationLevel.Signatures, both[0].Modifications);
        Assert.Equal(PdfModificationLevel.None, both[1].Modifications);
        Assert.Equal(PdfModificationLevel.Other, changed.Modifications);
        Assert.False(changed.AreChangesPermitted);
    }

    /// <summary>
    ///     Verifies that a later change that is permitted, a second signature, leaves the first signature intact,
    ///     though it no longer covers the whole file, and that the second signature covers it.
    /// </summary>
    [Fact]
    public void PdfKitSigning_LaterChanges_PermittedSecondSignature_KeepsFirstIntact()
    {
        // Arrange
        using var first = CreateSignerCertificate("First");
        using var second = CreateSignerCertificate("Second");
        var twice = Sign(Sign(BuildPdf(), first), second);

        // Act
        var verification = PdfSignatureVerifier.Verify(twice);

        // Assert
        Assert.Equal(2, verification.Signatures.Count);
        Assert.True(verification.Signatures[0].IsIntact);
        Assert.True(verification.Signatures[0].AreChangesPermitted);
        Assert.NotEqual(PdfModificationLevel.None, verification.Signatures[0].Modifications);
        Assert.False(verification.Signatures[0].CoversWholeFile);
        Assert.True(verification.Signatures[1].CoversWholeFile);
        Assert.True(verification.AreAllIntact);
    }

    // ----- sign -----

    /// <summary>
    ///     Verifies that PdfKit signs a document that is already signed by appending an incremental update, so the
    ///     bytes of the first signed document stay as they were, and that both signatures are intact.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Sign_SecondSignature_BothSignaturesIntact()
    {
        // Arrange
        using var first = CreateSignerCertificate("First");
        using var second = CreateSignerCertificate("Second");
        var once = Sign(BuildPdf(), first);

        // Act
        var twice = Sign(once, second);
        var verification = PdfSignatureVerifier.Verify(twice);

        // Assert
        Assert.True(twice.AsSpan(0, once.Length).SequenceEqual(once));
        Assert.Equal(2, verification.Signatures.Count);
        Assert.NotEqual(verification.Signatures[0].FieldName, verification.Signatures[1].FieldName);
        Assert.All(verification.Signatures, signature => Assert.True(signature.IsIntact));
        Assert.True(verification.AreAllIntact);
    }

    // ----- password -----

    /// <summary>
    ///     Verifies that PdfKit raises a password exception with a failure code for a missing password and another for a
    ///     wrong password, so the two can be told apart without reading the message.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Password_MissingAndWrongPassword_RaiseDistinctPasswordFailures()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("pw") });

        // Act
        var missing = Assert.Throws<PdfPasswordException>(() => PdfSignatureVerifier.Verify(bytes));
        var wrong = Assert.Throws<PdfPasswordException>(
            () => PdfSignatureVerifier.Verify(bytes, new PdfVerificationOptions { Password = "not-the-password" }));

        // Assert
        Assert.Equal(PdfErrorCodes.EncryptionPasswordRequired, missing.Code);
        Assert.Equal(PdfErrorCodes.EncryptionPasswordIncorrect, wrong.Code);
        Assert.DoesNotContain("not-the-password", wrong.Message, StringComparison.Ordinal);
    }

    // ----- bounded input -----

    /// <summary>
    ///     Verifies that PdfKit refuses a stream that is longer than the maximum input size without buffering it: a
    ///     stream that tells its length is refused before anything is read, and a stream that does not is read for at
    ///     most one byte more than the limit.
    /// </summary>
    [Fact]
    public void PdfKitSigning_Verify_StreamLongerThanMaxInputSize_IsRefusedBeforeBufferingIt()
    {
        // Arrange - a signed document is far longer than the smallest limit
        const int limit = 1024;
        using var certificate = CreateSignerCertificate("Signer");
        var signed = Sign(BuildPdf(), certificate);
        var options = new PdfVerificationOptions { MaxInputSize = limit };
        using var seekable = new MemoryStream(signed);
        using var unknownLength = new CountingStream(signed);
        using var withinLimit = new MemoryStream(signed);

        // Act
        var seekableFailure = Assert.Throws<PdfFormatException>(() => PdfSignatureVerifier.Verify(seekable, options));
        var unknownLengthFailure = Assert.Throws<PdfFormatException>(
            () => PdfSignatureVerifier.Verify(unknownLength, options));
        var accepted = PdfSignatureVerifier.Verify(withinLimit);

        // Assert
        Assert.True(signed.Length > limit);
        Assert.Contains("maximum input size", seekableFailure.Message, StringComparison.Ordinal);
        Assert.Equal(0, seekable.Position);
        Assert.Contains("maximum input size", unknownLengthFailure.Message, StringComparison.Ordinal);
        Assert.True(unknownLength.BytesRead <= limit + 1, $"{unknownLength.BytesRead} bytes were read");
        Assert.Single(accepted.Signatures);
    }
}
