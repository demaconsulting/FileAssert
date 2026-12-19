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
using DemaConsulting.FileAssert.Utilities;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;

namespace DemaConsulting.FileAssert.Configuration;

/// <summary>
///     Checks a YAML configuration document against the configuration schema and rejects unknown keys and
///     sections, keys, and list items that are written with nothing in them.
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
///         Only the first problem in document order is reported. The class holds no state and is
///         safe for concurrent use.
///     </para>
///     <para>
///         The node graph is also the only place where a section written with no value (<c>text:</c>), as
///         <c>[]</c>, or as <c>{}</c> can be told from a key that is absent, because the deserializer maps
///         both to null. Such a section would check nothing, so it is reported as an empty section; a
///         scalar key written with no value (<c>min-size:</c>) is reported as a key with no value; and a
///         null or <c>{}</c> item of a list of sections is reported as an empty item, as is a null item of
///         a list of plain strings such as <c>tags: [null]</c> (a null tag has no meaning and cannot be
///         matched by a filter). The <c>tests</c> and <c>files</c> lists are exempt, because the
///         configuration loader already reports an absent or empty one with its own message, and so is an
///         absent or empty list of plain strings (<c>tags:</c> and <c>tags: []</c>), which holds no check.
///     </para>
///     <para>
///         A quoted string with no usable text (<c>""</c>, <c>''</c>, or only blanks) is a value, not a null,
///         to the deserializer, but one that could never be meaningful for most keys, so the walk reports it
///         as an empty value (<c>Empty value for 'contains' in PATH (line L, column C)</c>) and a blank tag as
///         an empty item. The policy is declared per property with <see cref="BlankValueAttribute"/>: by
///         default an empty or whitespace-only string is rejected; for the text rule keys and the PDF
///         metadata <c>contains</c> and <c>matches</c> only the empty string is rejected, because a
///         whitespace-only text is something to look for; the PDF <c>password</c> accepts any string,
///         because an empty password is the empty user password. The modeling classes keep their own checks
///         as a backstop for objects that are built without a configuration file.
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
    ///     The longest unknown key (in characters) for which a suggestion is attempted, and the longest key text
    ///     echoed in a message.
    /// </summary>
    /// <remarks>
    ///     The longest known key is far shorter than this and a suggestion is at most two edits away, so no known key
    ///     can be close to a longer key. The cap also bounds the memory of the distance table, which grows with the
    ///     product of the two lengths, so a key of any length is handled in constant space.
    /// </remarks>
    internal const int MaxSuggestKeyLength = 64;

    /// <summary>
    ///     The explicit YAML tag that marks a scalar as null whatever its text (<c>!!null</c>).
    /// </summary>
    private const string NullTag = "tag:yaml.org,2002:null";

    /// <summary>
    ///     The plain spellings of null in YAML 1.2 core schema: no text, <c>~</c>, and three cases of <c>null</c>.
    /// </summary>
    private static readonly string[] NullSpellings = ["", "~", "null", "Null", "NULL"];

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
    ///     Thrown when the YAML parser gives up on the document, for example because it is nested beyond the
    ///     parser's depth limit (the message says so and carries the parser's reason); otherwise thrown for the
    ///     first problem in document order: an unknown key (the message names the key, its
    ///     path, its line and column, and a suggestion when a known key is close), an empty section, a key
    ///     with no value, an empty value (a string key whose value is blank), or an empty list item (a null
    ///     item, or a blank tag). Each message names the key or item, its path, and its line and column.
    /// </exception>
    internal static void Validate(string yamlText)
    {
        // Validate input before parsing
        ArgumentNullException.ThrowIfNull(yamlText);

        // Parse the text into a node graph that keeps the position of every key
        using var reader = new StringReader(yamlText);
        var stream = new YamlStream();
        try
        {
            SafeYamlLoader.Load(stream, reader);
        }
        catch (InvalidOperationException ex)
        {
            // The parser reports a document nested beyond its depth limit (and some malformed scalars) as an
            // InvalidOperationException; name the configuration so the one-line error makes sense on its own
            throw new InvalidOperationException(
                $"The configuration could not be read by the YAML parser (is it nested too deeply?): {ex.Message}", ex);
        }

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
    /// <returns>
    ///     The suggested known key, or null when no known key is close enough or the key is longer than
    ///     <see cref="MaxSuggestKeyLength"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="key"/> or <paramref name="known"/> is null.
    /// </exception>
    internal static string? Suggest(string key, IReadOnlyList<string> known)
    {
        // Validate input before comparing
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(known);

        // A key longer than any known key can be near none of them, so skip the comparison and its table
        if (key.Length > MaxSuggestKeyLength)
        {
            return null;
        }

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

                if (i > 1 && j > 1 && IsTransposition(first, second, i, j))
                {
                    distance[i, j] = Math.Min(distance[i, j], distance[i - 2, j - 2] + 1);
                }
            }
        }

        return distance[first.Length, second.Length];
    }

    /// <summary>
    ///     Determines whether the last two characters of two prefixes are the same two characters swapped.
    /// </summary>
    /// <param name="first">The first string.</param>
    /// <param name="second">The second string.</param>
    /// <param name="i">The length of the prefix of <paramref name="first"/>; at least 2.</param>
    /// <param name="j">The length of the prefix of <paramref name="second"/>; at least 2.</param>
    /// <returns>True when the two adjacent characters are transposed.</returns>
    private static bool IsTransposition(string first, string second, int i, int j)
    {
        var lastMatchesPenultimate = first[i - 1] == second[j - 2];
        var penultimateMatchesLast = first[i - 2] == second[j - 1];
        return lastMatchesPenultimate && penultimateMatchesLast;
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
    /// <exception cref="InvalidOperationException">Thrown for the first problem found below the node.</exception>
    private static void WalkNode(YamlNode node, Type type, string path)
    {
        // A list: check each item and number it in the path
        if (node is YamlSequenceNode sequence && IsList(type))
        {
            var itemType = type.GetGenericArguments()[0];
            for (var index = 0; index < sequence.Children.Count; index++)
            {
                // An item that is null (or {} in a list of schema objects) would check nothing or hold no value
                var item = sequence.Children[index];
                var itemPath = $"{path}[{index}]";
                if (IsEmptyItem(item, itemType))
                {
                    throw EmptyItem(item, itemPath, IsSchemaType(itemType));
                }

                WalkNode(item, itemType, itemPath);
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
    /// <exception cref="InvalidOperationException">Thrown for the first problem found in or below the mapping.</exception>
    private static void WalkMapping(YamlMappingNode mapping, Type type, string path)
    {
        // The schema of this mapping: key name to property type and blank-value policy, in declaration order
        var properties = type.GetProperties()
            .OrderBy(property => property.MetadataToken)
            .Select(property => (
                Alias: property.GetCustomAttribute<YamlMemberAttribute>()?.Alias,
                property.PropertyType,
                Policy: property.GetCustomAttribute<BlankValueAttribute>()?.Policy ?? BlankValuePolicy.Reject))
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

            // A section or key written with nothing in it would check nothing, so it is rejected here
            if (IsEmptyValue(valueNode, property.PropertyType))
            {
                throw IsSchemaType(property.PropertyType) || IsListOfSchemaType(property.PropertyType)
                    ? EmptySection(keyNode, key, path)
                    : NoValue(keyNode, key, path);
            }

            // A quoted string with no usable text is a value to the deserializer but not to the checks
            if (property.PropertyType == typeof(string) && IsBlankScalar(valueNode, property.Policy))
            {
                throw EmptyValue(keyNode, key, path);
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
    ///     Determines whether a type is a list whose items are schema classes.
    /// </summary>
    /// <param name="type">The type to test.</param>
    /// <returns>True when the type is a <see cref="List{T}"/> of a schema class.</returns>
    private static bool IsListOfSchemaType(Type type) =>
        IsList(type) && IsSchemaType(type.GetGenericArguments()[0]);

    /// <summary>
    ///     Determines whether a type is a <see cref="List{T}"/>.
    /// </summary>
    /// <param name="type">The type to test.</param>
    /// <returns>True when the type is a constructed <see cref="List{T}"/>.</returns>
    private static bool IsList(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);

    /// <summary>
    ///     Determines whether an item of a list holds nothing: a null scalar in any list, <c>{}</c> in a
    ///     list of schema objects, or a blank string in a list of plain strings.
    /// </summary>
    /// <remarks>
    ///     A null or blank item of a list of plain strings (such as a tag) has no meaning and no filter
    ///     can select it; code reading the list could not tell a null from a value.
    /// </remarks>
    /// <param name="item">The item node.</param>
    /// <param name="itemType">The item type of the list.</param>
    /// <returns>True when the item is empty and must be reported.</returns>
    private static bool IsEmptyItem(YamlNode item, Type itemType)
    {
        // A schema object is empty when it is null or has no entry
        if (IsSchemaType(itemType))
        {
            return IsNullScalar(item) || IsEmptyMapping(item);
        }

        // A plain value (a tag) is empty when it is null, or when it is a string with no usable text
        return IsNullScalar(item) || (itemType == typeof(string) && IsBlankScalar(item, BlankValuePolicy.Reject));
    }

    /// <summary>
    ///     Determines whether a node is a scalar whose text counts as blank under a policy.
    /// </summary>
    /// <remarks>
    ///     A null scalar has no text and is judged elsewhere, so it is not blank here; a node that is not a
    ///     scalar is a value of the wrong shape, which the deserializer reports.
    /// </remarks>
    /// <param name="node">The node to test.</param>
    /// <param name="policy">How a blank string is treated.</param>
    /// <returns>True when the node is a scalar string that the policy rejects as blank.</returns>
    private static bool IsBlankScalar(YamlNode node, BlankValuePolicy policy)
    {
        if (node is not YamlScalarNode { Value: { } text } scalar || IsNullScalar(scalar))
        {
            return false;
        }

        return policy switch
        {
            BlankValuePolicy.Reject => string.IsNullOrWhiteSpace(text),
            BlankValuePolicy.RejectEmptyOnly => text.Length == 0,
            _ => false
        };
    }

    /// <summary>
    ///     Determines whether a type is one of the two container lists, <c>tests</c> and <c>files</c>.
    /// </summary>
    /// <remarks>
    ///     The loader and the modeling classes already report an absent or empty container list with a
    ///     message of their own (<c>Configuration must specify at least one test</c>,
    ///     <c>Test '...' must specify at least one entry under 'files:'</c>), so the walk leaves it to them.
    /// </remarks>
    /// <param name="type">The type to test.</param>
    /// <returns>True when the type is a list of tests or a list of file entries.</returns>
    private static bool IsContainerList(Type type) =>
        type == typeof(List<FileAssertTestData>) || type == typeof(List<FileAssertFileData>);

    /// <summary>
    ///     Determines whether a node is a null scalar: a bare key (<c>key:</c>), <c>~</c>, or a plain
    ///     <c>null</c> in any of its YAML spellings, or a scalar explicitly tagged as null.
    /// </summary>
    /// <remarks>
    ///     A quoted scalar (<c>""</c>, <c>''</c>, <c>"null"</c>) is a string value, not a null, because
    ///     only plain scalars are resolved to null by YAML. YamlDotNet keeps the written text and the
    ///     style, so the test is made on those.
    /// </remarks>
    /// <param name="node">The node to test.</param>
    /// <returns>True when the node is a null scalar.</returns>
    private static bool IsNullScalar(YamlNode node) =>
        node is YamlScalarNode scalar && (HasNullTag(scalar) || IsPlainNullSpelling(scalar));

    /// <summary>
    ///     Determines whether a scalar carries the explicit <c>!!null</c> tag.
    /// </summary>
    /// <param name="scalar">The scalar to test.</param>
    /// <returns>True when the scalar is explicitly tagged as null.</returns>
    private static bool HasNullTag(YamlScalarNode scalar)
    {
        var tag = scalar.Tag;
        if (tag.IsEmpty || tag.IsNonSpecific)
        {
            return false;
        }

        return tag.Value == NullTag;
    }

    /// <summary>
    ///     Determines whether a plain (unquoted) scalar is written as no text or as a YAML spelling of null.
    /// </summary>
    /// <param name="scalar">The scalar to test.</param>
    /// <returns>True when the scalar is a plain null spelling.</returns>
    private static bool IsPlainNullSpelling(YamlScalarNode scalar)
    {
        if (scalar.Style != ScalarStyle.Plain)
        {
            return false;
        }

        return scalar.Value is null || NullSpellings.Contains(scalar.Value);
    }

    /// <summary>
    ///     Determines whether a node is a mapping with no entry (<c>{}</c>).
    /// </summary>
    /// <param name="node">The node to test.</param>
    /// <returns>True when the node is an empty mapping.</returns>
    private static bool IsEmptyMapping(YamlNode node) =>
        node is YamlMappingNode { Children.Count: 0 };

    /// <summary>
    ///     Determines whether the value written for a key is empty in a way that checks nothing.
    /// </summary>
    /// <remarks>
    ///     The rules by property type: a schema class is empty when it is null or <c>{}</c>; a list of schema
    ///     classes is empty when it is null or <c>[]</c>, except the container lists <c>tests</c> and
    ///     <c>files</c>, which keep their own messages; a list of strings is never reported when it is
    ///     absent, null, or <c>[]</c> (its items are checked by <see cref="WalkNode"/>); any other
    ///     (scalar) property is empty when it is null. A value whose shape does not fit its type is not
    ///     reported here; the deserializer reports it.
    /// </remarks>
    /// <param name="value">The value node of the key.</param>
    /// <param name="type">The type of the property that the key names.</param>
    /// <returns>True when the value is empty and must be reported.</returns>
    private static bool IsEmptyValue(YamlNode value, Type type)
    {
        // A schema object is empty when it is null or has no entry
        if (IsSchemaType(type))
        {
            return IsNullScalar(value) || IsEmptyMapping(value);
        }

        // A list of schema objects: null or [], except the container lists that have their own message
        if (IsListOfSchemaType(type))
        {
            return !IsContainerList(type) && (IsNullScalar(value) || value is YamlSequenceNode { Children.Count: 0 });
        }

        // A list of strings (the tags) is not a check; any other property is a scalar that needs a value
        return type != typeof(List<string>) && IsNullScalar(value);
    }

    /// <summary>
    ///     Builds the exception that reports a section written with nothing in it.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>An <see cref="InvalidOperationException"/> with the message shown to the user.</returns>
    private static InvalidOperationException EmptySection(YamlNode keyNode, string key, string path)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        return new InvalidOperationException(
            $"Empty section '{key}' {where} (line {keyNode.Start.Line}, column {keyNode.Start.Column})" +
            " - it would check nothing; add a check or remove it");
    }

    /// <summary>
    ///     Builds the exception that reports a scalar key written with no value.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>An <see cref="InvalidOperationException"/> with the message shown to the user.</returns>
    private static InvalidOperationException NoValue(YamlNode keyNode, string key, string path)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        return new InvalidOperationException(
            $"Key '{key}' {where} has no value (line {keyNode.Start.Line}, column {keyNode.Start.Column})" +
            " - give it a value or remove it");
    }

    /// <summary>
    ///     Builds the exception that reports a string key written with an empty or blank value.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>An <see cref="InvalidOperationException"/> with the message shown to the user.</returns>
    private static InvalidOperationException EmptyValue(YamlNode keyNode, string key, string path)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        return new InvalidOperationException(
            $"Empty value for '{key}' {where} (line {keyNode.Start.Line}, column {keyNode.Start.Column})" +
            " - give it a value or remove it");
    }

    /// <summary>
    ///     Builds the exception that reports a list item that is null or <c>{}</c>.
    /// </summary>
    /// <param name="itemNode">The item node, which carries the line and column.</param>
    /// <param name="itemPath">The path of the item from the document root, ending in its index.</param>
    /// <param name="isSchemaItem">True when the list holds schema objects (checks), false when it holds plain values.</param>
    /// <returns>An <see cref="InvalidOperationException"/> with the message shown to the user.</returns>
    private static InvalidOperationException EmptyItem(YamlNode itemNode, string itemPath, bool isSchemaItem)
    {
        var advice = isSchemaItem ? "add a check or remove it" : "give it a value or remove it";
        return new InvalidOperationException(
            $"Empty item in {itemPath} (line {itemNode.Start.Line}, column {itemNode.Start.Column}) - {advice}");
    }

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
        if (shown.Length > MaxSuggestKeyLength)
        {
            shown = shown[..MaxSuggestKeyLength] + "...";
        }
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
