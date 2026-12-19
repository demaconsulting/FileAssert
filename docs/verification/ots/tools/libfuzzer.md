## LibFuzzer Verification

This document provides the verification evidence for the `LibFuzzer` OTS software item.

### Required Functionality

LibFuzzer reports any input that crashes, hangs, or exhausts the memory of a fuzz target, and saves it as a file that
reproduces the defect.

### Verification Approach

LibFuzzer has no self-validation and runs only in the scheduled fuzz campaign, which is not part of the build. The
campaign was shown to find defects (it found, within seconds of its first run, inputs that crashed the JSON, YAML, XML,
and zip targets, saved as `crash-{hash}` files that the harness replays without the driver), but a campaign result
cannot be named by a requirement.

The evidence that the build records is the replay of seeds of exactly this form. A saved crash artifact is a plain file
of bytes that the harness replays with `replay {target} {file}`; after the defect is fixed, the minimized file is
committed as `fuzz/corpus/{target}/regression-{id}.seed`. The corpus replay tests run every committed seed, including
every regression seed, through its target on every build, so the build proves that every input that LibFuzzer once saved
for a defect is still handled, and that the artifacts of the driver are in the form that the replay accepts.

**Limitation**: the replay tests do not run the driver, so they do not prove that the driver still detects a crash. That
evidence is the scheduled workflow, which is not part of the trace matrix and does not run in a pull request. The
replay tests enforce a time deadline of 30 seconds per seed, so a seed that makes a target hang fails the test with the
seed named instead of hanging the run; they do not isolate memory exhaustion, which is caught by the scheduled
libFuzzer runs (`run-fuzz.ps1` passes `-timeout=30` and `-rss_limit_mb=4096` to the driver).

### Test Scenarios

The scenarios are the corpus replay tests that also verify SharpFuzz; each replays every seed of one target.

#### FuzzCorpus_Replay_Config_EveryInputIsHandled

**Scenario**: Every seed of the configuration corpus is replayed through the configuration target.

**Expected**: Every seed is handled; a seed that exposed a defect would fail the test and name the seed.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Text_EveryInputIsHandled

**Scenario**: Every seed of the text corpus is replayed through the text target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Xml_EveryInputIsHandled

**Scenario**: Every seed of the XML corpus is replayed through the XML target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Html_EveryInputIsHandled

**Scenario**: Every seed of the HTML corpus is replayed through the HTML target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Json_EveryInputIsHandled

**Scenario**: Every seed of the JSON corpus is replayed through the JSON target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Yaml_EveryInputIsHandled

**Scenario**: Every seed of the YAML corpus is replayed through the YAML target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Zip_EveryInputIsHandled

**Scenario**: Every seed of the zip corpus is replayed through the zip target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Pdf_EveryInputIsHandled

**Scenario**: Every seed of the PDF corpus is replayed through the PDF target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_EnvironmentTemplate_EveryInputIsHandled

**Scenario**: Every seed of the environment template corpus is replayed through its target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

#### FuzzCorpus_Replay_Glob_EveryInputIsHandled

**Scenario**: Every seed of the glob pattern corpus is replayed through the glob target.

**Expected**: As for the configuration corpus.

**Requirement coverage**: `FileAssert-OTS-LibFuzzer-CrashDetection`.

### Acceptance Criteria

- The ten scenarios above pass on every supported platform and runtime, and the requirement
  `FileAssert-OTS-LibFuzzer-CrashDetection` is linked to them in the ReqStream trace matrix.
- `pwsh ./fuzz/run-fuzz.ps1 -Target {target} -Duration 60` runs the driver, and a crash that it finds is saved as a
  file that `replay` reproduces (the supplementary evidence above).
