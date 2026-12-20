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

using System.Text.Json;
using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Applies dot-notation path assertions to a matched JSON file.
/// </summary>
internal sealed class FileAssertJsonAssert
{
    /// <summary>
    ///     Represents a single dot-notation path assertion with count constraints.
    /// </summary>
    /// <param name="Query">The dot-notation path to traverse within the JSON document.</param>
    /// <param name="Count">The exact element count expected, or null for no exact-count constraint.</param>
    /// <param name="Min">The minimum element count expected, or null for no lower-bound constraint.</param>
    /// <param name="Max">The maximum element count expected, or null for no upper-bound constraint.</param>
    private sealed record JsonQuery(string Query, int? Count, int? Min, int? Max);

    /// <summary>The list of configured dot-notation path assertions to evaluate against each matched JSON file.</summary>
    private readonly IReadOnlyList<JsonQuery> _queries;

    /// <summary>The fixed limits that bound the content read.</summary>
    private readonly InputLimits _limits;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertJsonAssert"/> class.
    /// </summary>
    /// <param name="queries">The list of dot-notation path assertions to apply.</param>
    /// <param name="limits">The fixed limits that bound the content read.</param>
    private FileAssertJsonAssert(IReadOnlyList<JsonQuery> queries, InputLimits limits)
    {
        _queries = queries;
        _limits = limits;
    }

    /// <summary>
    ///     Creates a new <see cref="FileAssertJsonAssert"/> from the provided query data.
    /// </summary>
    /// <param name="data">The list of query data objects from YAML configuration.</param>
    /// <param name="limits">
    ///     The fixed limits that bound the content read, or null for <see cref="InputLimits.Default"/>. Production
    ///     code never passes a value; it exists so that tests and the fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertJsonAssert"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no query is given, when a query does not specify a query string, or when the query path is malformed
    ///     (contains leading/trailing dots or consecutive dots).
    /// </exception>
    internal static FileAssertJsonAssert Create(IEnumerable<FileAssertQueryData> data, InputLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);

        var queries = data.Select(d =>
        {
            if (string.IsNullOrWhiteSpace(d.Query))
            {
                throw new InvalidOperationException("JSON query assertion must specify a 'query'");
            }

            if (d.Query.StartsWith('.') || d.Query.EndsWith('.') || d.Query.Contains(".."))
            {
                throw new InvalidOperationException(
                    $"JSON query assertion has malformed path '{MessageText.Sanitize(d.Query)}'");
            }

            return new JsonQuery(d.Query, d.Count, d.Min, d.Max);
        }).ToList();

        // A list with no query would check nothing
        if (queries.Count == 0)
        {
            throw new InvalidOperationException("JSON assertion must specify at least one query");
        }

        return new FileAssertJsonAssert(queries.AsReadOnly(), limits ?? InputLimits.Default);
    }

    /// <summary>
    ///     Parses the JSON entry and evaluates all configured dot-notation path queries, reporting violations.
    /// </summary>
    /// <remarks>
    ///     At most <see cref="InputLimits.MaxContentBytes"/> bytes are read; a larger entry fails the file with a
    ///     message that names the limit. The nesting depth is bounded by the parser's own default (64 levels), which
    ///     fails the file as one that cannot be parsed.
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

        // Attempt to parse the entry as a JSON document
        JsonDocument document;
        try
        {
            using var stream = container.OpenEntry(entryPath);
            using var reader = InputLimits.OpenReader(stream, _limits.MaxContentBytes, "The JSON content");
            var json = reader.ReadToEnd();
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            context.WriteError($"File '{displayPath}' could not be parsed as a JSON document");
            return;
        }
        catch (InputLimitException ex)
        {
            // A fixed limit is a failure of this file, and the message names the limit and its value
            context.WriteError($"File '{displayPath}' could not be read as JSON: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.WriteError($"File '{displayPath}' could not be read");
            return;
        }
        catch (InvalidDataException ex)
        {
            // Corrupt archive data is a failure of this file, with the reason
            context.WriteError($"File '{displayPath}' could not be read as JSON: {MessageText.Sanitize(ex.Message)}");
            return;
        }

        // Evaluate each query against the document root and apply count constraints
        using (document)
        {
            foreach (var q in _queries)
            {
                // System.Text.Json reports a property name it cannot decode (an escaped lone surrogate)
                // as an InvalidOperationException when the name is compared; that fails this query only
                int n;
                try
                {
                    n = CountJsonNodes(document.RootElement, q.Query);
                }
                catch (InvalidOperationException ex)
                {
                    context.WriteError(
                        $"File '{displayPath}' query '{MessageText.Sanitize(q.Query)}' could not be evaluated: " +
                        MessageText.Sanitize(ex.Message));
                    continue;
                }

                ApplyConstraints(context, displayPath, q.Query, q.Count, q.Min, q.Max, n);
            }
        }
    }

    /// <summary>
    ///     Traverses the JSON document using dot-notation and returns the count of matching elements.
    /// </summary>
    /// <param name="root">The root JSON element.</param>
    /// <param name="query">The dot-notation path to evaluate.</param>
    /// <returns>
    ///     The array length for array elements, 1 for non-array elements, or 0 when the
    ///     path does not exist or the current element is not an object.
    /// </returns>
    private static int CountJsonNodes(JsonElement root, string query)
    {
        var segments = query.Split('.', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length == 0)
        {
            return 0;
        }

        var current = root;

        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (current.ValueKind != JsonValueKind.Object)
            {
                return 0;
            }

            if (!current.TryGetProperty(segments[i], out var next))
            {
                return 0;
            }

            current = next;
        }

        if (current.ValueKind != JsonValueKind.Object)
        {
            return 0;
        }

        if (!current.TryGetProperty(segments[^1], out var leaf))
        {
            return 0;
        }

        return leaf.ValueKind == JsonValueKind.Array
            ? leaf.GetArrayLength()
            : 1;
    }

    /// <summary>
    ///     Applies count constraints to the given element count, reporting violations.
    /// </summary>
    /// <remarks>
    ///     A query that declares none of count, min, or max means "at least one match" (an implicit
    ///     <c>min: 1</c>), because a query that matches nothing would otherwise pass without checking anything.
    ///     An empty array counts as zero elements and so fails that default too. Any declared constraint
    ///     replaces the default, so <c>count: 0</c>, <c>max: N</c>, and an explicit <c>min: 0</c> remain
    ///     available to state that no match is acceptable.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="fileName">The file being validated.</param>
    /// <param name="query">The dot-notation path string.</param>
    /// <param name="count">The exact count constraint, or null.</param>
    /// <param name="min">The minimum count constraint, or null.</param>
    /// <param name="max">The maximum count constraint, or null.</param>
    /// <param name="n">The actual element count returned by the query.</param>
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
