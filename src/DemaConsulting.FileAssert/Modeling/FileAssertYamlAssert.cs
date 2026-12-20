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

using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;
using SharpYaml;
using SharpYaml.Model;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Applies dot-notation path assertions to a matched YAML file.
/// </summary>
internal sealed class FileAssertYamlAssert
{
    /// <summary>
    ///     Represents a single dot-notation path assertion with count constraints.
    /// </summary>
    /// <param name="Query">The dot-notation path to evaluate against the YAML document.</param>
    /// <param name="Count">The exact number of matching nodes required, or null if no exact-count check.</param>
    /// <param name="Min">The minimum number of matching nodes required, or null if no lower bound.</param>
    /// <param name="Max">The maximum number of matching nodes permitted, or null if no upper bound.</param>
    private sealed record YamlQuery(string Query, int? Count, int? Min, int? Max);

    /// <summary>The list of configured dot-notation path assertions to evaluate against each matched YAML file.</summary>
    private readonly IReadOnlyList<YamlQuery> _queries;

    /// <summary>The fixed limits that bound the content read.</summary>
    private readonly InputLimits _limits;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertYamlAssert"/> class.
    /// </summary>
    /// <param name="queries">The list of dot-notation path assertions to apply.</param>
    /// <param name="limits">The fixed limits that bound the content read.</param>
    private FileAssertYamlAssert(IReadOnlyList<YamlQuery> queries, InputLimits limits)
    {
        _queries = queries;
        _limits = limits;
    }

    /// <summary>
    ///     Creates a new <see cref="FileAssertYamlAssert"/> from the provided query data.
    /// </summary>
    /// <param name="data">The list of query data objects from YAML configuration.</param>
    /// <param name="limits">
    ///     The fixed limits that bound the content read, or null for <see cref="InputLimits.Default"/>. Production
    ///     code never passes a value; it exists so that tests and the fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertYamlAssert"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no queries are specified, when a query is empty or whitespace, when a query path is malformed
    ///     (starts or ends with a dot, or contains consecutive dots), or when a query's min exceeds its max. A query
    ///     that declares none of count, min, or max is accepted and means "at least one match" at run time.
    /// </exception>
    internal static FileAssertYamlAssert Create(IEnumerable<FileAssertQueryData> data, InputLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);

        var queries = data.Select(d =>
        {
            if (string.IsNullOrWhiteSpace(d.Query))
            {
                throw new InvalidOperationException("YAML query assertion must specify a 'query'");
            }

            if (d.Query.StartsWith('.') || d.Query.EndsWith('.') || d.Query.Contains(".."))
            {
                throw new InvalidOperationException(
                    $"YAML query assertion has malformed path '{MessageText.Sanitize(d.Query)}'");
            }

            if (d.Min.HasValue && d.Max.HasValue && d.Min.Value > d.Max.Value)
            {
                throw new InvalidOperationException(
                    $"YAML query '{MessageText.Sanitize(d.Query)}' has min greater than max");
            }

            return new YamlQuery(d.Query, d.Count, d.Min, d.Max);
        }).ToList();

        if (queries.Count == 0)
        {
            throw new InvalidOperationException("YAML assertion must specify at least one query");
        }

