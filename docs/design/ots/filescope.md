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
| `Scope.WriteAllText` | Writes a results file in one step as UTF-8 without a byte-order mark, creating folders |
| `Scope.CreateOrReplace` | Opens the log as an empty file that replaces the previous one, creating folders |
| `ScratchDirectory`, `LinkKind` (tests only) | Fixtures: real folders, hard links, symbolic links, junctions |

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
can make an outside file visible, by design; FileAssert is a trusted tool). FileAssert sorts the matches itself with an
ordinal comparison; the matcher does not order anything. A pattern that the matcher refuses (a recursive wildcard
inside a segment, an unclosed class, a parent segment after a wildcard, an empty pattern) raises a `PathException`, an
argument exception, when the pattern is compiled; `FileAssertFile.Create` turns it into a configuration error that names
the pattern and the test.

`PathHelpers` is the only unit that writes output: it opens `Scope.Trusted()` for the duration of one call (the scope
holds no operating-system handle, so disposing it does not affect a stream it returned) and calls `WriteAllText` for a
results file or `CreateOrReplace` for the log stream. Both replace the destination as a name: a symbolic link or a hard
link at the destination is replaced and never written through, so its target keeps its content (the pin tests exercise
hard links on every machine and symbolic links where the machine can create one). The scope is always trusted and never
contained: the user names the output location, so no root applies, and a contained scope would cost handle-based walks
that give no benefit here. The FileScope banned-API analyzer option is not enabled.

FileAssert keeps FileScope's default `Durable` setting and does not depend on what it adds beyond an atomic replacement
(the library documents a folder flush after the replacement on Linux and macOS; it is a power-loss guarantee that no
FileAssert requirement states and no test here observes). What FileAssert requires of an output write is atomic
replacement of the destination as a name, folder creation, UTF-8 text without a byte-order mark, and, for the log
stream, content that is in the file as soon as it is flushed.

FileAssert deliberately does not use FileScope for on-disk traversal (`Scope.Glob`), nor to read the configuration
file or the matched files; those remain plain `System.IO`. The measurements behind that decision are recorded in the
FileAssertFile design (*Performance* and *Known Limitation and Deferred Decision*).

The package version is a plain (minimum) version in the project file, kept current by Dependabot. The library is pre-1.0
and its API may change in any minor release, so an update is accepted on the evidence: the build, the tests (in
particular the FileScope pin tests), and a review of this design when the update changes behavior.
