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

using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Applies XPath query assertions to a matched XML file.
/// </summary>
internal sealed class FileAssertXmlAssert
{
    /// <summary>
    ///     Represents a single XPath query assertion with count constraints.
    /// </summary>
    /// <param name="Query">XPath expression to evaluate against the document.</param>
    /// <param name="Count">Expected exact node count; <see langword="null"/> means no exact count constraint.</param>
    /// <param name="Min">Minimum node count; <see langword="null"/> means no lower bound.</param>
    /// <param name="Max">Maximum node count; <see langword="null"/> means no upper bound.</param>
    private sealed record XmlQuery(string Query, int? Count, int? Min, int? Max);

    /// <summary>
    ///     The ordered list of XPath query assertions to apply when this rule runs.
    /// </summary>
    private readonly IReadOnlyList<XmlQuery> _queries;

    /// <summary>
    ///     The fixed limits that bound the content read and the element nesting.
    /// </summary>
    private readonly InputLimits _limits;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertXmlAssert"/> class.
    /// </summary>
    /// <param name="queries">The list of XPath query assertions to apply.</param>
    /// <param name="limits">The fixed limits that bound the content read and the element nesting.</param>
    private FileAssertXmlAssert(IReadOnlyList<XmlQuery> queries, InputLimits limits)
    {
        _queries = queries;
        _limits = limits;
    }

    /// <summary>
    ///     Creates a new <see cref="FileAssertXmlAssert"/> from the provided query data.
    /// </summary>
    /// <param name="data">The list of query data objects from YAML configuration.</param>
    /// <param name="limits">
    ///     The fixed limits that bound the content read and the element nesting, or null for
    ///     <see cref="InputLimits.Default"/>. Production code never passes a value; it exists so that tests and the
    ///     fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertXmlAssert"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no query is given or when a query does not specify a query string.
    /// </exception>
    internal static FileAssertXmlAssert Create(IEnumerable<FileAssertQueryData> data, InputLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);

        var queries = data.Select(d =>
        {
            if (string.IsNullOrWhiteSpace(d.Query))
            {
                throw new InvalidOperationException("XML query assertion must specify a 'query'");
            }

            return new XmlQuery(d.Query, d.Count, d.Min, d.Max);
        }).ToList();

        // A list with no query would check nothing
        if (queries.Count == 0)
        {
            throw new InvalidOperationException("XML assertion must specify at least one query");
        }

