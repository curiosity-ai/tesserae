---
name: plan
description: A card that displays a multi-step task with checkable sub-tasks, header/footer commands, and an overall progress bar. Use when showing a running task plan or agent task list in a Tesserae (C#/Transpose) app.
---

# Plan

A `Card`-based panel with a title, a list of tasks (each a circle/check icon + text), a footer message, and a progress indicator with an optional start/stop button.

## Create

`UI.Plan(string title)` — returns a `Plan`. Also `new Plan(title)`.
Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.AddTask(string title, bool completed)` — append a task row (filled check if completed).
- `.Title(string)` — update the heading.
- `.FooterMessage(string)` — text shown in the footer.
- `.HeaderCommands(params IComponent[])` / `.FooterCommands(params IComponent[])` — set the header/footer action area.
- `.Progress(int position, int total)` / `.Progress(float percent)` — set determinate progress.
- `.Indeterminate()` — animated indeterminate progress bar.
- `.StartStopButton(Action<Button>)` — wire the start/stop toggle; `.Start()` shows a play icon, `.Stop()` shows a stop icon.
- `.ShowStartStopButton()` / `.HideStartStopButton()` — toggle the button's visibility.
- `.SetModel(PlanModel)` — drive the whole plan from data, as often as it changes (a live run): steps
  (`PlanStepModel`: `Id`, `Title`, `Status`, `Progress`, `CurrentStage`, `Substeps`, `IsExpanded`) and their substeps
  (`PlanSubstepModel`: `Id`, `Title`, `Status`, `Message`) are matched by `Id`, so their elements, a running spinner and
  what the reader expanded are kept. A step is expanded or collapsed again only when its status or `IsExpanded` changes
  (by default: expanded while running or failed).
- `.OnSubstepClick((stepId, substepId) => …)` — a substep opens something (a sub-agent's run, a search's results); the
  rows show as clickable.

Statuses are `PlanStatus.Pending`, `Running`, `Completed`, `Failed` and `Canceled`.

## Example

```csharp
using static Tesserae.UI;

var plan = Plan("Database Migration")
    .HeaderCommands(Button("Update").NoBorder().Rounded())
    .AddTask("Backup database", true)
    .AddTask("Run schema update", true)
    .AddTask("Migrate data", false)
    .FooterMessage("Finalizing...")
    .Progress(2, 3)
    .Stop()
    .MaxWidth(800.px());
```

## A live plan with sub-agents

```csharp
var plan = Plan("Analysis").HideStartStopButton()
   .OnSubstepClick((step, substep) => OpenConversation(substep));

plan.SetModel(new PlanModel
{
    Title  = "Billing analysis",
    Status = PlanStatus.Running,
    Steps  = new List<PlanStepModel>
    {
        new PlanStepModel { Id = "explore", Title = "Explore · 2 agents", Status = PlanStatus.Running, Substeps = new List<PlanSubstepModel>
        {
            new PlanSubstepModel { Id = "lead",   Title = "Explore the application",  Status = PlanStatus.Running,   Message = "agent wait" },
            new PlanSubstepModel { Id = "agent1", Title = "↳ Trace OrderController",  Status = PlanStatus.Completed, Message = "Traced 3 workflows" },
            new PlanSubstepModel { Id = "agent2", Title = "↳ Explain 30 units",      Status = PlanStatus.Running,   Message = "units --task" },
        } },
    },
});
```

## Related

- ProgressIndicator — `progress-indicator.md`
- Full docs & API: `/tesserae/ai-chat/plan`
