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
  scheduled workflow runs) and are the main findings of the PDF, zip, and YAML targets. The managed memory of the
  target is capped by the .NET heap limit (`DOTNET_GCHeapHardLimit`, 4 GiB): `libfuzzer-dotnet` runs the target as a
  child process, so `-rss_limit_mb` measures the native driver and is only a backstop, and native memory of the
  target is not capped. The replay (the `replay` command, and the replay tests in the normal build) enforces a time
  deadline of 30 seconds per input through one shared mechanism (`Targets/SeedReplay.cs`): a hang fails the replay and
  names the input, so a saved `timeout-*` artifact does not block it. The first hang ends the replay (the stuck work
  cannot be cancelled in the process, and later inputs would pile up blocked threads); replay a hanging input alone, in
  its own process, or use libFuzzer's `-timeout` for full isolation. Neither isolates memory exhaustion: that is
  caught by the scheduled libFuzzer runs, not by the normal test run.

**SharpFuzz** instruments the assemblies under test (FileAssert, SharpYaml, HtmlAgilityPack, PdfKit, FileScope,
TestResults, HelpCards), so
that **libFuzzer** (`libfuzzer-dotnet`) can mutate inputs toward new branches. The assembly that holds the loop
(`DemaConsulting.FileAssert.Fuzz`) must never be instrumented: that crashes the process at start-up. The target code is
therefore in the harness and the code under test is in the instrumented libraries.

## Targets

- `config`: `FileAssertConfig.Parse`, which is the schema check, the deserialization, and the creation of every test,
  glob, and regular expression, through the same single safe load path (`FileAssertConfig.LoadData`) that the other
  targets use for their fixed configurations. Handled by design: the configuration errors that
  `Program.IsExpectedError` names.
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
  design: `InvalidOperationException` (exactly that type, not a subtype) for an invalid pattern.

For the content and PDF targets, a failed assertion is written to the context and is handled by design.

The text, xml, html, json, yaml, zip, and pdf targets use the small `InputLimits.Fuzz` profile (1 MiB of content,
documents, and nested archive; 4 MiB of PDF file; 16 MiB expanded and 10,000 entries per archive; 1,000 levels of
nesting), so that an execution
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
expression timeout of FileAssert), and the .NET heap is capped at 4 GiB (`DOTNET_GCHeapHardLimit`, set for the target
process) so that a runaway allocation is an exception (a crash artifact) instead of a stalled machine. The script also
passes `-rss_limit_mb=4096`, which limits the native driver process and is only a backstop. The longest input is 16 KiB
for `config`, 256 KiB for `zip` and `pdf`, and 64 KiB for the others.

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
   prints the command). The replay stops an input after 30 seconds and reports it as a hang, so a `timeout-*` artifact
   returns. The stack trace tells whether the defect is in FileAssert or in a third-party library.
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
asserts the clean failure of that file. No issue was filed unless the entry says so.

The YAML library of FileAssert was replaced: the findings of the YAML targets below were made with YamlDotNet 18.1.1,
before FileAssert moved to SharpYaml, and are kept only as history. SharpYaml is instrumented like the other libraries
(the script instruments every library except the harness, SharpFuzz, and the .NET framework assemblies), and every
`regression-*` seed is still replayed against it. None of the YamlDotNet findings reproduces under SharpYaml: the
inputs now load or fail as an ordinary YAML error.

Found by the first smoke runs of the harness (the hardening of FileAssert has contained them):

- .NET `XmlTextReader`: an XML declaration followed by bytes that are not valid text makes `XDocument.Load` throw
  `ArgumentOutOfRangeException` from `XmlTextReaderImpl.ReadData` while the encoding is switched.
  Repro: `xml/regression-undecodable-declaration.seed` (46 bytes).
- .NET `System.Text.Json`: a property name that ends with an incomplete surrogate escape makes the property lookup
  throw `InvalidOperationException` from `JsonDocument.TryGetNamedPropertyValue`.
  Repro: `json/regression-escaped-lone-surrogate.seed` (46 bytes).
