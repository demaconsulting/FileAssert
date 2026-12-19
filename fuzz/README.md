# FileAssert Fuzz Testing

This folder holds the fuzz testing of FileAssert: a harness with ten targets, the seed corpora, the libFuzzer
dictionaries, and `run-fuzz.ps1`, which builds, instruments, and runs them. The harness is deliberately outside
`DemaConsulting.FileAssert.slnx` and outside the project roots of `build.ps1`, so the normal build and test runs never
build it. What the normal build does run is the replay of every committed seed (`Fuzz/FuzzCorpusReplayTests.cs`).

## Approach

FileAssert reads files that it does not control. A *target* is one real code path of FileAssert driven by one input:

- A target returns normally when the input was handled, including when FileAssert reports it as a failed assertion or
  as a configuration error, which is the documented outcome for a bad input.
- A target throws when FileAssert threw something it does not document for that input, or when the safety net that
  contains an unexpected failure to one file reported it through `IContext.WriteUnexpectedError` (the failure reads
  `failed unexpectedly` to a user). The net is right for a user and wrong for a fuzzer, so the fuzzer must treat every
  contained surprise as a defect.
- A hang, an out-of-memory condition, and a stack overflow cannot be caught. They are found by the limits of the
  driver (`-timeout=30` seconds, `-rss_limit_mb=4096`, and the .NET heap limit, all set by `run-fuzz.ps1`, which the
  scheduled workflow runs) and are the main findings of the PDF, zip, and YAML targets. The replay tests in the normal
  build enforce a time deadline of 30 seconds per seed (a hang fails the test and names the seed) but do not isolate
  memory exhaustion: that is caught by the scheduled libFuzzer runs, not by the normal test run.

**SharpFuzz** instruments the assemblies under test (FileAssert, YamlDotNet, HtmlAgilityPack, PdfKit, FileScope), so
that **libFuzzer** (`libfuzzer-dotnet`) can mutate inputs toward new branches. The assembly that holds the loop
(`DemaConsulting.FileAssert.Fuzz`) must never be instrumented: that crashes the process at start-up. The target code is
therefore in the harness and the code under test is in the instrumented libraries.

## Targets

- `config`: `FileAssertConfig.Parse`, which is the schema check, the deserialization, and the creation of every test,
  glob, and regular expression. Handled by design: the configuration errors that `Program.IsExpectedError` names.
- `text`: `FileAssertTextAssert` with one rule of each kind.
- `xml`: `FileAssertXmlAssert` with XPath queries.
- `html`: `FileAssertHtmlAssert` with XPath queries.
- `json`: `FileAssertJsonAssert` with dot-notation paths.
- `yaml`: `FileAssertYamlAssert` with dot-notation paths (the document that is checked, not the configuration).
- `zip`: `FileAssertFile` with nested `zip:` blocks, so the archive reader, the nested archives, and the content
  checks are all reached.
- `pdf`: `FileAssertPdfAssert` with every check, including the signature checks (offline chain policy, no network).
- `environment-template`: `EnvironmentTemplate.Parse` and `TryResolve`; a canary proves that no message contains the
  template text. Handled by design: `FormatException`.
- `glob`: `FileAssertFile.Create` and `Run` with the input as the pattern, against 25 odd entry names. Handled by
  design: `InvalidOperationException` for an invalid pattern.

For the content and PDF targets, a failed assertion is written to the context and is handled by design.

The text, xml, html, json, yaml, and zip targets use the small `InputLimits.Fuzz` profile (1 MiB of content, documents,
and nested archive; 16 MiB expanded and 10,000 entries per archive; 1,000 levels of nesting), so that an execution
stays cheap and its memory low. A limit that an input exceeds is the documented outcome (a failed file that names the
limit); a corpus of oversize inputs only shows that the limits work. The production limits are larger and fixed.
The XML target includes the queries that select no elements (`count(//*)`, `//@id`, `//text()`), which make the
XPath evaluator throw `InvalidOperationException`; the per-file failure containment of the XML assert handles them.

