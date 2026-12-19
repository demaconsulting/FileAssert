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

using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace DemaConsulting.FileAssert.Utilities;

/// <summary>
///     Loads a YAML document into a <see cref="YamlStream"/> and refuses, as an ordinary parse error, the
///     constructs that make YamlDotNet overflow the stack.
/// </summary>
/// <remarks>
///     <para>
///         The node loader of YamlDotNet recurses without end for an alias that is part of a mapping key, in two
///         ways. A key that is an alias of an anchor defined <em>later</em> makes <c>YamlAliasNode.Equals</c> call
///         itself while the aliases are resolved, and a key that is (or contains) an alias of a collection makes
///         the hash code of the key visit the collection again and again when the collection contains itself.
///         A stack overflow ends the process and cannot be caught, so the document is checked as the parser
///         produces it, before the node loader sees it.
///     </para>
///     <para>
///         The rule is that an alias inside a mapping key (as the key, or anywhere in a key that is itself a
///         collection) must refer to an anchor that was defined earlier on a scalar. The YAML specification
///         already requires an anchor to precede its alias; the second part (a scalar) only rules out a key that
///         is a collection reached through an alias, which no query of FileAssert can use. An alias that is a
///         value or a sequence item is unaffected.
///     </para>
/// </remarks>
internal static class SafeYamlLoader
{
    /// <summary>
    ///     Loads all the documents of the text into the stream.
    /// </summary>
    /// <param name="stream">The stream that receives the documents.</param>
    /// <param name="reader">The reader that supplies the YAML text.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="stream"/> or <paramref name="reader"/> is null.
    /// </exception>
    /// <exception cref="YamlException">
    ///     Thrown when the text is not valid YAML, or when an alias inside a mapping key does not refer to an
    ///     earlier scalar; the exception carries the position of the problem.
    /// </exception>
    internal static void Load(YamlStream stream, TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(reader);

        stream.Load(new AliasKeyGuardParser(new Parser(reader)));
    }

    /// <summary>
    ///     A parser that passes every event through and watches the aliases that are inside mapping keys.
    /// </summary>
    /// <param name="inner">The parser that produces the events.</param>
    private sealed class AliasKeyGuardParser(IParser inner) : IParser
    {
        /// <summary>The anchors of scalars defined so far in the current document.</summary>
        private readonly HashSet<AnchorName> _scalarAnchors = [];

        /// <summary>The open collections of the current document, innermost on top.</summary>
        private readonly Stack<OpenCollection> _open = new();

        /// <inheritdoc />
        public ParsingEvent? Current => inner.Current;

        /// <inheritdoc />
        public bool MoveNext()
        {
            var more = inner.MoveNext();
            if (more && inner.Current is { } parsingEvent)
            {
                Observe(parsingEvent);
            }

            return more;
        }

        /// <summary>
        ///     Updates the state for one event and refuses an alias in a mapping key that is not an earlier scalar.
        /// </summary>
        /// <param name="parsingEvent">The event the parser has just produced.</param>
        private void Observe(ParsingEvent parsingEvent)
        {
            switch (parsingEvent)
            {
                case DocumentStart:
                    _scalarAnchors.Clear();
                    _open.Clear();
                    break;

                case MappingEnd or SequenceEnd:
                    _ = _open.TryPop(out _);
                    break;

                case AnchorAlias alias:
                    if (ConsumeNode() && !_scalarAnchors.Contains(alias.Value))
                    {
                        throw new YamlException(
                            alias.Start,
                            alias.End,
                            $"The alias '*{alias.Value}' is inside a mapping key and does not refer to a scalar that is defined earlier in the document");
                    }

                    break;

                case MappingStart mapping:
                    StartCollection(mapping, true);
                    break;

                case SequenceStart sequence:
                    StartCollection(sequence, false);
                    break;

                case Scalar scalar:
                    _ = ConsumeNode();
                    RecordAnchor(scalar, true);
                    break;
            }
        }

        /// <summary>
        ///     Counts a collection that has started as a node and opens it.
        /// </summary>
        /// <param name="node">The start event of the collection.</param>
        /// <param name="isMapping">True for a mapping, false for a sequence.</param>
        private void StartCollection(NodeEvent node, bool isMapping)
        {
            var inKey = ConsumeNode();
            RecordAnchor(node, false);
            _open.Push(new OpenCollection(isMapping, inKey));
        }

        /// <summary>
        ///     Remembers whether the anchor of a node, when it has one, names a scalar.
        /// </summary>
        /// <param name="node">The node that has just started.</param>
        /// <param name="isScalar">True when the node is a scalar.</param>
        private void RecordAnchor(NodeEvent node, bool isScalar)
        {
            if (node.Anchor.IsEmpty)
            {
                return;
            }

            if (isScalar)
            {
                _ = _scalarAnchors.Add(node.Anchor);
            }
            else
            {
                _ = _scalarAnchors.Remove(node.Anchor);
            }
        }

        /// <summary>
        ///     Counts one node in the innermost open collection.
        /// </summary>
        /// <returns>True when the node is inside a mapping key: it is a key, or it is inside a collection that is.</returns>
        private bool ConsumeNode()
        {
            return _open.TryPeek(out var collection) && collection.Consume();
        }
    }

    /// <summary>
    ///     A collection that has started and not yet ended.
    /// </summary>
    /// <param name="isMapping">True for a mapping, false for a sequence.</param>
    /// <param name="inKey">True when the collection is a mapping key or is inside one.</param>
    private sealed class OpenCollection(bool isMapping, bool inKey)
    {
        /// <summary>The number of child nodes read so far.</summary>
        private int _count;

        /// <summary>
        ///     Counts one child node.
        /// </summary>
        /// <returns>True when the child is inside a mapping key.</returns>
        internal bool Consume()
        {
            var isKey = isMapping && _count % 2 == 0;
            _count++;
            return inKey || isKey;
        }
    }
}
