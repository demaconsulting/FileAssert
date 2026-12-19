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
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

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
    ///     Thrown when no queries are specified, when a query does not specify a query string, when
    ///     the query path is malformed (contains leading/trailing dots or consecutive dots), or when a
    ///     query's min exceeds its max. A query that declares none of count, min, or max is accepted and
    ///     means "at least one match" at run time.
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
                    $"YAML query assertion has malformed path '{d.Query}'");
            }

            if (d.Min.HasValue && d.Max.HasValue && d.Min.Value > d.Max.Value)
            {
                throw new InvalidOperationException(
                    $"YAML query '{d.Query}' has min greater than max");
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
    ///     message that names the limit. The nesting depth is bounded by the parser's own limit, which fails the
    ///     file as one that cannot be parsed.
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

        // Attempt to parse the entry as a YAML document
        var yaml = new YamlStream();
        try
        {
            using var stream = container.OpenEntry(entryPath);
            using var reader = InputLimits.OpenReader(stream, _limits.MaxDocumentBytes, "The YAML document");
            SafeYamlLoader.Load(yaml, reader);
        }
        catch (InputLimitException ex)
        {
            // A fixed limit (document size) is a failure of this file, and the message names the limit and its value
            context.WriteError($"File '{displayPath}' could not be parsed as a YAML document: {ex.Message}");
            return;
        }
        catch (Exception ex) when (ex is YamlException or IOException or UnauthorizedAccessException)
        {
            context.WriteError($"File '{displayPath}' could not be parsed as a YAML document");
            return;
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or ArgumentException)
        {
            // The YAML parser reports a document nested beyond its depth limit, and some malformed scalars, as an
            // InvalidOperationException rather than a YamlException, and a node it cannot construct (for example an
            // alias after an undecodable character) as an ArgumentException; corrupt archive data is an
            // InvalidDataException. Each one fails this file, with the reason.
            context.WriteError($"File '{displayPath}' could not be parsed as a YAML document: {ex.Message}");
            return;
        }

        // Report zero matches for all queries when the document is empty
        if (yaml.Documents.Count == 0)
        {
            foreach (var q in _queries)
            {
                ApplyConstraints(context, displayPath, q.Query, q.Count, q.Min, q.Max, 0);
            }

            return;
        }

        // Evaluate each query against the root of the first YAML document
        var root = yaml.Documents[0].RootNode;

        foreach (var q in _queries)
        {
            var n = CountYamlNodes(root, q.Query);
            ApplyConstraints(context, displayPath, q.Query, q.Count, q.Min, q.Max, n);
        }
    }

    /// <summary>
    ///     Traverses the YAML document using dot-notation and returns the count of matching nodes.
    /// </summary>
    /// <param name="root">The root YAML node.</param>
    /// <param name="query">The dot-notation path to evaluate.</param>
    /// <returns>
    ///     The count of matching nodes: the sequence length for sequence nodes, or 1 for
    ///     scalar and mapping nodes, or 0 when the path does not exist.
    /// </returns>
    private static int CountYamlNodes(YamlNode root, string query)
    {
        var segments = query.Split('.', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length == 0)
        {
            return 0;
        }

        YamlNode? current = root;

        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (current is not YamlMappingNode mapping)
            {
                return 0;
            }

            if (!mapping.Children.TryGetValue(new YamlScalarNode(segments[i]), out current))
            {
                return 0;
            }
        }

        if (current is not YamlMappingNode finalMapping)
        {
            return 0;
        }

        if (!finalMapping.Children.TryGetValue(new YamlScalarNode(segments[^1]), out var leaf))
        {
            return 0;
        }

        return leaf switch
        {
            YamlSequenceNode seq => seq.Children.Count,
            YamlScalarNode => 1,
            YamlMappingNode => 1,
            _ => 0
        };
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
        // No constraint declared: the query must match at least once, so that it cannot pass checking nothing
        if (count == null && min == null && max == null)
        {
            if (n == 0)
            {
                context.WriteError(
                    $"File '{fileName}' query '{query}' matched nothing " +
                    "(a query that declares none of count, min, or max must match at least once)");
            }

            return;
        }

        if (count.HasValue && n != count.Value)
        {
            context.WriteError(
                $"File '{fileName}' query '{query}' returned {n} result(s) but expected exactly {count.Value}");
            return;
        }

        if (min.HasValue && n < min.Value)
        {
            context.WriteError(
                $"File '{fileName}' query '{query}' returned {n} result(s) which is below the minimum of {min.Value}");
        }

        if (max.HasValue && n > max.Value)
        {
            context.WriteError(
                $"File '{fileName}' query '{query}' returned {n} result(s) which exceeds the maximum of {max.Value}");
        }
    }
}