## Running

Run the script from any folder:

```text
pwsh ./fuzz/run-fuzz.ps1 -Help
pwsh ./fuzz/run-fuzz.ps1 -Mode Replay -Target All      # the committed seeds and saved crashes, no fuzzer, any OS
pwsh ./fuzz/run-fuzz.ps1 -Target xml -Duration 60      # one target for one minute
pwsh ./fuzz/run-fuzz.ps1 -Target All -Duration 600     # every target, ten minutes each
pwsh ./fuzz/run-fuzz.ps1 -Mode Build                   # only publish and instrument the harness
```

The script publishes the harness to `fuzz/bin/plain` with `-p:TargetFrameworks=net10.0` (mandatory: FileAssert
multi-targets `net10.0` and `net11.0`, and a machine without the .NET 11 SDK cannot restore it otherwise; the property
is harmless on a machine that has it), instruments a copy in `fuzz/bin/instrumented`, downloads the pinned
`libfuzzer-dotnet` release into `fuzz/.tools` (the tag and the SHA-256 are in the script; a mismatch stops it), and
fuzzes each target with a working corpus under `fuzz/work/corpus/{target}` that starts from the committed seeds. Crash
artifacts are saved under `fuzz/work/crashes/{target}`, the log under `fuzz/work/{target}.log`. The exit code is 1 when
an artifact was saved, and the script prints the exact `replay` command for each.

Where to run it:

- **Linux and WSL**: fully supported (the verified setup is Ubuntu 24.04 on WSL2 with the .NET 10 SDK and PowerShell).
  On WSL, clone the repository on the WSL file system, not under `/mnt/c`: that file system is very slow for the build
  and for the many small files of a fuzz run.
- **Windows**: the script uses the Windows release of the driver; it needs the .NET 10 SDK or later.
- **GitHub Actions**: the scheduled workflow `.github/workflows/fuzz.yaml` runs the script for every target and uploads
  the artifacts.
- **macOS**: only `-Mode Replay` and `-Mode Build`; the driver has no macOS release.

The libFuzzer limits are fixed in the script: an input that runs for 30 seconds is a hang (above the 10-second regular
expression timeout of FileAssert), and the .NET heap is capped at 4 GiB so that a runaway allocation is an exception
(a crash artifact) instead of a stalled machine. The longest input is 16 KiB for `config`, 256 KiB for `zip` and `pdf`,
and 64 KiB for the others.

## Without the script

The equivalent commands, for a machine where PowerShell is not available:

```text
dotnet tool restore
dotnet publish fuzz/DemaConsulting.FileAssert.Fuzz -c Release -p:TargetFrameworks=net10.0 -o fuzz/bin/plain
cp -r fuzz/bin/plain fuzz/bin/instrumented
ls fuzz/bin/instrumented/*.dll | grep -Ev '/(DemaConsulting.FileAssert.Fuzz|SharpFuzz.*|System.*|dnlib).dll$' \
  | xargs -n1 dotnet sharpfuzz
mkdir -p fuzz/work/corpus/xml fuzz/work/crashes/xml && cp fuzz/corpus/xml/* fuzz/work/corpus/xml/
FILEASSERT_FUZZ_TARGET=xml DOTNET_GCHeapHardLimit=0x100000000 ./fuzz/.tools/libfuzzer-dotnet-ubuntu \
  -max_total_time=60 -timeout=30 -max_len=65536 -dict=fuzz/dict/xml.dict -artifact_prefix=fuzz/work/crashes/xml/ \
  --target_path=dotnet --target_arg=$PWD/fuzz/bin/instrumented/DemaConsulting.FileAssert.Fuzz.dll \
  fuzz/work/corpus/xml fuzz/corpus/xml
dotnet fuzz/bin/plain/DemaConsulting.FileAssert.Fuzz.dll replay xml fuzz/work/crashes/xml
```

## Triage of a finding

