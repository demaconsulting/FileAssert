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

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace DemaConsulting.FileAssert.Configuration;

/// <summary>
///     Checks a YAML configuration document against the configuration schema and rejects unknown keys and
///     sections, keys, and list items that are written with nothing in them.
/// </summary>
/// <remarks>
///     <para>
///         A misspelled optional key would otherwise be dropped silently and the check it names would never
///         run. The schema is not written a second time: it is derived by reflection from the
///         <see cref="JsonPropertyNameAttribute.Name"/> of every property of the data transfer objects in
///         <c>FileAssertData.cs</c>, so those classes stay the single source of truth.
///     </para>
///     <para>
///         Two independent passes feed one collector. The schema walk goes through the YAML node graph rather than a
///         deserialized object because only the node graph keeps the line and column of each key and the path to it,
///         which the error message reports. The tag scan (<c>TagScan</c>) goes through the parser events and looks at
///         every node of the document, whatever the schema says about it. Every problem is collected and reported in
///         document order (by line, then column), so one run shows all of them; the report lists the
///         first <see cref="MaxReportedErrors"/> and counts the rest (<c>... and N more</c>), and the message of
///         a finding is built only when it is among those listed, so a file with a huge number of problems
///         costs one counter increment for each of the rest. The findings travel as separate items of a
///         <see cref="ConfigurationFindingsException"/>, so a reporter prints one line for each. Text that the file
///         controls and a finding echoes (a key, a tag, a segment of a path) is escaped and bounded by
///         <see cref="MessageText"/>: a key written as <c>"a\nb"</c> is shown as <c>a\nb</c> and can neither start
///         a line of its own nor reorder the text with a bidirectional control. The value of an unknown key is not
///         checked against the schema, but the tag scan still covers it. The text is loaded by
///         <see cref="YamlLoader"/>, so both passes are bounded by its fixed nesting limit; a YAML syntax error is
///         thrown by the loader before the walk and is reported alone, because the parser cannot continue past it.
///         The class holds no state and is safe for concurrent use.
///     </para>
///     <para>
///         A node may carry a YAML tag only when it is one of the seven tags of the YAML 1.2 Core schema
///         (<c>!!null</c>, <c>!!bool</c>, <c>!!int</c>, <c>!!float</c>, <c>!!str</c>, <c>!!seq</c>, <c>!!map</c>)
///         and the tag must fit the node (<c>!!int abc</c> and <c>!!null x</c> are refused, so a tag never converts a
///         value); the parser accepts any other tag silently, so the tag scan rejects it with its position. The scan visits every
///         node once, so a tag is found in a subtree of a shape the schema does not expect (<c>tags: [[!custom x]]</c>),
///         below an unknown key, and in a mapping key of any kind, including a key that is a collection
///         (<c>? [!custom a]</c>); a tagged anchor is reported where it is defined and not again at its aliases. The
///         schema walk reports no tag finding of its own, so no tag is reported twice.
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
///         because an empty password is the empty user password. The optional <c>description</c> of a test
///         follows the default policy, so a blank one (<c>description: ""</c>) is reported as an empty value and
///         one with no value (<c>description:</c>) as a key with no value; on any block other than a test it is an
///         unknown key. The test <c>name</c> must also stay on one line: a name that holds a line break or another
///         control character (a block scalar or an escape such as <c>"a\nb"</c> can write one) is reported as
///         <c>Test name in tests[N] (line L, column C) must be a single line without control characters</c>, because
///         the name is echoed in the failure header and in the results. The modeling classes keep their own checks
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
    ///     The longest unknown key (in characters) for which a suggestion is attempted, and the longest key, tag, or
    ///     path segment text echoed in a message (after escaping).
    /// </summary>
    /// <remarks>
    ///     The longest known key is far shorter than this and a suggestion is at most two edits away, so no known key
    ///     can be close to a longer key. The cap also bounds the memory of the distance table, which grows with the
    ///     product of the two lengths, so a key of any length is handled in constant space.
    /// </remarks>
    internal const int MaxSuggestKeyLength = 64;

    /// <summary>
    ///     The most schema findings that a report lists; any further finding is only counted (<c>... and N more</c>).
    /// </summary>
    internal const int MaxReportedErrors = 20;

    /// <summary>
    ///     The advice appended to an unknown key for which no known key is close.
    /// </summary>
    private const string UnknownKeyHint = " - remove it or turn it into a comment";

    /// <summary>
    ///     The explicit YAML tag that marks a scalar as null whatever its text (<c>!!null</c>).
    /// </summary>
    private const string NullTag = "tag:yaml.org,2002:null";

    /// <summary>The tag of a boolean in the YAML 1.2 Core schema (<c>!!bool</c>).</summary>
    private const string BoolTag = "tag:yaml.org,2002:bool";

    /// <summary>The tag of an integer in the YAML 1.2 Core schema (<c>!!int</c>).</summary>
    private const string IntTag = "tag:yaml.org,2002:int";

    /// <summary>The tag of a float in the YAML 1.2 Core schema (<c>!!float</c>).</summary>
    private const string FloatTag = "tag:yaml.org,2002:float";

    /// <summary>The tag of a string in the YAML 1.2 Core schema (<c>!!str</c>).</summary>
    private const string StrTag = "tag:yaml.org,2002:str";

    /// <summary>The tag of a sequence in the YAML 1.2 Core schema (<c>!!seq</c>).</summary>
    private const string SeqTag = "tag:yaml.org,2002:seq";

    /// <summary>The tag of a mapping in the YAML 1.2 Core schema (<c>!!map</c>).</summary>
    private const string MapTag = "tag:yaml.org,2002:map";

    /// <summary>
    ///     The plain spellings of null in YAML 1.2 core schema: no text, <c>~</c>, and three cases of <c>null</c>.
    /// </summary>
    private static readonly string[] NullSpellings = ["", "~", "null", "Null", "NULL"];

    /// <summary>The Core schema spelling of an integer that a typed key reads: decimal digits with an optional sign.</summary>
    private static readonly Regex CoreDecimalInteger = new(@"^[-+]?[0-9]+\z", RegexOptions.CultureInvariant, RegexTimeout.Default);

    /// <summary>The six Core schema spellings of a boolean.</summary>
    private static readonly Regex CoreBoolean = new(
        @"^(true|True|TRUE|false|False|FALSE)\z", RegexOptions.CultureInvariant, RegexTimeout.Default);

    /// <summary>
    ///     Checks that every key of a YAML configuration document is part of the configuration schema.
    /// </summary>
    /// <remarks>
    ///     An empty document, a document whose root is not a mapping, and a value whose shape does not match
    ///     the schema (for example <c>files: foo</c>) are not reported here: the deserializer that runs
    ///     afterwards reports them with its own type error. The configuration must be a single YAML document.
    /// </remarks>
    /// <param name="yamlText">The full text of the YAML configuration document.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="yamlText"/> is null.</exception>
    /// <exception cref="YamlException">
    ///     Thrown when the text is not valid YAML, repeats a key within one mapping, holds more than one
    ///     document, is nested beyond <see cref="YamlLoader.MaxNestingDepth"/> levels, or expands aliases beyond
    ///     <see cref="YamlLoader.MaxAliasExpansion"/> nodes; the exception carries the position of the problem.
    /// </exception>
    /// <exception cref="ConfigurationFindingsException">
    ///     Thrown (it is an <see cref="InvalidOperationException"/>) when either pass finds any problem: an unknown tag (anywhere in the document), an
    ///     unknown key (the finding names the key, its path, its line and column, and a suggestion when a known key is
    ///     close, or else advice to remove it or turn it into a comment), an empty section, a key with no value, an
    ///     empty value (a string key whose value is blank), or an empty list item (a null item, or a blank tag). The
    ///     exception carries one item for each problem in document order, at most <see cref="MaxReportedErrors"/> of
    ///     them, and the count of the further problems (<c>... and N more</c>). Each item names the key or item, its
    ///     path, and its line and column; every text of the file that it echoes is escaped and bounded by
    ///     <see cref="MessageText"/>, so an item is always one line.
    /// </exception>
    internal static void Validate(string yamlText)
    {
        // Validate input before parsing
        ArgumentNullException.ThrowIfNull(yamlText);

        // Load the text into a node graph that keeps the position of every key; an empty or comment-only
        // document has no node to check
        var root = YamlLoader.Load(yamlText, singleDocument: true);
        if (root == null)
        {
            return;
        }

        // Scan every node of the document for unsupported tags first (so that, at one position, the tag is listed
        // before a finding of the schema walk), then walk the document from its root against the top-level
        // configuration type; both passes feed the one collector
        var findings = new FindingCollector();
        TagScan.Run(yamlText, findings);
        WalkNode(root, typeof(FileAssertConfigData), string.Empty, findings);

        // Report all findings at once
        findings.ThrowIfAny();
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
    /// <param name="findings">The collector that receives every problem found below the node.</param>
    private static void WalkNode(YamlElement node, Type type, string path, FindingCollector findings)
    {
        // A list: check each item and number it in the path
        if (node is YamlSequence sequence && IsList(type))
        {
            var itemType = type.GetGenericArguments()[0];
            for (var index = 0; index < sequence.Count; index++)
            {
                // An item that is null (or {} in a list of schema objects) would check nothing or hold no value
                var item = sequence[index];
                var itemPath = $"{path}[{index}]";
                if (IsEmptyItem(item, itemType))
                {
                    findings.Report(item, () => EmptyItem(item, itemPath, IsSchemaType(itemType)));
                    continue;
                }

                WalkNode(item, itemType, itemPath, findings);
            }

            return;
        }

        // A mapping that stands for a schema object: check its keys; anything else is not checked here
        if (node is YamlMapping mapping && IsSchemaType(type))
        {
            WalkMapping(mapping, type, path, findings);
        }
    }

    /// <summary>
    ///     Checks the keys of one mapping against the properties of a schema type, then descends into the values.
    /// </summary>
    /// <param name="mapping">The mapping node to check.</param>
    /// <param name="type">The schema type that the mapping stands for.</param>
    /// <param name="path">The path of the mapping from the document root; empty for the root.</param>
    /// <param name="findings">The collector that receives every problem found in or below the mapping.</param>
    private static void WalkMapping(YamlMapping mapping, Type type, string path, FindingCollector findings)
    {
        // The schema of this mapping: key name to property type and blank-value policy, in declaration order
        var properties = type.GetProperties()
            .OrderBy(property => property.MetadataToken)
            .Select(property => (
                Alias: property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name,
                property.PropertyType,
                Policy: property.GetCustomAttribute<BlankValueAttribute>()?.Policy ?? BlankValuePolicy.Reject,
                SingleLineSubject: property.GetCustomAttribute<SingleLineValueAttribute>()?.Subject))
            .Where(property => property.Alias != null)
            .ToList();
        var known = properties.Select(p => p.Alias!).ToList();

        // Check the keys in document order so that the findings are reported in the order of the file
        foreach (var (keyNode, valueNode) in mapping)
        {
            var key = (keyNode as YamlValue)?.Value;
            var property = properties.FirstOrDefault(p => p.Alias == key);
            if (key == null || property.Alias == null)
            {
                // The value of an unknown key has no schema, so it is not checked against one (its tags are found
                // by the independent tag scan)
                findings.Report(keyNode, () => UnknownKey(keyNode, key, known, path));
                continue;
            }

            var childPath = ChildPath(path, key);

            // A section or key written with nothing in it would check nothing, so it is reported here
            if (IsEmptyValue(valueNode, property.PropertyType))
            {
                var isSection = IsSchemaType(property.PropertyType) || IsListOfSchemaType(property.PropertyType);
                findings.Report(keyNode, () => isSection
                    ? EmptySection(keyNode, key, path)
                    : NoValue(keyNode, key, path));
                continue;
            }

            // A quoted string with no usable text is a value to the deserializer but not to the checks
            if (property.PropertyType == typeof(string) && IsBlankScalar(valueNode, property.Policy))
            {
                findings.Report(keyNode, () => EmptyValue(keyNode, key, path));
                continue;
            }

            // A value that must stay on one line (the test name) is rejected when it holds a line break or another
            // control character
            if (property.SingleLineSubject != null && HasLineBreakOrControl(valueNode))
            {
                var subject = property.SingleLineSubject;
                findings.Report(keyNode, () => NotSingleLine(keyNode, subject, path));
                continue;
            }

            // A number or a flag must be written plain and in the Core spelling; the deserializer would also take a
            // quoted value, a tagged value, and other spellings of a number (0x10, 1_000), which are not YAML 1.2
            if (valueNode is YamlValue typedScalar && TypedKindOf(property.PropertyType) is { } typedKind
                && !IsPlainTypedValue(typedScalar, typedKind))
            {
                findings.Report(valueNode, () => NotPlainTyped(valueNode, key, path, typedKind));
                continue;
            }

            // Descend into the value with the type of the property that the key names
            if (valueNode != null)
            {
                WalkNode(valueNode, property.PropertyType, childPath, findings);
            }
        }
    }

    /// <summary>
    ///     Builds the path of a child key from the path of its mapping.
    /// </summary>
    /// <param name="path">The path of the mapping; empty for the document root.</param>
    /// <param name="key">The key text as written in the file, or null when the key is not a plain scalar.</param>
    /// <returns>
    ///     The path of the child, with <c>&lt;non-scalar key&gt;</c> standing for a key without text. The key is the
    ///     text of the file, so the segment is made safe to echo by <see cref="Echo"/>; a path is therefore always one
    ///     line of printable text.
    /// </returns>
    private static string ChildPath(string path, string? key)
    {
        var segment = key == null ? "<non-scalar key>" : Echo(key);
        return path.Length == 0 ? segment : $"{path}.{segment}";
    }

    /// <summary>
    ///     Makes a text of the configuration file safe to echo in a finding: control and bidirectional characters are
    ///     escaped and a very long text is cut, so that a key, a tag, or a path segment can neither forge a line nor
    ///     flood the report.
    /// </summary>
    /// <param name="text">The text as written in the file.</param>
    /// <returns>
    ///     The text escaped by <see cref="MessageText.Sanitize"/> and bounded to <see cref="MaxSuggestKeyLength"/>
    ///     characters (followed by <c>...</c> when it was cut).
    /// </returns>
    private static string Echo(string text) => MessageText.Sanitize(text, MaxSuggestKeyLength);

    /// <summary>
    ///     Determines whether a node is a scalar whose text holds a line break or another control character.
    /// </summary>
    /// <remarks>
    ///     A control character is one of the Unicode category Cc (which includes carriage return, line feed, tab, and
    ///     next line); the line separator and the paragraph separator are line breaks as well. A node that is not a
    ///     scalar is a value of the wrong shape, which the deserializer reports.
    /// </remarks>
    /// <param name="node">The node to test.</param>
    /// <returns>True when the scalar text holds such a character.</returns>
    private static bool HasLineBreakOrControl(YamlElement? node) =>
        node is YamlValue { Value: { } text } && text.Any(IsLineBreakOrControl);

    /// <summary>
    ///     Determines whether a character is a control character or a Unicode line or paragraph separator.
    /// </summary>
    /// <param name="character">The character to test.</param>
    /// <returns>True when the character must not appear in a single-line value.</returns>
    internal static bool IsLineBreakOrControl(char character) =>
        char.IsControl(character)
        || char.GetUnicodeCategory(character) is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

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
    private static bool IsEmptyItem(YamlElement item, Type itemType)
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
    private static bool IsBlankScalar(YamlElement? node, BlankValuePolicy policy)
    {
        if (node is not YamlValue { Value: { } text } scalar || IsNullScalar(scalar))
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
    ///     only plain scalars are resolved to null by YAML. The node keeps the written text and the
    ///     style, so the test is made on those. A missing node (no node at all) is null as well.
    /// </remarks>
    /// <param name="node">The node to test.</param>
    /// <returns>True when the node is a null scalar.</returns>
    private static bool IsNullScalar(YamlElement? node) =>
        node == null || (node is YamlValue scalar && IsNullValue(scalar));

    /// <summary>
    ///     Determines whether a scalar is a null: explicitly tagged as null, or written as a plain null spelling.
    /// </summary>
    /// <param name="scalar">The scalar to test.</param>
    /// <returns>True when the scalar is a null.</returns>
    private static bool IsNullValue(YamlValue scalar) => HasNullTag(scalar) || IsPlainNullSpelling(scalar);

    /// <summary>
    ///     Determines whether a scalar carries the explicit <c>!!null</c> tag.
    /// </summary>
    /// <param name="scalar">The scalar to test.</param>
    /// <returns>True when the scalar is tagged as null and its text is a Core null spelling (<c>!!null x</c> is not null).</returns>
    private static bool HasNullTag(YamlValue scalar) =>
        scalar.Tag == NullTag && NullSpellings.Contains(scalar.Value ?? string.Empty);

    /// <summary>
    ///     Determines whether a plain (unquoted) scalar is written as no text or as a YAML spelling of null.
    /// </summary>
    /// <param name="scalar">The scalar to test.</param>
    /// <returns>True when the scalar is a plain null spelling.</returns>
    private static bool IsPlainNullSpelling(YamlValue scalar)
    {
        // An explicit !!str tag makes the text a string (!!str null is the text "null"); !!null is handled by HasNullTag
        if (scalar.Scalar.Style != ScalarStyle.Plain || scalar.Scalar.Tag == StrTag)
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
    private static bool IsEmptyMapping(YamlElement? node) =>
        node is YamlMapping { Count: 0 };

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
    private static bool IsEmptyValue(YamlElement? value, Type type)
    {
        // A schema object is empty when it is null or has no entry
        if (IsSchemaType(type))
        {
            return IsNullScalar(value) || IsEmptyMapping(value);
        }

        // A list of schema objects: null or [], except the container lists that have their own message
        if (IsListOfSchemaType(type))
        {
            return !IsContainerList(type) && (IsNullScalar(value) || value is YamlSequence { Count: 0 });
        }

        // A list of strings (the tags) is not a check; any other property is a scalar that needs a value
        return type != typeof(List<string>) && IsNullScalar(value);
    }

    /// <summary>
    ///     Builds the message that reports a section written with nothing in it.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>The message shown to the user.</returns>
    private static string EmptySection(YamlElement keyNode, string key, string path)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        var (line, column) = YamlLoader.PositionOf(keyNode);
        return
            $"Empty section '{key}' {where} (line {line}, column {column})" +
            " - it would check nothing; add a check or remove it";
    }

    /// <summary>
    ///     Builds the message that reports a scalar key written with no value.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>The message shown to the user.</returns>
    private static string NoValue(YamlElement keyNode, string key, string path)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        var (line, column) = YamlLoader.PositionOf(keyNode);
        return
            $"Key '{key}' {where} has no value (line {line}, column {column})" +
            " - give it a value or remove it";
    }

    /// <summary>
    ///     The kinds of typed scalar that the configuration reads: a whole number or a flag.
    /// </summary>
    private enum TypedKind
    {
        /// <summary>A whole number (<see cref="int"/> or <see cref="long"/>), a plain decimal integer.</summary>
        Integer,

        /// <summary>A flag (<see cref="bool"/>), one of the six Core spellings.</summary>
        Boolean
    }

    /// <summary>
    ///     Tells which typed scalar a property holds.
    /// </summary>
    /// <param name="type">The type of the property.</param>
    /// <returns>The kind for an integer or a boolean (nullable or not); null for any other type.</returns>
    private static TypedKind? TypedKindOf(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (underlying == typeof(int) || underlying == typeof(long))
        {
            return TypedKind.Integer;
        }

        return underlying == typeof(bool) ? TypedKind.Boolean : null;
    }

    /// <summary>
    ///     Determines whether a scalar of a typed property is written the way the YAML 1.2 Core schema reads it.
    /// </summary>
    /// <remarks>
    ///     The value must be plain (a quoted scalar is text, even when tagged), must carry no tag or only the matching
    ///     <c>!!int</c> or <c>!!bool</c> tag, and must be exactly a decimal integer with an optional sign, or one of
    ///     <c>true</c>, <c>True</c>, <c>TRUE</c>, <c>false</c>, <c>False</c>, <c>FALSE</c>. Nothing is parsed with
    ///     <c>TryParse</c>, so <c>yes</c>, <c>on</c>, <c>0x10</c>, <c>0o7</c>, <c>1_000</c>, and <c>1:30</c> are not read.
    /// </remarks>
    /// <param name="scalar">The scalar.</param>
    /// <param name="kind">The kind that the property holds.</param>
    /// <returns>True when the scalar is a Core value of that kind.</returns>
    private static bool IsPlainTypedValue(YamlValue scalar, TypedKind kind)
    {
        if (scalar.Scalar.Style != ScalarStyle.Plain)
        {
            return false;
        }

        var tag = scalar.Scalar.Tag;
        var text = scalar.Value ?? string.Empty;
        var (matchingTag, pattern) = kind == TypedKind.Integer ? (IntTag, CoreDecimalInteger) : (BoolTag, CoreBoolean);
        var tagFits = string.IsNullOrEmpty(tag) || tag == matchingTag;
        return tagFits && pattern.IsMatch(text);
    }

    /// <summary>
    ///     Builds the message that reports a number or a flag that is not written plain in the Core spelling.
    /// </summary>
    /// <param name="valueNode">The value node, which carries the line and column.</param>
    /// <param name="key">The key text.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <param name="kind">The kind that the key holds.</param>
    /// <returns>The message shown to the user.</returns>
    private static string NotPlainTyped(YamlElement valueNode, string key, string path, TypedKind kind)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        var (line, column) = YamlLoader.PositionOf(valueNode);
        var expected = kind == TypedKind.Integer
            ? "a plain decimal integer, such as 3"
            : "plain true or false";
        return $"Value of '{Echo(key)}' {where} (line {line}, column {column}) must be {expected}" +
               " - YAML 1.2 reads no quoted, tagged, or other spelling (such as yes, 0x10, or 1_000)";
    }

    /// <summary>
    ///     Builds the message that reports a scalar key written with an empty or blank value.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>The message shown to the user.</returns>
    private static string EmptyValue(YamlElement keyNode, string key, string path)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        var (line, column) = YamlLoader.PositionOf(keyNode);
        return
            $"Empty value for '{key}' {where} (line {line}, column {column})" +
            " - give it a value or remove it";
    }

    /// <summary>
    ///     Builds the message that reports a value that must be a single line but holds a line break or another
    ///     control character.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="subject">What the value is, as the message names it (for example <c>Test name</c>).</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>The message shown to the user.</returns>
    private static string NotSingleLine(YamlElement keyNode, string subject, string path)
    {
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        var (line, column) = YamlLoader.PositionOf(keyNode);
        return
            $"{subject} {where} (line {line}, column {column})" +
            " must be a single line without control characters";
    }

    /// <summary>
    ///     Builds the message that reports a list item that is null or <c>{}</c>.
    /// </summary>
    /// <param name="itemNode">The item node, which carries the line and column.</param>
    /// <param name="itemPath">The path of the item from the document root, ending in its index.</param>
    /// <param name="isSchemaItem">True when the list holds schema objects (checks), false when it holds plain values.</param>
    /// <returns>The message shown to the user.</returns>
    private static string EmptyItem(YamlElement itemNode, string itemPath, bool isSchemaItem)
    {
        var advice = isSchemaItem ? "add a check or remove it" : "give it a value or remove it";
        var (line, column) = YamlLoader.PositionOf(itemNode);
        return $"Empty item in {itemPath} (line {line}, column {column}) - {advice}";
    }

    /// <summary>
    ///     Builds the message that reports an unknown key.
    /// </summary>
    /// <param name="keyNode">The key node, which carries the line and column.</param>
    /// <param name="key">The key text, or null when the key is not a plain scalar.</param>
    /// <param name="known">The known keys of the mapping, in declaration order.</param>
    /// <param name="path">The path of the mapping that holds the key; empty for the document root.</param>
    /// <returns>
    ///     The message shown to the user: it ends with a suggestion when a known key is close, or else with advice
    ///     to remove the key or turn it into a comment.
    /// </returns>
    private static string UnknownKey(
        YamlElement keyNode, string? key, IReadOnlyList<string> known, string path)
    {
        // Name the key, where it is, and where it is written (full path, so it can be found in a long file)
        var shown = key == null ? "<non-scalar key>" : Echo(key);
        var where = path.Length == 0 ? "at the top level" : $"in {path}";
        var (line, column) = YamlLoader.PositionOf(keyNode);
        var message = $"Unknown key '{shown}' {where} (line {line}, column {column})";

        // Suggest the known key that is close, or else tell the user what to do with the key
        var suggestion = key == null ? null : Suggest(key, known);
        return suggestion != null
            ? message + $" - did you mean '{MessageText.Escape(suggestion)}'?"
            : message + UnknownKeyHint;
    }

    /// <summary>
    ///     Scans every node of a YAML document for tags that are not of the YAML 1.2 Core schema, independently of the
    ///     configuration schema.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The scan reads the parser events of the document, one for each node as it is written: every mapping,
    ///         sequence, and scalar, every mapping key at any depth (a key that is itself a collection included), and
    ///         the node under an unknown key or of a shape that the schema does not expect. An alias is an event of
    ///         its own that carries no tag, so a tagged anchor is reported once, where it is defined, however
    ///         often an alias repeats it. The scan has no knowledge of the schema, so the schema walk has no tag
    ///         logic and no tag can be missed or reported twice because of the shape of the document.
    ///     </para>
    ///     <para>
    ///         The scan is iterative, so it has no recursion to bound: it keeps one small frame for each open
    ///         collection, and the parser itself refuses a document nested beyond <see cref="YamlLoader.MaxNestingDepth"/>
    ///         levels, the same limit that <see cref="YamlLoader"/> applies before the schema walk. Each finding goes
    ///         straight to the capped <see cref="FindingCollector"/>, so memory stays bounded for any number of tags,
    ///         and the path of a node is built only for a node that carries an unsupported tag or opens a collection.
    ///     </para>
    /// </remarks>
    private sealed class TagScan(FindingCollector findings)
    {
        /// <summary>
        ///     The seven tags of the YAML 1.2 Core schema, the only tags that a configuration may use.
        /// </summary>
        private static readonly string[] CoreTags = [NullTag, BoolTag, IntTag, FloatTag, StrTag, SeqTag, MapTag];

        /// <summary>The text of a null in the Core schema (section 10.3.2): empty, <c>~</c>, or three cases of <c>null</c>.</summary>
        private static readonly Regex CoreNullPattern = new(@"^(|~|null|Null|NULL)\z", RegexOptions.CultureInvariant, RegexTimeout.Default);

        /// <summary>The text of an integer in the Core schema: decimal, <c>0o</c> octal, or <c>0x</c> hexadecimal.</summary>
        private static readonly Regex CoreIntPattern = new(
            @"^([-+]?[0-9]+|0o[0-7]+|0x[0-9a-fA-F]+)\z", RegexOptions.CultureInvariant, RegexTimeout.Default);

        /// <summary>The text of a float in the Core schema, including infinity and not-a-number.</summary>
        private static readonly Regex CoreFloatPattern = new(
            @"^([-+]?(\.[0-9]+|[0-9]+(\.[0-9]*)?)([eE][-+]?[0-9]+)?|[-+]?\.(inf|Inf|INF)|\.(nan|NaN|NAN))\z",
            RegexOptions.CultureInvariant, RegexTimeout.Default);

        /// <summary>
        ///     The collections that are open at the current event, innermost on top.
        /// </summary>
        private readonly Stack<Frame> _frames = new();

        /// <summary>
        ///     The scalar text of every anchor of the document so far (null for an anchored collection), which is the
        ///     text of the key that an alias of the anchor stands for.
        /// </summary>
        private readonly Dictionary<string, string?> _anchors = new(StringComparer.Ordinal);

        /// <summary>
        ///     Scans a document that the loader has already accepted and reports each unsupported tag.
        /// </summary>
        /// <param name="yamlText">The YAML text, which is valid and holds one document.</param>
        /// <param name="findings">The collector that receives one finding for each unsupported tag.</param>
        internal static void Run(string yamlText, FindingCollector findings)
        {
            var scan = new TagScan(findings);
            using var reader = new StringReader(yamlText);
            var parser = Parser.CreateParser(reader, YamlLoader.MaxNestingDepth);
            while (parser.MoveNext())
            {
                scan.Read(parser.Current);
            }
        }

        /// <summary>
        ///     Reads one event of the document.
        /// </summary>
        /// <param name="current">The event.</param>
        private void Read(ParsingEvent? current)
        {
            switch (current)
            {
                case DocumentStart:
                    _anchors.Clear();
                    _frames.Clear();
                    break;

                case Scalar scalar:
                    Visit(scalar, scalar.Tag, scalar.Value, scalar.Anchor, isCollection: false);
                    break;

                case AnchorAlias alias:
                    Visit(alias, null, _anchors.GetValueOrDefault(alias.Value), null, isCollection: false);
                    break;

                case MappingStart mapping:
                    _frames.Push(new Frame(true, Visit(mapping, mapping.Tag, null, mapping.Anchor, isCollection: true)));
                    break;

                case SequenceStart sequence:
                    _frames.Push(new Frame(false, Visit(sequence, sequence.Tag, null, sequence.Anchor, isCollection: true)));
                    break;

                case MappingEnd or SequenceEnd:
                    _frames.TryPop(out _);
                    break;
            }
        }

        /// <summary>
        ///     Visits one node: records its anchor, advances its parent, and reports its tag when it is unsupported.
        /// </summary>
        /// <param name="node">The event of the node, which carries its position.</param>
        /// <param name="tag">The tag as the parser resolved it; null or empty when the node is untagged.</param>
        /// <param name="text">The scalar text of the node, or of the scalar that an alias stands for; otherwise null.</param>
        /// <param name="anchor">The anchor that the node defines, or null.</param>
        /// <param name="isCollection">True for the start of a mapping or a sequence.</param>
        /// <returns>The path that the children of the node are under; meaningful for a collection only.</returns>
        private string Visit(ParsingEvent node, string? tag, string? text, string? anchor, bool isCollection)
        {
            // An alias of this anchor stands for its scalar text when it is a mapping key
            if (!string.IsNullOrEmpty(anchor))
            {
                _anchors[anchor] = isCollection ? null : text;
            }

            // Place the node under its parent; the path is only needed for a collection or a reported tag
            var unsupportedTag = IsUnsupportedTag(tag) ? tag : null;
            var mismatchedTag = unsupportedTag == null && !string.IsNullOrEmpty(tag) && !TagFits(tag, node, text)
                ? tag
                : null;
            var reportedTag = unsupportedTag ?? mismatchedTag;
            _frames.TryPeek(out var parent);
            var (named, children) = Place(parent, text, isCollection, isCollection || reportedTag != null);
            if (reportedTag != null)
            {
                // Copy into a non-nullable local so that the report below captures a tag that cannot be null
                string shownTag = reportedTag;
                var isMismatch = mismatchedTag != null;
                var (line, column) = (node.Start.Line + 1, node.Start.Column + 1);
                findings.Report(
                    line,
                    column,
                    () => isMismatch
                        ? DescribeMismatch(line, column, shownTag, named)
                        : Describe(line, column, shownTag, named));
            }

            return children;
        }

        /// <summary>
        ///     Places a node under its parent collection and advances the parent to its next node.
        /// </summary>
        /// <param name="parent">The innermost open collection, or null for the root.</param>
        /// <param name="text">The scalar text of the node, or null when it is not a scalar.</param>
        /// <param name="isCollection">True when the node is a mapping or a sequence.</param>
        /// <param name="needsPath">True when a path is wanted; otherwise the paths are empty.</param>
        /// <returns>
        ///     The path that a message names the node by (a key is named by its mapping, a value by its key, an item
        ///     by its index), and the path that the children of the node are under (a collection used as a key has
        ///     the segment <c>&lt;non-scalar key&gt;</c>).
        /// </returns>
        private static (string Named, string Children) Place(Frame? parent, string? text, bool isCollection, bool needsPath)
        {
            // The root of the document
            if (parent == null)
            {
                return (string.Empty, string.Empty);
            }

            // An item of a sequence
            if (!parent.IsMapping)
            {
                var item = needsPath ? $"{parent.Location}[{parent.ItemCount}]" : string.Empty;
                parent.ItemCount++;
                return (item, item);
            }

            // The nodes of a mapping alternate between key and value; a key is named by its mapping
            if (parent.NextIsKey)
            {
                parent.NextIsKey = false;
                parent.KeyText = isCollection ? null : text;
                return (parent.Location, needsPath ? ChildPath(parent.Location, null) : string.Empty);
            }

            // The value of the key just read
            parent.NextIsKey = true;
            var value = needsPath ? ChildPath(parent.Location, parent.KeyText) : string.Empty;
            return (value, value);
        }

        /// <summary>
        ///     Determines whether a tag is present and is not a tag of the YAML 1.2 Core schema.
        /// </summary>
        /// <remarks>
        ///     The parser accepts every other tag silently and the deserializer ignores it; a tag that FileAssert
        ///     does not understand is a sign that the file was written for another reader.
        /// </remarks>
        /// <param name="tag">The tag as the parser resolved it; null or empty when the node is untagged.</param>
        /// <returns>True when the tag must be rejected.</returns>
        private static bool IsUnsupportedTag([NotNullWhen(true)] string? tag) =>
            !string.IsNullOrEmpty(tag) && !CoreTags.Contains(tag);

        /// <summary>
        ///     Determines whether a Core tag fits the node that carries it, so that a tag never converts a value.
        /// </summary>
        /// <remarks>
        ///     <c>!!null</c>, <c>!!bool</c>, <c>!!int</c>, and <c>!!float</c> fit only a scalar whose text is of that
        ///     type in the YAML 1.2 Core schema (section 10.3.2), <c>!!str</c> fits any scalar, <c>!!seq</c> fits only
        ///     a sequence, and <c>!!map</c> fits only a mapping.
        /// </remarks>
        /// <param name="tag">The resolved Core tag.</param>
        /// <param name="node">The event of the node that carries the tag.</param>
        /// <param name="text">The scalar text of the node; null when it is not a scalar.</param>
        /// <returns>True when the tag fits the node.</returns>
        private static bool TagFits(string tag, ParsingEvent node, string? text) => node switch
        {
            MappingStart => tag == MapTag,
            SequenceStart => tag == SeqTag,
            _ => tag switch
            {
                NullTag => CoreNullPattern.IsMatch(text ?? string.Empty),
                BoolTag => CoreBoolean.IsMatch(text ?? string.Empty),
                IntTag => CoreIntPattern.IsMatch(text ?? string.Empty),
                FloatTag => CoreFloatPattern.IsMatch(text ?? string.Empty),
                StrTag => true,
                _ => false
            }
        };

        /// <summary>
        ///     Builds the message that reports a Core tag that does not match the value it is written on.
        /// </summary>
        /// <param name="line">The line of the tagged node, counting from one.</param>
        /// <param name="column">The column of the tagged node, counting from one.</param>
        /// <param name="tag">The tag as the parser resolved it.</param>
        /// <param name="path">The path of the node from the document root; empty for the root.</param>
        /// <returns>The message shown to the user.</returns>
        private static string DescribeMismatch(int line, int column, string tag, string path)
        {
            var where = path.Length == 0 ? "at the top level" : $"in {path}";
            return $"The tag '{Echo(tag)}' {where} (line {line}, column {column}) does not match the value" +
                   " - a tag never converts a value; remove the tag or write a value of that type";
        }

        /// <summary>
        ///     Builds the message that reports a tag that is not a tag of the YAML 1.2 Core schema.
        /// </summary>
        /// <param name="line">The line of the tagged node, counting from one.</param>
        /// <param name="column">The column of the tagged node, counting from one.</param>
        /// <param name="tag">The tag as the parser resolved it.</param>
        /// <param name="path">The path of the node from the document root; empty for the root.</param>
        /// <returns>The message shown to the user.</returns>
        private static string Describe(int line, int column, string tag, string path)
        {
            // Name the tag (escaped and capped, so it can neither forge a line nor flood the message) and where it is written
            var where = path.Length == 0 ? "at the top level" : $"in {path}";
            return $"Unknown tag '{Echo(tag)}' {where} (line {line}, column {column}) - remove the tag";
        }

        /// <summary>
        ///     The state of one open collection.
        /// </summary>
        /// <param name="isMapping">True for a mapping; false for a sequence.</param>
        /// <param name="location">The path of the collection from the document root.</param>
        private sealed class Frame(bool isMapping, string location)
        {
            /// <summary>Gets a value indicating whether the collection is a mapping.</summary>
            public bool IsMapping { get; } = isMapping;

            /// <summary>Gets the path of the collection from the document root.</summary>
            public string Location { get; } = location;

            /// <summary>Gets or sets a value indicating whether the next node of a mapping is a key.</summary>
            public bool NextIsKey { get; set; } = true;

            /// <summary>Gets or sets the number of items of a sequence read so far.</summary>
            public int ItemCount { get; set; }

            /// <summary>Gets or sets the text of the key just read, or null when it is not a scalar.</summary>
            public string? KeyText { get; set; }
        }
    }

    /// <summary>
    ///     Collects the findings of one schema walk and reports them as a single error.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The report lists the findings in document order, by line and then column, whatever the order in
    ///         which the walk found them (the tag of a value is found before the empty-section problem of its key,
    ///         for example); findings at the same position keep the order in which they were found.
    ///     </para>
    ///     <para>
    ///         Only the <see cref="MaxReportedErrors"/> first findings of the document are kept, each as its position and
    ///         a delegate that builds its message, and a message is built only when the report is thrown; every
    ///         other finding is only counted. The memory and the cost of a file with a huge number of problems
    ///         therefore stay small.
    ///     </para>
    /// </remarks>
    private sealed class FindingCollector
    {
        /// <summary>
        ///     The findings that are listed in the report, in document order.
        /// </summary>
        private readonly List<Finding> _kept = [];

        /// <summary>
        ///     The number of findings reported so far, listed or not.
        /// </summary>
        private int _total;

        /// <summary>
        ///     Records one finding.
        /// </summary>
        /// <param name="at">The node whose position places the finding in the document.</param>
        /// <param name="describe">Builds the message; called only for a finding that the report lists.</param>
        public void Report(YamlElement at, Func<string> describe)
        {
            var (line, column) = YamlLoader.PositionOf(at);
            Report(line, column, describe);
        }

        /// <summary>
        ///     Records one finding at a position.
        /// </summary>
        /// <param name="line">The line of the finding, counting from one.</param>
        /// <param name="column">The column of the finding, counting from one.</param>
        /// <param name="describe">Builds the message; called only for a finding that the report lists.</param>
        public void Report(int line, int column, Func<string> describe)
        {
            _total++;

            // Find where the finding belongs among those kept: after every finding that is not later than it
            var index = _kept.Count;
            while (index > 0 && (line, column).CompareTo((_kept[index - 1].Line, _kept[index - 1].Column)) < 0)
            {
                index--;
            }

            // A finding that falls beyond the last listed place is only counted
            if (index >= MaxReportedErrors)
            {
                return;
            }

            // Keep it, and drop the finding that it pushes out of the listed places
            _kept.Insert(index, new Finding(line, column, describe));
            if (_kept.Count > MaxReportedErrors)
            {
                _kept.RemoveAt(MaxReportedErrors);
            }
        }

        /// <summary>
        ///     Throws one <see cref="ConfigurationFindingsException"/> that carries the findings, if there are any.
        /// </summary>
        /// <exception cref="ConfigurationFindingsException">
        ///     Thrown when at least one finding was reported; it carries each listed finding as one item and the number of
        ///     findings that were only counted (more than <see cref="MaxReportedErrors"/>).
        /// </exception>
        public void ThrowIfAny()
        {
            if (_total == 0)
            {
                return;
            }

            // Build the messages of the listed findings only; the rest are carried as a count
            var findings = _kept.Select(finding => finding.Describe()).ToList();
            throw new ConfigurationFindingsException(findings, _total - _kept.Count);
        }

        /// <summary>
        ///     One kept finding: where it is and how to describe it.
        /// </summary>
        /// <param name="Line">The line of the finding, counting from one.</param>
        /// <param name="Column">The column of the finding, counting from one.</param>
        /// <param name="Describe">Builds the message of the finding.</param>
        private readonly record struct Finding(int Line, int Column, Func<string> Describe);
    }
}

