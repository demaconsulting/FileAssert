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

using DemaConsulting.FileAssert.Cli;
using DemaConsulting.FileAssert.Configuration;
using DemaConsulting.FileAssert.Utilities;

namespace DemaConsulting.FileAssert.Modeling;

/// <summary>
///     Applies text content rules to a file by reading it as UTF-8 text.
/// </summary>
internal sealed class FileAssertTextAssert
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FileAssertTextAssert"/> class.
    /// </summary>
    /// <param name="rules">The list of content rules to apply.</param>
    /// <param name="limits">The fixed limits that bound the content read.</param>
    private FileAssertTextAssert(IReadOnlyList<FileAssertRule> rules, InputLimits limits)
    {
        Rules = rules;
        _limits = limits;
    }

    /// <summary>
    ///     The fixed limits that bound the content read.
    /// </summary>
    private readonly InputLimits _limits;

    /// <summary>
    ///     Gets the list of content rules to apply to each file.
    /// </summary>
    internal IReadOnlyList<FileAssertRule> Rules { get; }

    /// <summary>
    ///     Creates a new <see cref="FileAssertTextAssert"/> from the provided rule data.
    /// </summary>
    /// <param name="data">The list of rule data objects from YAML configuration.</param>
    /// <param name="regexTimeout">
    ///     The evaluation timeout of the regular expression rules, or null for <see cref="RegexTimeout.Default"/>.
    ///     Production code never passes a value; it exists so that tests can provoke a timeout quickly.
    /// </param>
    /// <param name="limits">
    ///     The fixed limits that bound the content read, or null for <see cref="InputLimits.Default"/>. Production
    ///     code never passes a value; it exists so that tests and the fuzz harness can use small limits.
    /// </param>
    /// <returns>A new <see cref="FileAssertTextAssert"/> instance.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the list holds no rule (it would check nothing) or when a rule is invalid.
    /// </exception>
    internal static FileAssertTextAssert Create(
        IEnumerable<FileAssertRuleData> data, TimeSpan? regexTimeout = null, InputLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        var rules = data.Select(rule => FileAssertRule.Create(rule, regexTimeout)).ToList();

        // A list with no rule would check nothing
        if (rules.Count == 0)
        {
            throw new InvalidOperationException("Text assertion must specify at least one rule");
        }

        return new FileAssertTextAssert(rules.AsReadOnly(), limits ?? InputLimits.Default);
    }

    /// <summary>
    ///     Reads the entry content as UTF-8 text and applies all configured rules, reporting violations.
    /// </summary>
    /// <remarks>
    ///     At most <see cref="InputLimits.MaxContentBytes"/> bytes are read; a larger entry fails the file with a
    ///     message that names the limit, and no rule is applied to a truncated text.
    /// </remarks>
    /// <param name="context">The context used for reporting errors.</param>
    /// <param name="container">The container from which the entry is opened.</param>
    /// <param name="entryPath">The relative path of the entry to validate.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="context"/>, <paramref name="container"/>, or
    ///     <paramref name="entryPath"/> is null.
    /// </exception>
    internal void Run(IContext context, IFileContainer container, string entryPath)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(entryPath);

        // Compute the display path once for use in error messages
        var displayPath = container.GetDisplayPath(entryPath);

        // Read the entry content as UTF-8 text for rule evaluation, within the fixed size limit
        string content;
        try
        {
            using var stream = container.OpenEntry(entryPath);
            using var reader = InputLimits.OpenReader(stream, _limits.MaxContentBytes, "The text content");
            content = reader.ReadToEnd();
        }
        catch (InputLimitException ex)
        {
            // A fixed limit is a failure of this file, and the message names the limit and its value
            context.WriteError($"File '{displayPath}' could not be read as text: {MessageText.Sanitize(ex.Message)}");
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.WriteError($"File '{displayPath}' could not be read as text");
            return;
        }
        catch (InvalidDataException ex)
        {
            // Corrupt archive data is a failure of this file, with the reason
            context.WriteError($"File '{displayPath}' could not be read as text: {MessageText.Sanitize(ex.Message)}");
            return;
        }

        // Apply each rule to validate the file content
        foreach (var rule in Rules)
        {
            rule.Apply(context, displayPath, content);
        }
    }
}
