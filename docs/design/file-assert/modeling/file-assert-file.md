### FileAssertFile Design

![Modeling Structure](ModelingView.svg)

#### Overview

The `FileAssertFile` class locates files in a directory or in a zip archive (through the container abstraction) using a
glob pattern, enforces optional minimum, maximum, and exact count constraints (an entry that declares none of them
must match at least one file) and per-file size constraints, and delegates per-file assertions to file-type-specific
assert units.

#### Class Structure

##### Properties

| Property | Type | Description |
| :----------- | :------------------------------- | :------------------------------------------------ |
| `Pattern` | `string` | Glob pattern used to locate files, as written. |
| `TestName` | `string?` | Name of the owning test, used in messages; `null` when created without one. |
| `Min` | `int?` | Optional minimum number of matching files. |
| `Max` | `int?` | Optional maximum number of matching files. |
| `Count` | `int?` | Optional exact number of matching files. |
| `MinSize` | `long?` | Optional minimum file size in bytes per file. |
| `MaxSize` | `long?` | Optional maximum file size in bytes per file. |
| `TextAssert` | `FileAssertTextAssert?` | Text content assertions (null if not declared). |
| `PdfAssert` | `FileAssertPdfAssert?` | PDF document assertions (null if not declared). |
| `XmlAssert` | `FileAssertXmlAssert?` | XML node assertions (null if not declared). |
| `HtmlAssert` | `FileAssertHtmlAssert?` | HTML node assertions (null if not declared). |
| `YamlAssert` | `FileAssertYamlAssert?` | YAML node assertions (null if not declared). |
| `JsonAssert` | `FileAssertJsonAssert?` | JSON node assertions (null if not declared). |
| `ZipAssert` | `FileAssertZipAssert?` | Zip archive entry assertions; `null` if absent. |

##### Factory Method

```csharp
internal static FileAssertFile Create(FileAssertFileData data, string? testName = null, InputLimits? limits = null)
```

The factory validates that `Pattern` is not null or whitespace before constructing
the instance, then compiles the pattern (see *Glob Semantics*): a pattern that is not valid
raises `InvalidOperationException` naming the pattern, the test, and the reason, so a malformed
pattern is a configuration error at load time rather than a failure during the run. Each
file-type assert is created from the corresponding data block when
that block is present. `testName` is stored in `TestName` and forwarded to the nested
`FileAssertZipAssert.Create`; it is passed at creation, not at run time, so that the
`Run` signature stays unchanged. A `null` `testName` (a unit created directly, as in
unit tests) omits the test name from messages. `limits` are the fixed limits (see *InputLimits Design*); they are
passed to the text, JSON, YAML, XML, HTML, and zip asserts so that they bound what each reads, and a `null` value
means `InputLimits.Default`. Production code never passes a value; tests and the fuzz harness pass small limits so
that no input has to be large.

##### Execution Method

```csharp
internal void Run(IContext context, IFileContainer container)
internal void Run(IContext context, IFileContainer container, string? archive)
```

The two-argument overload delegates to the three-argument overload with `archive` set to `null`.
`FileAssertZipAssert.Run` calls the three-argument overload with the display path of the archive
so that a message can name it. The `archive` text is echoed as it is, because the only caller passes a display path
produced by `ZipFileContainer.GetDisplayPath`, which is already escaped and bounded to 512 characters; a caller that
passes any other text must sanitize it first.

Execution proceeds in six phases:

1. **File discovery** — the compiled `GlobPattern` (FileScope) is evaluated, in memory, against
   each entry name returned by `container.GetFileEntries()`; the matched entry paths are sorted with an
   ordinal comparison so the order of later per-file messages is deterministic.

2. **Default minimum** — If none of `Min`, `Max`, and `Count` is set and no file matched,
   an error is written and execution returns immediately. Setting any of the three replaces
   this default.

3. **Minimum count validation** — If `Min` is set and the match count is below it,
   an error is written and execution returns immediately.

4. **Maximum count validation** — If `Max` is set and the match count exceeds it,
   an error is written and execution returns immediately.

5. **Exact count validation** — If `Count` is set and the match count does not equal
   it, an error is written and execution returns immediately. Early return prevents
   misleading per-file errors when the count constraint already signals a failure.

