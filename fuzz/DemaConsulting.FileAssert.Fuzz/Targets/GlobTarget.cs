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
using DemaConsulting.FileAssert.Modeling;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Fuzz target for the glob patterns of a file entry: compiles the input as a pattern and matches it against
///     a fixed set of entry names.
/// </summary>
/// <remarks>
///     <see cref="FileAssertFile.Create"/> rejects absolute, UNC, and drive-qualified patterns, normalizes the
///     pattern, and compiles it with the glob matcher; <see cref="FileAssertFile.Run(DemaConsulting.FileAssert.Cli.IContext, DemaConsulting.FileAssert.Utilities.IFileContainer)"/>
///     then matches every entry name. The names include dot names, backslashes, parent segments, long names, and
///     non-ASCII names. A pattern that is not valid is a configuration error by design
///     (<see cref="InvalidOperationException"/>, exactly that type); anything else, and any hang, is a defect.
/// </remarks>
internal static class GlobTarget
{
    /// <summary>The fixed entry names the pattern is matched against.</summary>
    private static readonly string[] EntryNames =
    [
        "a",
        "a.txt",
        "./a",
        "a/../b",
        ".hidden",
        "dir/.hidden",
        "dir/sub/file.txt",
        "dir/sub/file.TXT",
        "dir\\file.txt",
        "a b/c d.txt",
        "deep/a/b/c/d/e/f/g/h/i/j/k.txt",
        "UPPER/LOWER.xml",
        "!bang",
        "{brace}.txt",
        "[bracket].txt",
        "\u00fcn\u00ef/c\u00f6d\u00e9/\u0444\u0430\u0439\u043b.txt",
        "日本語/ファイル.json",
        "x.tar.gz",
        "trailing.",
        "-dash",
        "a/b/",
        "..",
        "a//b",
        "~tilde",
        "a\uFFFEb.exe",
        "\uD800lone.txt",
        "high-at-end\uD800",
        "c\U0001FFFFd.txt",
        "long/" + new string('n', 200) + ".txt"
    ];

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the pattern, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when FileAssert contained an unexpected failure.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        FileAssertFile file;
        try
        {
            file = FileAssertFile.Create(new FileAssertFileData { Pattern = TargetSupport.Decode(data), Min = 0 }, "fuzz-glob");
        }
        catch (InvalidOperationException ex) when (ex.GetType() == typeof(InvalidOperationException))
        {
            // An invalid pattern is a configuration error by design. Only that exact type is accepted: a subtype,
            // such as ObjectDisposedException, is a defect that must reach the fuzzer
            return;
        }

        var context = new FuzzContext();
        file.Run(context, new ByteArrayFileContainer(EntryNames));
        context.AssertNoUnexpectedFailure();
    }
}
