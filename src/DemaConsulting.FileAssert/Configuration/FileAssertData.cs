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

using System.Text.Json.Serialization;

namespace DemaConsulting.FileAssert.Configuration;

/// <summary>
///     Says how the configuration schema walk treats a string value that is written as blank.
/// </summary>
internal enum BlankValuePolicy
{
    /// <summary>
    ///     An empty or whitespace-only string is a configuration error. This is the default for a string
    ///     property that has no <see cref="BlankValueAttribute"/>.
    /// </summary>
    Reject,

    /// <summary>
    ///     Only the empty string is a configuration error; a whitespace-only string is a legitimate value
    ///     (a text to look for, for example).
    /// </summary>
    RejectEmptyOnly,

    /// <summary>
    ///     Any string, including the empty string, is accepted.
    /// </summary>
    Allow
}

/// <summary>
///     Marks a string property of a data transfer object whose blank values are judged differently from the
///     default (<see cref="BlankValuePolicy.Reject"/>).
/// </summary>
/// <remarks>
///     The schema walk reads this attribute, so the data classes stay the single source of truth for the
///     schema and a blank value is reported with the line and column of its key.
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class BlankValueAttribute : Attribute
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="BlankValueAttribute"/> class.
    /// </summary>
    /// <param name="policy">How a blank value of the property is treated.</param>
    public BlankValueAttribute(BlankValuePolicy policy)
    {
        Policy = policy;
    }

    /// <summary>
    ///     Gets how a blank value of the property is treated.
    /// </summary>
    public BlankValuePolicy Policy { get; }
}

/// <summary>
///     Marks a string property of a data transfer object whose value must stay on one line and hold no control
///     character; the schema walk reports a value that does with the line and column of its key.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class SingleLineValueAttribute : Attribute
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SingleLineValueAttribute"/> class.
    /// </summary>
    /// <param name="subject">What the value is, as the error message names it (for example <c>Test name</c>).</param>
    public SingleLineValueAttribute(string subject)
    {
        Subject = subject;
    }

    /// <summary>
    ///     Gets what the value is, as the error message names it.
    /// </summary>
    public string Subject { get; }
}

/// <summary>
///     YAML data transfer object representing a single file assertion rule.
/// </summary>
/// <remarks>
///     A rule states exactly one of its four keys, and the value must not be an empty string (an empty
///     <c>contains</c> or <c>matches</c> is always true and an empty <c>does-not-contain</c> or
///     <c>does-not-contain-regex</c> is always false). A whitespace-only value is a legitimate text to look
///     for, so only the empty string is rejected. The YAML key of each property of the data transfer objects is
///     the name given by its <see cref="JsonPropertyNameAttribute"/>, which SharpYaml reads to map the key and
///     which the schema walk reads to know the keys.
/// </remarks>
internal sealed class FileAssertRuleData
{
    /// <summary>
    ///     Gets or sets the substring that the file content must contain.
    /// </summary>
    [JsonPropertyName("contains")]
    [BlankValue(BlankValuePolicy.RejectEmptyOnly)]
    public string? Contains { get; set; }

    /// <summary>
    ///     Gets or sets the substring that the file content must NOT contain.
    /// </summary>
    [JsonPropertyName("does-not-contain")]
    [BlankValue(BlankValuePolicy.RejectEmptyOnly)]
    public string? DoesNotContain { get; set; }

    /// <summary>
    ///     Gets or sets the regular expression pattern that the file content must match.
    /// </summary>
    [JsonPropertyName("matches")]
    [BlankValue(BlankValuePolicy.RejectEmptyOnly)]
    public string? Matches { get; set; }

    /// <summary>
    ///     Gets or sets the regular expression pattern that the file content must NOT match.
    /// </summary>
    [JsonPropertyName("does-not-contain-regex")]
    [BlankValue(BlankValuePolicy.RejectEmptyOnly)]
    public string? DoesNotContainRegex { get; set; }
}