6. **Per-file validation** — Each matched entry is inspected individually:
   a. Validates size constraints (`MinSize`, `MaxSize`) using `container.GetEntrySize(entryPath)`.
      Size violations are recorded via `context.WriteError` but do NOT cause early return;
      the remaining per-file assertions continue to execute.
   b. If `TextAssert` is defined, delegates to `FileAssertTextAssert.Run(context, container, entryPath)`.
   c. If `PdfAssert` is defined, delegates to `FileAssertPdfAssert.Run(context, container, entryPath)`.
   d. If `XmlAssert` is defined, delegates to `FileAssertXmlAssert.Run(context, container, entryPath)`.
   e. If `HtmlAssert` is defined, delegates to `FileAssertHtmlAssert.Run(context, container, entryPath)`.
   f. If `YamlAssert` is defined, delegates to `FileAssertYamlAssert.Run(context, container, entryPath)`.
   g. If `JsonAssert` is defined, delegates to `FileAssertJsonAssert.Run(context, container, entryPath)`.
   h. If `ZipAssert` is defined, delegates to `FileAssertZipAssert.Run(context, container, entryPath)`.

   The size check and every assert call (a to h) run through a private guard, the safety net of the failure
   containment. The listing in phase 1 is guarded the same way. A failure that no assert unit handled fails only
   that check of that file and the remaining checks and files still run; see *Error Handling*. Such a failure is
   reported through `IContext.WriteUnexpectedError`, whose text carries `FileAssertFile.UnexpectedFailureMarker`
   (`failed unexpectedly`). The user guide relies on the text, so it must not change without changing both; the
   fuzz harness relies on the typed call, never on the text.

##### Count Constraint Error Messages

```text
Error: pattern '<Pattern>' in test '<TestName>' matched no files
Error: pattern '<Pattern>' in test '<TestName>' matched no files in '<archive>'
Pattern '<Pattern>' matched <n> file(s), but expected at least <Min>
Pattern '<Pattern>' matched <n> file(s), but expected at most <Max>
Pattern '<Pattern>' matched <n> file(s), but expected exactly <Count>
Pattern '<Pattern>' matched <n> file(s), but expected at least <Min> in '<archive>'
Pattern '<Pattern>' matched <n> file(s), but expected at most <Max> in '<archive>'
Pattern '<Pattern>' matched <n> file(s), but expected exactly <Count> in '<archive>'
```

The first two messages are written by the default minimum. The ` in test '<TestName>'` part is
omitted when `TestName` is `null`, and the ` in '<archive>'` part is omitted when `archive` is `null`
(a pattern of a test rather than of a zip block). The minimum, maximum, and exact count messages carry the same
` in '<archive>'` suffix when `archive` is not `null`, so that an error for an entry of an archive (including an
archive nested in another) names the archive, whose display path is the full breadcrumb
(for example `outer.zip > inner.zip`).

The pattern and the test name come from the configuration, where a quoted scalar can hold a line break or an escape
sequence, so every message that echoes them (these, the listing failure message, the unexpected-failure message, and the
`Invalid pattern` message, whose parser text is also bounded by `MessageText.Sanitize`) writes them through
`MessageText.Sanitize`: control characters and bidirectional controls become `\n` or `\uXXXX`, and a text longer than
200 characters is cut and ends with `...`, so an ordinary pattern reads as it was written. Only the displayed text is
bounded; the pattern that is compiled and matched, and the test name, keep their full value.

##### Size Constraint Error Messages

```text
File '<displayPath>' is <n> byte(s), which is less than the minimum <MinSize> bytes
File '<displayPath>' is <n> byte(s), which exceeds the maximum <MaxSize> bytes
```

#### YAML Configuration

```yaml
files:
  - pattern: "**/*.cs"
    min: 1
    max: 100
    count: 5
    min-size: 10
    max-size: 1048576
    text:
      - contains: "Copyright (c) DEMA Consulting"
```

All properties except `pattern` are optional. An entry that sets none of `min`, `max`, and `count`
must match at least one file (an implicit `min: 1`); setting any of them replaces that default, so
`count: 0` or `max: 0` states that no file may match and `min: 0` accepts any number of files.

#### Glob Semantics

A configured pattern is rewritten by `NormalizePattern` and then compiled with the FileScope default options
(case ignored on every operating system, names that start with a dot matched, braces literal):

