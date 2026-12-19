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
///     Loads a YAML document into a <see cref="YamlStream"/> and refuses, as an ordinary parse error, the one
///     construct that makes YamlDotNet overflow the stack.
/// </summary>
/// <remarks>
///     <para>
///         A mapping key that is an alias of an anchor that is defined later in the document, in a mapping with
///         more than one entry, sends the node loader of YamlDotNet into endless recursion
///         (<c>YamlAliasNode.Equals</c> calls itself) while the aliases are resolved. A stack overflow ends the
///         process and cannot be caught, so the document is checked as the parser produces it, before the node
///         loader sees it.
///     </para>
///     <para>
///         The YAML specification already requires an alias to refer to an anchor that precedes it, so a
///         document that is refused here is not valid YAML. An alias that is a value or a sequence item, or a key
///         whose anchor is defined earlier, is unaffected.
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
    ///     Thrown when the text is not valid YAML, or when a mapping key is an alias of an anchor that is defined
    ///     later; the exception carries the position of the problem.
    /// </exception>
    internal static void Load(YamlStream stream, TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(reader);

        stream.Load(new AliasKeyGuardParser(new Parser(reader)));
    }

    /// <summary>
    ///     A parser that passes every event through and watches the aliases that are mapping keys.
    /// </summary>
    /// <param name="inner">The parser that produces the events.</param>
    private sealed class AliasKeyGuardParser(IParser inner) : IParser
    {
        /// <summary>The anchors defined so far in the current document.</summary>
        private readonly HashSet<AnchorName> _defined = [];

        /// <summary>
        ///     The open collections of the current document, innermost first: for a mapping the number of nodes
        ///     read so far (an even number means that the next node is a key), for a sequence -1.
        /// </summary>
        private readonly Stack<int> _open = new();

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
        ///     Updates the state for one event and refuses a forward alias that is a mapping key.
        /// </summary>
        /// <param name="parsingEvent">The event the parser has just produced.</param>
        private void Observe(ParsingEvent parsingEvent)
        {
            switch (parsingEvent)
            {
                case DocumentStart:
                    _defined.Clear();
                    _open.Clear();
                    break;

                case MappingEnd or SequenceEnd:
                    _ = _open.TryPop(out _);
                    break;

                case AnchorAlias alias:
                    var isKey = ConsumeNode();
                    if (isKey && !_defined.Contains(alias.Value))
                    {
                        throw new YamlException(
                            alias.Start,
                            alias.End,
                            $"The alias '*{alias.Value}' is a mapping key and refers to an anchor that is defined later in the document");
                    }

                    break;

                case NodeEvent node:
                    _ = ConsumeNode();
                    if (!node.Anchor.IsEmpty)
                    {
                        _defined.Add(node.Anchor);
                    }

                    if (node is MappingStart)
                    {
                        _open.Push(0);
                    }
                    else if (node is SequenceStart)
                    {
                        _open.Push(-1);
                    }

                    break;
            }
        }

        /// <summary>
        ///     Counts one node in the innermost open collection.
        /// </summary>
        /// <returns>True when the node is a key of an open mapping.</returns>
        private bool ConsumeNode()
        {
            if (!_open.TryPeek(out var count) || count < 0)
            {
                return false;
            }

            _ = _open.Pop();
            _open.Push(count + 1);
            return count % 2 == 0;
        }
    }
}