/// <summary>
///     YAML data transfer object representing a file pattern with optional constraints and rules.
/// </summary>
internal sealed class FileAssertFileData
{
    /// <summary>
    ///     Gets or sets the glob pattern used to match files.
    /// </summary>
    [JsonPropertyName("pattern")]
    public string? Pattern { get; set; }

    /// <summary>
    ///     Gets or sets the minimum number of files that must match the pattern.
    /// </summary>
    [JsonPropertyName("min")]
    public int? Min { get; set; }

    /// <summary>
    ///     Gets or sets the maximum number of files that may match the pattern.
    /// </summary>
    [JsonPropertyName("max")]
    public int? Max { get; set; }

    /// <summary>
    ///     Gets or sets the exact number of files that must match the pattern.
    /// </summary>
    [JsonPropertyName("count")]
    public int? Count { get; set; }

    /// <summary>
    ///     Gets or sets the minimum file size in bytes.
    /// </summary>
    [JsonPropertyName("min-size")]
    public long? MinSize { get; set; }

    /// <summary>
    ///     Gets or sets the maximum file size in bytes.
    /// </summary>
    [JsonPropertyName("max-size")]
    public long? MaxSize { get; set; }

    /// <summary>
    ///     Gets or sets the list of text-content assertion rules to apply to each matching file.
    /// </summary>
    [JsonPropertyName("text")]
    public List<FileAssertRuleData>? Text { get; set; }

    /// <summary>
    ///     Gets or sets the PDF assertion block for this file pattern.
    /// </summary>
    [JsonPropertyName("pdf")]
    public FileAssertPdfData? Pdf { get; set; }

    /// <summary>
    ///     Gets or sets the list of XML XPath query assertions for this file pattern.
    /// </summary>
    [JsonPropertyName("xml")]
    public List<FileAssertQueryData>? Xml { get; set; }

    /// <summary>
    ///     Gets or sets the list of HTML XPath query assertions for this file pattern.
    /// </summary>
    [JsonPropertyName("html")]
    public List<FileAssertQueryData>? Html { get; set; }

    /// <summary>
    ///     Gets or sets the list of YAML dot-notation path assertions for this file pattern.
    /// </summary>
    [JsonPropertyName("yaml")]
    public List<FileAssertQueryData>? Yaml { get; set; }

    /// <summary>
    ///     Gets or sets the list of JSON dot-notation path assertions for this file pattern.
    /// </summary>
    [JsonPropertyName("json")]
    public List<FileAssertQueryData>? Json { get; set; }

    /// <summary>
    ///     Gets or sets the zip archive entry assertion block for this file pattern.
    /// </summary>
    [JsonPropertyName("zip")]
    public FileAssertZipData? Zip { get; set; }
}

/// <summary>
///     YAML data transfer object for a PDF metadata assertion rule.
/// </summary>
internal sealed class FileAssertPdfMetadataRuleData
{
    /// <summary>
    ///     Gets or sets the metadata field name to check (e.g. "Title", "Author").
    /// </summary>
    [JsonPropertyName("field")]
    public string? Field { get; set; }

    /// <summary>
    ///     Gets or sets the substring that the field value must contain.
    /// </summary>
    [JsonPropertyName("contains")]
    [BlankValue(BlankValuePolicy.RejectEmptyOnly)]
    public string? Contains { get; set; }

    /// <summary>
    ///     Gets or sets the regular expression pattern the field value must match.
    /// </summary>
    [JsonPropertyName("matches")]
    [BlankValue(BlankValuePolicy.RejectEmptyOnly)]
    public string? Matches { get; set; }
}

/// <summary>
///     YAML data transfer object for PDF page count constraints.
/// </summary>
/// <remarks>
///     At least one of <c>min</c> and <c>max</c> must be given; a <c>pages</c> block with neither would
///     check nothing.
/// </remarks>
internal sealed class FileAssertPdfPagesData
{
    /// <summary>
    ///     Gets or sets the minimum number of pages required.
    /// </summary>
    [JsonPropertyName("min")]
    public int? Min { get; set; }

