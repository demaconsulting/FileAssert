## CanvasNet Verification

This document provides the verification evidence for the `CanvasNet` OTS software item.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders the diagram blocks of the Markdown documents through its Pandoc filter, and
renders and compares the README hero image.

### Verification Approach

The CI build-docs job runs `dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before
the first document is compiled, exercising the tool's built-in self-validation suite and recording the results
for ReqStream. Every Pandoc step of the job then runs the CanvasNet filter, and FileAssert checks each generated
document.

### Test Scenarios

#### CanvasNetTool_PandocFilter

**Scenario**: Self-validation runs the tool as a Pandoc filter.

**Expected**: The diagram blocks of the document are rendered.

**Requirement coverage**: `FileAssert-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderSvg

**Scenario**: Self-validation renders a drawing to SVG.

**Expected**: A valid SVG is written.

**Requirement coverage**: `FileAssert-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderPng

**Scenario**: Self-validation renders a drawing to PNG.

**Expected**: A valid PNG is written.

**Requirement coverage**: `FileAssert-OTS-CanvasNet-Render`.

#### CanvasNetTool_Compare

**Scenario**: Self-validation compares two images against thresholds.

**Expected**: The comparison result matches the thresholds.

**Requirement coverage**: `FileAssert-OTS-CanvasNet-Render`.

### Acceptance Criteria

- The self-validation step exits with code 0 and every named test passes.
- The requirements `FileAssert-OTS-CanvasNet-PandocFilter` and `FileAssert-OTS-CanvasNet-Render` are linked to
  their named tests in the ReqStream trace matrix.