1. Reproduce it: `dotnet fuzz/bin/plain/DemaConsulting.FileAssert.Fuzz.dll replay {target} {artifact}` (the script
   prints the command). The stack trace tells whether the defect is in FileAssert or in a third-party library.
2. Minimize it: run libFuzzer with `-minimize_crash=1` on the artifact, or reduce it by hand.
3. Fix it (a FileAssert defect), or contain it in FileAssert (a third-party defect: an input or depth cap, or a per-file
   failure) and record it in the log below.
4. Keep the minimized input as `fuzz/corpus/{target}/regression-{short-id}.seed` and add a named unit test that asserts
   the clean per-file failure. The seeds are binary: they are marked `binary` in `.gitattributes` so that line
   endings are never rewritten, and they must stay small (a few kilobytes) and free of secrets.
5. Regenerate the starting seeds with `dotnet fuzz/bin/plain/DemaConsulting.FileAssert.Fuzz.dll seed fuzz/corpus`
   (the seeds named `regression-*` and `found-*` are kept). Signed seeds use a certificate that exists only in memory;
   never commit a key.

## Third-party findings

Defects of the libraries that FileAssert uses are not fixed here; FileAssert must contain them, and the repro is kept.
With `FUZZ_REPORT_THIRD_PARTY=1`, the PDF target also prints what PdfKit threw, once per distinct kind. Every finding
below is contained: its minimized input is a `regression-*.seed` that the replay tests run, and a named unit test
asserts the clean failure of that file. No issue was filed.

Found by the first smoke runs of the harness (the hardening of FileAssert has contained them):

- .NET `XmlTextReader`: an XML declaration followed by bytes that are not valid text makes `XDocument.Load` throw
  `ArgumentOutOfRangeException` from `XmlTextReaderImpl.ReadData` while the encoding is switched.
  Repro: `xml/regression-undecodable-declaration.seed` (46 bytes).
- .NET `System.Text.Json`: a property name that ends with an incomplete surrogate escape makes the property lookup
  throw `InvalidOperationException` from `JsonDocument.TryGetNamedPropertyValue`.
  Repro: `json/regression-escaped-lone-surrogate.seed` (46 bytes).
- YamlDotNet 18.1.1: a plain scalar with an invalid sequence makes the scanner throw `InvalidOperationException` from
  `Scanner.ScanPlainScalar`. Repro: `yaml/regression-malformed-plain-scalar.seed` (75 bytes).
- .NET `ZipArchive`: an entry with a corrupt local file header throws `InvalidDataException` when the entry is opened.
  Repro: `zip/regression-corrupt-local-header.seed` (391 bytes).

Found by the campaign (YamlDotNet 18.1.1, all in `YamlStream.Load`):

- `ArgumentException` ("The current event is of an unsupported type", parameter `parser`) from
  `YamlNode.ParseNode`, reached through `YamlMappingNode.Load`: an alias after a NUL character in a plain scalar.
  Minimized input `3A 20 FF 00 2A FF` (base64 `OiD/ACr/`, 6 bytes); as text, `": a\0*b"`. Contained by the YAML assert,
  which fails the file. Repro: `yaml/regression-argument-exception.seed`.
- **Stack overflow** (the process ends, nothing can catch it): `YamlAliasNode.Equals` calls itself (it calls
  `Equals(other)` where `other` is a `YamlAliasNode`, which binds to the same method) when the node loader resolves a
  mapping key that is an alias of an anchor that is defined *later* in the document, in a mapping with at least two
  entries. Minimized input `a: 1\n*b: &b 1\n` (hex `61 3A 20 31 0A 2A 62 3A 20 26 62 20 31 0A`, 14 bytes); stack:
  `YamlAliasNode.Equals`
  repeated about 87,000 times, under `YamlMappingNode.ResolveAliases`, `DocumentLoadingState.ResolveAliases`,
  `YamlDocument..ctor`. Found twice: through the YAML target and through the config target (the configuration schema
  check loads the same way). Repro: `yaml/regression-forward-alias-key.seed`,
  `config/regression-forward-alias-key.seed`.