    /// <summary>
    ///     Gets or sets the maximum number of pages allowed.
    /// </summary>
    [JsonPropertyName("max")]
    public int? Max { get; set; }
}

/// <summary>
///     YAML data transfer object for PDF version constraints.
/// </summary>
/// <remarks>
///     The bounds are text of the form <c>major.minor</c> (for example <c>1.7</c>); they are kept as text
///     so an unquoted <c>2.0</c> in the YAML file keeps its trailing zero. The text is validated when the
///     assertions are created.
/// </remarks>
internal sealed class FileAssertPdfVersionData
{
    /// <summary>
    ///     Gets or sets the lowest PDF version allowed, as <c>major.minor</c>.
    /// </summary>
    [JsonPropertyName("min")]
    public string? Min { get; set; }

    /// <summary>
    ///     Gets or sets the highest PDF version allowed, as <c>major.minor</c>.
    /// </summary>
    [JsonPropertyName("max")]
    public string? Max { get; set; }
}

/// <summary>
///     YAML data transfer object for the PDF conformance claims.
/// </summary>
internal sealed class FileAssertPdfConformanceData
{
    /// <summary>
    ///     Gets or sets the PDF/A claim the document must make: a part (1 to 4) optionally followed by a
    ///     conformance level letter, for example <c>3b</c> or <c>3</c>.
    /// </summary>
    [JsonPropertyName("pdfa")]
    public string? Pdfa { get; set; }

    /// <summary>
    ///     Gets or sets the PDF/UA part (1 or 2) the document must claim.
    /// </summary>
    [JsonPropertyName("pdfua")]
    public int? Pdfua { get; set; }
}

/// <summary>
///     YAML data transfer object for a PDF element count constraint (attachments, bookmarks, form fields).
/// </summary>
internal sealed class FileAssertPdfCountData
{
    /// <summary>
    ///     Gets or sets the minimum count required.
    /// </summary>
    [JsonPropertyName("min")]
    public int? Min { get; set; }

    /// <summary>
    ///     Gets or sets the maximum count allowed.
    /// </summary>
    [JsonPropertyName("max")]
    public int? Max { get; set; }
}

/// <summary>
///     YAML data transfer object for the digital signature checks of a PDF document.
/// </summary>
internal sealed class FileAssertPdfSignaturesData
{
    /// <summary>
    ///     Gets or sets the bounds of the number of signatures (signature fields with a value, including
    ///     document timestamps).
    /// </summary>
    [JsonPropertyName("count")]
    public FileAssertPdfCountData? Count { get; set; }

    /// <summary>
    ///     Gets or sets whether the document must have at least one signature and every signature must be
    ///     intact; only true is accepted, and null leaves it unchecked.
    /// </summary>
    [JsonPropertyName("valid")]
    public bool? Valid { get; set; }

    /// <summary>
    ///     Gets or sets whether the document must have at least one signature and every signature must be
    ///     intact with a signer certificate chain to a trusted root; only true is accepted, and null
    ///     leaves it unchecked.
    /// </summary>
    [JsonPropertyName("trusted")]
    public bool? Trusted { get; set; }

    /// <summary>
    ///     Gets or sets whether a signature must cover the whole file, so that nothing follows the last
    ///     signature; only true is accepted, and null leaves it unchecked.
    /// </summary>
    [JsonPropertyName("covers-whole-file")]
    public bool? CoversWholeFile { get; set; }
}

