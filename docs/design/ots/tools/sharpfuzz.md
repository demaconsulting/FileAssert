## SharpFuzz OTS Design

SharpFuzz is a pair of OTS items that let .NET code be fuzzed: the `SharpFuzz.CommandLine` dotnet tool (command
`sharpfuzz`), which instruments assemblies, and the `SharpFuzz` library, which runs a fuzz target inside the process
that the fuzzing driver starts.

### Purpose

FileAssert reads documents, archives, and data of any origin with its own code and with third-party parsers. SharpFuzz
lets a coverage-guided fuzzer (see LibFuzzer) see which branches of that code an input reaches, so that the fuzzer can
steer toward inputs that crash, hang, or exhaust the memory of a parser.

### Features Used

- **Assembly instrumentation** (`dotnet sharpfuzz <assembly>`): rewrites an assembly in place so that it reports
  the branches it executes. It is applied to the FileAssert assembly and to the third-party parser assemblies
  (SharpYaml, HtmlAgilityPack, PdfKit, FileScope, TestResults, HelpCards).
- **LibFuzzer entry point** (`SharpFuzz.Fuzzer.LibFuzzer.Run`): called once by the fuzz harness; it reads each
  generated input from the driver and passes it to the fuzz target as a span of bytes. An exception that escapes the
  target ends the process, which is how the driver recognizes a crash.

### Integration Pattern

The fuzz harness (`fuzz/DemaConsulting.FileAssert.Fuzz`) is an executable outside the solution and outside the
project roots of `build.ps1`, so the build and the test runs never see it. It references the `SharpFuzz` package, at a
plain (minimum) version, and the FileAssert project, to which it has access through `InternalsVisibleTo`. The package
reference is the only place where SharpFuzz appears in code: the fuzz targets (`fuzz/.../Targets`) are plain
functions of a span of bytes, so they are also compiled into the test project and replayed there without SharpFuzz.

The `sharpfuzz` tool is kept at the same version as the package in `.config/dotnet-tools.json`; the single Dependabot
NuGet pull request updates both (see `.github/dependabot.yml`). `fuzz/run-fuzz.ps1` publishes the
harness, copies the published folder, and instruments the copy:

1. Every library is instrumented except the harness assembly itself, `SharpFuzz*.dll`, `dnlib.dll`, and the
   `System.*` assemblies. **The assembly that holds the `LibFuzzer.Run` call must never be instrumented**: doing so
   crashes the process at start-up. The code under test is therefore in separate assemblies, and the targets in the
   harness only call it.
2. The un-instrumented copy is kept for the replay mode, which needs no fuzzer.

The libFuzzer driver runs the instrumented harness as a child process (`--target_path=dotnet`), so its memory is not
the memory that the driver's `-rss_limit_mb` measures. `run-fuzz.ps1` therefore caps the managed memory of the target
with `DOTNET_GCHeapHardLimit` (4 GiB): a runaway allocation becomes an `OutOfMemoryException` that escapes the target
and is the crash signal. Native memory of the target is not capped.

The replay mode (`replay {target} {path}...`) runs each input once, with no fuzzer, through `Targets/SeedReplay.cs`,
which gives each input a deadline of 30 seconds (the deadline of the fuzzer) and reports an input that does not finish
as a hang that names it. The first hang ends the replay: the stuck work of a timed-out input cannot be cancelled in
the process, so replaying more inputs would pile up blocked threads. The command reports the target and the input as a
hang and exits with a non-zero code, and the replay tests fail with the same description. Full isolation of a hanging
input needs a process of its own (`replay {target} {file}` per input) or libFuzzer's `-timeout` in the fuzzing loop. The
corpus replay tests call the same `SeedReplay`, so one implementation is under test.
An exception that signals resource exhaustion is thrown again by the replay instead of being reported for one input.

The project is built with `-p:TargetFrameworks=net10.0` because the FileAssert project multi-targets `net10.0` and
`net11.0`, and a machine without the .NET 11 SDK cannot restore it otherwise. SharpFuzz is a build-time and
test-time tool of the repository only; it is never part of the FileAssert package.