/// <summary>
///     The error of a configuration that breaks the schema: it carries every finding as a separate item, so that a
///     reporter prints exactly one line for each, whatever text the configuration file contained.
/// </summary>
/// <remarks>
///     <para>
///         The exception derives from <see cref="InvalidOperationException"/>, so a caller that handles the schema
///         error as an invalid operation keeps working; <see cref="Exception.Message"/> joins the lines with
///         <see cref="Environment.NewLine"/> for such a consumer. A consumer that reports line by line (the command
///         line) reads <see cref="Lines"/> instead of splitting the message, because only the items are known to be
///         whole findings: the text of the file that a finding echoes is escaped (see <see cref="MessageText"/>) and
///         can never contain a line break of its own.
///     </para>
///     <para>
///         The items are escaped again by the constructor, which is a no-op for the text that the schema walk
///         builds (the escape is idempotent) and makes the one-line invariant hold for any caller. The exception is
///         immutable and holds at most <see cref="FileAssertConfigSchema.MaxReportedErrors"/> items.
///     </para>
/// </remarks>
internal sealed class ConfigurationFindingsException : InvalidOperationException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ConfigurationFindingsException"/> class.
    /// </summary>
    /// <param name="findings">The listed findings, in document order; each becomes one item.</param>
    /// <param name="omittedCount">The number of further findings that were counted but not listed; not negative.</param>
    /// <exception cref="ArgumentNullException"><paramref name="findings"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="omittedCount"/> is negative.</exception>
    internal ConfigurationFindingsException(IReadOnlyList<string> findings, int omittedCount)
        : base(Join(findings, omittedCount))
    {
        // The base constructor has validated both arguments; keep the escaped items and the count
        Findings = findings.Select(MessageText.Escape).ToList().AsReadOnly();
        OmittedCount = omittedCount;
    }

    /// <summary>
    ///     Gets the listed findings, in document order, each one line without control characters.
    /// </summary>
    internal IReadOnlyList<string> Findings { get; }

    /// <summary>
    ///     Gets the number of further findings that were counted but not listed.
    /// </summary>
    internal int OmittedCount { get; }

    /// <summary>
    ///     Gets every line of the report: the listed findings, followed by <c>... and N more</c> when some were not listed.
    /// </summary>
    internal IReadOnlyList<string> Lines => LinesOf(Findings, OmittedCount);

    /// <summary>
    ///     Builds the message of the exception: the lines joined by <see cref="Environment.NewLine"/>.
    /// </summary>
    /// <param name="findings">The listed findings.</param>
    /// <param name="omittedCount">The number of findings that are not listed.</param>
    /// <returns>The joined lines.</returns>
    private static string Join(IReadOnlyList<string> findings, int omittedCount)
    {
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentOutOfRangeException.ThrowIfNegative(omittedCount);
        return string.Join(Environment.NewLine, LinesOf(findings.Select(MessageText.Escape).ToList(), omittedCount));
    }

    /// <summary>
    ///     Appends the <c>... and N more</c> line to the findings when some were not listed.
    /// </summary>
    /// <param name="findings">The listed findings.</param>
    /// <param name="omittedCount">The number of findings that are not listed.</param>
    /// <returns>The report lines.</returns>
    private static List<string> LinesOf(IReadOnlyList<string> findings, int omittedCount)
    {
        var lines = findings.ToList();
        if (omittedCount > 0)
        {
            lines.Add($"... and {omittedCount} more");
        }

        return lines;
    }
}
