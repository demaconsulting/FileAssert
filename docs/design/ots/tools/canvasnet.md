## CanvasNet OTS Design

DemaConsulting.CanvasNet.Tool is a .NET dotnet tool that draws images for the documentation.

### Purpose

The CanvasNet tool draws the pictures of the repository at authoring time: it renders the SVG source of the README
hero image (`docs/images/hero.svg`) to the PNG image that the README shows, and compares a fresh drawing with the
committed PNG. The documents of the repository are compiled by PrintMark, which embeds the CanvasNet drawing library
itself, so the CanvasNet command-line tool is not a part of the document pipeline.

### Features Used

- **Rendering**: `docs/images/render-hero.ps1` renders `docs/images/hero.svg` to PNG (`canvasnet render`).
- **Image comparison**: `docs/images/render-hero.ps1` compares the committed PNG with a fresh drawing
  (`canvasnet compare`).
- **Self-validation**: runs its built-in test suite and writes the results (`--validate --results`).

### Integration Pattern

CanvasNet is installed as a .NET local tool from `.config/dotnet-tools.json`. The build-docs job runs
`dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the first document is
compiled and stores the results as OTS evidence. It then runs `pwsh docs/images/render-hero.ps1 -Check`, which draws
the hero image again and fails the build when the committed `hero.png` differs. CanvasNet is a build-time tool only.