        return new FileAssertXmlAssert(queries.AsReadOnly(), limits ?? InputLimits.Default);
    }

    /// <summary>
    ///     Parses the XML entry and evaluates all configured XPath queries, reporting violations.
    /// </summary>
    /// <remarks>
    ///     At most <see cref="InputLimits.MaxDocumentBytes"/> bytes are read and the elements may nest at most
    ///     <see cref="InputLimits.MaxNestingDepth"/> levels deep; a document beyond either limit fails the file with a
    ///     message that names the limit.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container from which the entry is opened.</param>
    /// <param name="entryPath">The relative path of the entry to validate.</param>
    internal void Run(IContext context, IFileContainer container, string entryPath)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(entryPath);

        // Compute the display path once for use in error messages
        var displayPath = container.GetDisplayPath(entryPath);

        // Attempt to parse the entry as an XML document
        XDocument document;
        try
        {
            using var stream = container.OpenEntry(entryPath);
            document = LoadDocument(stream, _limits);
        }
        catch (InputLimitException ex)
        {
            // A fixed limit (content size or element nesting) is a failure of this file, and the message names the
            // limit and its value
            context.WriteError($"File '{displayPath}' could not be parsed as an XML document: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            context.WriteError($"File '{displayPath}' could not be parsed as an XML document");
            return;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentOutOfRangeException)
        {
            // Corrupt archive data fails this file, and so does the argument error that
            // the XML reader raises for some malformed byte sequences; both carry the reason
            context.WriteError($"File '{displayPath}' could not be parsed as an XML document: {MessageText.Sanitize(ex.Message)}");
            return;
        }

        // Evaluate each configured XPath query and apply count constraints
        foreach (var q in _queries)
        {
            int n;
            try
            {
                n = document.XPathSelectElements(q.Query).Count();
            }
            catch (XPathException)
            {
                context.WriteError(
                    $"File '{displayPath}' query '{MessageText.Sanitize(q.Query)}' is not a valid XPath expression");
                continue;
            }
            catch (InvalidOperationException)
            {
                // The evaluator throws this when the expression does not select elements: a number, a string,
                // a Boolean, an attribute, a text node, or the document itself (for example count(//a))
                context.WriteError(
                    $"File '{displayPath}' query '{MessageText.Sanitize(q.Query)}' must select elements; " +
                    "it evaluated to something else (a number, string, Boolean, attribute, text, or the document)");
                continue;
            }

            ApplyConstraints(context, displayPath, q.Query, q.Count, q.Min, q.Max, n);
        }
    }

    /// <summary>
    ///     Loads an XML document from a stream with a parser configured for untrusted input.
    /// </summary>
    /// <remarks>
    ///     The document type declaration is ignored (<see cref="DtdProcessing.Ignore"/>): a document that carries a
    ///     <c>DOCTYPE</c> (XHTML, a property list, many SVG files) still loads, but its DTD is skipped, so no entity
    ///     defined there is ever expanded and an entity-expansion bomb is inert. A reference to an entity that only a
    ///     DTD defines therefore fails the file as one that cannot be parsed. No resolver is set, so no external resource is ever
    ///     fetched. The reader is disposed before the stream is, and does not close the stream.
    ///     <para>
    ///         The document is first read into memory, at most <see cref="InputLimits.MaxDocumentBytes"/> bytes, and then
    ///         scanned once for its element nesting before the tree is built: building and querying a tree grows
    ///         quadratically with the nesting, so a document nested beyond <see cref="InputLimits.MaxNestingDepth"/>
    ///         levels is rejected before any tree exists. The scan stops at the first element beyond the limit, so its
    ///         cost is bounded by the limit and not by the document.
    ///     </para>
    /// </remarks>
    /// <param name="stream">The stream that holds the XML document. Must not be null.</param>
    /// <param name="limits">The fixed limits that bound the content read and the element nesting.</param>
    /// <returns>The loaded document.</returns>
    /// <exception cref="XmlException">Thrown when the stream is not a well-formed XML document.</exception>
    /// <exception cref="InputLimitException">
    ///     Thrown when the document is larger than the content limit or nested deeper than the nesting limit.
    /// </exception>
    private static XDocument LoadDocument(Stream stream, InputLimits limits)
    {
        // Ignore the DTD and resolve nothing external, so the document cannot trigger entity expansion or I/O
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null
        };

        // Read the bytes within the size limit, so the document is never larger in memory than the limit
        var bytes = InputLimits.ReadAllBytes(stream, limits.MaxDocumentBytes, "The XML document");
        using var content = new MemoryStream(bytes, writable: false);

        // Scan the nesting before the tree is built, then rewind for the real parse
        ScanNesting(content, settings, limits.MaxNestingDepth);
        content.Position = 0;

        using var reader = XmlReader.Create(content, settings);
        return XDocument.Load(reader);
    }

    /// <summary>
    ///     Reads a document node by node and fails as soon as an element is nested deeper than the limit.
    /// </summary>
    /// <param name="content">The stream that holds the XML document, positioned at its start.</param>
    /// <param name="settings">The reader settings, which are the settings of the parse that follows.</param>
    /// <param name="maxDepth">The deepest element nesting accepted, counted with the root element as level one.</param>
    /// <exception cref="XmlException">Thrown when the content is not well-formed XML.</exception>
    /// <exception cref="InputLimitException">Thrown when an element is nested deeper than <paramref name="maxDepth"/>.</exception>
    private static void ScanNesting(Stream content, XmlReaderSettings settings, int maxDepth)
    {
        using var reader = XmlReader.Create(content, settings);
        while (reader.Read())
        {
            // The root element has depth 0, so an element at depth maxDepth is on level maxDepth + 1
            if (reader.NodeType == XmlNodeType.Element && reader.Depth >= maxDepth)
            {
                throw InputLimits.NestingExceeded(maxDepth, "The XML document");
            }
        }
    }

    /// <summary>
    ///     Applies count constraints to the given node count, reporting violations.
    /// </summary>
    /// <remarks>
    ///     A query that declares none of count, min, or max means "at least one match" (an implicit
    ///     <c>min: 1</c>), because a query that matches nothing would otherwise pass without checking anything.
    ///     Any declared constraint replaces that default, so <c>count: 0</c>, <c>max: N</c>, and an explicit
    ///     <c>min: 0</c> remain available to state that no match is acceptable.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="fileName">The file being validated.</param>
    /// <param name="query">The XPath query string.</param>
    /// <param name="count">The exact count constraint, or null.</param>
    /// <param name="min">The minimum count constraint, or null.</param>
    /// <param name="max">The maximum count constraint, or null.</param>
    /// <param name="n">The actual node count returned by the query.</param>
    private static void ApplyConstraints(
        IContext context, string fileName, string query,
        int? count, int? min, int? max, int n)
    {
        // The query is configuration text of any length: escape and bound it once for every message below
        var shownQuery = MessageText.Sanitize(query);

        // No constraint declared: the query must match at least once, so that it cannot pass checking nothing
        if (count == null && min == null && max == null)
        {
            if (n == 0)
            {
                context.WriteError(
                    $"File '{fileName}' query '{shownQuery}' matched nothing " +
                    "(a query that declares none of count, min, or max must match at least once)");
            }

            return;
        }

        if (count.HasValue && n != count.Value)
        {
            context.WriteError(
                $"File '{fileName}' query '{shownQuery}' returned {n} result(s) but expected exactly {count.Value}");
            return;
        }

        if (min.HasValue && n < min.Value)
        {
            context.WriteError(
                $"File '{fileName}' query '{shownQuery}' returned {n} result(s) which is below the minimum of {min.Value}");
        }

        if (max.HasValue && n > max.Value)
        {
            context.WriteError(
                $"File '{fileName}' query '{shownQuery}' returned {n} result(s) which exceeds the maximum of {max.Value}");
        }
    }
}
