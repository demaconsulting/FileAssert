---
title: JSON and YAML assertions
summary: Count JSON and YAML values with dot-separated paths.
aliases:
  - json
  - yaml
tags:
  - reference
order: 6
see-also:
  - configuration
examples:
  - name: data
    kind: source
    language: yaml
    save-as: data.yaml
    description: Count values of a JSON file and of a YAML file.
    content: |
      tests:
        - name: Data
          files:
            - pattern: app.json
              json:
                - query: version
                  count: 1
                - query: files
                  count: 2
            - pattern: app.yaml
              yaml:
                - query: server.port
                  count: 1
                - query: features
                  min: 1
  - name: check
    kind: command
    language: shell
    description: Run the test suite. Exits 0 when every query passes.
    content: '{{tool}} --config data.yaml'
  - name: no-match
    kind: source
    language: yaml
    save-as: query-no-match.yaml
    description: A JSON query without count, min, or max for a missing property.
    content: |
      tests:
        - name: Data
          files:
            - pattern: app.json
              json:
                - query: missing
  - name: no-match-run
    kind: command
    language: shell
    description: Run it. A query that matches nothing is an error. Exits 1.
    content: '{{tool}} --config query-no-match.yaml'
    exit: 1
    expect: "query 'missing' matched nothing"
---
A `json` or `yaml` block is a list of queries. A query is a path of
property names separated by dots, such as `server.port`, read from the root
of the document, and the number of values it must find (full file:
[[#data]]):

- query: Required. The dot-separated path.
- count: Exactly this many values.
- min, max: At least, or at most, this many values.

```shell
{{tool}} --config data.yaml
```

## Counting

A path that does not exist counts 0, an array counts its items (an empty
array counts 0), and any other value counts 1. A path cannot index an array,
and a path that starts or ends with a dot, or has two dots in a row, is an
error. count is checked first; when it fails, min and max are not checked.

A query without count, min, or max means `min: 1`: a query that counts 0 is
an error, `File 'FILE' query 'QUERY' matched nothing`, so a wrong path cannot
pass without checking anything (example: [[#no-match]]). Any of count, min,
and max replaces that default. To say that a path must not exist, write
`count: 0` or `max: 0`; `min: 0` accepts any number. A `json` or `yaml`
block needs at least one query.

## JSON

JSON files that cannot be parsed fail with
`could not be parsed as a JSON document`. A JSON file larger than 64 MiB fails with `exceeds the fixed limit`.

## YAML

YAML queries read the first document of the file; an empty file counts 0
for every query, so a query without count, min, or max fails on it. Files are read as YAML 1.2, so `yes`, `no`,
`on`, and `off` are plain text. A YAML file larger than 16 MiB, nested deeper than 64 levels, with aliases that
expand without bound, with a key repeated in one mapping, or that is not valid YAML, fails with
`could not be parsed as a YAML document` and the reason.
