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

using System.Text;

namespace DemaConsulting.FileAssert.Fuzz.Seeds;

/// <summary>
///     Generates the seed corpora: small, valid inputs that give the fuzzer a start inside every parser.
/// </summary>
/// <remarks>
///     <para>
///         A seed is written as <c>{folder}/{target}/{name}.seed</c>. The extension is deliberate: the seeds are
///         binary or hostile-looking by design and must not be picked up by the spell checker, the YAML linter, the
///         Markdown linter, or the review tracking, which select files by extension.
///     </para>
///     <para>
///         Every seed is small (a few kilobytes) and contains no secret. The signed PDF is signed with a
///         certificate that exists only in memory for the duration of the call; only the signed document is written,
///         never a key. The seeds of the text formats are literals; the PDF and zip seeds are built with the writers
///         of the libraries, so they are valid for the version in use.
///     </para>
/// </remarks>
internal static class SeedGenerator
{
    /// <summary>
    ///     Writes every seed of every target under a folder, replacing the seeds that are already there.
    /// </summary>
    /// <param name="folder">The corpus folder; a subfolder is created for each target.</param>
    /// <returns>The number of seed files written.</returns>
    internal static int Generate(string folder)
    {
        var seeds = TextSeeds().Concat(PdfSeeds.All()).Concat(ArchiveSeeds.All()).ToList();

        // Replace the generated seeds of every target, so a renamed or removed seed does not linger. Seeds that
        // were added by hand are kept: regressions (regression-*.seed) and the inputs that the fuzz campaign found
        // interesting (found-*.seed).
        foreach (var targetFolder in seeds.Select(seed => Path.Combine(folder, seed.Target)).Distinct())
        {
            Directory.CreateDirectory(targetFolder);
            Directory.EnumerateFiles(targetFolder, "*.seed")
                .Where(path => !IsKeptSeed(Path.GetFileName(path)))
                .ToList()
                .ForEach(File.Delete);
        }

        seeds.ForEach(seed => File.WriteAllBytes(Path.Combine(folder, seed.Target, seed.Name + ".seed"), seed.Data));
        return seeds.Count;
    }

    /// <summary>
    ///     Tells whether a seed file was added by hand and must survive the regeneration of the generated seeds.
    /// </summary>
    /// <param name="fileName">The file name of the seed.</param>
    /// <returns>True for a regression seed and for a seed that the fuzz campaign found.</returns>
    private static bool IsKeptSeed(string fileName) =>
        fileName.StartsWith("regression-", StringComparison.Ordinal) ||
        fileName.StartsWith("found-", StringComparison.Ordinal);

    /// <summary>
    ///     A seed: the target it belongs to, its file name without extension, and its bytes.
    /// </summary>
    /// <param name="Target">The name of the target.</param>
    /// <param name="Name">The file name without the extension.</param>
    /// <param name="Data">The bytes of the seed.</param>
    internal readonly record struct Seed(string Target, string Name, byte[] Data);

    /// <summary>
    ///     Creates a seed from text.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    /// <param name="name">The file name without the extension.</param>
    /// <param name="text">The text, written as UTF-8 without a byte order mark.</param>
    /// <returns>The seed.</returns>
    internal static Seed FromText(string target, string name, string text) =>
        new(target, name, new UTF8Encoding(false).GetBytes(text));

    /// <summary>
    ///     Creates the seeds of the formats that are text.
    /// </summary>
    /// <returns>The seeds of the configuration, text, XML, HTML, JSON, YAML, environment template, and glob targets.</returns>
    private static IEnumerable<Seed> TextSeeds() =>
        ConfigSeeds().Concat(DocumentSeeds()).Concat(SmallSeeds());

