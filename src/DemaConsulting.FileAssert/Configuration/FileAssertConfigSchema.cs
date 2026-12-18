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

using System.Reflection;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;

namespace DemaConsulting.FileAssert.Configuration;

/// <summary>
///     Checks a YAML configuration document against the configuration schema and rejects unknown keys.
/// </summary>
/// <remarks>
///     <para>
///         A misspelled optional key would otherwise be dropped silently and the check it names would never
///         run. The schema is not written a second time: it is derived by reflection from the
///         <see cref="YamlMemberAttribute.Alias"/> of every property of the data transfer objects in
///         <c>FileAssertData.cs</c>, so those classes stay the single source of truth.
///     </para>
///     <para>
///         The check walks the YAML node graph rather than a deserialized object because only the node graph
///         keeps the line and column of each key and the path to it, which the error message reports.
///         Only the first unknown key in document order is reported. The class holds no state and is
///         safe for concurrent use.
///     </para>
/// </remarks>
internal static class FileAssertConfigSchema
{
    /// <summary>
    ///     The longest key (in characters) for which a whole-key suggestion may be one edit away at most;
    ///     longer keys may be two edits away.
    /// </summary>
    private const int ShortKeyLength = 4;

    /// <summary>
    ///     The shortest key (in characters) for which a hyphen-segment suggestion is attempted; shorter keys
    ///     are too ambiguous to match a fragment of another key.
    /// </summary>
    private const int MinSegmentKeyLength = 3;

    /// <summary>
    ///     Checks that every key of a YAML configuration document is part of the configuration schema.
    /// </summary>
    /// <remarks>
    ///     An empty document, a document whose root is not a mapping, and a value whose shape does not match
    ///     the schema (for example <c>files: foo</c>) are not reported here: the deserializer that runs
    ///     afterwards reports them with its own type error. Only the first document of a stream is read,
    ///     as the deserializer does.
    /// </remarks>
    /// <param name="yamlText">The full text of the YAML configuration document.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yamlText"/> is null.</exception>
    /// <exception cref="YamlDotNet.Core.YamlException">
    ///     Thrown when the text is not valid YAML or repeats a key within one mapping; the exception carries
    ///     the position of the problem.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown for the first unknown key in document order. The message names the key, its path, its line
    ///     and column, and a suggestion when a known key is close.
    /// </exception>
    internal static void Validate(string yamlText)
    {
        // Validate input before parsing
        ArgumentNullException.ThrowIfNull(yamlText);

        // Parse the text into a node graph that keeps the position of every key
        using var reader = new StringReader(yamlText);
        var stream = new YamlStream();
        stream.Load(reader);

        // An empty or comment-only document has no node to check
        if (stream.Documents.Count == 0)
        {
            return;
        }

        // Walk the first document from its root against the top-level configuration type
        WalkNode(stream.Documents[0].RootNode, typeof(FileAssertConfigData), string.Empty);
    }

    /// <summary>
    ///     Suggests the known key that a mistyped key most likely stands for.
    /// </summary>
    /// <remarks>
    ///     Keys are compared ignoring case and reading <c>_</c> as <c>-</c>. Two tiers are tried in order.
    ///     Tier 1 picks the known key with the smallest edit distance to the whole key, accepted at one
    ///     edit for keys of up to four characters and at two edits for longer keys. Tier 2, tried only when
    ///     tier 1 found nothing and the key has at least three characters, picks the first known key that has
    ///     a hyphen-separated segment within one edit of the whole key, so <c>szie</c> finds <c>min-size</c>
    ///     through its segment <c>size</c>. A tie goes to the key declared first in <paramref name="known"/>.
    /// </remarks>
    /// <param name="key">The unknown key as written in the configuration file.</param>
    /// <param name="known">The known keys of the mapping, in declaration order.</param>
    /// <returns>The suggested known key, or null when no known key is close enough.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="key"/> or <paramref name="known"/> is null.
    /// </exception>
    internal static string? Suggest(string key, IReadOnlyList<string> known)
    {
        // Validate input before comparing
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(known);

        // Compare in one normal form so that case and underscore-for-hyphen slips are tolerated
        var normalized = key.ToLowerInvariant().Replace('_', '-');

        // Tier 1: the known key nearest to the whole key; OrderBy is stable, so ties keep declaration order
        var limit = normalized.Length <= ShortKeyLength ? 1 : 2;
        var wholeKey = known
            .Select(candidate => (Candidate: candidate, Distance: EditDistance(normalized, candidate)))
            .Where(match => match.Distance <= limit)
            .OrderBy(match => match.Distance)
            .Select(match => match.Candidate)
            .FirstOrDefault();
        if (wholeKey != null || normalized.Length < MinSegmentKeyLength)
        {
            return wholeKey;
        }

        // Tier 2: the first known key with a hyphen-separated segment that is one edit from the key
        return known.FirstOrDefault(candidate =>
            candidate.Contains('-')
            && candidate.Split('-').Any(segment => EditDistance(normalized, segment) <= 1));
    }

