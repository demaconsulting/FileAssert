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
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     Loads YAML text into the SharpYaml node tree through bounded APIs only, as an ordinary parse error for every
///     construct that cannot be loaded safely.
/// </summary>
/// <remarks>
///     <para>
///         The rule of this unit is that untrusted YAML is loaded only with
///         <c>YamlSerializer.Deserialize&lt;YamlElement&gt;</c> and the explicit <see cref="CreateOptions"/>: a
///         nesting limit of <see cref="MaxNestingDepth"/> levels (a deeper document would overflow the stack, which
///         ends the process and cannot be caught) and an alias expansion limit of <see cref="MaxAliasExpansion"/>
///         nodes (an alias bomb). The unbounded model loader of SharpYaml (<c>YamlStream.Load</c>) has no alias
///         expansion limit and is never used. The limits are fixed constants, not the defaults of the library, so
///         the limit is stated here and survives a change of those defaults.
///     </para>
///     <para>
///         The text is parsed as a string, never as a <see cref="Stream"/>: the stream overloads of SharpYaml decode
///         strictly and throw for an undecodable byte, while callers of this unit decode the bytes themselves
///         (an invalid byte becomes U+FFFD) before they get here.
///     </para>
///     <para>
///         The deserializer reads only the first document and ignores the rest, so the whole stream is parsed to
///         events first (the same nesting limit applies, and no tree is built): a syntax error anywhere fails the
///         load, and a second document is counted so that a caller can refuse it. The node tree accepts a mapping
///         with a repeated key and throws for every keyed lookup of such a mapping, so a duplicate key is refused
///         here, without recursion, and callers read mappings by enumeration only.
///     </para>
///     <para>
///         A node produced from an alias keeps the position of the anchor it copies, not the position of the alias.
///     </para>
/// </remarks>
internal static class YamlLoader
{
    /// <summary>
    ///     The fixed nesting limit, in levels of mappings and sequences.
    /// </summary>
    /// <remarks>
    ///     Raising it overflows the stack of the process for a hostile document of a few thousand levels.
    /// </remarks>
    internal const int MaxNestingDepth = 64;

    /// <summary>
    ///     The fixed limit on the number of nodes that the aliases of a document may expand to.
    /// </summary>
    internal const int MaxAliasExpansion = 100_000;

    /// <summary>
    ///     The longest key or alias text (in characters) that a message echoes.
    /// </summary>
    internal const int MaxKeyEchoLength = 64;

    /// <summary>
    ///     Creates the serializer options that every load uses: the YAML 1.2 Core schema and the fixed limits.
    /// </summary>
    /// <remarks>
    ///     A new instance is returned on every call. The options are init-only, so the one setting that callers
    ///     differ in, the handling of a key that maps to no member, is a parameter.
    /// </remarks>
    /// <param name="unmappedMembers">How a key that maps to no member of the target type is handled.</param>
    /// <returns>A new <see cref="YamlSerializerOptions"/> with the fixed limits.</returns>
    internal static YamlSerializerOptions CreateOptions(
        JsonUnmappedMemberHandling unmappedMembers = JsonUnmappedMemberHandling.Skip) =>
        new()
        {
            MaxDepth = MaxNestingDepth,
            MaxAliasExpansion = MaxAliasExpansion,
            Schema = YamlSchemaKind.Core,
            UnmappedMemberHandling = unmappedMembers
        };

    /// <summary>
    ///     Loads the first document of the text.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <param name="singleDocument">True to refuse a stream of more than one document.</param>
    /// <returns>
    ///     The root node of the first document, or null for an empty or comment-only stream. A document that holds
    ///     only a marker (<c>---</c>) is an empty scalar.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="YamlException">
    ///     Thrown when the text is not valid YAML, is nested beyond <see cref="MaxNestingDepth"/> levels, expands
    ///     aliases beyond <see cref="MaxAliasExpansion"/> nodes, repeats a key within one mapping, or (when
    ///     <paramref name="singleDocument"/> is true) holds more than one document; the exception carries the
    ///     position of the problem.
    /// </exception>
    internal static YamlElement? Load(string text, bool singleDocument)
    {
        // Validate input before parsing
        ArgumentNullException.ThrowIfNull(text);

        // Parse the whole stream to events: a syntax error in any document fails the load
        CheckEvents(text, singleDocument);

        // Build the tree of the first document with the bounded deserializer
        var root = YamlSerializer.Deserialize<YamlElement>(text, CreateOptions());

        // The tree accepts a repeated key and cannot be searched when one exists, so refuse it here
        if (root != null)
        {
            CheckDuplicateKeys(root);
        }

        return root;
    }

