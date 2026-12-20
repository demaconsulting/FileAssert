---
title: Getting started
summary: Install FileAssert, write a first test suite, and run it.
aliases:
  - start
  - quickstart
  - examples
tags:
  - tutorial
order: 1
see-also:
  - command-line
  - configuration
  - troubleshooting
examples:
  - name: install-local
    kind: snippet
    language: shell
    save-as: install-local.sh
    description: Add the tool to the tool manifest of a repository.
    content: |
      dotnet new tool-manifest
      dotnet tool install --local DemaConsulting.FileAssert
  - name: run-in-ci
    kind: snippet
    language: shell
    save-as: run-in-ci.sh
    description: Restore the manifest tools in CI, then run the tool.
    content: |
      dotnet tool restore
      dotnet {{tool}} --config fileassert.yaml
  - name: version
    kind: command
    language: shell
    description: Print the version and exit.
    content: '{{tool}} --version'
  - name: no-config
    kind: command
    language: shell
    description: Without a configuration file, the tool says how to start. Exits 1.
    content: '{{tool}}'
    exit: 1
    expect: 'No configuration file found'
  - name: first
    kind: source
    language: yaml
    save-as: fileassert.yaml
    description: A first test suite, which checks a build report.
    content: |
      tests:
        - name: Report
          description: The build report is generated and says that the build passed
          tags:
            - docs
          files:
            - pattern: report.md
              count: 1
              text:
                - contains: 'Status: Passed'
  - name: run
    kind: command
    language: shell
    description: Run the test suite. Exits 0 when every assertion passes.
    content: '{{tool}} --config fileassert.yaml'
  - name: topic
    kind: command
    language: shell
    description: Print a help topic, here the format of the configuration file.
    content: '{{tool}} help configuration'
    expect: 'A test suite is a YAML file'
---
{{tool}} checks files against a test suite written in YAML: how many files
match a pattern, how large they are, and what they contain. It exits 0 when
every assertion passes and 1 when one fails, so a build step can fail on it.
A run that checks nothing, such as a pattern that matches no file or a query
that matches nothing, is a failure too.

1. Install it in your repository as a local tool (needs the .NET 10 SDK or
   later). A local tool runs as `dotnet {{tool}}`, as in every command below:

   ```shell
   dotnet new tool-manifest
   dotnet tool install --local DemaConsulting.FileAssert
   ```

2. Write a test suite named fileassert.yaml (full file: [[#first]]). Each
   test has a `name`, an optional `description`, and a list of `files`
   entries; each entry has a `pattern` and the checks that the matching
   files must pass (more in [[configuration]]).

3. Run it. A passing run prints only the banner and exits 0. A failed test
   prints one header line, `Test 'NAME' failed` followed by
   ` - description: ...` when the test has a description, and then one line
   for every failed assertion; the run exits 1:

   ```shell
   dotnet {{tool}} --config fileassert.yaml
   ```

   Patterns are relative to the folder of the configuration file.

4. Keep the outcome in CI. --results also writes the outcome of each test
   as a TRX or JUnit file (more in [[command-line]]):

   ```shell
   dotnet {{tool}} --config fileassert.yaml --results results.trx
   ```

The other topics write commands as `{{tool}} ...`, the global form; with a
local tool, start them with `dotnet {{tool}}`. Without --config the tool
reads .fileassert.yaml in the current folder. When that file is missing, it
prints `No configuration file found` and exits 1, so a build step that runs
in the wrong folder fails instead of passing.

Find a topic with `{{tool}} help --search WORDS`, and add --json to any help
command to get the answer as JSON.

## Install details

Skip `dotnet new tool-manifest` when .config/dotnet-tools.json already
exists, and commit that file. In CI, set up .NET 10 first when the runner
has an older one (for example actions/setup-dotnet with
`dotnet-version: 10.x`), then restore the tools and run them with the
`dotnet` prefix:

```shell
dotnet tool restore
dotnet {{tool}} --config fileassert.yaml
```

For one machine, install it globally with
`dotnet tool install -g DemaConsulting.FileAssert` and run it as {{tool}},
without the `dotnet` prefix.

This help describes {{tool}} {{version}}.