- YamlDotNet 18.1.1 (history): a plain scalar with an invalid sequence makes the scanner throw
  `InvalidOperationException` from `Scanner.ScanPlainScalar`. Repro: `yaml/regression-malformed-plain-scalar.seed` (75
  bytes). Reported on YamlDotNet/YamlDotNet#541.
- .NET `ZipArchive`: an entry with a corrupt local file header throws `InvalidDataException` when the entry is opened.
  Repro: `zip/regression-corrupt-local-header.seed` (391 bytes).
- .NET `ZipArchive`: an entry that is flagged as encrypted (or uses an unsupported compression method) makes
  `ZipArchiveEntry.Open` throw `NotSupportedException` ("The entry's encryption method is not supported."). Found by
  the scheduled workflow (run 50577914128, `zip` target), where the entry was itself an archive: the exception escaped
  the archive checks and was only contained by the failure containment of the file loop, which the harness reports as
  a crash. The entry is now reported as a clean failure of that file, with its reason, by `ZipFileContainer`. Not a
  denial of service; no issue filed. Repro: `zip/regression-encrypted-entry.seed` (391 bytes).
- FileAssert `YamlLoader` (found by the review of the YAML loader, not by a fuzz run): a key repeated in a YAML
  document after the first was not refused, because only the first document was checked for repeated keys. The key
  is now refused in every document, as an ordinary YAML error with a position.
  Repro: `yaml/regression-duplicate-key-later-document.seed` (62 bytes).
- FileScope 0.2.0: a pattern (or an entry name) with a lone surrogate or with U+FFFE makes `GlobPattern.Parse` (and
  `GlobPattern.IsMatch`) throw a plain `ArgumentException` ("String contains invalid Unicode code points") from the
  runtime's Unicode normalization (`PathKey.Prepare`), where FileScope documents `PathException`; the other
  noncharacters are accepted, and the behavior is the same with the ICU of Windows and of Linux. Found by the scheduled
  workflow (run 50660716012, `glob` target): the exception escaped `FileAssertFile.Create`. Contained: FileAssert
  refuses a lone surrogate and every noncharacter in a pattern itself, as an ordinary `Invalid pattern` configuration
  error, turns any `ArgumentException` of the parser into the same error, and matches an entry name that holds such a
  character with U+FFFD in its place. Not a denial of service; the issue for FileScope is not filed yet.
  Repro: `glob/regression-noncharacter-pattern.seed` (12 bytes).
- FileAssert `ZipFileContainer`: found by the scheduled workflow (run 50660716012, `zip` target, after 5.9 million
  executions): the file `fuzz.zip > inner.zip` failed as unexpected with an `ArgumentOutOfRangeException` ("Stream
  length must be non-negative and less than the maximum array length ... - origin", parameter `value`: the message of
  a memory stream that refuses a position or a length). The input is an archive of 662 bytes that holds, as a stored
  entry whose headers claim 0xFF000112 bytes (more than 4 GiB), an archive of its own. The sizes in an entry header are
  not true, and the length that the entry stream of a runtime reports (and whether it can seek at all; a stored entry is
  seekable on .NET 11 and not on .NET 10) can come from them, so the archive reader and the preflight must never be
  given a stream whose position or length come from the archive. The artifact does not reproduce by replay on .NET
  10.0.8, 10.0.15, or 10.0.16 (Windows and Linux), nor in 15 minutes of fuzzing of the code before the fix (5.2 million
  executions), so the exact frame was not seen: the exception reached the safety net of the file loop, and the harness
  did not record where it was thrown (it does now: a crash message lists the exceptions thrown while the input was
  processed, with their stack traces). Fixed by making every entry stream forward-only (it never seeks and reports no
  length or position), so that a nested archive is always read into memory by the bytes that it holds and bounded by
  `MaxNestedArchiveBytes`, never by a claim, and by reporting every argument, not-supported, or arithmetic exception
  that the archive reader raises for an archive as an invalid archive. The archive fails as
  `could not be read as a zip archive: ...`. Not a denial of service. Repro:
  `zip/regression-stored-entry-claimed-length.seed` (662 bytes).

