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
  contains an unexpected failure to one file wrote a message that contains `failed unexpectedly`. The net is right for
  a user and wrong for a fuzzer, so the fuzzer must treat every contained surprise as a defect.
- A hang, an out-of-memory condition, and a stack overflow cannot be caught. They are found by the limits of the
  driver (`-timeout`, the .NET heap limit) and are the main findings of the PDF, zip, and YAML targets.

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
The XML target does not yet contain the queries that select no elements (`count(//a)`, `//@id`, `//text()`), which
make the XPath evaluator throw `InvalidOperationException`; they are added together with the per-file failure
containment that handles them.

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
   (the seeds named `regression-*` are kept). Signed seeds use a certificate that exists only in memory; never commit a
   key.

## Third-party findings

Defects of the libraries that FileAssert uses are not fixed here; FileAssert must contain them, and the repro is kept.
With `FUZZ_REPORT_THIRD_PARTY=1`, the PDF target also prints what PdfKit threw, once per distinct kind.

- .NET `XmlTextReader`: an XML declaration followed by bytes that are not valid text makes `XDocument.Load` throw
  `ArgumentOutOfRangeException` from `XmlTextReaderImpl.ReadData` while the encoding is switched. Not yet contained.
- .NET `System.Text.Json`: a property name that ends with an incomplete surrogate escape makes the property lookup
  throw `InvalidOperationException` from `JsonDocument.TryGetNamedPropertyValue`. Not yet contained.
- YamlDotNet: a plain scalar with an invalid sequence makes the scanner throw `InvalidOperationException` from
  `Scanner.ScanPlainScalar`. Not yet contained.
- .NET `ZipArchive`: an entry with a corrupt local file header throws `InvalidDataException` when the entry is opened.
  Not yet contained.
These were found by the first smoke runs of the harness, before the failure containment of FileAssert was hardened,
and are listed so that the hardening is verified against them.
