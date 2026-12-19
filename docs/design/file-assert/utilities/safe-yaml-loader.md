### SafeYamlLoader Design

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`SafeYamlLoader` loads a YAML document into a `YamlDotNet.RepresentationModel.YamlStream` and refuses, as an ordinary
YAML error of that document, the constructs that make YamlDotNet overflow the stack. The fuzz campaign found two, both
with an alias that is part of a mapping key:

- A key that is an alias of an anchor defined *later* in the document, in a mapping with more than one entry, sends
  `YamlAliasNode.Equals` into endless recursion (it calls itself) while the node loader resolves the aliases.
- A key that is, or contains, an alias of a collection makes `YamlMappingNode.GetHashCode` visit the collection again
  and again when the collection contains itself (an alias of an anchor that is still open).

A stack overflow ends the process and cannot be caught, so a single file would take down the whole run and every other
test with it; the document therefore has to be refused before the node loader sees it.

The rule is that **an alias inside a mapping key** (as the key, or anywhere inside a key that is itself a collection)
**must refer to an anchor that was defined earlier on a scalar**. The YAML specification requires an anchor to precede
its alias, so no valid document is refused for the first reason; the second part (a scalar) only rules out a key that
is a collection reached through an alias, which no query of FileAssert can use. An alias that is a value or a sequence
item (even of an anchor defined later) is unaffected.

#### Class Structure

```csharp
internal static class SafeYamlLoader
{
    internal static void Load(YamlStream stream, TextReader reader);
}
```

| Member | Description |
| :----- | :---------- |
| `Load(stream, reader)` | Loads all documents of the text into the stream through the guard. |
| `AliasKeyGuardParser` | Private `IParser` decorator over YamlDotNet's `Parser`: passes every event through. |
| `OpenCollection` | Private: a collection that has started; counts its children and knows whether it is inside a key. |

#### Algorithm

`Load` wraps a `Parser` over the reader in `AliasKeyGuardParser` and calls `YamlStream.Load(IParser)`. The guard sees
each event once, as the node loader consumes it:

1. A `DocumentStart` clears the set of scalar anchors and the stack of open collections (anchors do not carry over
   from one document of a stream to the next).
2. Every node event (scalar, alias, start of a mapping, start of a sequence) counts as one child of the innermost open
   collection. The child is *inside a key* when the collection is itself inside a key, or when the collection is a
   mapping and the child is at an even position (a key). A `MappingStart` or `SequenceStart` pushes an open collection
   that remembers whether it is inside a key; a `MappingEnd` or `SequenceEnd` pops.
3. A node event with an anchor updates the set of scalar anchors when the node starts: a scalar adds its anchor, a
   collection removes it (an anchor that is defined again on a collection no longer names a scalar).
4. An alias that is inside a key and whose anchor is not in the set of scalar anchors throws `YamlException` with the
   position of the alias: `The alias '*name' is inside a mapping key and does not refer to a scalar that is defined
   earlier in the document`.

The work per event is constant (a hash set lookup and a stack operation), so the guard adds a small fraction to the
parse time and no memory beyond the open collections and the anchor names.

#### Design Decisions

- **Refuse the construct, not the symptom.** The recursion cannot be caught, so the only protection is to not give the
  node loader the input. The guard is a decorator of the parser's event stream, which keeps the document unread twice
  and leaves the library's own limits (nesting depth, duplicate keys) in place.
- **Refuse by rule, not by cycle detection.** Recognizing only the cycles that were found would leave the next shape
  (an exponentially shared structure as a key takes the hash code as long) open. The rule "a scalar, defined earlier"
  needs no model of the library's internals and is easy to review.
- **Keys only.** The overflows need an alias in a key; aliases in value positions are resolved without the failing
  comparison and without hashing, so every document that works today keeps working.
- **A `YamlException`.** Both callers already handle it as a document that is not valid YAML (the YAML assert fails the
  file; the configuration check reports it with its line and column as a configuration error).

#### Error Handling

| Scenario | Handling |
| :------- | :------- |
| An alias in a mapping key is not an earlier scalar | `YamlException` naming the alias, with its position. |
| The text is not valid YAML | The parser's own `YamlException` (or `InvalidOperationException`), unchanged. |
| Null `stream` or `reader` | `ArgumentNullException`. |

#### Dependencies

- YamlDotNet (`Parser`, `IParser`, `YamlStream`, the parsing events).

#### Callers

- `FileAssertYamlAssert.Run`: the YAML file under test.
- `FileAssertConfigSchema.Validate`: the configuration document. The deserializer that runs afterwards reads the same
  text, which the guard has already accepted.