- **Stack overflow**: `YamlMappingNode.GetHashCode` recurses without end from `YamlMappingNode.Load` (`TryAdd`) when
  a mapping key is an alias of a collection that contains itself (an alias of an anchor that is still open). Minimized
  input (32 bytes, base64 `JmJhc2UKICA6ICoBICpiYXNlCiAgOiAqYmFzZQogIDo=`): `&base\n  : *\x01 *base\n  : *base\n  :`.
  Repro: `yaml/regression-collection-alias-key.seed`, `config/regression-collection-alias-key.seed`.

The two stack overflows are contained by `SafeYamlLoader` (Utilities), through which the YAML assert and the
configuration check load: an alias inside a mapping key must refer to a scalar that is defined earlier, otherwise the
document fails as a YAML error with the position of the alias. The rule is on the parser events, before the node
loader sees the document, and needs no model of the library's internals.

PdfKit: no finding in two runs of 30 minutes (3.5 million executions): every malformed PDF failed cleanly or passed.

## Campaign results

The campaign ran in WSL (Ubuntu 24.04 on WSL2, 28 cores, .NET 10.0.116, a clone on the ext4 file system), with every
library under test instrumented by SharpFuzz 2.3.0 (FileAssert, FileScope, PdfKit Core/Layout/Signing,
HtmlAgilityPack, YamlDotNet) and libFuzzer from the pinned `libfuzzer-dotnet` release, each target as its own
process, in parallel. The `cov:` counter of libFuzzer is the counter of the driver itself (2 or 3 in every run); the
size of the covered feature set is `ft:`.

The runs below are the runs on the final code; the runs before a fix are listed only where they found something. A
target counts as clean when it ran for the whole time without an artifact. The second run of a target continues from
the corpus of the first; the two yaml runs are independent processes.

| Target | Run | Executions | Exec/s | ft | Corpus |
| :----- | :-- | ---: | ---: | ---: | :----- |
| config | 30 min | 6,363,335 | 3,533 | 25,586 | 2,122 / 1,316 KB |
| text | 10 min | 4,844,715 | 8,061 | 77 | 7 / 43 B |
| text | 10 min | 6,473,916 | 10,771 | 77 | 6 / 39 B |
| xml | 10 min | 3,486,893 | 5,801 | 141 | 17 / 3.7 KB |
| xml | 10 min | 4,540,620 | 7,555 | 141 | 17 / 3.6 KB |
| html | 10 min | 972,765 | 1,618 | 8,671 | 1,192 / 1,076 KB |
| html | 10 min | 1,783,576 | 2,967 | 8,910 | 1,105 / 959 KB |
| json | 10 min | 3,237,403 | 5,386 | 175 | 23 / 607 B |
| json | 10 min | 4,340,396 | 7,221 | 175 | 22 / 491 B |
| yaml | 30 min | 9,588,258 | 5,323 | 17,349 | 1,940 / 1,193 KB |
| yaml | 30 min | 9,209,010 | 5,113 | 18,131 | 2,050 / 930 KB |
| zip | 30 min | 10,575,618 | 5,872 | 17,916 | 1,460 / 908 KB |
| zip | 30 min | 10,591,186 | 5,880 | 19,471 | 1,090 / 673 KB |
| pdf | 30 min | 1,665,750 | 924 | 51,276 | 3,309 / 5,645 KB |
| pdf | 30 min | 1,812,739 | 1,006 | 58,136 | 3,083 / 4,518 KB |
| environment-template | 10 min | 4,159,151 | 6,920 | 451 | 99 / 11 KB |
| environment-template | 10 min | 5,592,938 | 9,306 | 451 | 91 / 9.6 KB |
| glob | 10 min | 3,037,318 | 5,053 | 2,068 | 396 / 63 KB |
| glob | 10 min | 4,119,787 | 6,854 | 2,071 | 358 / 70 KB |

