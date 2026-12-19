---
title: Zip archive assertions
summary: Check the entries of zip archives with the same assertions as files.
aliases:
  - archive
  - nupkg
tags:
  - reference
order: 8
see-also:
  - configuration
examples:
  - name: package
    kind: source
    language: yaml
    save-as: zip.yaml
    description: Check the documents and the data of a package, and look for libraries.
    content: |
      tests:
        - name: Package
          files:
            - pattern: package.zip
              count: 1
              zip:
                files:
                  - pattern: 'docs/*.md'
                    count: 1
                    text:
                      - contains: 'Status: Passed'
                  - pattern: app.json
                    count: 1
                    json:
                      - query: version
                        count: 1
        - name: Binaries
          tags:
            - release
          files:
            - pattern: package.zip
              zip:
                files:
                  - pattern: '**/*.dll'
                    min: 1
  - name: check
    kind: command
    language: shell
    description: Run the test Package. Exits 0 when every entry passes.
    content: '{{tool}} --config zip.yaml Package'
  - name: missing-entry
    kind: command
    language: shell
    description: Run the tests tagged release. The package has no library, so this exits 1.
    content: '{{tool}} --config zip.yaml release'
    exit: 1
    expect: 'matched 0 file(s), but expected at least 1'
---
A `zip` block checks the entries of each matching archive (full file:
[[#package]]). Its `files` list has the same file entries as a test: a
`pattern`, counts, sizes, and content blocks, even a `zip` block for an
archive inside the archive. The list must have at least one entry, and a `zip`
section written with no value or as `{}` is an error that names it
([[configuration]]).

```shell
{{tool}} --config zip.yaml Package
```

Patterns match the paths of the entries inside the archive, such as
`docs/*.md`, with the rules of [[configuration]] (case does not matter), and
an entry is named as the archive stores it. Sizes are the uncompressed sizes of the entries. As in a test,
an entry that has none of min, max, and count means `min: 1`; use
`count: 0` or `max: 0` when the archive must not have the entry.

An archive may store one name more than once, or `a/b.txt` and `a\b.txt`.
Every such entry is counted and checked, and a warning names the archive and
the name. Messages tell the entries apart: `a/b.txt (occurrence 2 of 2)`.

## Formats

Any zip format works, so the same block checks a NuGet package (.nupkg) or
another format that is a zip archive. A file that is not a zip archive
fails with `could not be read as a zip archive`. An entry whose data is
damaged fails with the reason, such as `could not be read as text`, and the
other entries and tests are still checked.

## Limits

Every archive is read within fixed limits that no setting changes: at most 500,000 entries and a central directory
of at most 128 MiB (both checked against what the archive announces, before its directory is read), at most 8 GiB
read from all its entries together (counted on the bytes read, not on the sizes the archive claims), and, for an
archive inside an archive, at most 256 MiB held in memory. A zip bomb, or an archive over a limit, fails with `could
not be read as a zip archive` or `exceeds the fixed limit of N bytes`, naming the limit; the run goes on.

## Messages

Messages about an entry name the archive and the entry, separated by `>`.
A wrong number of entries names only the pattern. A pattern that matches
no entry, and has no min, max, or count, is reported as `Error: pattern
'GLOB' in test 'NAME' matched no files in 'ARCHIVE'`.