    /// <summary>
    ///     Computes the optimal string alignment distance between two strings.
    /// </summary>
    /// <remarks>
    ///     The distance counts insertions, deletions, substitutions, and the transposition of two adjacent
    ///     characters (the commonest typing slip) as one edit each. The comparison is case-sensitive; callers
    ///     normalize the case first.
    /// </remarks>
    /// <param name="first">The first string.</param>
    /// <param name="second">The second string.</param>
    /// <returns>The number of edits needed to turn <paramref name="first"/> into <paramref name="second"/>.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="first"/> or <paramref name="second"/> is null.
    /// </exception>
    internal static int EditDistance(string first, string second)
    {
        // Validate input before comparing
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        // distance[i, j] is the distance between the first i characters of one string and the first j of the other
        var distance = new int[first.Length + 1, second.Length + 1];

        // Turning a prefix into the empty string, or the reverse, costs one edit per character
        for (var i = 0; i <= first.Length; i++)
        {
            distance[i, 0] = i;
        }

        for (var j = 0; j <= second.Length; j++)
        {
            distance[0, j] = j;
        }

        // Fill the table with the cheapest of delete, insert, and substitute; add the adjacent transposition
        for (var i = 1; i <= first.Length; i++)
        {
            for (var j = 1; j <= second.Length; j++)
            {
                var substitution = first[i - 1] == second[j - 1] ? 0 : 1;
                distance[i, j] = Math.Min(
                    Math.Min(distance[i - 1, j] + 1, distance[i, j - 1] + 1),
                    distance[i - 1, j - 1] + substitution);

                if (i > 1 && j > 1 && first[i - 1] == second[j - 2] && first[i - 2] == second[j - 1])
                {
                    distance[i, j] = Math.Min(distance[i, j], distance[i - 2, j - 2] + 1);
                }
            }
        }

        return distance[first.Length, second.Length];
    }

    /// <summary>
    ///     Checks one YAML node and everything below it against the schema type that the node stands for.
    /// </summary>
    /// <remarks>
    ///     The recursion is driven by the node graph, so nesting such as a zip block inside a zip block is
    ///     followed to any depth. A node whose shape does not match its schema type (a scalar where a mapping
    ///     is expected, say) ends the descent without an error; the deserializer reports it.
    /// </remarks>
    /// <param name="node">The YAML node to check.</param>
    /// <param name="type">The type of the property that holds the node.</param>
    /// <param name="path">The path of the node from the document root; empty for the root.</param>
    /// <exception cref="InvalidOperationException">Thrown for the first unknown key found below the node.</exception>
    private static void WalkNode(YamlNode node, Type type, string path)
    {
        // A list of schema objects: check each item and number it in the path
        if (node is YamlSequenceNode sequence
            && type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(List<>))
        {
            var itemType = type.GetGenericArguments()[0];
            for (var index = 0; index < sequence.Children.Count; index++)
            {
                WalkNode(sequence.Children[index], itemType, $"{path}[{index}]");
            }

            return;
        }

        // A mapping that stands for a schema object: check its keys; anything else is not checked here
        if (node is YamlMappingNode mapping && IsSchemaType(type))
        {
            WalkMapping(mapping, type, path);
        }
    }

    /// <summary>
    ///     Checks the keys of one mapping against the properties of a schema type, then descends into the values.
    /// </summary>
    /// <param name="mapping">The mapping node to check.</param>
    /// <param name="type">The schema type that the mapping stands for.</param>
    /// <param name="path">The path of the mapping from the document root; empty for the root.</param>
    /// <exception cref="InvalidOperationException">Thrown for the first unknown key found in or below the mapping.</exception>
    private static void WalkMapping(YamlMappingNode mapping, Type type, string path)
    {
        // The schema of this mapping: key name to property type, in declaration order
        var properties = type.GetProperties()
            .OrderBy(property => property.MetadataToken)
            .Select(property => (Alias: property.GetCustomAttribute<YamlMemberAttribute>()?.Alias, property.PropertyType))
            .Where(property => property.Alias != null)
            .ToList();

        // Check the keys in document order so that the first unknown key in the file is the one reported
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            var key = (keyNode as YamlScalarNode)?.Value;
            var property = properties.FirstOrDefault(p => p.Alias == key);
            if (key == null || property.Alias == null)
            {
                throw UnknownKey(keyNode, key, properties.Select(p => p.Alias!).ToList(), path);
            }

            // Descend into the value with the type of the property that the key names
            var childPath = path.Length == 0 ? key : $"{path}.{key}";
            WalkNode(valueNode, property.PropertyType, childPath);
        }
    }

    /// <summary>
    ///     Determines whether a type is one of the schema classes that a mapping can stand for.
    /// </summary>
    /// <remarks>
    ///     The schema classes are the classes of the namespace that declares
    ///     <see cref="FileAssertConfigData"/>; <see cref="string"/> and the collection and value types
    ///     are not mappings.
    /// </remarks>
    /// <param name="type">The type to test.</param>
    /// <returns>True when the type is a schema class.</returns>
    private static bool IsSchemaType(Type type) =>
        type.IsClass
        && type != typeof(string)
        && type.Namespace == typeof(FileAssertConfigData).Namespace;

    /// <summary>
    ///     Builds the exception that reports an unknown key.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text, or null when the key is not a plain scalar.</param>
    /// <param name="known">The known keys of the mapping, in declaration order.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>An <see cref="InvalidOperationException"/> with the message shown to the user.</returns>
    private static InvalidOperationException UnknownKey(
        YamlNode keyNode, string? key, IReadOnlyList<string> known, string path)
    {
        // Name the key, where it is, and where it is written (full path, so it can be found in a long file)
        var shown = key ?? "<non-scalar key>";
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        var message = $"Unknown key '{shown}' {where} (line {keyNode.Start.Line}, column {keyNode.Start.Column})";

        // Add a suggestion when a known key is close
        var suggestion = key == null ? null : Suggest(key, known);
        if (suggestion != null)
        {
            message += $" - did you mean '{suggestion}'?";
        }

        return new InvalidOperationException(message);
    }
}
