## CanvasNet OTS Design

DemaConsulting.CanvasNet.Tool is a .NET dotnet tool that draws diagrams and images for the documentation.

### Purpose

CanvasNet renders the diagram blocks of the Markdown documents during the Pandoc conversion and draws the README
hero image.

### Features Used

- **Pandoc filter**: `docs/filters/canvasnet.lua` starts `canvasnet pandoc-filter` once per document to render
  diagram blocks into the HTML.
- **Rendering**: `docs/images/render-hero.ps1` renders `docs/images/hero.svg` to PNG.
- **Image comparison**: `docs/images/render-hero.ps1` compares the committed PNG with a fresh drawing.
- **Self-validation**: runs its built-in test suite and writes the results (`--validate --results`).

### Integration Pattern

CanvasNet is installed as a .NET local tool from `.config/dotnet-tools.json`. Every document definition lists
`docs/filters/canvasnet.lua` as a Pandoc filter, so each Pandoc step of the build-docs job uses it. The build-docs
job runs the self-validation before the first document is compiled and stores
`artifacts/canvasnet-self-validation.trx` as OTS evidence. CanvasNet is a build-time tool only.
