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

using DemaConsulting.FileAssert.Configuration;
using FileAssertProgram = DemaConsulting.FileAssert.Program;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Fuzz target for the configuration: parses the input as a FileAssert YAML configuration file.
/// </summary>
/// <remarks>
///     <see cref="FileAssertConfig.Parse"/> is the real load path after the file is read: schema validation, strict
///     deserialization, and creation of every test, file entry, glob pattern, regular expression, and password
///     template. Nothing is run. The configuration is written by the user and is trusted, but a hostile or damaged
///     file must still be reported as a configuration error, never as a crash or a hang. The exceptions that
///     <see cref="FileAssertProgram.IsExpectedError"/> names are the documented configuration errors.
/// </remarks>
internal static class ConfigTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the configuration file, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">
    ///     Thrown when a configuration that parsed has no test or a test has no file, or when a schema finding holds a
    ///     control character.
    /// </exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        FileAssertConfig config;
        try
        {
            config = FileAssertConfig.Parse(TargetSupport.Decode(data), "fuzz.yaml");
        }
        catch (Exception ex) when (FileAssertProgram.IsExpectedError(ex))
        {
            // A configuration error is the documented outcome for a bad configuration, but a schema finding must
            // stay one printable line, whatever the file echoed in it (a key with a line break or an escape sequence)
            if (ex is ConfigurationFindingsException findings && findings.Lines.Any(line => line.Any(char.IsControl)))
            {
                throw new FuzzCrashException("A schema finding holds a control character, so it can forge a line");
            }

            return;
        }

        // A configuration that loads must define something to check, or a run would pass vacuously
        if (config.Tests.Count == 0 || config.Tests.Any(test => test.Files.Count == 0))
        {
            throw new FuzzCrashException("A configuration that loaded defines no test, or a test without a file entry");
        }
    }
}