    /// <summary>
    ///     Describes a YAML failure for a message shown to the user: the reason, then the position.
    /// </summary>
    /// <remarks>
    ///     The <see cref="Exception.Message"/> of a SharpYaml failure starts with its own zero-based position, so the
    ///     message uses the <see cref="YamlException.Reason"/> and adds the one-based line and column of
    ///     <see cref="YamlException.Start"/>. An exception that has no reason is described by its message alone.
    /// </remarks>
    /// <param name="exception">The failure.</param>
    /// <returns>The reason followed by <c>(line L, column C)</c>, or the message when there is no reason.</returns>
    internal static string Describe(YamlException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return string.IsNullOrEmpty(exception.Reason)
            ? exception.Message
            : $"{exception.Reason} (line {exception.Start.Line + 1}, column {exception.Start.Column + 1})";
    }

    /// <summary>
    ///     Gets the position where a node starts, as the user reads it.
    /// </summary>
    /// <remarks>
    ///     SharpYaml counts lines and columns from zero; the position returned here counts from one, as the
    ///     messages of FileAssert do.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <returns>The line and column, both counting from one; (1, 1) for a node of an unknown kind.</returns>
    internal static (int Line, int Column) PositionOf(YamlElement node)
    {
        var start = StartOf(node);
        return (start.Line + 1, start.Column + 1);
    }

    /// <summary>
    ///     Gets the position where a node starts, as SharpYaml counts it (from zero).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The start mark; the default mark for a node of an unknown kind.</returns>
    private static Mark StartOf(YamlElement node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return node switch
        {
            YamlValue value => value.Scalar.Start,
            YamlMapping mapping => mapping.MappingStart.Start,
            YamlSequence sequence => sequence.SequenceStart.Start,
            _ => default
        };
    }

    /// <summary>
    ///     Parses the whole text to events, counting the documents and checking that every alias names an anchor that
    ///     its document defined earlier.
    /// </summary>
    /// <remarks>
    ///     The deserializer checks the aliases of the first document only, so this pass checks the aliases of every
    ///     document (anchors belong to one document), which keeps a defect in a later document a failure of the load.
    /// </remarks>
    /// <param name="text">The YAML text.</param>
    /// <param name="singleDocument">True to refuse a second document.</param>
    private static void CheckEvents(string text, bool singleDocument)
    {
        using var reader = new StringReader(text);
        var parser = Parser.CreateParser(reader, MaxNestingDepth);
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        var documents = 0;
        while (parser.MoveNext())
        {
            switch (parser.Current)
            {
                case DocumentStart start:
                    anchors.Clear();
                    if (++documents > 1 && singleDocument)
                    {
                        throw new YamlException(
                            start.Start, start.End, "The configuration holds more than one YAML document");
                    }

                    break;

                case NodeEvent { Anchor: { Length: > 0 } anchor }:
                    anchors.Add(anchor);
                    break;

                case AnchorAlias alias when !anchors.Contains(alias.Value):
                    throw new YamlException(
                        alias.Start, alias.End, $"Alias '*{Shorten(alias.Value)}' references an unknown anchor");
            }
        }
    }

    /// <summary>
    ///     Cuts a text that a message echoes to <see cref="MaxKeyEchoLength"/> characters.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, or its first characters followed by <c>...</c> when it is longer than the cap.</returns>
    private static string Shorten(string text) =>
        text.Length > MaxKeyEchoLength ? text[..MaxKeyEchoLength] + "..." : text;

    /// <summary>
    ///     Refuses a mapping that has the same scalar key twice, without recursion.
    /// </summary>
    /// <remarks>
    ///     Keys are compared by their text with an ordinal comparison, whether they are plain or quoted, so <c>a</c> and <c>'a'</c>
    ///     repeat each other and <c>1</c> and <c>01</c> do not. A key that is not a scalar is never compared. The
    ///     walk is bounded by the alias expansion limit.
    /// </remarks>
    /// <param name="root">The root of the tree.</param>
    private static void CheckDuplicateKeys(YamlElement root)
    {
        var pending = new Stack<YamlElement>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            switch (pending.Pop())
            {
                case YamlMapping mapping:
                    CheckMapping(mapping, pending);
                    break;

                case YamlSequence sequence:
                    foreach (var item in sequence)
                    {
                        pending.Push(item);
                    }

                    break;
            }
        }
    }

    /// <summary>
    ///     Checks the keys of one mapping and queues its keys and values for the walk.
    /// </summary>
    /// <param name="mapping">The mapping to check.</param>
    /// <param name="pending">The nodes still to visit.</param>
    private static void CheckMapping(YamlMapping mapping, Stack<YamlElement> pending)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, value) in mapping)
        {
            if (key is YamlValue { Value: { } text } && !keys.Add(text))
            {
                var at = StartOf(key);
                throw new YamlException(at, at, $"Duplicate key {Shorten(text)}");
            }

            pending.Push(key);
            if (value != null)
            {
                pending.Push(value);
            }
        }
    }
}