The config target also ran for 10 minutes (1,982,413 executions) before the first stack overflow was fixed, and again
until the overflow found it (4.4 million executions); the 30-minute run is the clean one.

What the numbers say. The text, xml, json, and environment-template targets saturate within seconds: the code of
FileAssert that they reach is small, and the parsers behind them (`System.Text.Json`, `XmlReader`, the regular
expression engine, `ZipArchive`) are .NET framework assemblies that cannot be instrumented (they are ReadyToRun images,
and SharpFuzz stops with "Cannot instrument mixed-mode assemblies"), so the fuzzer mutates without feedback from them.
They are still worth their cost: they run millions of hostile inputs through the real containment code. The coverage
feedback is real for config, yaml, html, zip, glob, and pdf (FileAssert, YamlDotNet, HtmlAgilityPack, FileScope, and
PdfKit are instrumented), and the corpora of yaml, config, zip, and pdf were still growing at the end of the runs.

Findings, by target:

- yaml: three (the `ArgumentException`, and the two stack overflows of the previous section); fixed and re-run clean.
- config: the first stack overflow, through the configuration schema check; fixed and re-run clean.
- Every other target: no crash, hang, out-of-memory, or slow input in any run.

## Memory and time at the production limits

The fixed production limits (`InputLimits.Default`) were checked with the real command line on Linux, one file at the
limit per run (peak resident set size and wall time of the whole process, including about 40 MB for the runtime):

| Input | Peak memory | Time | Result |
| :---- | ---: | ---: | :----- |
| XML 16 MiB, 700,000 elements with attributes | 271 MB | 2.4 s | checked |
| XML 16 MiB, 4.2 million empty elements | 374 MB | 3.6 s | checked |
| XML 16 MiB, 999 levels, 4.2 million siblings | 390 MB | 9.9 s | checked (`//*`) |
| XML 1,000 and 1,001 levels | 46 MB | 0.2 s | checked; limit failure |
| HTML 16 MiB, 2.4 million empty elements | 1,333 MB | 8.9 s | checked |
| HTML 16 MiB, 999 levels, 2 million siblings | 110 MB | 0.4 s | failed by HtmlAgilityPack's depth limit |
| YAML 16 MiB, 4.2 million sequence items | 626 MB | 4.0 s | checked |
| YAML 15 MiB, 1.3 million mapping pairs | 589 MB | 3.9 s | checked |
| YAML 16 MiB, 5.6 million empty flow sequences | 840 MB | 5.6 s | checked |
| YAML, 7 levels of aliases of 9 (billion laughs) | 41 MB | 0.2 s | checked; aliases are not expanded |
| JSON 64 MiB, 33 million numbers | 1,152 MB | 2.2 s | checked |
| JSON 8 MiB, 700,000 properties | 98 MB | 0.4 s | checked |
| Text 64 MiB, 33 million lines, two rules | 1,550 MB | 10.8 s | a regex timed out after 10 s: contained |
| Text 64 MiB on one line | 305 MB | 0.5 s | checked |
| Zip, 500,000 entries (45 MB), text check of each | 526 MB | 10.2 s | checked |
| Zip, 500,001 entries | 230 MB | 1.0 s | failed with the entry limit |
| Zip, one entry of 2 GiB of zeros (2 MB), as text | 181 MB | 0.5 s | failed with the content limit |

No input needed more than 1.6 GB. The longest run, 43 seconds, was `//a[contains(.,'x')]` on the 999-level XML: an XPath
that visits the 4.2 million siblings below each of 999 nested elements, a cost that the query of the user decides.
No limit was lowered. HTML (about 550 bytes per element for the tree) and text (the content and its lines) use the most
memory; a machine that runs FileAssert over files of such size needs a few gigabytes free.

## Corpus

The campaign added 60 small inputs (14 KB in total) as `found-*.seed` files, chosen from the merged corpora of the
runs (`libFuzzer -merge`), spread over the sizes, and the seeds of the three crashes as `regression-*.seed` files.
Both kinds are replayed by the normal tests and kept when the generated seeds are regenerated.
