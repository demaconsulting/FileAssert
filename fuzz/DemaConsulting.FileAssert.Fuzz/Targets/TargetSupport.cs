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

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Helpers shared by the fuzz targets.
/// </summary>
internal static class TargetSupport
{
    /// <summary>
    ///     Reads the first file entry of the first test of a fixed configuration document.
    /// </summary>
    /// <remarks>
    ///     The fixed configurations of the targets are constants of this harness, so they are loaded by the same
    ///     path as every configuration of a user (<see cref="FileAssertConfig.LoadData"/>, which Parse also uses):
    ///     a misspelled key, a repeated key, or a second document in a fixed configuration fails the replay tests
    ///     at once instead of silently fuzzing less than intended.
    /// </remarks>
    /// <param name="yaml">The configuration document.</param>
    /// <returns>The data of the first file entry of the first test.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the document defines no test or file entry.</exception>
    internal static FileAssertFileData LoadFileData(string yaml)
    {
        var data = FileAssertConfig.LoadData(yaml);
        var file = data.Tests?.FirstOrDefault()?.Files?.FirstOrDefault();
        return file ?? throw new InvalidOperationException("A fixed fuzz configuration must define a test with a file entry");
    }

    /// <summary>
    ///     Decodes fuzz bytes as UTF-8 text, replacing invalid sequences, so every input is some text.
    /// </summary>
    /// <param name="data">The bytes to decode.</param>
    /// <returns>The decoded text.</returns>
    internal static string Decode(ReadOnlySpan<byte> data) => System.Text.Encoding.UTF8.GetString(data);
}
