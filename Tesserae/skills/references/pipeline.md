---
name: pipeline
description: The stages a run passes through, left to right, with the status and detail of each. Use for build, deploy or import progress in a Tesserae (C#/Transpose) app.
---

# Pipeline

It only shows. A flow the user steps through is a `Stepper`; tasks with steps of their own are a `Plan`.

## Create

- `UI.Pipeline(params PipelineStage[] stages)`
- `UI.PipelineStage(string label, WorkStatus status = Idle, string detail = null)` — keep it to change it later.

## Key configuration

- `PipelineStage.SetStatus(WorkStatus, string detail = null)` / `.Detail(string)` — drawn in place; nothing moves.
- `.Add(stage)`, `.Clear()`, `.Stages`.
- `.Compact()` — smaller and without the details, for a table row.

## Example

```csharp
using static Tesserae.UI;

var test = PipelineStage("Test", WorkStatus.Running);
var run  = Pipeline(PipelineStage("Build", WorkStatus.Done, "2 min 10 s"), test, PipelineStage("Deploy", WorkStatus.Queued));

test.SetStatus(WorkStatus.Done, "418 passed");
```

## Related

- `work-status.md`
- `stepper.md`
- `plan.md`
- `run-tape.md`
