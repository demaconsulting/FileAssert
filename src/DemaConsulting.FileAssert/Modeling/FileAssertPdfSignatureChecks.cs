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

using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Verifies the digital signatures of a PDF file (their number, validity, trust, and whether one of
///     them covers the whole file) and applies the configured <c>signatures</c> checks.
/// </summary>
/// <remarks>
///     The verification needs the raw bytes of the file, so the file is read once more from its container
///     and only when a signature check is configured. It is offline and deterministic: the trust of a
///     signer certificate is evaluated under an explicit chain policy that uses the operating system trust
///     store, does not check revocation, and downloads nothing. Signature problems are reported as issues
///     by PdfKit and never thrown; only a file that cannot be opened at all throws, and the caller reports
///     that for the one file. The verification is never partly compared: when PdfKit could not read all
///     signature fields, or could not finish the analysis of the changes after a signature, the check
///     fails with "could not be fully determined" instead of a verdict. Names and messages derive from the
///     document, so they are sanitized, and field names are shortened.
/// </remarks>
internal sealed class FileAssertPdfSignatureChecks
{
    /// <summary>The maximum number of signature messages quoted in one failure message.</summary>
    private const int MaxNamedSignatures = 5;

    /// <summary>The maximum length of a field name or issue message quoted in a failure message.</summary>
    private const int MaxNameLength = 80;

    /// <summary>The signature count constraints, or null when the count is not checked.</summary>
    private readonly FileAssertPdfDocumentChecks.CountConstraint? _count;

    /// <summary>Whether every signature must be intact.</summary>
    private readonly bool _valid;

    /// <summary>Whether every signature must be intact and trusted.</summary>
    private readonly bool _trusted;

    /// <summary>Whether a signature must cover the whole file.</summary>
    private readonly bool _coversWholeFile;

    /// <summary>
    ///     Creates the chain policy of the trust check, or null to use the offline operating system
    ///     policy. Injectable so tests can trust a certificate without installing it anywhere.
    /// </summary>
    private readonly Func<X509ChainPolicy>? _chainPolicyFactory;

    /// <summary>
    ///     The verification options that supply the limits of PdfKit, or null for its defaults.
    ///     Injectable so tests can provoke an incomplete verification with a small document.
    /// </summary>
    private readonly PdfVerificationOptions? _limits;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertPdfSignatureChecks"/> class.
    /// </summary>
    /// <param name="data">The validated signature data.</param>
    /// <param name="chainPolicyFactory">The chain policy factory, or null for the offline system policy.</param>
    /// <param name="limits">The verification limits, or null for the PdfKit defaults.</param>
    private FileAssertPdfSignatureChecks(
        FileAssertPdfSignaturesData data,
        Func<X509ChainPolicy>? chainPolicyFactory,
        PdfVerificationOptions? limits)
    {
        _count = data.Count != null
            ? FileAssertPdfDocumentChecks.CountConstraint.FromData("signatures count", "signature(s)", data.Count)
            : null;
        _valid = FileAssertPdfDocumentChecks.RequireTrue(data.Valid, "signatures valid");
        _trusted = FileAssertPdfDocumentChecks.RequireTrue(data.Trusted, "signatures trusted");
        _coversWholeFile = FileAssertPdfDocumentChecks.RequireTrue(data.CoversWholeFile, "signatures covers-whole-file");
        _chainPolicyFactory = chainPolicyFactory;
        _limits = limits;
    }

    /// <summary>
    ///     Creates a new <see cref="FileAssertPdfSignatureChecks"/> from the provided signature data.
    /// </summary>
    /// <param name="data">The signature data deserialized from YAML configuration.</param>
    /// <param name="chainPolicyFactory">
    ///     Creates the chain policy of the trust check; null selects the offline operating system policy.
    ///     Called only when the <c>trusted</c> check is configured.
    /// </param>
    /// <param name="limits">The verification limits; null selects the PdfKit defaults.</param>
    /// <returns>A new <see cref="FileAssertPdfSignatureChecks"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no check is configured, when the count has a negative bound, no bound, or a minimum
    ///     greater than its maximum, or when <c>valid</c>, <c>trusted</c>, or <c>covers-whole-file</c> is
    ///     <c>false</c>.
    /// </exception>
    internal static FileAssertPdfSignatureChecks Create(
        FileAssertPdfSignaturesData data,
        Func<X509ChainPolicy>? chainPolicyFactory = null,
        PdfVerificationOptions? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);

        // A block without a check would verify nothing, which is a mistake in the file
        if (data.Count == null && data.Valid == null && data.Trusted == null && data.CoversWholeFile == null)
        {
            throw new InvalidOperationException(
                "PDF 'signatures' must specify at least one of 'count', 'valid', 'trusted', or 'covers-whole-file'");
        }

        return new FileAssertPdfSignatureChecks(data, chainPolicyFactory, limits);
    }

    /// <summary>
    ///     Creates the chain policy that decides trust: the operating system trust store, no revocation
    ///     check, and no certificate download.
    /// </summary>
    /// <remarks>
    ///     Revocation is not checked and missing intermediate certificates are not downloaded, so the
    ///     result does not depend on the network and the same file gives the same answer on a machine with
    ///     the same trust store. A certificate chain is evaluated at the time of the check.
    /// </remarks>
    /// <returns>A new <see cref="X509ChainPolicy"/>.</returns>
    internal static X509ChainPolicy CreateOfflineChainPolicy()
    {
        return new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.System,
            RevocationMode = X509RevocationMode.NoCheck,
            DisableCertificateDownloads = true
        };
    }

    /// <summary>
    ///     Creates the verification options for one file.
    /// </summary>
    /// <remarks>
    ///     The options that decide the result are stated explicitly, so a PdfKit update cannot silently
    ///     change them: the analysis of later changes is on (a signature followed by a disallowed change is
    ///     not intact), a new signature field is not allowed under form-fill certification, and the chain
    ///     policy is the one of this unit. The chain policy is created only when trust is checked. The
    ///     limits keep the PdfKit defaults, and a limit that is reached is visible as an incomplete
    ///     verification. No timestamp chain policy is given, so the trust of a timestamp authority is not
    ///     evaluated.
    /// </remarks>
    /// <param name="password">The password to open the document with, or null.</param>
    /// <returns>The verification options.</returns>
    internal PdfVerificationOptions CreateOptions(string? password)
    {
        return (_limits ?? PdfVerificationOptions.Default) with
        {
            Password = password,
            ChainPolicy = _trusted ? (_chainPolicyFactory ?? CreateOfflineChainPolicy)() : null,
            TimestampChainPolicy = null,
            AnalyzeChanges = true,
            AllowNewSignatureFieldsUnderFormFillCertification = false
        };
    }

    /// <summary>
    ///     Reads the file, verifies its signatures, and applies the configured checks.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="openEntry">Opens a new stream over the bytes of the file.</param>
    /// <param name="password">The password to open the document with, or null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument other than the password is null.</exception>
    internal void Run(IContext context, string displayPath, Func<Stream> openEntry, string? password)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(displayPath);
        ArgumentNullException.ThrowIfNull(openEntry);

        // PdfKit reads the stream into memory and refuses one beyond its input limit before it allocates
        PdfSignatureVerification verification;
        using (var stream = openEntry())
        {
            verification = PdfSignatureVerifier.Verify(stream, CreateOptions(password));
        }

        Apply(context, displayPath, verification);
    }

    /// <summary>
    ///     Applies the configured checks to a verification result, reporting violations.
    /// </summary>
    /// <remarks>
    ///     The checks run in a fixed order: completeness, count, valid, trusted, and covers-whole-file.
    ///     Each violated check reports once. When the verification is incomplete no check is compared.
    ///     The signatures are those of the file in field order, and the count includes document timestamps.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The display path of the file, used in error messages.</param>
    /// <param name="verification">The verification result.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    internal void Apply(IContext context, string displayPath, PdfSignatureVerification verification)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(displayPath);
        ArgumentNullException.ThrowIfNull(verification);

        // An incomplete verification cannot be compared with any bound or requirement
        if (!verification.IsComplete)
        {
            var reason = verification.Issues.Count > 0
                ? $": {Shorten(verification.Issues[0].Message)}"
                : string.Empty;
            context.WriteError(
                $"File '{displayPath}' PDF signatures could not be fully determined because PdfKit could not read all signature fields{reason}");
            return;
        }

        var signatures = verification.Signatures;
        if (_count != null)
        {
            FileAssertPdfDocumentChecks.ApplyCount(
                context, displayPath, _count.Noun, signatures.Count, false, _count.Min, _count.Max);
        }

        if (_valid)
        {
            ApplyValid(context, displayPath, signatures);
        }

        if (_trusted)
        {
            ApplyTrusted(context, displayPath, signatures);
        }

        if (_coversWholeFile)
        {
            ApplyCoversWholeFile(context, displayPath, signatures);
        }
    }

    /// <summary>
    ///     Formats signature messages as a bounded list.
    /// </summary>
    /// <param name="items">The messages, one per signature.</param>
    /// <returns>
    ///     The first five messages separated by semicolons, followed by the number of further messages. Each
    ///     message is sanitized because it derives from the document.
    /// </returns>
    internal static string DescribeSignatureProblems(IReadOnlyList<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var quoted = string.Join("; ", items.Take(MaxNamedSignatures).Select(FileAssertPdfDocumentChecks.Sanitize));
        var more = items.Count > MaxNamedSignatures
            ? string.Create(CultureInfo.InvariantCulture, $"; and {items.Count - MaxNamedSignatures} more")
            : string.Empty;
        return quoted + more;
    }

    /// <summary>
    ///     Names a signature by its field name for a message.
    /// </summary>
    /// <param name="fieldName">The field name from the document, which can be empty.</param>
    /// <returns>The sanitized name in single quotes, shortened when it is long.</returns>
    internal static string FormatFieldName(string? fieldName)
    {
        return string.IsNullOrEmpty(fieldName) ? "signature '(unnamed)'" : $"signature '{Shorten(fieldName)}'";
    }

    /// <summary>
    ///     Sanitizes text from the document and shortens it to the maximum length.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without control characters, ending in three dots when it was cut.</returns>
    private static string Shorten(string text)
    {
        var clean = FileAssertPdfDocumentChecks.Sanitize(text);
        return clean.Length > MaxNameLength ? clean[..MaxNameLength] + "..." : clean;
    }

    /// <summary>
    ///     Applies the validity check: at least one signature and every signature intact.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="signatures">The signatures of the file.</param>
    private static void ApplyValid(IContext context, string displayPath, IReadOnlyList<PdfSignatureInfo> signatures)
    {
        if (signatures.Count == 0)
        {
            context.WriteError($"File '{displayPath}' PDF has no digital signatures but valid signatures are required");
            return;
        }

        var undetermined = signatures
            .Where(IsChangeAnalysisIncomplete)
            .Select(signature => FormatFieldName(signature.FieldName))
            .ToList();
        var invalid = signatures
            .Where(signature => !IsChangeAnalysisIncomplete(signature) && !signature.IsIntact)
            .Select(signature => $"{FormatFieldName(signature.FieldName)} is not intact: {DescribeIntegrity(signature)}")
            .ToList();
        ReportUndetermined(context, displayPath, "validity", undetermined);
        if (invalid.Count > 0)
        {
            context.WriteError($"File '{displayPath}' PDF signatures are not valid: {DescribeSignatureProblems(invalid)}");
        }
    }

    /// <summary>
    ///     Applies the trust check: at least one signature and every signature intact with a trusted signer
    ///     certificate chain.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="signatures">The signatures of the file.</param>
    private static void ApplyTrusted(IContext context, string displayPath, IReadOnlyList<PdfSignatureInfo> signatures)
    {
        if (signatures.Count == 0)
        {
            context.WriteError($"File '{displayPath}' PDF has no digital signatures but trusted signatures are required");
            return;
        }

        var undetermined = signatures
            .Where(IsChangeAnalysisIncomplete)
            .Select(signature => FormatFieldName(signature.FieldName))
            .ToList();
        var untrusted = signatures
            .Where(signature => !IsChangeAnalysisIncomplete(signature) && !signature.IsTrusted)
            .Select(signature => signature.IsIntact
                ? $"{FormatFieldName(signature.FieldName)} has a signer certificate that is not trusted: {DescribeChain(signature)}"
                : $"{FormatFieldName(signature.FieldName)} is not intact: {DescribeIntegrity(signature)}")
            .ToList();
        ReportUndetermined(context, displayPath, "trust", undetermined);
        if (untrusted.Count > 0)
        {
            context.WriteError($"File '{displayPath}' PDF signatures are not trusted: {DescribeSignatureProblems(untrusted)}");
        }
    }

    /// <summary>
    ///     Applies the whole-file check: at least one signature covers the final bytes of the file.
    /// </summary>
    /// <remarks>
    ///     The signatures are in field order, which is not the order of the revisions, so "the last
    ///     signature" is not used: the check passes when any signature covers the whole file. It does not
    ///     depend on the signature being valid, so combine it with <c>valid</c>.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="signatures">The signatures of the file.</param>
    private static void ApplyCoversWholeFile(
        IContext context,
        string displayPath,
        IReadOnlyList<PdfSignatureInfo> signatures)
    {
        if (signatures.Count == 0)
        {
            context.WriteError(
                $"File '{displayPath}' PDF has no digital signatures but a signature that covers the whole file is required");
            return;
        }

        if (signatures.Any(signature => signature.CoversWholeFile))
        {
            return;
        }

        // The analysis of the later revisions was cut short, so which bytes follow is not known
        var undetermined = signatures
            .Where(IsChangeAnalysisIncomplete)
            .Select(signature => FormatFieldName(signature.FieldName))
            .ToList();
        if (undetermined.Count > 0)
        {
            ReportUndetermined(context, displayPath, "coverage of the whole file", undetermined);
            return;
        }

        // The signature of the last revision shows what follows it
        var last = signatures.MaxBy(signature => signature.CoveredRevisionIndex ?? -1)!;
        var reason = last.Modifications == PdfModificationLevel.None
            ? "bytes that no signature covers follow the last signature"
            : $"later revisions with changes of level {last.Modifications} follow the last signature";
        context.WriteError($"File '{displayPath}' PDF no signature covers the whole file: {reason}");
    }

    /// <summary>
    ///     Reports the signatures whose later changes PdfKit could not analyze completely.
    /// </summary>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="displayPath">The file being validated.</param>
    /// <param name="what">What could not be determined, for example <c>trust</c>.</param>
    /// <param name="undetermined">The names of the affected signatures.</param>
    private static void ReportUndetermined(
        IContext context,
        string displayPath,
        string what,
        IReadOnlyList<string> undetermined)
    {
        if (undetermined.Count > 0)
        {
            context.WriteError(
                $"File '{displayPath}' PDF signature {what} could not be fully determined because PdfKit could not analyze all later changes: {DescribeSignatureProblems(undetermined)}");
        }
    }

    /// <summary>
    ///     Gets a value indicating whether PdfKit stopped the analysis of the changes after a signature.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <returns>True when the analysis of later changes is incomplete.</returns>
    private static bool IsChangeAnalysisIncomplete(PdfSignatureInfo signature)
    {
        return signature.Issues.Any(issue => issue.Kind == PdfSignatureIssueKind.ChangeAnalysisIncomplete);
    }

    /// <summary>
    ///     Describes why a signature is not intact, from its error-severity issues.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <returns>The issue messages, or a generic text when PdfKit gave none.</returns>
    private static string DescribeIntegrity(PdfSignatureInfo signature)
    {
        var messages = signature.Issues
            .Where(issue => issue.Severity == PdfIssueSeverity.Error)
            .Select(issue => Shorten(issue.Message))
            .ToList();
        return messages.Count > 0 ? string.Join(", ", messages) : "its digest, signature, or changes are not valid";
    }

    /// <summary>
    ///     Describes why the signer certificate chain was not trusted, from its status flags.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <returns>The names of the chain status flags, or a generic text when there are none.</returns>
    private static string DescribeChain(PdfSignatureInfo signature)
    {
        if (signature.Chain == null)
        {
            return "the certificate chain was not evaluated";
        }

        var flags = signature.Chain.Status.Select(status => status.Status.ToString()).Distinct().ToList();
        return flags.Count > 0 ? string.Join(", ", flags) : "the chain did not validate";
    }
}
