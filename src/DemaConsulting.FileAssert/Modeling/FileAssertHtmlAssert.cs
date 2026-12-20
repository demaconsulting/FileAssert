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

using System.Xml.XPath;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;
using HtmlAgilityPack;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Applies XPath query assertions to a matched HTML file using HtmlAgilityPack.
/// </summary>
internal sealed class FileAssertHtmlAssert
{
    /// <summary>
    ///     Represents a single XPath query assertion with count constraints.
    /// </summary>
    /// <param name="Query">The XPath expression to evaluate against the parsed HTML document.</param>
    /// <param name="Count">The exact node count expected, or null for no exact-count constraint.</param>
    /// <param name="Min">The minimum node count expected, or null for no lower-bound constraint.</param>
    /// <param name="Max">The maximum node count expected, or null for no upper-bound constraint.</param>
    private sealed record HtmlQuery(string Query, int? Count, int? Min, int? Max);

    /// <summary>
    ///     The ordered list of XPath query assertions to evaluate against the parsed HTML document.
    /// </summary>
    private readonly IReadOnlyList<HtmlQuery> _queries;

    /// <summary>
    ///     The fixed limits that bound the content read and the element nesting.
    /// </summary>
    private readonly InputLimits _limits;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertHtmlAssert"/> class.
    /// </summary>
    /// <param name="queries">The list of XPath query assertions to apply.</param>
    /// <param name="limits">The fixed limits that bound the content read and the element nesting.</param>
    private FileAssertHtmlAssert(IReadOnlyList<HtmlQuery> queries, InputLimits limits)
    {
        _queries = queries;
        _limits = limits;
    }

    /// <summary>
    ///     Creates a new <see cref="FileAssertHtmlAssert"/> from the provided query data.
    /// </summary>
    /// <param name="data">The list of query data objects from YAML configuration.</param>
    /// <param name="limits">
    ///     The fixed limits that bound the content read and the element nesting, or null for
    ///     <see cref="InputLimits.Default"/>. Production code never passes a value; it exists so that tests and the
    ///     fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertHtmlAssert"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no query is given or when a query does not specify a query string.
    /// </exception>
    internal static FileAssertHtmlAssert Create(IEnumerable<FileAssertQueryData> data, InputLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);

        var queries = data.Select(d =>
        {
            if (string.IsNullOrWhiteSpace(d.Query))
            {
                throw new InvalidOperationException("HTML query assertion must specify a 'query'");
            }

            return new HtmlQuery(d.Query, d.Count, d.Min, d.Max);
        }).ToList();

        // A list with no query would check nothing
        if (queries.Count == 0)
        {
            throw new InvalidOperationException("HTML assertion must specify at least one query");
        }

        return new FileAssertHtmlAssert(queries.AsReadOnly(), limits ?? InputLimits.Default);
    }

    /// <summary>
    ///     Parses the HTML entry and evaluates all configured XPath queries, reporting violations.
    ///     HtmlAgilityPack is intentionally lenient (as browsers are): syntactically imperfect
    ///     HTML is still parsed into a DOM and queries are evaluated against it.
    ///     I/O errors (entry not found, access denied) are reported as parse failures.
    ///     At most <see cref="InputLimits.MaxDocumentBytes"/> bytes are read, and the parser refuses elements nested
    ///     deeper than <see cref="InputLimits.MaxNestingDepth"/> levels; a document beyond either limit fails the
    ///     file with a message that names the limit.
    /// </summary>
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

        // Load the HTML document using HtmlAgilityPack; HAP is lenient by design, so a read failure is the
        // usual cause of a parse error, and anything the parser itself throws fails this file only. The nesting
        // option makes the parser stop at the limit, because its cost grows quadratically with the nesting.
        var doc = new HtmlDocument { OptionMaxNestedChildNodes = _limits.MaxNestingDepth };
        try
        {
            using var stream = container.OpenEntry(entryPath);
            using var bounded = InputLimits.OpenBounded(stream, _limits.MaxDocumentBytes, "The HTML document");
            doc.Load(bounded);
        }
        catch (InputLimitException ex)
        {
            // A fixed limit (document size) is a failure of this file, and the message names the limit and its value
            context.WriteError($"File '{displayPath}' could not be parsed as an HTML document: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.WriteError($"File '{displayPath}' could not be parsed as an HTML document");
            return;
        }
        // Generic catch is justified here: HtmlAgilityPack throws a plain System.Exception for some documents
        // (for example when its nesting limit is exceeded), so the parse failure has no narrower type to catch.
        // The exception comes from the parser or the entry stream, and the message names the reason; the file
        // fails, and the run continues. Resource exhaustion is not a parse error: it is excluded so that it reaches
        // the safety net of FileAssertFile and is reported as an unexpected failure.
        catch (Exception ex) when (!InputLimits.IsResourceFatal(ex))
        {
            context.WriteError($"File '{displayPath}' could not be parsed as an HTML document: {MessageText.Sanitize(ex.Message)}");
            return;
        }

        // Evaluate each configured XPath query and apply count constraints
        foreach (var q in _queries)
        {
            int n;
            try
            {
                n = doc.DocumentNode.SelectNodes(q.Query)?.Count ?? 0;
            }
            catch (XPathException)
            {
                context.WriteError(
                    $"File '{displayPath}' query '{MessageText.Sanitize(q.Query)}' is not a valid XPath expression that selects nodes");
                continue;
            }

            ApplyConstraints(context, displayPath, q.Query, q.Count, q.Min, q.Max, n);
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