/// <summary>
///     YAML data transfer object for the PDF assertion block.
/// </summary>
/// <remarks>
///     The block must declare at least one check (metadata, pages, text, signatures, or a document-level
///     check). A block with only a <c>password</c> opens the file but checks nothing and is rejected.
/// </remarks>
internal sealed class FileAssertPdfData
{
    /// <summary>
    ///     Gets or sets the list of metadata field assertions.
    /// </summary>
    [JsonPropertyName("metadata")]
    public List<FileAssertPdfMetadataRuleData>? Metadata { get; set; }

    /// <summary>
    ///     Gets or sets the page count constraints.
    /// </summary>
    [JsonPropertyName("pages")]
    public FileAssertPdfPagesData? Pages { get; set; }

    /// <summary>
    ///     Gets or sets the list of text content rules applied to extracted PDF text.
    /// </summary>
    [JsonPropertyName("text")]
    public List<FileAssertRuleData>? Text { get; set; }

    /// <summary>
    ///     Gets or sets the password used to open a PDF that needs a user password.
    /// </summary>
    /// <remarks>
    ///     The value is a secret. It may contain <c>${NAME}</c> environment variable references, which are
    ///     resolved when the assertions run, so the secret can be supplied by the environment rather than
    ///     written in the configuration file. This class deliberately has no member that prints it. A blank
    ///     value is accepted: an empty password is the empty user password that PdfKit tries by default, so
    ///     it is not a mistake, and a reference to an environment variable that is set to nothing resolves
    ///     to it as well.
    /// </remarks>
    [JsonPropertyName("password")]
    [BlankValue(BlankValuePolicy.Allow)]
    public string? Password { get; set; }

    /// <summary>
    ///     Gets or sets the PDF version constraints.
    /// </summary>
    [JsonPropertyName("version")]
    public FileAssertPdfVersionData? Version { get; set; }

    /// <summary>
    ///     Gets or sets whether the document must be a tagged PDF (true) or must not be (false);
    ///     null leaves it unchecked.
    /// </summary>
    [JsonPropertyName("tagged")]
    public bool? Tagged { get; set; }

    /// <summary>
    ///     Gets or sets whether the document must be encrypted (true) or must not be (false);
    ///     null leaves it unchecked.
    /// </summary>
    [JsonPropertyName("encrypted")]
    public bool? Encrypted { get; set; }

    /// <summary>
    ///     Gets or sets the PDF/A and PDF/UA conformance claims the document must make. The claims are
    ///     read from the document's XMP metadata and are not validated; use <c>pdfa-clean</c> and
    ///     <c>pdfua-clean</c> for the problem checks.
    /// </summary>
    [JsonPropertyName("conformance")]
    public FileAssertPdfConformanceData? Conformance { get; set; }

    /// <summary>
    ///     Gets or sets whether the PDF/A-3 problem check must find no problem (true) or at least one
    ///     (false); null leaves it unchecked. It is a checker, not a validator.
    /// </summary>
    [JsonPropertyName("pdfa-clean")]
    public bool? PdfaClean { get; set; }

    /// <summary>
    ///     Gets or sets whether the PDF/UA problem check must find no error (true) or at least one
    ///     (false); null leaves it unchecked. It is a checker, not a validator.
    /// </summary>
    [JsonPropertyName("pdfua-clean")]
    public bool? PdfuaClean { get; set; }

    /// <summary>
    ///     Gets or sets the digital signature checks (count, valid, trusted, covers-whole-file).
    /// </summary>
    [JsonPropertyName("signatures")]
    public FileAssertPdfSignaturesData? Signatures { get; set; }

    /// <summary>
    ///     Gets or sets the embedded file (attachment) count constraints.
    /// </summary>
    [JsonPropertyName("attachments")]
    public FileAssertPdfCountData? Attachments { get; set; }

    /// <summary>
    ///     Gets or sets the bookmark (outline item, at every level) count constraints.
    /// </summary>
    [JsonPropertyName("bookmarks")]
    public FileAssertPdfCountData? Bookmarks { get; set; }