    /// <summary>
    ///     Creates the seeds of the configuration target.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> ConfigSeeds()
    {
        yield return FromText("config", "minimal", "tests:\n  - name: minimal\n    files:\n      - pattern: \"*.txt\"\n        text:\n          - contains: \"hello\"\n");
        yield return FromText(
            "config",
            "sizes-and-counts",
            "tests:\n  - name: counts\n    tags: [smoke, fast]\n    files:\n      - pattern: \"**/*.log\"\n        min: 1\n        max: 10\n        min-size: 1\n        max-size: 1048576\n      - pattern: \"data/\"\n        count: 0\n");
        yield return FromText(
            "config",
            "documents",
            "tests:\n  - name: documents\n    files:\n      - pattern: \"a.xml\"\n        xml:\n          - query: \"//item\"\n            min: 1\n      - pattern: \"a.html\"\n        html:\n          - query: \"//a[@href]\"\n            count: 2\n      - pattern: \"a.json\"\n        json:\n          - query: \"a.b\"\n            min: 1\n      - pattern: \"a.yaml\"\n        yaml:\n          - query: \"name\"\n            max: 1\n");
        yield return FromText(
            "config",
            "pdf-checks",
            "tests:\n  - name: pdf\n    files:\n      - pattern: \"*.pdf\"\n        pdf:\n          password: \"${PDF_PASSWORD}\"\n          metadata:\n            - field: Title\n              contains: \"Report\"\n          pages:\n            min: 1\n          version:\n            min: \"1.4\"\n          conformance:\n            pdfa: \"3b\"\n          signatures:\n            count:\n              min: 1\n            valid: true\n");
        yield return FromText(
            "config",
            "zip-nested",
            "tests:\n  - name: zip\n    files:\n      - pattern: \"*.zip\"\n        zip:\n          files:\n            - pattern: \"**/*.txt\"\n              text:\n                - matches: \"v[0-9]+\"\n            - pattern: \"inner.zip\"\n              zip:\n                files:\n                  - pattern: \"*.xml\"\n");
        yield return FromText("config", "unknown-key", "tests:\n  - name: bad\n    files:\n      - pattern: \"*.txt\"\n        mincount: 1\n");
        yield return FromText("config", "empty-section", "tests:\n  - name: empty\n    files:\n      - pattern: \"*.txt\"\n        text:\n");
        yield return FromText("config", "many-schema-errors", ManySchemaErrors());
        yield return FromText(
            "config",
            "unknown-key-control",
            "\"bad\\nkey\": 1\n\"esc\\u001B-key\": 2\n\"rtl\\u202E-key\": 3\n\"tag\\rkey\": 4\ntests:\n  - name: control\n    description: \"escape \\u001B[31m and bidi \\u202E done\"\n    files:\n      - pattern: \"*.txt\"\n        \"min\\tsize\": 1\n");
        yield return FromText(
            "config",
            "description",
            "tests:\n  - name: folded\n    description: \"A description that\n      continues on a second line\"\n    files:\n      - pattern: \"*.txt\"\n  - name: block\n    description: |\n      Literal block\n      with two lines\n    files:\n      - pattern: \"*.md\"\n");
        yield return FromText("config", "description-blank", "tests:\n  - name: blank\n    description: \"   \"\n    files:\n      - pattern: \"*.txt\"\n");
        yield return FromText(
            "config",
            "unknown-key-tagged-value",
            "bogus: !custom\n  inner: !other x\n  list:\n    - !third y\ntests:\n  - name: tagged\n    files:\n      - pattern: \"*.txt\"\n        pdf: !custom {}\n");
        yield return FromText(
            "config",
            "tags-in-complex-keys-and-shapes",
            "? [!custom a, {k: !other b}]\n: &anchor !third {x: 1}\nalias: *anchor\ntests:\n  - name: shapes\n    tags: [[!custom x], {y: !other z}]\n    ? !key [!deep {n: !leaf v}]\n    : 1\n    files:\n      - pattern: [!custom \"*.txt\"]\n");
        yield return FromText(
            "config",
            "name-multi-line",
            "tests:\n  - name: |\n      first line\n      second line\n    files:\n      - pattern: \"*.txt\"\n  - name: \"tab\\there\\u2028and separator\"\n    files:\n      - pattern: \"*.md\"\n");
        yield return FromText(
            "config",
            "yaml-features",
            "# a comment\nanchors:\n  base: &base\n    pattern: \"*.md\"\ntests:\n  - name: \"quoted: name\"\n    files:\n      - <<: *base\n        text:\n          - does-not-contain-regex: 'TODO|FIXME'\n");
    }

    /// <summary>
    ///     Creates the text of a configuration with more schema errors than a report lists, so that the cap and the
    ///     <c>... and N more</c> line are reached: twenty-five unknown keys (one of them close to a known key) and
    ///     one empty section.
    /// </summary>
    /// <returns>The configuration text.</returns>
    private static string ManySchemaErrors()
    {
        var text = new StringBuilder("tests:\n  - name: many\n    files:\n      - pattern: \"*.txt\"\n        szie: 1\n");
        for (var index = 1; index < 25; index++)
        {
            text.Append("        unknown-").Append(index).Append(": 1\n");
        }

        return text.Append("        text:\n").ToString();
    }