| Rule | Effect |
| :--- | :--- |
| Backslashes become `/` | A Windows-style pattern selects the same entries everywhere. |
| A single leading `/` is dropped | Anchors at the base folder, not absolute: `/tmp/a.txt` is `tmp/a.txt`. |
| Trailing `/` or final `**` means `/**/*` | `sub/` and `sub/**` select the files beneath `sub`, not an entry `sub`. |
| `*` is one segment; `**` as a segment spans folders | `**/*.txt` includes top-level files. |
| `?` is one character; `[abc]`, `[a-z]`, `[!abc]` are classes | `[?]` and `[[]` are a literal `?` and `[`. |
| `.` and `..` collapse; repeated `/` is one | `sub/../a.txt` is `a.txt`; `sub//a.txt` is `sub/a.txt`. |
| A leading `..` | Matches nothing: the pattern text cannot name a path elsewhere. |
| Two or more leading separators, or a drive | `Create` throws: `//h/x`, `\\h\x`, `C:\x`, `C:x`, `/C:/x`. |
| Malformed pattern | `InvalidOperationException` from `Create`; see below. |
| A lone surrogate or a noncharacter | `InvalidOperationException` from `Create`; see below. |

A single leading `/` or `\` is the compatibility form that anchors a pattern at the base folder (`/a.txt` is
`a.txt`, `/sub/a.txt` is `sub/a.txt`); it is not an absolute path. Two or more leading separators and a drive prefix
(a letter and a colon) throw an `InvalidOperationException` from `Create` on every operating system, with the
message `Invalid pattern 'P' in test 'T': absolute and UNC paths are not supported; patterns are relative to the
configuration folder`.

`IsAbsoluteOrUnc` makes the absolute and UNC decision before the pattern is compiled, so it does not depend on the
operating system. It replaces every backslash with `/`, refuses a pattern that starts with two separators, and then
looks for a drive prefix (an ASCII letter and a colon) at the start of the pattern **after dropping the one leading
separator that `NormalizePattern` also drops**. A drive behind that one separator is therefore refused too: `/C:/x`
and `\C:\x` would otherwise be rewritten to the rooted drive pattern `C:/x`, which selects nothing, and `/C:x` would be
left to the drive-relative handling of the matcher instead of the documented message. A single leading separator before
an ordinary name, including one whose second character is not a colon (`/ab:c.txt`, `/1:a.txt`), is the supported
base-anchored form and is accepted. A malformed pattern is `**` inside a segment, an unclosed
`[`, or a `..` after a wildcard.

Every rejection of a pattern is one configuration error, `Invalid pattern 'P' in test 'T': <reason>`. FileScope
documents `PathException` (an `ArgumentException`) for a pattern it refuses, and `CompilePattern` converts any
`ArgumentException` from `GlobPattern.Parse` (the original is the inner exception), so an argument exception that
FileScope does not document cannot escape from `Create`. Only argument exceptions are converted: an exhausted
resource or an unrelated defect is never hidden. The one such exception that is known comes from the Unicode
normalization of the runtime, which FileScope applies to every pattern and name: it throws `ArgumentException`
(`String contains invalid Unicode code points`) for a lone surrogate and for U+FFFE, and accepts the other
noncharacters. `FindInvalidCodePoint` therefore refuses, before FileScope is called, a pattern that holds a lone
surrogate or any Unicode noncharacter (U+FDD0 to U+FDEF and the last two code points of every plane), with
`Invalid pattern 'P' in test 'T': a pattern must not contain a lone surrogate or a noncharacter (U+XXXX at position N)`.
The rule is the same on every runtime and operating system (it was verified with the ICU of Linux and of Windows),
and does not depend on which noncharacters a runtime happens to refuse. A valid supplementary character (a surrogate
pair) is accepted.

The same normalization refuses an entry **name** that holds such a character (a Windows file name can hold a lone
surrogate, and an archive can store U+FFFE), which would otherwise fail the listing of the pattern as an unexpected
failure. `ForMatching` therefore replaces each such character of a name with U+FFFD for the comparison only, so that
the entry is still matched by a wildcard (a rule that no file may match `*.exe` holds for a name that carries one)
and is never skipped; the entry keeps its own name in every message and for every later read.

The matcher cleans each candidate name lexically before comparing, so a zip entry stored as `./c.txt`,
`a//b.txt`, or `x/../y.txt` is selected by the pattern for its cleaned form and is reported, sized, and opened
under the name the archive stores. A rooted entry name (`/rooted.txt`) never matches a relative pattern.

The differences from the glob engine used before FileScope (Microsoft.Extensions.FileSystemGlobbing) are listed
for users in the User Guide (*Glob patterns*) and are pinned, one expectation each, by the glob regression tests,
which mark every changed expectation. The preserved behaviors (single leading slash, trailing slash, final `**`,
`.`-segments, patterns that leave the container lexically) are the ones a configuration was most likely to rely on.

#### Performance

File selection compares every entry name with one pattern, so its cost is the cost of listing the files plus a
linear pass over the names. The change of engine was measured against the previous one (the previous matcher
fed by `Directory.EnumerateFiles`, which is also what the container still does) before the previous engine was
removed. The method: a release build on .NET 10 and Windows, a tree of 5,000 files in 100 folders (10 by 10 by
50), best of 8 warm runs, and cold runs as one process per measurement. The comparison cannot be re-run now that
the previous engine is gone, so the numbers are recorded here as a documented timing comparison rather than as
a test; the opt-in benchmark `FileAssertFileBenchmarkTests` (set `FILEASSERT_BENCHMARK=1`) re-measures the
current path, and no test asserts a wall-clock budget.

| Scenario (5,000 files) | Previous engine (enumerate and match) | Enumerate and FileScope in-memory match |
| :--- | ---: | ---: |
| warm `**/*.txt` (4,000 hits) | 24.7 ms | 24.7 ms |
| warm `**/f1*.txt` (900 hits) | 17.2 ms | 17.1 ms |
| warm `**/*` (5,000 hits) | 42.0 ms | 38.6 ms |
| matching 5,000 names against `**/*.md`, in memory only | 5.0 ms | 4.3 ms |

The in-memory matching is equal to or faster than the previous engine, which meets the project's rule that a
change of engine must not be more than 20 percent slower. Linux and macOS were not measured.

A second measurement was made when the previous engine was removed, on the same machine in a slower state (the
directory listing alone took 75 ms), over the same tree, best of 12 runs, matching the 5,000 listed names only and
including the ordinal sort that `FileAssertFile` now does:

| Pattern | Previous engine (match only) | FileScope match and ordinal sort |
| :--- | ---: | ---: |
| `**/*.txt` | 9.9 ms | 13.2 ms |
| `**/f1*.txt` | 10.7 ms | 13.7 ms |
| `**/*` | 10.4 ms | 5.0 ms |
| `d5/e5/*.md` | 3.1 ms | 2.7 ms |

The difference is at most about 3 ms in a total of about 85 ms, which is dominated by the directory listing that
both engines share, so the end-to-end change is within 5 percent either way.

#### Known Limitation and Deferred Decision

Directory entries are listed with `Directory.EnumerateFiles(AllDirectories)`, as before, which follows links to
folders, and the matched files are read with `File.OpenRead`, which follows links to files. **Links are followed
by design**: a symbolic link or junction inside the base folder lists, and lets the checks read, the files it
points to, even when they are outside the base folder. FileAssert is a trusted tool (the user writes the
configuration and the folder it describes), so the contract is only that a *pattern* cannot lexically escape the
base folder (see *Glob Semantics*); the listing and the reads are not contained, and no requirement says they
are. A link cycle below the configuration folder (for example a junction that points at its own parent) is
also not detected: the listing does not end, or ends with a path-too-long error, exactly as it did before
this change. This is unchanged behavior and is recorded here as a known limitation.

FileScope offers an on-disk traversal (`Scope.Glob`) that terminates on a link cycle and reports it. It was
measured as a replacement for the listing and not adopted, because it is 2.2 to 4.3 times slower for broad
patterns and the project's rule rejects a change of more than 20 percent:

| Scenario (5,000 files, warm unless stated) | `Directory.EnumerateFiles` and match | `Scope.Glob` (links followed) |
| :--- | ---: | ---: |
| `**/*.txt` (4,000 hits) | 24.7 ms | 53.6 ms |
| `**/*` (5,000 hits) | 42.0 ms | 181.7 ms |
| cold `**/*.txt`, one process each | about 46 ms | about 165 to 187 ms |
| literal-base `d5/e5/*.md` | 54.5 ms | 1.4 ms |

`Scope.Glob` wins by a wide margin only when the pattern has a literal base folder (and loses by a similar
margin at a cold start on a small tree), so the decision is deferred: if link-cycle safety becomes a requirement,
the traversal can be adopted, accepting the cost or limiting it to patterns with a literal base. It would also
change which files are counted (two names that reach one file through a link would count once) and the case
handling of a literal base on case-sensitive file systems, which is why it is not adopted silently.

#### Design Decisions

- **Default minimum of one**: A pattern that matches nothing would run its content checks over zero files and
  pass without checking anything. The default applies only when none of `min`, `max`, and `count` is declared,
  so each declared constraint keeps its meaning; `max: 5` alone still passes with zero files because an explicit
  upper bound has a legitimate zero-file reading. There is no global opt-out: intended emptiness is stated per
  entry with `count: 0` or `max: 0`.
- **Same rule inside a zip block**: Entries of a `zip:` block run through the same class, so the same default
  applies; every count message (no match, minimum, maximum, exact) names the archive through the `archive`
  parameter. `IFileContainer` is not changed.
- **Test name set at creation**: `Create` takes the test name instead of `Run`, which leaves every existing
  `Run(context, container)` call site unchanged.
- **Message through `WriteError`**: The no-match message carries a literal `Error: ` prefix and is written with
  `context.WriteError`, so it follows `--silent` and `--log`, marks only its own test as failed in the results
  file, and lets the other tests run.
- **Echoed exception text is escaped and bounded**: The text of an exception that this class echoes into a
  message (the cause of a failed check or listing) can come from the content of an input file, so it passes through
  `MessageText.Sanitize` (control characters escaped, length bounded) before it is written. A file cannot forge a
  line of the report.
- **`IContext` and `IFileContainer` parameters**: Accepting interfaces rather than concrete types
  allows `FileAssertFile` to be called identically for on-disk files (via `DirectoryFileContainer`)
  and for zip archive entries (via `ZipFileContainer`), with no conditional logic in this class.
- **One in-memory matcher for both containers**: The `FileScope` `GlobPattern` decides from the entry name alone,
  so the directory container and the zip container share one engine and one set of semantics. Directory entries
  are still listed with plain `System.IO` enumeration (see *Known Limitation and Deferred Decision*). Because
  the match is decided from the name alone, a pattern is always relative to the container and its text cannot
  lexically leave it (`..` beyond the top selects nothing; two or more leading separators, a drive prefix, and
  so any absolute or UNC form, are rejected when the pattern is created; a single leading `/` is the
  base-anchored compatibility form, not an absolute path). This is not a containment
  guarantee: the listing follows links, so a link inside the folder can make an outside file visible, by design.
  A `GlobPattern` is used rather than a `PatternList` so that a leading `!` stays
  an ordinary character of a name.
- **Entries are carried by key, not by name**: `Run` obtains `(name, key)` pairs from
  `IFileContainer.GetFileEntries()`, matches the glob against the name, and passes the key to the asserters. A
  container whose names are unique uses the name as the key (the interface default); `ZipFileContainer` gives
  entries that share a name distinct keys, so none is dropped, the count includes every entry, and every matched
  entry is checked. The matches are sorted by name with a stable sort, so entries of one name stay in archive order.
- **Pattern compiled at creation**: A malformed pattern is a configuration error, reported with the pattern and
  the test name when the configuration is loaded. The consequence is that an invalid pattern in a test that a
  test filter would skip still fails the load.
- **Early return on count failure**: Reporting a count mismatch and stopping avoids
  cascading content-rule errors for files that should not exist at all.
- **Size checked before content**: File size is inspected before reading content to
  avoid unnecessary I/O when a size violation is already present.
- **Lazy content and document loading**: File content is read as text only when at
  least one text rule is defined. File-type parsing (PDF, XML, HTML, YAML, JSON) is
  attempted only when the corresponding assertion block is declared, avoiding
  unnecessary I/O and third-party library invocations.

#### Purpose

`FileAssertFile` is responsible for a single file-pattern assertion within a test. It
discovers files on disk via a glob pattern, enforces count and size constraints, and
delegates per-file content validation to file-type-specific assert units.

#### Data Model

| Property | Type | Description |
| :----------- | :---------------------- | :--------------------------------------------------- |
| `Pattern` | `string` | Glob pattern used to discover files (required). |
| `TestName` | `string?` | Owning test name for messages; `null` if unknown. |
| `Min` | `int?` | Minimum number of matching files; `null` = no bound. |
| `Max` | `int?` | Maximum number of matching files; `null` = no bound. |
| `Count` | `int?` | Exact number of matching files; `null` = no bound. |
| `MinSize` | `long?` | Minimum file size in bytes; `null` = no bound. |
| `MaxSize` | `long?` | Maximum file size in bytes; `null` = no bound. |
| `TextAssert` | `FileAssertTextAssert?` | Text content assert unit; `null` if not declared. |
| `PdfAssert` | `FileAssertPdfAssert?` | PDF assert unit; `null` if not declared. |
| `XmlAssert` | `FileAssertXmlAssert?` | XML assert unit; `null` if not declared. |
| `HtmlAssert` | `FileAssertHtmlAssert?` | HTML assert unit; `null` if not declared. |
| `YamlAssert` | `FileAssertYamlAssert?` | YAML assert unit; `null` if not declared. |
| `JsonAssert` | `FileAssertJsonAssert?` | JSON assert unit; `null` if not declared. |
| `ZipAssert` | `FileAssertZipAssert?` | Zip archive assert unit; `null` if not declared. |

#### Key Methods

| Method | Purpose |
| :--- | :--- |
| `Create(data, testName = null, limits = null)` | Factory: compiles the pattern, builds assert units. |
| `NormalizePattern(pattern)` | Rewrites a pattern to the compiled form; drops one leading `/` (base-anchored). |
| `IsAbsoluteOrUnc(pattern)` | Tells whether a pattern is absolute, UNC, or drive-qualified (`Create` rejects it). |
| `Run(context, container)` | Discovers entries, checks count/size, runs assert units. |
| `Run(context, container, archive)` | Same; names the archive in a message. |

#### Error Handling

| Scenario | Handling |
| :------------------------------------- | :-------------------------------------------------------------------- |
| Null or whitespace `Pattern` in data | `InvalidOperationException` thrown by `Create`. |
| `Pattern` is not a valid glob | `InvalidOperationException` from `Create`, naming the pattern, test, and reason. |
| `Pattern` is absolute, UNC, or a drive path | `InvalidOperationException` from `Create` (message: *Glob Semantics*). |
| No match and none of `Min`/`Max`/`Count` | Error written via `context.WriteError`; `Run` returns immediately. |
| Count below `Min` | Error via `context.WriteError` (names the archive); `Run` returns. |
| Count above `Max` | Error via `context.WriteError` (names the archive); `Run` returns. |
| Count not equal to `Count` constraint | Error via `context.WriteError` (names the archive); `Run` returns. |
| File size outside `MinSize`/`MaxSize` | Error written via `context.WriteError`; per-file assertions continue. |
| Parse errors in assert units | Assert units catch parse exceptions and call `context.WriteError`. |
| Listing the matches fails | `could not list files` (expected kinds) or `failed unexpectedly`; `Run` returns. |
| Size check or assert unit throws | `could not be completed` (expected kinds) or `failed unexpectedly`. |

#### Dependencies

- **Delegates to**:
  - `FileAssertTextAssert.Run` for text content rules.
  - `FileAssertPdfAssert.Run` for PDF document rules.
  - `FileAssertXmlAssert.Run` for XML XPath rules.
  - `FileAssertHtmlAssert.Run` for HTML XPath rules.
  - `FileAssertYamlAssert.Run` for YAML path rules.
  - `FileAssertJsonAssert.Run` for JSON path rules.
  - `FileAssertZipAssert.Run` for zip archive entry rules.
- **OTS dependency**: FileScope (`GlobPattern`, `GlobOptions`) for compiling the pattern and matching entry names.
- **Utilities dependency**: `MessageText` (escapes and bounds echoed exception text, the pattern, and the test name),
  `IFileContainer` (the entries to list, size, and open), and `InputLimits` (the fixed limits passed on to the asserts).
- **Cli interface**: `IContext` (`WriteError`, and `WriteUnexpectedError` for a failure that no assert unit expected).

#### Callers

- **Caller**: `FileAssertTest.Run` iterates the `Files` collection and calls `Run` on each instance;
  `FileAssertZipAssert.Run` calls the archive overload for the entries of a `zip:` block.
- **Created by**: `FileAssertTest.Create` via `FileAssertFile.Create`.
