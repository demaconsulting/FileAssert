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

using DemaConsulting.FileAssert.Modeling;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Fuzz target for the <c>xml:</c> assertions: parses the input as an XML document and evaluates XPath queries.
/// </summary>
/// <remarks>
///     The queries use functions, predicates, and axes, so the query evaluation is exercised as well as the parser.
///     They include expressions that do not select elements (<c>count(//*)</c>, <c>//@id</c>, and <c>//text()</c>):
///     the XPath evaluator throws an <see cref="InvalidOperationException"/> for them, which the XML assert unit
///     must turn into a failure of that query, so the target proves that it does.
/// </remarks>
internal static class XmlTarget
{
    /// <summary>The name of the file the input is presented as.</summary>
    private const string EntryName = "f.xml";

    /// <summary>The fixed configuration: the XPath queries.</summary>
    private const string Config = """
        tests:
          - name: fuzz-xml
            files:
              - pattern: f.xml
                xml:
                  - query: "//*"
                    min: 0
                  - query: "/*/*[1]"
                    min: 0
                  - query: "//a[contains(.,'x')]"
                    min: 0
                  - query: "//*[local-name()='b']"
                    min: 0
                  - query: "/descendant::*[position()<5]"
                    min: 0
                  - query: "count(//*)"
                    min: 0
                  - query: "//@id"
                    min: 0
                  - query: "//text()"
                    min: 0
        """;

    /// <summary>The XML assert unit built once from <see cref="Config"/>.</summary>
    private static readonly FileAssertXmlAssert Checks = FileAssertXmlAssert.Create(TargetSupport.LoadFileData(Config).Xml!, InputLimits.Fuzz);

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the XML file.</param>
    /// <exception cref="FuzzCrashException">Thrown when FileAssert contained an unexpected failure.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        var context = new FuzzContext();
        Checks.Run(context, new ByteArrayFileContainer(EntryName, data), EntryName);
        context.AssertNoUnexpectedFailure();
    }
}
