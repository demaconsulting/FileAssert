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
///     Fuzz target for the <c>zip:</c> assertions: reads the input as a zip archive, and archives nested in it, and
///     checks the entries.
/// </summary>
/// <remarks>
///     The input goes through <see cref="FileAssertFile"/>, the loop that matches the entries and runs every
///     per-file check, so the archive reader, the nested archives, and the content assertions are all reached. A
///     defect that the failure containment of the file loop converts into a message is turned back into a crash by
///     <see cref="FuzzContext.AssertNoUnexpectedFailure"/>. An archive that is damaged, or too large for a limit,
///     is a failure of the archive by design and not a crash.
/// </remarks>
internal static class ZipTarget
{
    /// <summary>The name of the file the input is presented as.</summary>
    private const string EntryName = "fuzz.zip";

    /// <summary>The fixed configuration: size and content checks of the entries, and one level of nesting.</summary>
    private const string Config = """
        tests:
          - name: fuzz-zip
            files:
              - pattern: fuzz.zip
                zip:
                  files:
                    - pattern: "**/*"
                      min: 0
                      min-size: 0
                      max-size: 1048576
                    - pattern: "**/*.txt"
                      min: 0
                      text:
                        - contains: "a"
                        - does-not-contain-regex: 'password\s*=\s*\S+'
                    - pattern: "**/*.xml"
                      min: 0
                      xml:
                        - query: "//*"
                          min: 0
                    - pattern: "**/*.json"
                      min: 0
                      json:
                        - query: "a.b"
                          min: 0
                    - pattern: "**/*.yaml"
                      min: 0
                      yaml:
                        - query: "a.b"
                          min: 0
                    - pattern: "**/*.html"
                      min: 0
                      html:
                        - query: "//a[@href]"
                          min: 0
                    - pattern: "**/*.zip"
                      min: 0
                      zip:
                        files:
                          - pattern: "**/*.txt"
                            min: 0
                            text:
                              - contains: "a"
                          - pattern: "**/*.xml"
                            min: 0
                            xml:
                              - query: "//*"
                                min: 0
        """;

    /// <summary>The file entry built once from <see cref="Config"/>.</summary>
    private static readonly FileAssertFile Checks = FileAssertFile.Create(
        TargetSupport.LoadFileData(Config), "fuzz-zip", InputLimits.Fuzz);

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the zip archive.</param>
    /// <exception cref="FuzzCrashException">Thrown when FileAssert contained an unexpected failure.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        var context = new FuzzContext();
        Checks.Run(context, new ByteArrayFileContainer(EntryName, data));
        context.AssertNoUnexpectedFailure();
    }
}