    /// <summary>
    ///     Gets or sets the form field (terminal, value-holding field) count constraints.
    /// </summary>
    [JsonPropertyName("form-fields")]
    public FileAssertPdfCountData? FormFields { get; set; }

    /// <summary>
    ///     Gets or sets whether the document must be well formed; only true is accepted, and null leaves
    ///     it unchecked.
    /// </summary>
    [JsonPropertyName("well-formed")]
    public bool? WellFormed { get; set; }

    /// <summary>
    ///     Gets or sets whether the text of every page must be completely readable; only true is
    ///     accepted, and null leaves it unchecked.
    /// </summary>
    [JsonPropertyName("text-complete")]
    public bool? TextComplete { get; set; }

    /// <summary>
    ///     Gets or sets whether the document must contain hidden text (true) or must not (false);
    ///     null leaves it unchecked.
    /// </summary>
    [JsonPropertyName("hidden-text")]
    public bool? HiddenText { get; set; }
}

/// <summary>
///     YAML data transfer object for the zip archive assertion block.
/// </summary>
internal sealed class FileAssertZipData
{
    /// <summary>
    ///     Gets or sets the list of file assertions to validate against the files inside the zip archive.
    ///     Each file uses the same <see cref="FileAssertFileData"/> schema as top-level file assertions,
    ///     enabling the full assertion suite (text, xml, html, yaml, json, pdf, nested zip) inside archives.
    /// </summary>
    [JsonPropertyName("files")]
    public List<FileAssertFileData>? Files { get; set; }
}

/// <summary>
///     YAML data transfer object for a structured-document query assertion (XML, HTML, YAML, JSON).
/// </summary>
/// <remarks>
///     A query that declares none of <c>count</c>, <c>min</c>, and <c>max</c> must match at least once
///     (an implicit <c>min: 1</c>); any declared constraint replaces that default.
/// </remarks>
internal sealed class FileAssertQueryData
{
    /// <summary>
    ///     Gets or sets the query string (XPath or dot-notation path).
    /// </summary>
    [JsonPropertyName("query")]
    public string? Query { get; set; }

    /// <summary>
    ///     Gets or sets the exact count of matching nodes expected. Declaring it replaces the implicit
    ///     minimum of one match.
    /// </summary>
    [JsonPropertyName("count")]
    public int? Count { get; set; }

    /// <summary>
    ///     Gets or sets the minimum number of matching nodes required. Declaring it replaces the implicit
    ///     minimum of one match, so <c>min: 0</c> accepts a query that matches nothing.
    /// </summary>
    [JsonPropertyName("min")]
    public int? Min { get; set; }

    /// <summary>
    ///     Gets or sets the maximum number of matching nodes allowed. Declaring it replaces the implicit
    ///     minimum of one match.
    /// </summary>
    [JsonPropertyName("max")]
    public int? Max { get; set; }
}

/// <summary>
///     YAML data transfer object representing a named test containing file assertions.
/// </summary>
internal sealed class FileAssertTestData
{
    /// <summary>
    ///     Gets or sets the name of this test; it must be a single line without control characters.
    /// </summary>
    [JsonPropertyName("name")]
    [SingleLineValue("Test name")]
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the optional description of this test, shown when the test fails.
    /// </summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    /// <summary>
    ///     Gets or sets the optional list of tags used for test filtering.
    /// </summary>
    [JsonPropertyName("tags")]
    public List<string>? Tags { get; set; }

    /// <summary>
    ///     Gets or sets the list of file assertions to perform in this test.
    /// </summary>
    [JsonPropertyName("files")]
    public List<FileAssertFileData>? Files { get; set; }
}

/// <summary>
///     YAML data transfer object representing the top-level configuration file.
/// </summary>
internal sealed class FileAssertConfigData
{
    /// <summary>
    ///     Gets or sets the list of tests defined in this configuration.
    /// </summary>
    [JsonPropertyName("tests")]
    public List<FileAssertTestData>? Tests { get; set; }
}
