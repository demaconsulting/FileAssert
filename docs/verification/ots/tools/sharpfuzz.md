## SharpFuzz Verification

This document provides the verification evidence for the `SharpFuzz` OTS software item.

### Required Functionality

SharpFuzz instruments the FileAssert assembly and the third-party parser assemblies so that a coverage-guided fuzzer can
see which branches an input reaches, and its library connects the fuzz targets of the harness to the fuzzing driver.

### Verification Approach

SharpFuzz has no self-validation, and the instrumentation and the fuzzing run only in the scheduled fuzz campaign, which
is not part of the build and has no pass or fail result that a requirement can name. The evidence that the build records
is therefore indirect but complete in what it can claim: the fuzz targets are the code that SharpFuzz instruments and
drives, and the corpus replay tests compile the same target source files into the test project and run every committed
seed through its target, on every build and on every supported platform and runtime. A seed that exposes a defect, a
target that was renamed or removed, a corpus folder that no target reads, or a target without a seed fails the build.
Each seed runs on a background task with a deadline of 30 seconds, through the same `SeedReplay` mechanism that the
`replay` command of the harness uses, so a target that hangs fails the test and names the seed instead of hanging the
run, and a saved `timeout-*` artifact does not block the command line replay. The first hang ends a replay (the stuck
work cannot be cancelled in the process): the command exits non-zero and the test fails, both naming the target and the
input. Memory exhaustion is not isolated in the
normal test run: the scheduled libFuzzer runs catch it. The mechanism is the .NET heap limit that `run-fuzz.ps1` sets
for the target process (`DOTNET_GCHeapHardLimit`, 4 GiB), because libFuzzer runs the .NET target as a child process and
its `-rss_limit_mb=4096` option measures only the native driver and is a backstop. `-timeout=30` ends a hang.

The scheduled campaign adds supplementary evidence that is not part of the trace matrix: the workflow instruments the
assemblies with the pinned `sharpfuzz` tool, runs each target with LibFuzzer, and records the log (executions per
second, the coverage features that grew) and any crash artifacts. A campaign in which the coverage features of a target
do not grow shows that the instrumentation is not effective, which is investigated before the campaign result is
accepted.

**Limitation**: the scheduled workflow does not run in a pull request and is not linked to a requirement. If it were
disabled, the build would still replay the corpora and pass; a reviewer must therefore check that the workflow has run
recently when this item is reviewed.

### Test Scenarios

#### FuzzCorpus_Replay_Config_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/config` is run through the configuration target (`FileAssertConfig.Parse`).

**Expected**: Every seed is handled: it loads, or it is rejected with a documented configuration error.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Text_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/text` is run through the text target.

**Expected**: No exception escapes and no message of the safety net for an unexpected failure is written.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Xml_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/xml` is run through the XML target.

**Expected**: As for the text target.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Html_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/html` is run through the HTML target.

**Expected**: As for the text target.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Json_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/json` is run through the JSON target.

**Expected**: As for the text target.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Yaml_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/yaml` is run through the YAML target.

**Expected**: As for the text target.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Zip_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/zip` is run through the zip target, which checks the entries of the archive
and of archives nested in it.

**Expected**: As for the text target.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Pdf_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/pdf` is run through the PDF target, which applies every PDF check, including
the signature checks with the offline certificate chain policy.

**Expected**: As for the text target.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_EnvironmentTemplate_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/environment-template` is run through the environment template target.

**Expected**: A malformed reference is rejected with a message that never contains the template text, and a template
without a dollar sign resolves to itself.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_Glob_EveryInputIsHandled

**Scenario**: Every seed of `fuzz/corpus/glob` is compiled as a glob pattern and matched against a fixed set of entry
names.

**Expected**: An invalid pattern is rejected as a configuration error; every other pattern matches without an exception.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Seeds_EveryTarget_HasAtLeastOneSeed

**Scenario**: The seed files of every registered target are counted.

**Expected**: Every target has at least one seed, so that no replay passes over nothing.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Registry_EveryTarget_IsRegistered

**Scenario**: The corpus folders next to the tests are compared with the registered target names.

**Expected**: The two lists are equal and not empty.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Context_UnexpectedErrorAfterMessageCap_IsStillDetected

**Scenario**: The harness context receives more ordinary error messages than it stores, then one failure reported
through `WriteUnexpectedError`.

**Expected**: The target check reports a crash that names the message, although the message was not stored, so the
message cap never hides a defect from the fuzzer.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Context_OrdinaryErrorsOnly_IsNotACrash

**Scenario**: The harness context receives ordinary assertion failure messages, one of which contains the text
`failed unexpectedly` as a name taken from a fuzzed file.

**Expected**: The target check reports no crash: only the typed `WriteUnexpectedError` call is a finding, never text in
a message.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_Replay_ZipEntryNamedLikeMarker_IsNotACrash

**Scenario**: An archive with one entry named `failed unexpectedly.txt` whose content fails the text check (it has no
`a`) is run through `FileAssertFile` with a zip configuration, in a harness context of its own.

**Expected**: The check fails with an ordinary message that names the entry, so the message holds the marker text
(the test asserts it does, which is what makes the test able to fail), and the harness context reports no crash: a file
name that holds the marker text is not a defect, and a classification by message text would fail this test.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_SeedReplay_HangingTarget_ReportsFailureNamingSeed

**Scenario**: The replay mechanism (`SeedReplay`, shared by the `replay` command and the replay tests) runs a fake
target that never returns, with a 200 ms deadline, then a target that returns at once and a target that throws.

**Expected**: The hang is reported as a failure that names the seed and the deadline (`did not finish within 0.2 seconds
(a hang)`); the quick target is a success; the throwing target is reported with its exception type and message.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_SeedReplay_RunAll_HangEndsReplay

**Scenario**: The replay mechanism replays three seeds through a fake target that throws for the first input and blocks
for the second, with a 200 ms deadline.

**Expected**: The throw and the hang are both reported with their seed paths, the third input is never started, the
replay report says that it stopped on a hang, and only two inputs were replayed.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_SeedReplay_RunAll_NoHang_ReplaysEveryInput

**Scenario**: The replay mechanism replays three seeds through a target that throws for every input.

**Expected**: All three inputs are replayed and all three failures are reported; the replay did not stop on a hang.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_SeedReplay_DefaultDeadline_IsThirtySeconds

**Scenario**: The default deadline of the replay mechanism is read.

**Expected**: It is 30 seconds, the deadline that libFuzzer applies to a hang, for the command line and for the tests.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_SeedReplay_IncludeStackTrace_DescribesExceptionWithStack

**Scenario**: The replay mechanism runs a throwing target and is asked to include the stack trace, as the command line
does.

**Expected**: The description starts with the seed name and holds the exception type, the message, and a stack frame.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

#### FuzzCorpus_SeedReplay_ResourceFatalException_IsRethrown

**Scenario**: The replay mechanism runs a target that throws `OutOfMemoryException`.

**Expected**: The original exception reaches the caller; it is not reported as the failure of one seed, because
continuing under memory pressure would hide it.

**Requirement coverage**: `FileAssert-OTS-SharpFuzz-Instrumentation`.

### Acceptance Criteria

- The twenty-one scenarios above pass on every supported platform and runtime, and the requirement
  `FileAssert-OTS-SharpFuzz-Instrumentation` is linked to them in the ReqStream trace matrix.
- `pwsh ./fuzz/run-fuzz.ps1 -Mode Build` publishes and instruments the harness without error, and a campaign run of
  every target shows coverage features that grow (the supplementary evidence above).
