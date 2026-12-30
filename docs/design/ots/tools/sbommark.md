## SbomMark OTS Design

SbomMark (`DemaConsulting.SbomMark.MSBuild` and `DemaConsulting.SbomMark.Tool`) gives the tool package its software
bill of materials (SBOM): a CycloneDX 1.6 and an SPDX 2.3 document that describe the package, the components it
contains, and the files it ships.

### Purpose

Consumers of the FileAssert package use the SBOMs to inventory its dependencies and match them against vulnerability
data. SbomMark embeds both documents in the package during `dotnet pack` and checks them in CI.

### Features Used

- **SBOM generation**: during `dotnet pack` the documents are embedded in the package at
  `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`.
- **Package verification** (`sbommark verify`): compares every file of the package with the files that the SBOM lists.
- **Conformance checking** (`sbommark check --profile ntia-2021`): evaluates the SBOM against the NTIA 2021 minimum
  elements.
- **Extraction** (`sbommark extract`): writes the embedded SBOMs as standalone files that carry the SHA-512 of the
  package, for the release assets.
- **Dependency report** (`sbommark report`): lists the shipped and the build-time components for the Build Notes.
- **Self-validation** (`--validate`): the built-in test suite of the tool.

### Integration Pattern

The MSBuild extension is a build-time package reference of the `DemaConsulting.FileAssert` project
(`PrivateAssets="all"`), so it never becomes a dependency of the tool package. The project sets no SBOM identity or
supplier properties: the identity of the SBOM comes from the nuspec of the package, and its supplier defaults to the
package authors. It sets `SbomMarkConformance` to `ntia-2021`, so that `dotnet pack` evaluates the same conformance
profile as the CI gate. It also sets `SbomMarkRandomIdentity` to `true` and `SbomMarkNamespaceBaseUri` to
`https://github.com/demaconsulting/FileAssert/sbom`, so that every pack gives its SBOMs a random SPDX document
namespace and CycloneDX serial number under a namespace base that the project owns: the default identity, derived
from the package name and version, would be shared by the different packages of the three CI operating systems and by
every rebuild of a version. It also lists `SBM3046` and `SBM3049` in `WarningsNotAsErrors`, so that a stale license
review stays a visible warning instead of failing the build. The concluded license of PdfKit.Core is a compound `AND`
expression that differs from its declared license; CycloneDX records the declared license and the concluded licenses as
separate license objects (marked `declared` and `concluded`), so it needs no exception. The shipped third-party packages
carry reviewed concluded licenses, stated with `SbomMarkConclude` items in the project; the items carry no `Version`, so
each covers every resolved version of its package, and the `Declared` license guards it: a package that stops
declaring that license raises `SBM3049`, which forces a new review. The SharpYaml conclusion records
that its upstream license text is the MIT text of its author followed by the retained MIT notice of the library it is
forked from, so the concluded license stays `MIT`. The tool is multi-targeted, so
the package ships one runtime folder per target framework, and every shipped binary is recorded under the component that
brought it. The project references no sibling projects, so it needs neither bundled assets nor a list of published
projects.

The `sbommark` command is also consumed as a dotnet tool restored from `.config/dotnet-tools.json`. The CI build job
runs `dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx` before the build. After
`dotnet pack` it loops over the packages in `src/DemaConsulting.FileAssert/bin/Release/*.nupkg` and, for each one, runs
`dotnet sbommark verify <package>` and `dotnet sbommark check <package> --profile ntia-2021`, which fail the build on
any finding. A further informational step runs `dotnet sbommark check <package> --profile bsi-tr-03183-2` for each
package and never fails the job. The build job then runs
`dotnet sbommark extract <package> --output src/DemaConsulting.FileAssert/bin/Release` for each package. Once the
FileAssert package has been installed and self-validated, the build job also runs
`fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark` with the package it has just built, which
asserts that the package contains both SBOMs and that the extraction wrote one
`DemaConsulting.FileAssert.<version>.cdx.json` and one `.spdx.json`, and stores the results as OTS evidence. The job
uploads the two files with the package, so that the release attaches them as assets. The documentation job runs
`dotnet sbommark report <package> --depth 1 --dependencies all --group license --build-dependencies` on the package of
the Linux build, which is the package that the release publishes, and includes the result in the Build Notes; its
FileAssert `build-notes` assertions check that the report lists the build-time components. Each invocation is a single
process call with no persistent state.

The project sets `SbomMarkDecorationFile` to `sbom-decoration.yaml`, which credits Simon Cropp as the supplier and
manufacturer of the source-only Polyfill package, whose nuspec names only the package as its author, and records the
upstream source repository and a description of the package.
