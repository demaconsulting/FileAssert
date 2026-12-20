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

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Tests.Ots;
using DemaConsulting.FileAssert.Utilities;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

namespace DemaConsulting.FileAssert.Tests.Modeling;

/// <summary>
///     Unit tests for the <see cref="FileAssertPdfSignatureChecks"/> class. The tests that sign and verify
///     documents with PdfKit also serve as the evidence that the PdfKit.Signing library provides that
///     feature. Every certificate is created in memory and signs only the documents of one test: no
///     certificate is installed into a store and no key material is written to disk or checked in. The
///     fixture helpers are internal so the other test classes that need a signed document can use them.
/// </summary>
[Collection("Sequential")]
public sealed class FileAssertPdfSignatureChecksTests
{
    // ----- fixtures -----

    /// <summary>
    ///     Creates a self-signed certificate with an ECDSA P-256 key that can sign a document.
    /// </summary>
    /// <param name="commonName">The common name of the certificate.</param>
    /// <returns>The certificate with its private key; the caller disposes it.</returns>
    internal static X509Certificate2 CreateCertificate(string commonName)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
    }

    /// <summary>
    ///     Builds a one-page PDF document that is not signed.
    /// </summary>
    /// <returns>The bytes of the PDF document.</returns>
    internal static byte[] BuildPdf()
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
    /// <param name="options">The signature options (for example a time-stamping client), or null for none.</param>
    /// <returns>The bytes of the signed document.</returns>
    internal static byte[] Sign(byte[] pdf, X509Certificate2 certificate, PdfSignatureOptions? options = null)
    {
        var signer = new PdfCertificateSigner(certificate);
        return PdfDocumentSigner.SignAsync(pdf, signer, options).GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Builds a document that is signed by a new certificate.
    /// </summary>
    /// <returns>The bytes of the signed document.</returns>
    internal static byte[] BuildSignedPdf()
    {
        using var certificate = CreateCertificate("Signer");
        return Sign(BuildPdf(), certificate);
    }

    /// <summary>
    ///     Flips one bit of a byte inside the signed range, near the start of the file.
    /// </summary>
    /// <param name="signed">The bytes of a signed document.</param>
    /// <returns>The bytes of the changed document.</returns>
    internal static byte[] Tamper(byte[] signed)
    {
        var copy = (byte[])signed.Clone();
        var start = Encoding.Latin1.GetString(copy).IndexOf("%PDF-", StringComparison.Ordinal);
        copy[start + 20] ^= 0x01;
        return copy;
    }

    /// <summary>
    ///     Appends an incremental update that changes the title of a document.
    /// </summary>
    /// <param name="pdf">The bytes of a document.</param>
    /// <param name="title">The new title.</param>
    /// <returns>The bytes of the document with the update.</returns>
    internal static byte[] AppendIncrementalTitleChange(byte[] pdf, string title)
    {
        using var input = new MemoryStream(pdf);
        using var document = PdfDocument.Open(input);
        document.Info.Title = title;
        using var output = new MemoryStream();
        document.Save(output, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        return output.ToArray();
    }

    /// <summary>
    ///     Appends plain bytes after the end of a document.
    /// </summary>
    /// <param name="pdf">The bytes of a document.</param>
    /// <returns>The bytes of the document followed by a comment.</returns>
    internal static byte[] AppendTrailingBytes(byte[] pdf)
    {
        return [.. pdf, .. "\n% trailing"u8.ToArray()];
    }

    /// <summary>
    ///     Creates a chain policy that trusts only the given certificate, without a revocation check and
    ///     without downloads, so no certificate has to be installed into a store.
    /// </summary>
    /// <param name="certificates">The certificates to trust as roots.</param>
    /// <returns>The chain policy.</returns>
    internal static X509ChainPolicy CreateCustomRootPolicy(params X509Certificate2[] certificates)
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
    ///     Verifies the signatures of a document and applies the signature checks to the result.
    /// </summary>
    /// <param name="pdf">The bytes of the PDF file.</param>
    /// <param name="data">The signature configuration.</param>
    /// <param name="chainPolicyFactory">The chain policy factory, or null for the offline system policy.</param>
    /// <param name="limits">The verification limits, or null for the PdfKit defaults.</param>
    /// <param name="password">The password to open the document with, or null.</param>
    /// <returns>The exit code of the context and the text of its error log.</returns>
    private static (int ExitCode, string Log) Apply(
        byte[] pdf,
        FileAssertPdfSignaturesData data,
        Func<X509ChainPolicy>? chainPolicyFactory = null,
        PdfVerificationOptions? limits = null,
        string? password = null)
    {
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var checks = FileAssertPdfSignatureChecks.Create(data, chainPolicyFactory, limits);

        // The context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            checks.Run(context, "input.pdf", () => new MemoryStream(pdf), password);
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty);
    }

    /// <summary>
    ///     Creates the signature configuration with the given checks.
    /// </summary>
    /// <param name="count">The count constraint, or null.</param>
    /// <param name="valid">The valid check, or null.</param>
    /// <param name="trusted">The trusted check, or null.</param>
    /// <param name="coversWholeFile">The covers-whole-file check, or null.</param>
    /// <returns>The signature configuration.</returns>
    private static FileAssertPdfSignaturesData Signatures(
        FileAssertPdfCountData? count = null,
        bool? valid = null,
        bool? trusted = null,
        bool? coversWholeFile = null)
    {
        return new FileAssertPdfSignaturesData
        {
            Count = count,
            Valid = valid,
            Trusted = trusted,
            CoversWholeFile = coversWholeFile
        };
    }

    /// <summary>
    ///     Creates a count constraint.
    /// </summary>
    /// <param name="min">The minimum, or null.</param>
    /// <param name="max">The maximum, or null.</param>
    /// <returns>The count data.</returns>
    private static FileAssertPdfCountData Count(int? min, int? max) => new() { Min = min, Max = max };

    // ----- Create -----

    /// <summary>
    ///     Verifies that Create throws <see cref="ArgumentNullException"/> when data is null.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_NullData_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => FileAssertPdfSignatureChecks.Create(null!));
    }

    /// <summary>
    ///     Verifies that a block without any check is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_NoKey_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => FileAssertPdfSignatureChecks.Create(Signatures()));
        Assert.Contains("'signatures' must specify at least one of", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a count without a bound is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_CountNoBound_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfSignatureChecks.Create(Signatures(Count(null, null))));
        Assert.Contains("'signatures count' must specify at least one of 'min' or 'max'", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a negative count bound is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_CountNegative_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfSignatureChecks.Create(Signatures(Count(-1, null))));
        Assert.Contains("'signatures count' must not have a negative min or max", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a count whose minimum is greater than its maximum is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_CountMinGreaterThanMax_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfSignatureChecks.Create(Signatures(Count(2, 1))));
        Assert.Contains("'signatures count' has min greater than max", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that <c>valid: false</c> is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_ValidFalse_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfSignatureChecks.Create(Signatures(valid: false)));
        Assert.Contains("'signatures valid' must be true", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that <c>trusted: false</c> is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_TrustedFalse_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfSignatureChecks.Create(Signatures(trusted: false)));
        Assert.Contains("'signatures trusted' must be true", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that <c>covers-whole-file: false</c> is a configuration error.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_CoversWholeFileFalse_ThrowsInvalidOperationException()
    {
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(
            () => FileAssertPdfSignatureChecks.Create(Signatures(coversWholeFile: false)));
        Assert.Contains("'signatures covers-whole-file' must be true", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a block with every check is created.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Create_AllKeys_Creates()
    {
        // Act
        var checks = FileAssertPdfSignatureChecks.Create(Signatures(Count(1, 2), true, true, true));

        // Assert
        Assert.NotNull(checks);
    }

    /// <summary>
    ///     Verifies that a configuration without a trust check never creates the chain policy: the options have no
    ///     chain policy and the factory is not called, also while a file is checked.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_CreateOptions_NoTrustedCheck_HasNoChainPolicy()
    {
        // Arrange - a factory that fails when it is called
        var calls = 0;
        X509ChainPolicy Fail()
        {
            calls++;
            throw new InvalidOperationException("The chain policy must not be created");
        }

        var checks = FileAssertPdfSignatureChecks.Create(Signatures(Count(1, 1), valid: true), Fail);

        // Act
        var options = checks.CreateOptions(null);
        var (exitCode, log) = Apply(BuildSignedPdf(), Signatures(Count(1, 1), valid: true), Fail);

        // Assert
        Assert.Null(options.ChainPolicy);
        Assert.True(exitCode == 0, log);
        Assert.Equal(0, calls);
    }

    // ----- count -----

    /// <summary>
    ///     Verifies that a minimum count fails for an unsigned document.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CountMinOnUnsignedDocument_ReportsBelowMinimum()
    {
        // Act
        var (exitCode, log) = Apply(BuildPdf(), Signatures(Count(1, null)));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF has 0 signature(s) which is below the minimum of 1", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a maximum of zero asserts that a document is unsigned.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CountMaxZeroOnUnsignedDocument_NoError()
    {
        // Act
        var (exitCode, log) = Apply(BuildPdf(), Signatures(Count(null, 0)));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that two signatures are within bounds of one to two.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CountTwoSignatures_WithinBounds_NoError()
    {
        // Arrange
        using var first = CreateCertificate("First");
        using var second = CreateCertificate("Second");
        var bytes = Sign(Sign(BuildPdf(), first), second);

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(Count(1, 2)));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that more signatures than the maximum fail.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CountExceedsMax_ReportsExceeds()
    {
        // Arrange
        using var first = CreateCertificate("First");
        using var second = CreateCertificate("Second");
        var bytes = Sign(Sign(BuildPdf(), first), second);

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(Count(null, 1)));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF has 2 signature(s) which exceeds the maximum of 1", log, StringComparison.Ordinal);
    }

    // ----- valid -----

    /// <summary>
    ///     Verifies that a document with an intact signature is valid.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_ValidSignedDocument_NoError()
    {
        // Act
        var (exitCode, log) = Apply(BuildSignedPdf(), Signatures(valid: true));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a document changed inside the signed range is not valid and the message names the
    ///     digest mismatch.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_ValidTamperedDocument_ReportsDigestMismatch()
    {
        // Act
        var (exitCode, log) = Apply(Tamper(BuildSignedPdf()), Signatures(valid: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF signatures are not valid: signature 'Signature1' is not intact:", log, StringComparison.Ordinal);
        Assert.Contains("digest", log, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Verifies that a disallowed change after the signature makes it not valid.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_ValidLaterDisallowedChange_ReportsDisallowedChanges()
    {
        // Arrange
        var bytes = AppendIncrementalTitleChange(BuildSignedPdf(), "Changed");

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(valid: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF signatures are not valid", log, StringComparison.Ordinal);
        Assert.Contains("change", log, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Verifies that a document without a signature does not satisfy <c>valid</c>.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_ValidUnsignedDocument_ReportsNoSignatures()
    {
        // Act
        var (exitCode, log) = Apply(BuildPdf(), Signatures(valid: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF has no digital signatures but valid signatures are required", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the list of signature messages quotes at most five and counts the rest.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_DescribeSignatureProblems_ManyProblems_BoundedAtFiveThenCount()
    {
        // Arrange
        var items = Enumerable.Range(1, 8).Select(i => $"signature 'S{i}' is not intact").ToList();

        // Act
        var text = FileAssertPdfSignatureChecks.DescribeSignatureProblems(items);

        // Assert
        Assert.Equal(
            "signature 'S1' is not intact; signature 'S2' is not intact; signature 'S3' is not intact; " +
            "signature 'S4' is not intact; signature 'S5' is not intact; and 3 more",
            text);
    }

    /// <summary>
    ///     Verifies that a field name from the document is escaped and shortened before it is quoted.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_FormatFieldName_ControlCharacters_Sanitized()
    {
        // Arrange
        var hostile = "Sig\r\nFile 'x' forged" + new string('a', 100);

        // Act
        var named = FileAssertPdfSignatureChecks.FormatFieldName(hostile);
        var unnamed = FileAssertPdfSignatureChecks.FormatFieldName(null);

        // Assert - the control characters are visible escapes, and the name is cut at the bound of a name
        Assert.DoesNotContain('\n', named);
        Assert.DoesNotContain('\r', named);
        Assert.StartsWith("signature 'Sig\\r\\nFile 'x' forged", named, StringComparison.Ordinal);
        Assert.EndsWith("...'", named, StringComparison.Ordinal);
        Assert.Equal("signature '".Length + MessageText.MaxNameLength + "...'".Length, named.Length);
        Assert.Equal("signature '(unnamed)'", unnamed);
    }

    /// <summary>
    ///     Creates a signature as PdfKit reports it, with chosen values. PdfKit creates its results itself and its
    ///     properties can be set only inside the library, so the values are set through reflection; the result is
    ///     what the verifier returns for a signature with these issues.
    /// </summary>
    /// <param name="fieldName">The field name of the signature.</param>
    /// <param name="kind">The kind of the entry.</param>
    /// <param name="isIntact">Whether the signature is intact.</param>
    /// <param name="issues">The issues of the signature.</param>
    /// <returns>The signature.</returns>
    private static PdfSignatureInfo CreateSignatureInfo(
        string fieldName,
        PdfSignatureKind kind,
        bool isIntact,
        params PdfSignatureIssue[] issues)
    {
        var info = new PdfSignatureInfo();
        SetProperty(info, nameof(PdfSignatureInfo.FieldName), fieldName);
        SetProperty(info, nameof(PdfSignatureInfo.Kind), kind);
        SetProperty(info, nameof(PdfSignatureInfo.IsIntact), isIntact);
        SetProperty(info, nameof(PdfSignatureInfo.Issues), issues);
        return info;
    }

    /// <summary>
    ///     Creates a complete verification result with the given signatures.
    /// </summary>
    /// <param name="signatures">The signatures.</param>
    /// <returns>The verification result.</returns>
    private static PdfSignatureVerification CreateVerification(params PdfSignatureInfo[] signatures)
    {
        var verification = new PdfSignatureVerification();
        SetProperty(verification, nameof(PdfSignatureVerification.Signatures), signatures);
        return verification;
    }

    /// <summary>
    ///     Sets a property with an internal setter.
    /// </summary>
    /// <param name="target">The object to change.</param>
    /// <param name="name">The name of the property.</param>
    /// <param name="value">The value.</param>
    private static void SetProperty(object target, string name, object? value)
    {
        var property = target.GetType().GetProperty(name);
        Assert.NotNull(property);
        property.SetValue(target, value);
    }

    /// <summary>
    ///     Applies the checks to a verification result.
    /// </summary>
    /// <param name="verification">The verification result.</param>
    /// <param name="data">The signature configuration.</param>
    /// <returns>The exit code of the context and the text of its error log.</returns>
    private static (int ExitCode, string Log) ApplyVerification(
        PdfSignatureVerification verification,
        FileAssertPdfSignaturesData data)
    {
        using var tempDir = new TemporaryDirectory();
        var logPath = tempDir.GetFilePath("errors.log");
        var checks = FileAssertPdfSignatureChecks.Create(data);

        // The context is disposed before the log is read so that the log writer is flushed
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logPath]))
        {
            checks.Apply(context, "input.pdf", verification);
            exitCode = context.ExitCode;
        }

        return (exitCode, File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty);
    }

    /// <summary>
    ///     Verifies that the reason a signature is not intact lists at most five of its error issues, escapes
    ///     the control characters of each, cuts a long one, and counts the rest, in one line.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_ManyErrorIssues_IntegrityMessageBounded()
    {
        // Arrange - eight error issues, one with a forged log line and one very long
        var issues = new List<PdfSignatureIssue>
        {
            new(PdfSignatureIssueKind.DigestMismatch, "first\r\nFile 'x' forged"),
            new(PdfSignatureIssueKind.InvalidSignature, new string('y', MessageText.MaxTextLength * 3))
        };
        issues.AddRange(Enumerable.Range(3, 6).Select(i => new PdfSignatureIssue(PdfSignatureIssueKind.DigestMismatch, $"issue {i}")));
        var signature = CreateSignatureInfo("Signature1", PdfSignatureKind.Approval, false, [.. issues]);

        // Act
        var (exitCode, log) = ApplyVerification(CreateVerification(signature), Signatures(valid: true));

        // Assert
        Assert.Equal(1, exitCode);
        var line = Assert.Single(log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.EndsWith(
            "PDF signatures are not valid: signature 'Signature1' is not intact: first\\r\\nFile 'x' forged; " +
            $"{new string('y', MessageText.MaxTextLength)}...; issue 3; issue 4; issue 5; and 3 more",
            line,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that an incomplete verification gives a neutral message that does not claim a cause the
    ///     result does not tell, and quotes the first issue of the document.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_Incomplete_MessageIsNeutral()
    {
        // Arrange - two signatures and a limit of one
        using var first = CreateCertificate("First");
        using var second = CreateCertificate("Second");
        var bytes = Sign(Sign(BuildPdf(), first), second);
        var limits = PdfVerificationOptions.Default with { MaxSignatures = 1 };

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(Count(1, 5), valid: true), limits: limits);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF signatures could not be fully determined", log, StringComparison.Ordinal);
        Assert.DoesNotContain("could not read all signature fields", log, StringComparison.Ordinal);
    }

    // ----- trusted -----

    /// <summary>
    ///     Verifies that a self-signed certificate is intact but not trusted under the operating system
    ///     policy, and the message names the chain status.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedSelfSignedWithSystemPolicy_ReportsNotTrusted()
    {
        // Act
        var (exitCode, log) = Apply(BuildSignedPdf(), Signatures(valid: true, trusted: true));

        // Assert - valid passes and only the trust check fails
        Assert.Equal(1, exitCode);
        Assert.DoesNotContain("are not valid", log, StringComparison.Ordinal);
        Assert.Contains(
            "PDF signatures are not trusted: signature 'Signature1' has a signer certificate that is not trusted:",
            log,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a certificate in the custom trust store of an injected policy is trusted, without
    ///     installing anything into a machine or user store.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedWithCustomRoot_NoError()
    {
        // Arrange
        using var certificate = CreateCertificate("Trusted signer");
        var bytes = Sign(BuildPdf(), certificate);

        // Act
        var (exitCode, log) = Apply(
            bytes,
            Signatures(valid: true, trusted: true, coversWholeFile: true),
            () => CreateCustomRootPolicy(certificate));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that only the signature of an untrusted signer is named.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedSecondSignatureUntrusted_NamesOnlyThatSignature()
    {
        // Arrange - the policy trusts the first signer only
        using var first = CreateCertificate("First");
        using var second = CreateCertificate("Second");
        var bytes = Sign(Sign(BuildPdf(), first), second);

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(trusted: true), () => CreateCustomRootPolicy(first));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("signature 'Signature2'", log, StringComparison.Ordinal);
        Assert.DoesNotContain("signature 'Signature1'", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a tampered signature is reported as not intact, not as untrusted.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedTamperedDocument_ReportsNotIntact()
    {
        // Arrange
        using var certificate = CreateCertificate("Trusted signer");
        var bytes = Tamper(Sign(BuildPdf(), certificate));

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(trusted: true), () => CreateCustomRootPolicy(certificate));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF signatures are not trusted: signature 'Signature1' is not intact:", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document without a signature does not satisfy <c>trusted</c>.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedUnsignedDocument_ReportsNoSignatures()
    {
        // Act
        var (exitCode, log) = Apply(BuildPdf(), Signatures(trusted: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF has no digital signatures but trusted signatures are required", log, StringComparison.Ordinal);
    }

    // ----- timestamps -----

    /// <summary>
    ///     Verifies that a document timestamp counts as a signature: it satisfies a count of exactly one, and a
    ///     maximum of zero fails and counts it.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_DocumentTimestamp_IsCountedAsSignature()
    {
        // Arrange
        using var authority = new TestTimestampAuthority();
        var stamped = authority.AddDocumentTimestamp(BuildPdf());

        // Act
        var (withinExit, withinLog) = Apply(stamped, Signatures(Count(1, 1)));
        var (noneExit, noneLog) = Apply(stamped, Signatures(Count(null, 0)));

        // Assert
        Assert.True(withinExit == 0, withinLog);
        Assert.Equal(1, noneExit);
        Assert.Contains("PDF has 1 signature(s) which exceeds the maximum of 0", noneLog, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a document timestamp is trusted when its time-stamping authority chain validates under the
    ///     chain policy.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedDocumentTimestampWithTrustedAuthority_NoError()
    {
        // Arrange
        using var authority = new TestTimestampAuthority();
        var stamped = authority.AddDocumentTimestamp(BuildPdf());

        // Act
        var (exitCode, log) = Apply(
            stamped,
            Signatures(valid: true, trusted: true, coversWholeFile: true),
            () => CreateCustomRootPolicy(authority.Certificate));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a document timestamp of an authority that the policy does not trust is reported as such,
    ///     naming the time-stamping authority certificate and not a signer, which a document timestamp does not have.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedDocumentTimestampWithUntrustedAuthority_NamesAuthority()
    {
        // Arrange
        using var authority = new TestTimestampAuthority();
        var stamped = authority.AddDocumentTimestamp(BuildPdf());

        // Act - the default offline policy trusts only the roots of the machine
        var (exitCode, log) = Apply(stamped, Signatures(trusted: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("time-stamping authority certificate", log, StringComparison.Ordinal);
        Assert.DoesNotContain("signer certificate", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the trust of a signature is decided by its signer: a timestamp embedded in the signature,
    ///     whose authority the policy does not trust, adds only a warning and does not fail the check.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_TrustedSignatureWithUntrustedSignatureTimestamp_SignerTrustDecides()
    {
        // Arrange - the policy trusts the signer and not the authority
        using var signer = CreateCertificate("Signer");
        using var authority = new TestTimestampAuthority();
        var signed = Sign(BuildPdf(), signer, new PdfSignatureOptions { TimestampClient = authority });

        // Act
        var (exitCode, log) = Apply(
            signed,
            Signatures(valid: true, trusted: true),
            () => CreateCustomRootPolicy(signer));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    // ----- order -----

    /// <summary>
    ///     Verifies that the failures of one file that violates every configured check are written once each, in the
    ///     fixed order of the checks: count, valid, trusted, and covers-whole-file.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_AllChecksFail_ReportInFixedOrder()
    {
        // Arrange - a changed signature followed by bytes that no signature covers
        var bytes = AppendTrailingBytes(Tamper(BuildSignedPdf()));

        // Act
        var (exitCode, log) = Apply(
            bytes,
            Signatures(Count(2, null), valid: true, trusted: true, coversWholeFile: true));

        // Assert
        Assert.Equal(1, exitCode);
        var lines = log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string[] expectedInOrder =
        [
            "PDF has 1 signature(s) which is below the minimum of 2",
            "PDF signatures are not valid:",
            "PDF signatures are not trusted:",
            "PDF no signature covers the whole file:"
        ];
        Assert.Equal(expectedInOrder.Length, lines.Length);
        for (var i = 0; i < expectedInOrder.Length; i++)
        {
            Assert.Contains(expectedInOrder[i], lines[i], StringComparison.Ordinal);
        }
    }

    // ----- covers-whole-file -----

    /// <summary>
    ///     Verifies that a signature of the last revision covers the whole file.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CoversWholeFileSignedLast_NoError()
    {
        // Act
        var (exitCode, log) = Apply(BuildSignedPdf(), Signatures(coversWholeFile: true));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that bytes after the signature mean no signature covers the whole file.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CoversWholeFileTrailingBytes_ReportsUnsignedData()
    {
        // Act
        var (exitCode, log) = Apply(AppendTrailingBytes(BuildSignedPdf()), Signatures(coversWholeFile: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "PDF no signature covers the whole file: bytes that no signature covers follow the last signature",
            log,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a later revision means no signature covers the whole file.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CoversWholeFileLaterRevision_ReportsLaterRevisions()
    {
        // Arrange
        var bytes = AppendIncrementalTitleChange(BuildSignedPdf(), "Changed");

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(coversWholeFile: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "PDF no signature covers the whole file: later revisions with changes of level",
            log,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that the check passes when the second signature covers the file although the first
    ///     does not.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CoversWholeFileSecondSignatureCoversFile_NoError()
    {
        // Arrange
        using var first = CreateCertificate("First");
        using var second = CreateCertificate("Second");
        var bytes = Sign(Sign(BuildPdf(), first), second);

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(coversWholeFile: true));

        // Assert
        Assert.True(exitCode == 0, log);
    }

    /// <summary>
    ///     Verifies that a document without a signature does not satisfy <c>covers-whole-file</c>.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_CoversWholeFileUnsignedDocument_ReportsNoSignatures()
    {
        // Act
        var (exitCode, log) = Apply(BuildPdf(), Signatures(coversWholeFile: true));

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "PDF has no digital signatures but a signature that covers the whole file is required",
            log,
            StringComparison.Ordinal);
    }

    // ----- offline verification -----

    /// <summary>
    ///     Verifies that the default chain policy uses the system trust store, no revocation check, and no
    ///     downloads.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_CreateOfflineChainPolicy_IsOfflineSystemTrust()
    {
        // Act
        var policy = FileAssertPdfSignatureChecks.CreateOfflineChainPolicy();

        // Assert
        Assert.Equal(X509ChainTrustMode.System, policy.TrustMode);
        Assert.Equal(X509RevocationMode.NoCheck, policy.RevocationMode);
        Assert.True(policy.DisableCertificateDownloads);
    }

    /// <summary>
    ///     Verifies that the verification options of both option sets (with and without the trust check) pin the
    ///     change analysis, the form-fill option, and the password, and that the chain policy exists only when
    ///     trust is checked.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_CreateOptions_PinsAnalyzeChangesAndPassword()
    {
        // Arrange
        var withTrust = FileAssertPdfSignatureChecks.Create(Signatures(trusted: true));
        var withoutTrust = FileAssertPdfSignatureChecks.Create(Signatures(valid: true));

        // Act
        var trustOptions = withTrust.CreateOptions("pw");
        var plainOptions = withoutTrust.CreateOptions("pw");

        // Assert - both option sets state the analysis, the form-fill option, and the password
        Assert.True(trustOptions.AnalyzeChanges);
        Assert.False(trustOptions.AllowNewSignatureFieldsUnderFormFillCertification);
        Assert.Equal("pw", trustOptions.Password);
        Assert.True(plainOptions.AnalyzeChanges);
        Assert.False(plainOptions.AllowNewSignatureFieldsUnderFormFillCertification);
        Assert.Equal("pw", plainOptions.Password);

        // Assert - the chain policy is the offline one, and only when trust is checked
        Assert.NotNull(trustOptions.ChainPolicy);
        Assert.Equal(X509RevocationMode.NoCheck, trustOptions.ChainPolicy.RevocationMode);
        Assert.Null(plainOptions.ChainPolicy);
    }

    /// <summary>
    ///     Verifies that no timestamp chain policy is given, so PdfKit judges the chain of a timestamp authority
    ///     with the signer policy, and that the password is not set when there is none.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_CreateOptions_NoTimestampChainPolicy_FallsBackToSignerPolicy()
    {
        // Arrange
        using var signer = CreateCertificate("Signer");
        using var authority = new TestTimestampAuthority();
        var checks = FileAssertPdfSignatureChecks.Create(
            Signatures(trusted: true),
            () => CreateCustomRootPolicy(signer));
        var signed = Sign(BuildPdf(), signer, new PdfSignatureOptions { TimestampClient = authority });

        // Act
        var options = checks.CreateOptions(null);
        var (exitCode, log) = Apply(signed, Signatures(trusted: true), () => CreateCustomRootPolicy(signer));

        // Assert - no policy of its own, so the authority (which the signer policy does not trust) is judged with
        // the signer policy, and that does not change the verdict about the signer
        Assert.Null(options.TimestampChainPolicy);
        Assert.Null(options.Password);
        Assert.True(exitCode == 0, log);
        var verification = PdfSignatureVerifier.Verify(signed, options);
        var signature = Assert.Single(verification.Signatures);
        Assert.Contains(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.UntrustedCertificate);
    }

    // ----- incomplete verification -----

    /// <summary>
    ///     Verifies that more signatures than PdfKit verifies make every check report that the result could
    ///     not be fully determined, without comparing anything.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_MoreSignaturesThanLimit_ReportsCouldNotBeDetermined()
    {
        // Arrange
        using var first = CreateCertificate("First");
        using var second = CreateCertificate("Second");
        var bytes = Sign(Sign(BuildPdf(), first), second);
        var limits = PdfVerificationOptions.Default with { MaxSignatures = 1 };

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(Count(2, 2), valid: true), limits: limits);

        // Assert - one failure that says why, and no comparison with the count
        Assert.Equal(1, exitCode);
        Assert.Contains("PDF signatures could not be fully determined", log, StringComparison.Ordinal);
        Assert.DoesNotContain("below the minimum", log, StringComparison.Ordinal);
        Assert.DoesNotContain("are not valid", log, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Verifies that a signature whose later changes could not all be analyzed is reported as not fully
    ///     determined instead of valid or invalid.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_ChangeAnalysisIncomplete_ReportsCouldNotBeDetermined()
    {
        // Arrange - two later revisions, and the analysis stops after one
        var bytes = AppendIncrementalTitleChange(AppendIncrementalTitleChange(BuildSignedPdf(), "One"), "Two");
        var limits = PdfVerificationOptions.Default with { MaxRevisionsAnalyzed = 1 };

        // Act
        var (exitCode, log) = Apply(bytes, Signatures(valid: true), limits: limits);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains(
            "PDF signature validity could not be fully determined because PdfKit could not analyze all later changes: signature 'Signature1'",
            log,
            StringComparison.Ordinal);
        Assert.DoesNotContain("are not valid", log, StringComparison.Ordinal);
    }

    // ----- failure reporting -----

    /// <summary>
    ///     Verifies that a failure to read the file is not handled by the unit; the caller reports it.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Run_EntryOpenFails_Propagates()
    {
        // Arrange
        var checks = FileAssertPdfSignatureChecks.Create(Signatures(valid: true));
        using var context = Context.Create(["--silent"]);

        // Act & Assert
        Assert.Throws<IOException>(() => checks.Run(
            context,
            "input.pdf",
            () => throw new IOException("cannot read"),
            null));
    }

    /// <summary>
    ///     Verifies that no failure message contains the password the document was opened with.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_Apply_FailureMessages_ContainNoPassword()
    {
        // Arrange - an encrypted document without signatures, so every check fails
        const string password = "sig-password-77";
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256(password) });

        // Act
        var (exitCode, log) = Apply(
            bytes,
            Signatures(Count(1, null), valid: true, trusted: true, coversWholeFile: true),
            password: password);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("no digital signatures", log, StringComparison.Ordinal);
        Assert.DoesNotContain(password, log, StringComparison.Ordinal);
    }

    // ----- PdfKit.Signing evidence -----

    /// <summary>
    ///     Verifies that PdfKit signs a document with a local certificate and verifies the signature.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_PdfKitSigning_SignsAndVerifiesDocument()
    {
        // Arrange
        var bytes = BuildSignedPdf();

        // Act
        var verification = PdfSignatureVerifier.Verify(bytes);

        // Assert
        var signature = Assert.Single(verification.Signatures);
        Assert.True(verification.IsComplete);
        Assert.True(signature.IsByteRangeValid);
        Assert.True(signature.IsDigestValid);
        Assert.True(signature.IsSignatureValid);
        Assert.True(signature.IsIntact);
        Assert.True(signature.CoversWholeFile);
        Assert.True(verification.AreAllIntact);
        Assert.Empty(PdfSignatureVerifier.Verify(BuildPdf()).Signatures);
    }

    /// <summary>
    ///     Verifies that PdfKit reports a changed document and a disallowed later change.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_PdfKitSigning_ReportsTamperedAndLaterChanges()
    {
        // Arrange
        var signed = BuildSignedPdf();

        // Act
        var tampered = Assert.Single(PdfSignatureVerifier.Verify(Tamper(signed)).Signatures);
        var changed = Assert.Single(PdfSignatureVerifier.Verify(AppendIncrementalTitleChange(signed, "Changed")).Signatures);
        var trailing = Assert.Single(PdfSignatureVerifier.Verify(AppendTrailingBytes(signed)).Signatures);

        // Assert
        Assert.False(tampered.IsIntact);
        Assert.False(tampered.IsDigestValid);
        Assert.Contains(tampered.Issues, issue => issue.Kind == PdfSignatureIssueKind.DigestMismatch);
        Assert.False(changed.IsIntact);
        Assert.False(changed.CoversWholeFile);
        Assert.Contains(changed.Issues, issue => issue.Kind == PdfSignatureIssueKind.DisallowedChanges);
        Assert.True(trailing.IsIntact);
        Assert.False(trailing.CoversWholeFile);
    }

    /// <summary>
    ///     Verifies that PdfKit never trusts a signer without a chain policy and trusts a certificate of a
    ///     custom root policy.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_PdfKitSigning_WithoutChainPolicy_IsNeverTrusted()
    {
        // Arrange
        using var certificate = CreateCertificate("Signer");
        var bytes = Sign(BuildPdf(), certificate);

        // Act
        var withoutPolicy = Assert.Single(PdfSignatureVerifier.Verify(bytes).Signatures);
        var withPolicy = Assert.Single(PdfSignatureVerifier.Verify(
            bytes,
            new PdfVerificationOptions { ChainPolicy = CreateCustomRootPolicy(certificate) }).Signatures);

        // Assert
        Assert.True(withoutPolicy.IsIntact);
        Assert.Null(withoutPolicy.Chain);
        Assert.False(withoutPolicy.IsTrusted);
        Assert.True(withPolicy.IsTrusted);
    }

    /// <summary>
    ///     Verifies that PdfKit reports an incomplete verification when a limit is reached.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_PdfKitSigning_ReportsIncompleteVerification()
    {
        // Arrange
        using var first = CreateCertificate("First");
        using var second = CreateCertificate("Second");
        var twoSignatures = Sign(Sign(BuildPdf(), first), second);
        var twoRevisions = AppendIncrementalTitleChange(AppendIncrementalTitleChange(BuildSignedPdf(), "One"), "Two");

        // Act
        var tooMany = PdfSignatureVerifier.Verify(twoSignatures, new PdfVerificationOptions { MaxSignatures = 1 });
        var cutShort = PdfSignatureVerifier.Verify(twoRevisions, new PdfVerificationOptions { MaxRevisionsAnalyzed = 1 });

        // Assert
        Assert.False(tooMany.IsComplete);
        Assert.Contains(tooMany.Issues, issue => issue.Kind == PdfSignatureIssueKind.MalformedSignature);
        var signature = Assert.Single(cutShort.Signatures);
        Assert.Contains(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.ChangeAnalysisIncomplete);
    }

    /// <summary>
    ///     Verifies that PdfKit opens an encrypted document with its password and refuses it without.
    /// </summary>
    [Fact]
    public void FileAssertPdfSignatureChecks_PdfKitSigning_EncryptedDocument_OpensWithPassword()
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var bytes = document.ToArray(new PdfSaveOptions { Encryption = PdfEncryptionOptions.Aes256("pw") });

        // Act
        var verification = PdfSignatureVerifier.Verify(bytes, new PdfVerificationOptions { Password = "pw" });

        // Assert
        Assert.True(verification.IsEncrypted);
        Assert.Empty(verification.Signatures);
        Assert.Throws<PdfPasswordException>(() => PdfSignatureVerifier.Verify(bytes));
    }
}
