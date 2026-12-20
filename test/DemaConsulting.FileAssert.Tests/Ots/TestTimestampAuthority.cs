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

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing;

namespace DemaConsulting.FileAssert.Tests.Ots;

/// <summary>
///     An in-process RFC 3161 time-stamping authority for the tests, which never uses the network.
/// </summary>
/// <remarks>
///     The authority has its own self-signed certificate with the critical time-stamping extended key usage that
///     RFC 3161 requires, created in memory for the test and never written to disk or installed into a store. It
///     answers each request with a token signed by that certificate that certifies a fixed time, so a test chooses
///     the time a token certifies and the validity window of the authority certificate independently. A test that
///     wants to trust the authority passes <see cref="Certificate"/> to a custom root chain policy. The authority is
///     a <see cref="IPdfTimestampClient"/>, so it creates both signature timestamps (through
///     <see cref="PdfSignatureOptions.TimestampClient"/>) and document timestamps (through
///     <see cref="AddDocumentTimestamp"/>). The test disposes the authority, which disposes its certificate.
/// </remarks>
internal sealed class TestTimestampAuthority : IPdfTimestampClient, IDisposable
{
    /// <summary>
    ///     The policy object identifier that the authority puts in its tokens (a private test arc).
    /// </summary>
    private const string PolicyOid = "1.3.6.1.4.1.55555.1.1";

    /// <summary>
    ///     The object identifier of the time-stamping extended key usage.
    /// </summary>
    private const string TimeStampingOid = "1.3.6.1.5.5.7.3.8";

    /// <summary>
    ///     The object identifier of a TSTInfo content type.
    /// </summary>
    private const string TstInfoContentTypeOid = "1.2.840.113549.1.9.16.1.4";

    /// <summary>
    ///     The object identifier of the signing-certificate-v2 attribute.
    /// </summary>
    private const string SigningCertificateV2Oid = "1.2.840.113549.1.9.16.2.47";

    /// <summary>
    ///     The object identifier of the SHA-256 digest algorithm.
    /// </summary>
    private const string Sha256Oid = "2.16.840.1.101.3.4.2.1";

    /// <summary>
    ///     The object identifier of the SHA-384 digest algorithm.
    /// </summary>
    private const string Sha384Oid = "2.16.840.1.101.3.4.2.2";

    /// <summary>
    ///     The object identifier of the SHA-512 digest algorithm.
    /// </summary>
    private const string Sha512Oid = "2.16.840.1.101.3.4.2.3";

    /// <summary>
    ///     Initializes a new instance of the <see cref="TestTimestampAuthority"/> class.
    /// </summary>
    /// <param name="time">
    ///     The time that every token certifies, or null for the current time (to the second).
    /// </param>
    /// <param name="certificateNotBefore">
    ///     The start of the validity of the authority certificate, or null for one day ago.
    /// </param>
    /// <param name="certificateNotAfter">
    ///     The end of the validity of the authority certificate, or null for one year from now.
    /// </param>
    public TestTimestampAuthority(
        DateTimeOffset? time = null,
        DateTimeOffset? certificateNotBefore = null,
        DateTimeOffset? certificateNotAfter = null)
    {
        var now = DateTimeOffset.UtcNow;
        Time = time ?? new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero);
        Certificate = CreateAuthorityCertificate(
            "Test Time-Stamping Authority",
            certificateNotBefore ?? now.AddDays(-1),
            certificateNotAfter ?? now.AddYears(1));
    }

    /// <summary>
    ///     Gets the self-signed certificate of the authority, with its private key.
    /// </summary>
    public X509Certificate2 Certificate { get; }

    /// <summary>
    ///     Gets the time that every token certifies.
    /// </summary>
    public DateTimeOffset Time { get; }

    /// <inheritdoc />
    public int EstimatedTokenSize => 4096;

    /// <inheritdoc />
    public Task<byte[]> GetTimestampTokenAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The token states that the digest existed at the fixed time
        var serialNumber = RandomNumberGenerator.GetBytes(8);
        serialNumber[0] = (byte)((serialNumber[0] & 0x7F) | 0x01);
        var info = new Rfc3161TimestampTokenInfo(
            new Oid(PolicyOid),
            new Oid(GetHashOid(digestAlgorithm)),
            hash,
            serialNumber,
            Time);
        var cms = new SignedCms(new ContentInfo(new Oid(TstInfoContentTypeOid), info.Encode()), detached: false);
        var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, Certificate)
        {
            IncludeOption = X509IncludeOption.EndCertOnly,
            DigestAlgorithm = new Oid(Sha256Oid)
        };

        // RFC 3161 tokens name their signing certificate with the signing-certificate-v2 attribute
        signer.SignedAttributes.Add(
            new AsnEncodedData(new Oid(SigningCertificateV2Oid), EncodeSigningCertificateV2(Certificate)));
        cms.ComputeSignature(signer);
        return Task.FromResult(cms.Encode());
    }

    /// <summary>
    ///     Adds a document timestamp, issued by this authority, to a PDF document.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF document, signed or not.</param>
    /// <returns>The bytes of the document with the document timestamp appended as an incremental update.</returns>
    public byte[] AddDocumentTimestamp(byte[] pdf)
    {
        return PdfDocumentSigner.AddDocumentTimestampAsync(pdf, this).GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Creates a self-signed certificate of a time-stamping authority.
    /// </summary>
    /// <param name="commonName">The common name of the certificate.</param>
    /// <param name="notBefore">The start of the validity.</param>
    /// <param name="notAfter">The end of the validity.</param>
    /// <returns>The certificate with its private key; the caller disposes it.</returns>
    public static X509Certificate2 CreateAuthorityCertificate(
        string commonName,
        DateTimeOffset notBefore,
        DateTimeOffset notAfter)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension([new Oid(TimeStampingOid)], true));
        return request.CreateSelfSigned(notBefore, notAfter);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Certificate.Dispose();
    }

    /// <summary>
    ///     Gets the object identifier of a digest algorithm.
    /// </summary>
    /// <param name="algorithm">The digest algorithm.</param>
    /// <returns>The dotted object identifier.</returns>
    private static string GetHashOid(PdfDigestAlgorithm algorithm)
    {
        return algorithm switch
        {
            PdfDigestAlgorithm.Sha384 => Sha384Oid,
            PdfDigestAlgorithm.Sha512 => Sha512Oid,
            _ => Sha256Oid
        };
    }

    /// <summary>
    ///     Encodes a SigningCertificateV2 value that names a certificate by its SHA-256 hash.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The DER encoding.</returns>
    private static byte[] EncodeSigningCertificateV2(X509Certificate2 certificate)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            writer.WriteOctetString(SHA256.HashData(certificate.RawData));
        }

        return writer.Encode();
    }
}
