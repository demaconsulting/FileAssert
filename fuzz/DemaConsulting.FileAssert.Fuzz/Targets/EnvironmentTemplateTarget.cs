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

using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Fuzz target for the environment variable templates of the PDF <c>password</c> option.
/// </summary>
/// <remarks>
///     <para>
///         The template may be a secret, so the unit promises that nothing it reports contains the text. The target
///         checks the promise with a canary: it parses the input behind a fixed marker string and requires that the
///         marker never appears in an exception message, in the text of an exception, or in the text of the template
///         object. (Checking the input itself would be wrong: a short input can legitimately appear inside a fixed
///         message.)
///     </para>
///     <para>
///         It also checks that an input without a dollar sign resolves to itself.
///     </para>
/// </remarks>
internal static class EnvironmentTemplateTarget
{
    /// <summary>A marker that no message of the unit can contain by chance; the secret stand-in.</summary>
    private const string Canary = "kX7!secret-canary!";

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the template text, read as UTF-8.</param>
    /// <exception cref="FuzzCrashException">Thrown when the unit leaks the text or resolves a literal wrongly.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        var text = Canary + TargetSupport.Decode(data);

        EnvironmentTemplate template;
        try
        {
            template = EnvironmentTemplate.Parse(text);
        }
        catch (FormatException ex)
        {
            // A malformed reference is a documented error, but its description must not carry the text
            if (ex.Message.Contains(Canary, StringComparison.Ordinal) || ex.ToString().Contains(Canary, StringComparison.Ordinal))
            {
                throw new FuzzCrashException("The message of a malformed environment variable reference contains the template text");
            }

            return;
        }

        if (template.ToString().Contains(Canary, StringComparison.Ordinal))
        {
            throw new FuzzCrashException("The text of an environment template contains the template text");
        }

        var resolved = template.TryResolve(name => name.Length % 2 == 0 ? "value" : null, out var value, out var undefinedName);
        CheckResolution(text, resolved, value, undefinedName);
    }

    /// <summary>
    ///     Checks the outcome of resolving a template.
    /// </summary>
    /// <param name="text">The text that was parsed.</param>
    /// <param name="resolved">Whether every referenced variable was defined.</param>
    /// <param name="value">The resolved text.</param>
    /// <param name="undefinedName">The first undefined variable, or null.</param>
    /// <exception cref="FuzzCrashException">Thrown when the outcome is inconsistent.</exception>
    private static void CheckResolution(string text, bool resolved, string value, string? undefinedName)
    {
        // A failed resolution names the variable and returns no text; a successful one names none
        if (resolved == (undefinedName != null) || (!resolved && value.Length != 0))
        {
            throw new FuzzCrashException("The resolution of an environment template is inconsistent");
        }

        // Text without a dollar sign has no reference and no escape, so it resolves to itself
        if (!text.Contains('$') && (!resolved || value != text))
        {
            throw new FuzzCrashException("A template without a dollar sign did not resolve to itself");
        }
    }
}
