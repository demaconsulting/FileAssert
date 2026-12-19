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
///     Fuzz target for the <c>json:</c> assertions: parses the input as a JSON document and walks dot-notation paths.
/// </summary>
/// <remarks>
///     The paths include nested, array, and oddly named segments, so both the parser and the path navigation are
///     exercised.
/// </remarks>
internal static class JsonTarget
{
    /// <summary>The name of the file the input is presented as.</summary>
    private const string EntryName = "f.json";

    /// <summary>The fixed configuration: the dot-notation paths.</summary>
    private const string Config = """
        tests:
          - name: fuzz-json
            files:
              - pattern: f.json
                json:
                  - query: "name"
                    min: 0
                  - query: "a.b"
                    min: 0
                  - query: "items"
                    min: 0
                  - query: "a.b.c.d"
                    min: 0
                  - query: "items.x"
                    min: 0
                  - query: "$"
                    min: 0
        """;

    /// <summary>The JSON assert unit built once from <see cref="Config"/>.</summary>
    private static readonly FileAssertJsonAssert Checks = FileAssertJsonAssert.Create(TargetSupport.LoadFileData(Config).Json!, InputLimits.Fuzz);

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the JSON file.</param>
    /// <exception cref="FuzzCrashException">Thrown when FileAssert contained an unexpected failure.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        var context = new FuzzContext();
        Checks.Run(context, new ByteArrayFileContainer(EntryName, data), EntryName);
        context.AssertNoUnexpectedFailure();
    }
}
