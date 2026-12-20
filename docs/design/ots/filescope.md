## DemaConsulting.FileScope OTS Design

DemaConsulting.FileScope is a NuGet library produced by DEMA Consulting. It provides an in-memory glob matcher and
operating-system-level file operations (atomic write, replace-at-open streams, scoped access). FileAssert uses two
small parts of it: the in-memory glob matcher, and the atomic output operations.

### Purpose

FileAssert selects the files a configuration names with glob patterns, in a directory and inside zip archives, and
writes its results and log files. FileScope gives it one matcher for both kinds of container, with the same meaning
on every operating system, and output files that are replaced in one step instead of being written in place.

### Classification

DemaConsulting.FileScope is produced by another repository with its own requirements and release lifecycle, and
FileAssert does not change it. It is linked into the tool and ships in its package, so it is classified as a runtime
OTS software item.

### Features Used

| Feature | Usage in FileAssert |
| :--- | :--- |
| `GlobPattern.Parse`, `GlobOptions.Default` | Compile the pattern once at load; a bad one raises `PathException` |
| `GlobPattern.IsMatch` | Decide from the entry name alone whether a file of a directory or zip is selected |
| `Scope.Trusted()` | A scope over the working directory that follows links, with no roots; output files only |
| `Scope.WriteAllText` | Writes a results file in one step (temporary file and rename), creating folders |
| `Scope.CreateOrReplace` | Opens the log as a new empty file that replaces the previous one, as a write stream |
| `ScratchDirectory`, `LinkKind` (tests only) | Fixtures for tests that need real folders, hard links, and junctions |

### Integration Pattern

`FileAssertFile` compiles its pattern with the explicit default options (case ignored on every operating system,
dot-prefixed names matched, braces literal) and keeps the compiled `GlobPattern`; it uses `GlobPattern` and not
`PatternList` so that a leading `!` stays an ordinary character of a name. It first rejects a pattern with two or
more leading separators or a drive prefix (an absolute or UNC path, an error on every operating system), then
rewrites the configured pattern (forward slashes, a single leading slash dropped because it anchors the pattern at
the base folder and is not absolute, a trailing slash or final `**` selects the files beneath a folder) so that
configurations written for earlier releases keep their meaning. The directory and the zip container list their own
entries and `FileAssertFile` matches the names in memory, so both use one engine and a pattern is always
relative to the listed folder: its text cannot name a path outside it. The listing itself follows links (a link
can make an outside file visible, by design; FileAssert is a trusted tool). The matches are sorted with an
ordinal comparison.

`PathHelpers` is the only unit that writes output: it opens `Scope.Trusted()` for the duration of one call (the scope
holds no operating-system handle, so disposing it does not affect a stream it returned) and calls `WriteAllText` for a
results file or `CreateOrReplace` for the log stream. The scope is always trusted and never contained: the user names
the output location, so no root applies, and a contained scope would cost handle-based walks that give no benefit
here. The FileScope banned-API analyzer option is not enabled.

FileAssert keeps FileScope's default `Durable` setting. A durable `WriteAllText` flushes the content before the
replacement and, on Linux and macOS, flushes the destination folder after it, so the replacement itself survives a
power loss or an operating-system crash there; a durable `CreateOrReplace` likewise flushes the folder on Linux and
macOS after replacing the file, and the content of the log stream stays the caller's to flush. Windows flushes no
folder.

FileAssert deliberately does not use FileScope for on-disk traversal (`Scope.Glob`), nor to read the configuration
file or the matched files; those remain plain `System.IO`. The measurements behind that decision are recorded in the
FileAssertFile design (*Performance* and *Known Limitation and Deferred Decision*).

The package version is an exact pin in the project file because the library is pre-1.0 and its API may change in any
minor release. Upgrading it requires re-running the tests (in particular the FileScope pin tests) and a review of this
design.