        return new FileAssertYamlAssert(queries.AsReadOnly(), limits ?? InputLimits.Default);
    }

    /// <summary>
    ///     Parses the YAML entry and evaluates all configured dot-notation path queries, reporting violations.
    /// </summary>
    /// <remarks>
    ///     At most <see cref="InputLimits.MaxDocumentBytes"/> bytes are read; a larger entry fails the file with a
    ///     message that names the limit. The bytes are decoded as text first (an invalid byte becomes U+FFFD), then
    ///     loaded by <see cref="YamlLoader"/>, whose fixed limits (nesting depth, alias expansion) and refusals (a
    ///     repeated key or a syntax error in any document) fail the file as one that cannot be parsed, with the
    ///     reason and the position. An I/O or access failure fails the file as one that could not be read, without
    ///     the exception text. Only the first document is queried. Tags are data: a tagged node counts like an
    ///     untagged one.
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

        // Attempt to load the entry as a YAML document
        YamlElement? root;
        try
        {
            using var stream = container.OpenEntry(entryPath);
            using var reader = InputLimits.OpenReader(stream, _limits.MaxDocumentBytes, "The YAML document");
            root = YamlLoader.Load(reader.ReadToEnd(), singleDocument: false);
        }
        catch (InputLimitException ex)
        {
            // A fixed limit (document size) is a failure of this file, and the message names the limit and its value
            context.WriteError(
                $"File '{displayPath}' could not be parsed as a YAML document: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (YamlException ex)
        {
            // The text is not valid YAML, or it is beyond a fixed limit, or it repeats a key: fail this file, with the reason
            context.WriteError(
                $"File '{displayPath}' could not be parsed as a YAML document: {YamlLoader.Describe(ex)}");
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The file could not be read: say so without the exception text, which can quote an absolute path
            context.WriteError($"File '{displayPath}' could not be read as a YAML document");
            return;
        }
        catch (InvalidDataException ex)
        {
            // Corrupt archive data fails this file, with the reason
            context.WriteError(
                $"File '{displayPath}' could not be parsed as a YAML document: " +
                MessageText.Sanitize(ex.Message));
            return;
        }

        // Evaluate each query against the root of the first YAML document; an empty stream has no root, so
        // every query counts zero matches
        foreach (var q in _queries)
        {
            var n = CountYamlNodes(root, q.Query);
            ApplyConstraints(context, displayPath, q.Query, q.Count, q.Min, q.Max, n);
        }
    }

    /// <summary>
    ///     Traverses the YAML document using dot-notation and returns the count of matching nodes.
    /// </summary>
    /// <remarks>
    ///     A mapping is searched by enumeration, never by a keyed lookup: a keyed lookup of SharpYaml throws for a
    ///     mapping that holds a key twice, and a key is matched by its text, so <c>1</c> and <c>'1'</c> are both
    ///     found by the segment <c>1</c>. The path is split at every dot and each segment must name a key of the
    ///     mapping reached so far. A sequence part-way along a path ends the match with a count of zero: there is no
    ///     indexing and no fan-out over the items of a sequence. A key that contains a dot cannot be addressed.
    /// </remarks>
    /// <param name="root">The root YAML node, or null for an empty document.</param>
    /// <param name="query">The dot-notation path to evaluate.</param>
    /// <returns>
    ///     The count of matching nodes: the sequence length for sequence nodes, or 1 for
    ///     scalar and mapping nodes, or 0 when the path does not exist.
    /// </returns>
    private static int CountYamlNodes(YamlElement? root, string query)
    {
        var segments = query.Split('.', StringSplitOptions.RemoveEmptyEntries);

        if (root == null || segments.Length == 0)
        {
            return 0;
        }

        // Follow the segments down; each one must name a key of the mapping reached so far
        var current = root;
        foreach (var segment in segments)
        {
            if (current is not YamlMapping mapping || !TryFindChild(mapping, segment, out current))
            {
                return 0;
            }
        }

        return current switch
        {
            YamlSequence seq => seq.Count,
            _ => 1
        };
    }

    /// <summary>
    ///     Finds the value of the key with the given text in a mapping, by enumeration.
    /// </summary>
    /// <param name="mapping">The mapping to search.</param>
    /// <param name="key">The text of the key.</param>
    /// <param name="value">The value of the key; null for a key written with no node at all.</param>
    /// <returns>True when the mapping holds the key.</returns>
    private static bool TryFindChild(YamlMapping mapping, string key, out YamlElement? value)
    {
        var found = mapping.Where(pair => pair.Key is YamlValue { Value: { } text } && text == key)
            .Select(pair => (Present: true, pair.Value))
            .FirstOrDefault();
        value = found.Value;
        return found.Present;
    }

    /// <summary>
    ///     Applies count constraints to the given node count, reporting violations.
    /// </summary>
    /// <remarks>
    ///     A query that declares none of count, min, or max means "at least one match" (an implicit
    ///     <c>min: 1</c>), because a query that matches nothing would otherwise pass without checking anything.
    ///     An empty document counts as zero matches and so fails that default too. Any declared constraint
    ///     replaces the default, so <c>count: 0</c>, <c>max: N</c>, and an explicit <c>min: 0</c> remain
    ///     available to state that no match is acceptable.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="fileName">The file being validated.</param>
    /// <param name="query">The dot-notation path string.</param>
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