Found by the campaign (YamlDotNet 18.1.1, all in `YamlStream.Load`; history):

- `ArgumentException` ("The current event is of an unsupported type", parameter `parser`) from
  `YamlNode.ParseNode`, reached through `YamlMappingNode.Load`: an alias after a NUL character in a plain scalar.
  Minimized input `3A 20 FF 00 2A FF` (base64 `OiD/ACr/`, 6 bytes); as text, `": a\0*b"`. Contained by the YAML assert,
  which fails the file. Repro: `yaml/regression-argument-exception.seed`. Reported as YamlDotNet/YamlDotNet#1180.
- Two **stack overflows** (the process ends, nothing can catch them) in alias handling when a mapping key is an alias.
  Both are known upstream (YamlDotNet/YamlDotNet#375 and YamlDotNet/YamlDotNet#1170) and have been reported to the
  maintainers privately with minimal reproductions; the inputs are deliberately not described here. Found through
  the YAML and config targets; the regression seeds are under `yaml/` and `config/` with names starting
  `regression-`.

With SharpYaml the YAML text is contained by `YamlLoader` (Utilities), through which the YAML assert and the
configuration load: a fixed nesting limit of 64 levels (a deeper document would overflow the stack), a fixed limit of
100,000 nodes on alias expansion (the model loader of the library has no such limit and is never used), a pass over
the whole text as events (a syntax error or an alias without an anchor in any document fails the file), and a refusal
of a repeated key. Each is an ordinary YAML error with a position. The behavior of the library that FileAssert
relies on is pinned by `Ots/SharpYamlTests.cs`, and the `yaml` and `config` targets are the fuzz evidence when the
version is bumped (see `docs/design/ots/sharpyaml.md`).

PdfKit: no finding in two runs of 30 minutes (3.5 million executions): every malformed PDF failed cleanly or passed.

## Campaign results

The campaign ran in WSL (Ubuntu 24.04 on WSL2, 28 cores, .NET 10.0.116, a clone on the ext4 file system), with every
library under test instrumented by SharpFuzz 2.3.0 (FileAssert, FileScope, PdfKit Core/Layout/Signing, HtmlAgilityPack,
and the YAML library, YamlDotNet at the time) and libFuzzer from the pinned `libfuzzer-dotnet` release, each target as
its own process, in parallel. The `cov:` counter of libFuzzer is the counter of the driver itself (2 or 3 in every run);
the size of the covered feature set is `ft:`.

The runs below are the runs on the final code of that campaign; the runs before a fix are listed only where they found
something. The first `yaml` and `config` rows were measured on YamlDotNet 18.1.1, before the move to SharpYaml, and are
history; the rows marked SharpYaml are the campaign after the move (the harness code of both targets is unchanged, and
SharpYaml was instrumented). A target counts as clean when it ran for the whole time without an artifact. The second
run of a target continues from the corpus of the first; the two yaml runs are independent processes. The two SharpYaml
runs were made in parallel, on the same machine, from the committed seeds; no input from either run was added to the
corpus, because they found nothing that the committed seeds do not already reach.

| Target | Run | Executions | Exec/s | ft | Corpus |
| :----- | :-- | ---: | ---: | ---: | :----- |
| config (YamlDotNet, history) | 30 min | 6,363,335 | 3,533 | 25,586 | 2,122 / 1,316 KB |
| config (SharpYaml) | 20 min | 3,341,415 | 2,782 | 24,717 | 1,989 / 523 KB |
| text | 10 min | 4,844,715 | 8,061 | 77 | 7 / 43 B |
| text | 10 min | 6,473,916 | 10,771 | 77 | 6 / 39 B |
| xml | 10 min | 3,486,893 | 5,801 | 141 | 17 / 3.7 KB |
| xml | 10 min | 4,540,620 | 7,555 | 141 | 17 / 3.6 KB |
| html | 10 min | 972,765 | 1,618 | 8,671 | 1,192 / 1,076 KB |
| html | 10 min | 1,783,576 | 2,967 | 8,910 | 1,105 / 959 KB |
| json | 10 min | 3,237,403 | 5,386 | 175 | 23 / 607 B |
| json | 10 min | 4,340,396 | 7,221 | 175 | 22 / 491 B |
| yaml (YamlDotNet, history) | 30 min | 9,588,258 | 5,323 | 17,349 | 1,940 / 1,193 KB |
| yaml (YamlDotNet, history) | 30 min | 9,209,010 | 5,113 | 18,131 | 2,050 / 930 KB |
| yaml (SharpYaml) | 20 min | 3,546,003 | 2,952 | 18,542 | 1,690 / 422 KB |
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
feedback is real for config, yaml, html, zip, glob, and pdf (FileAssert, the YAML library, HtmlAgilityPack, FileScope,
and PdfKit are instrumented), and the corpora of yaml, config, zip, and pdf were still growing at the end of the runs.

Findings, by target:

- yaml: three with YamlDotNet (the `ArgumentException`, and the two stack overflows of the previous section); fixed and
  re-run clean. With SharpYaml: no crash, hang, out-of-memory, stack overflow, or slow input in 3.5 million executions.
- config: the first stack overflow with YamlDotNet, through the configuration schema check; fixed and re-run clean.
  With SharpYaml: no finding in 3.3 million executions.
- Every other target: no crash, hang, out-of-memory, or slow input in any run of the campaign. After the campaign, the
  scheduled workflow (run 50577914128) found one crash in the `zip` target: the encrypted entry described in the
  findings above, fixed and kept as a regression seed.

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
| YAML, nested aliases (billion laughs) | 41 MB | 0.2 s | checked; aliases are not expanded |
| JSON 64 MiB, 33 million numbers | 1,152 MB | 2.2 s | checked |
| JSON 8 MiB, 700,000 properties | 98 MB | 0.4 s | checked |
| Text 64 MiB, 33 million lines, two rules | 1,550 MB | 10.8 s | a regex timed out after 10 s: contained |
| Text 64 MiB on one line | 305 MB | 0.5 s | checked |
| Zip, 500,000 entries (45 MB), text check of each | 526 MB | 10.2 s | checked |
| Zip, 500,001 entries | 230 MB | 1.0 s | failed with the entry limit |
| Zip, one entry of 2 GiB of zeros (2 MB), as text | 181 MB | 0.5 s | failed with the content limit |

No input needed more than 1.6 GB. The YAML rows were measured with YamlDotNet, before the move to SharpYaml. SharpYaml
builds a larger tree (in the migration evaluation, not re-measured since, its worst case, 16 MiB of empty flow
sequences, needed about 1.8 GB), and
it fails an alias bomb at the fixed bound of 100,000 expanded nodes instead of leaving it unexpanded. The longest run,
43 seconds, was `//a[contains(.,'x')]` on the 999-level XML: an XPath that visits the 4.2 million siblings below each of
999 nested elements, a cost that the query of the user decides. No limit was lowered. HTML (about 550 bytes per element
for the tree) and text (the content and its lines) use the most memory; a machine that runs FileAssert over files of
such size needs a few gigabytes free.

## Corpus

The campaign added 60 small inputs (14 KB in total) as `found-*.seed` files, chosen from the merged corpora of the
runs (`libFuzzer -merge`), spread over the sizes, and the seeds of the three crashes as `regression-*.seed` files.
Both kinds are replayed by the normal tests and kept when the generated seeds are regenerated. The move to SharpYaml
added, for both the `yaml` and the `config` target, `regression-alias-expansion.seed` (an alias fan-out that the bound
of 100,000 nodes refuses), `regression-nesting-limit.seed` (65 levels of flow sequences, one beyond the fixed limit),
and `tags-and-yaml12.seed` (tags, YAML 1.1 booleans, an octal-looking number, a merge key, a repeated key, and a
document marker), so the new rules are reached from the first execution. The SharpYaml campaign saved no crash and
added no seed; its working corpora (about 1,700 and 2,000 inputs) were replayed once against the plain harness with no
failure.
