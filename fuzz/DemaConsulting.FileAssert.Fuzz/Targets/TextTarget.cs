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
///     Fuzz target for the <c>text:</c> assertions: reads the input as a text file and applies every kind of text rule.
/// </summary>
/// <remarks>
///     The assert unit is called directly, not through the failure containment of the file loop, so a defect in the
///     unit surfaces as an exception. The regular expressions are fixed and each starts with a literal, so the
///     fixed rules cannot themselves be the cause of a slow input; a short regular expression timeout still keeps a
///     pathological input from looking like a hang, and a timeout is a rule failure, not a crash.
/// </remarks>
internal static class TextTarget
{
    /// <summary>The name of the file the input is presented as.</summary>
    private const string EntryName = "f.txt";

    /// <summary>The fixed configuration: one rule of each kind.</summary>
    private const string Config = """
        tests:
          - name: fuzz-text
            files:
              - pattern: f.txt
                text:
                  - contains: "a"
                  - does-not-contain: "zzz"
                  - matches: '[0-9]{4}-[0-9]{2}-[0-9]{2}'
                  - matches: '(?i)error:\s*\w+'
                  - does-not-contain-regex: 'password\s*=\s*\S+'
        """;

    /// <summary>The text assert unit built once from <see cref="Config"/>.</summary>
    private static readonly FileAssertTextAssert Checks = FileAssertTextAssert.Create(
        TargetSupport.LoadFileData(Config).Text!, TimeSpan.FromMilliseconds(100), InputLimits.Fuzz);

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the text file.</param>
    /// <exception cref="FuzzCrashException">Thrown when FileAssert contained an unexpected failure.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        var context = new FuzzContext();
        Checks.Run(context, new ByteArrayFileContainer(EntryName, data), EntryName);
        context.AssertNoUnexpectedFailure();
    }
}