    /// <summary>
    ///     Creates the seeds of the text, XML, HTML, JSON, and YAML targets.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> DocumentSeeds()
    {
        yield return FromText("text", "log", "2026-12-18 10:00:01 info started\n2026-12-18 10:00:02 error: disk full\npassword = hunter2\n");
        yield return FromText("text", "plain", "a plain text file\nwith two lines\n");
        yield return FromText("text", "unicode", "caf\u00e9 \u65e5\u672c\u8a9e \U0001F600 a\r\nline\u2028separator\n");
        yield return FromText("text", "settings", "name = value\nerror:   none\nversion=1.2.3\n");

        yield return FromText("xml", "document", "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root id=\"r\"><a id=\"1\" x=\"y\">text x</a><b>two</b><item/><item/></root>\n");
        yield return FromText("xml", "namespaces", "<ns:root xmlns:ns=\"urn:fuzz\" xmlns=\"urn:default\"><ns:a ns:id=\"1\"/><b>t</b><!-- comment --><?pi data?><![CDATA[<raw>]]></ns:root>");
        yield return FromText("xml", "doctype", "<?xml version=\"1.0\"?>\n<!DOCTYPE root [\n  <!ENTITY e \"expansion\">\n  <!ENTITY f \"&e;&e;&e;\">\n]>\n<root>&f;</root>\n");
        yield return FromText("xml", "xhtml", "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">\n<html xmlns=\"http://www.w3.org/1999/xhtml\"><body><a href=\"x\">x</a></body></html>");
        yield return FromText("xml", "nested", "<a><b><c><d><e><f><g><h id=\"deep\">x</h></g></f></e></d></c></b></a>");

        yield return FromText("html", "page", "<!DOCTYPE html>\n<html><head><title>Page</title><script>var a = 1;</script></head><body class=\"main\"><p>One <span>two</span></p><a href=\"/x\">x</a></body></html>\n");
        yield return FromText("html", "malformed", "<div><p>unclosed <b>bold <i>italic</div></p><a href=x>no quotes<table><tr><td>cell");
        yield return FromText("html", "entities", "<p class=\"a b\">&amp; &lt; &#169; &unknown; <br/> <img src=a.png alt=''></p>");
        yield return FromText("html", "nested", "<div><div><div><div><div><span class=\"x\"><p>deep</p></span></div></div></div></div></div>");

        yield return FromText("json", "object", "{\"name\":\"fuzz\",\"a\":{\"b\":{\"c\":{\"d\":1}}},\"items\":[1,2,{\"x\":null}],\"flag\":true}");
        yield return FromText("json", "array", "[{\"name\":\"a\"},{\"name\":\"b\"},[],{}]");
        yield return FromText("json", "escapes", "{\"name\":\"\\u00e9\\n\\\"q\\\"\",\"a\":{\"b\":1.5e10},\"$\":\"dollar\",\"\":\"empty\"}");
        yield return FromText("json", "nested", "[[[[[[[[[[[[[[[[1]]]]]]]]]]]]]]]]");

        yield return FromText("yaml", "mapping", "name: fuzz\na:\n  b:\n    c:\n      d: 1\nitems:\n  - one\n  - two: 2\n");
        yield return FromText("yaml", "anchors", "base: &base\n  name: x\nderived:\n  <<: *base\n  extra: [1, 2, 3]\nalias: *base\n");
        yield return FromText("yaml", "multi-document", "name: first\n---\nname: second\n...\n");
        yield return FromText("yaml", "flow", "{name: \"quoted\", items: [a, b, {c: d}], a: {b: null}}\n");
    }

    /// <summary>
    ///     Creates the seeds of the environment template and glob targets.
    /// </summary>
    /// <returns>The seeds.</returns>
    private static IEnumerable<Seed> SmallSeeds()
    {
        yield return FromText("environment-template", "plain", "plain text");
        yield return FromText("environment-template", "reference", "${HOME}/x-${AB_1}");
        yield return FromText("environment-template", "escape", "cost: $${not-a-reference} and $5");
        yield return FromText("environment-template", "unterminated", "start ${open");
        yield return FromText("environment-template", "bad-name", "${1x} ${a-b} ${}");

        yield return FromText("glob", "recursive", "**/*.txt");
        yield return FromText("glob", "wildcards", "dir/sub/*.[tT]?t");
        yield return FromText("glob", "folder", "dir/");
        yield return FromText("glob", "anchored", "/a.txt");
        yield return FromText("glob", "hidden", "**/.hidden");
        yield return FromText("glob", "parent", "a/../b");
        yield return FromText("glob", "drive", "C:\\x\\*.txt");
        yield return FromText("glob", "unc", "//server/share/*.txt");
        yield return FromText("glob", "bang", "!bang");
        yield return FromText("glob", "unicode", "\u65e5\u672c\u8a9e/*.json");
        yield return FromText("glob", "deep", "a/**/b/**/c/**/*.x");
    }
}
