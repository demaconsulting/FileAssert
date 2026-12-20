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

using System.Globalization;
using System.Text.Json.Serialization;
using SharpYaml;
using SharpYaml.Events;
using SharpYaml.Model;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     Loads YAML text into the SharpYaml node tree with fixed limits and with its own validation first, as an
///     ordinary parse error for every construct that cannot be loaded safely.
/// </summary>
/// <remarks>
///     <para>
///         The rule of this unit is that every load of untrusted YAML passes through <see cref="Load"/>, which
///         validates the events of the whole stream first and then builds the tree with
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
///         with a repeated key and throws for every keyed lookup of such a mapping, so a duplicate key in any
///         document is refused in the same events pass, without recursion, and callers read mappings by enumeration
///         only. The same pass refuses a collection that contains an alias of itself, in every document.
///     </para>
///     <para>
///         A key or an alias name that a message echoes passes through <see cref="MessageText"/>, so it is escaped
///         and bounded.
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
    ///     aliases beyond <see cref="MaxAliasExpansion"/> nodes, holds a collection that contains an alias of itself,
    ///     repeats a key within one mapping (in any document), or (when
    ///     <paramref name="singleDocument"/> is true) holds more than one document; the exception carries the
    ///     position of the problem.
    /// </exception>
    internal static YamlElement? Load(string text, bool singleDocument)
    {
        // Validate input before parsing
        ArgumentNullException.ThrowIfNull(text);

        // Parse the whole stream to events: a syntax error, an unknown alias, a self-referencing alias, or a
        // repeated key in any document fails the load
        CheckEvents(text, singleDocument);

        // Build the tree of the first document with the bounded deserializer
        try
        {
            return YamlSerializer.Deserialize<YamlElement>(text, CreateOptions());
        }
        catch (YamlException ex) when (IsAliasExpansionFailure(ex))
        {
            // Say it in the words of FileAssert, not in the words of the library's option names
            throw new YamlException(
                ex.Start,
                ex.End,
                $"The aliases of the document expand to more than {MaxAliasExpansion.ToString("N0", CultureInfo.InvariantCulture)} nodes");
        }
    }

    /// <summary>
    ///     Tells whether a failure of the deserializer is the alias expansion limit being exceeded.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns>True when the reason of the failure names the alias expansion limit.</returns>
    private static bool IsAliasExpansionFailure(YamlException exception) =>
        exception.Reason?.Contains("MaxAliasExpansion", StringComparison.Ordinal) == true;

    /// <summary>
    ///     Describes a YAML failure for a message shown to the user: the reason, then the position.
    /// </summary>
    /// <remarks>
    ///     The <see cref="Exception.Message"/> of a SharpYaml failure starts with its own zero-based position, so the
    ///     message uses the <see cref="YamlException.Reason"/> and adds the one-based line and column of
    ///     <see cref="YamlException.Start"/>. An exception that has no reason is described by its message alone.
    /// </remarks>
    /// <param name="exception">The failure.</param>
    /// <returns>
    ///     The reason, escaped and bounded by <see cref="MessageText.Sanitize"/>, followed by
    ///     <c>(line L, column C)</c>; the sanitized message alone when there is no reason.
    /// </returns>
    internal static string Describe(YamlException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        // The reason can quote text of the input, so it is escaped and bounded before it is echoed
        return string.IsNullOrEmpty(exception.Reason)
            ? MessageText.Sanitize(exception.Message)
            : $"{MessageText.Sanitize(exception.Reason)} " +
              $"(line {exception.Start.Line + 1}, column {exception.Start.Column + 1})";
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
    ///     Parses the whole text to events, counting the documents, checking that every alias names an anchor that its
    ///     document defined earlier and is not inside the collection it names, and refusing a mapping that repeats a
    ///     scalar key.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The deserializer checks the aliases of the first document only, so this pass checks the aliases of
    ///         every document (anchors belong to one document), which keeps a defect in a later document a failure
    ///         of the load. An alias is a self-reference when the latest definition of its name is a collection that
    ///         is still open, so <c>&amp;a [*a]</c> is refused while <c>&amp;a [&amp;a x, *a]</c>, whose inner anchor
    ///         is a scalar, is not.
    ///     </para>
    ///     <para>
    ///         Keys are compared by their text with an ordinal comparison, whether they are plain or quoted, so
    ///         <c>a</c> and <c>'a'</c> repeat each other and <c>1</c> and <c>01</c> do not. The alias of an
    ///         anchored scalar is compared as that scalar. A key that is a collection is never compared. A new
    ///         mapping starts a new set of keys, so a key that another mapping or document holds is not a repeat.
    ///         The stack of open collections is bounded by <see cref="MaxNestingDepth"/>.
    ///     </para>
    /// </remarks>
    /// <param name="text">The YAML text.</param>
    /// <param name="singleDocument">True to refuse a second document.</param>
    private static void CheckEvents(string text, bool singleDocument)
    {
        using var reader = new StringReader(text);
        var parser = Parser.CreateParser(reader, MaxNestingDepth);

        // The latest definition of every anchor of the document so far
        var anchors = new Dictionary<string, AnchorDefinition>(StringComparer.Ordinal);
        var frames = new Stack<KeyFrame>();
        var documents = 0;
        while (parser.MoveNext())
        {
            var current = parser.Current;
            switch (current)
            {
                case DocumentStart start:
                    anchors.Clear();
                    frames.Clear();
                    if (++documents > 1 && singleDocument)
                    {
                        throw new YamlException(
                            start.Start, start.End, "The configuration holds more than one YAML document");
                    }

                    break;

                case NodeEvent { Anchor: { Length: > 0 } anchor }:
                    anchors[anchor] = new AnchorDefinition((current as Scalar)?.Value);
                    break;

                case AnchorAlias alias:
                    CheckAlias(anchors, alias);
                    break;
            }

            TrackKeys(frames, anchors, current);
        }
    }

    /// <summary>
    ///     Checks that an alias names an anchor defined earlier in its document and does not name a collection that
    ///     is still open, that is, one that contains the alias.
    /// </summary>
    /// <param name="anchors">The latest definition of every anchor of the document so far.</param>
    /// <param name="alias">The alias event.</param>
    /// <exception cref="YamlException">The anchor is unknown, or the alias is inside the collection it names.</exception>
    private static void CheckAlias(Dictionary<string, AnchorDefinition> anchors, AnchorAlias alias)
    {
        var shownName = MessageText.Sanitize(alias.Value, MessageText.MaxNameLength);
        if (!anchors.TryGetValue(alias.Value, out var definition))
        {
            throw new YamlException(alias.Start, alias.End, $"Alias '*{shownName}' references an unknown anchor");
        }

        if (definition.Collection is { IsOpen: true })
        {
            throw new YamlException(
                alias.Start, alias.End, $"Alias '*{shownName}' refers to the collection that contains it");
        }
    }

    /// <summary>
    ///     Follows the open collections of the event stream and checks the key of every mapping node against the keys
    ///     of its mapping.
    /// </summary>
    /// <param name="frames">The open collections, innermost on top.</param>
    /// <param name="anchors">The latest definition of every anchor of the document so far.</param>
    /// <param name="current">The event just read, if any.</param>
    private static void TrackKeys(
        Stack<KeyFrame> frames, Dictionary<string, AnchorDefinition> anchors, ParsingEvent? current)
    {
        switch (current)
        {
            case Scalar scalar:
                ReadNode(frames, scalar, scalar.Value);
                break;

            case AnchorAlias alias:
                ReadNode(frames, alias, anchors.GetValueOrDefault(alias.Value)?.Text);
                break;

            case MappingStart mapping:
                ReadNode(frames, mapping, null);
                PushFrame(frames, anchors, mapping.Anchor, isMapping: true);
                break;

            case SequenceStart sequence:
                ReadNode(frames, sequence, null);
                PushFrame(frames, anchors, sequence.Anchor, isMapping: false);
                break;

            case MappingEnd or SequenceEnd:
                CloseFrame(frames);
                break;
        }
    }

    /// <summary>
    ///     Opens a collection and links it to its anchor, if it has one.
    /// </summary>
    /// <param name="frames">The open collections, innermost on top.</param>
    /// <param name="anchors">The latest definition of every anchor of the document so far.</param>
    /// <param name="anchor">The anchor name of the collection, or null or empty when it has none.</param>
    /// <param name="isMapping">True for a mapping; false for a sequence.</param>
    private static void PushFrame(
        Stack<KeyFrame> frames, Dictionary<string, AnchorDefinition> anchors, string? anchor, bool isMapping)
    {
        var frame = new KeyFrame(isMapping);
        frames.Push(frame);

        // The anchor was recorded when the event was read; it now names this collection
        if (!string.IsNullOrEmpty(anchor) && anchors.TryGetValue(anchor, out var definition))
        {
            definition.Collection = frame;
        }
    }

    /// <summary>
    ///     Closes the innermost open collection, so an alias that follows is no longer inside it.
    /// </summary>
    /// <param name="frames">The open collections, innermost on top.</param>
    private static void CloseFrame(Stack<KeyFrame> frames)
    {
        if (frames.TryPop(out var closed))
        {
            closed.IsOpen = false;
        }
    }

    /// <summary>
    ///     Reads one node of the event stream as an item of the innermost open collection; in key position of a
    ///     mapping, a scalar key is checked against the keys seen so far.
    /// </summary>
    /// <param name="frames">The open collections, innermost on top.</param>
    /// <param name="node">The event of the node (a scalar, an alias, or the start of a collection).</param>
    /// <param name="scalarText">The text of the node when it is a scalar or an alias of one; otherwise null.</param>
    /// <exception cref="YamlException">The node is a scalar key that its mapping already holds.</exception>
    private static void ReadNode(Stack<KeyFrame> frames, ParsingEvent node, string? scalarText)
    {
        if (!frames.TryPeek(out var frame) || !frame.IsMapping)
        {
            return;
        }

        // The nodes of a mapping alternate between key and value
        var isKey = frame.NextIsKey;
        frame.NextIsKey = !isKey;
        if (isKey && scalarText != null && !frame.Keys.Add(scalarText))
        {
            throw new YamlException(
                node.Start,
                node.End,
                $"Duplicate key {MessageText.Sanitize(scalarText, MessageText.MaxNameLength)}");
        }
    }

    /// <summary>
    ///     The state of one open collection of the event stream.
    /// </summary>
    /// <param name="isMapping">True for a mapping; false for a sequence, whose items are never keys.</param>
    private sealed class KeyFrame(bool isMapping)
    {
        /// <summary>Gets a value indicating whether the collection is a mapping.</summary>
        public bool IsMapping { get; } = isMapping;

        /// <summary>Gets or sets a value indicating whether the next node of a mapping is a key.</summary>
        public bool NextIsKey { get; set; } = true;

        /// <summary>Gets or sets a value indicating whether the collection has started and not yet ended.</summary>
        public bool IsOpen { get; set; } = true;

        /// <summary>Gets the ordinal texts of the scalar keys of a mapping seen so far.</summary>
        public HashSet<string> Keys { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>
    ///     The latest definition of an anchor name in a document.
    /// </summary>
    /// <param name="text">The scalar text of an anchored scalar; null for an anchored collection.</param>
    private sealed class AnchorDefinition(string? text)
    {
        /// <summary>Gets the scalar text of the anchored node; null for a collection.</summary>
        public string? Text { get; } = text;

        /// <summary>Gets or sets the anchored collection; null for a scalar.</summary>
        public KeyFrame? Collection { get; set; }
    }
}
