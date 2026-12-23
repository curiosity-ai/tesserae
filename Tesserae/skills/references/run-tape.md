---
name: run-tape
description: The latest runs of a job as bars, height for duration and fill for result. Use for build or job history in a Tesserae (C#/Transpose) app.
---

# RunTape

It shows as many of the newest runs as fit its width. Where only the status counts, use `UptimeBars`.

## Create

- `UI.RunTape(params TapeRun[] runs)` — oldest first.
- `UI.TapeRun(WorkStatus status, double duration, string label = null)` — seconds, unless formatted otherwise.

## Key configuration

- `.Runs(IEnumerable<TapeRun>)` — replace them.
- `.FormatDuration(Func<double, string>)` — in the tooltip.
- `.OnRunClick(Action<TapeRun>)` — makes the bars buttons.
- Width and height are the usual `.W(...)` / `.H(...)`; 56px high by default.

One tab stop; the arrow keys go from run to run, and each says its status and duration.

## Example

```csharp
using static Tesserae.UI;

var tape = RunTape(TapeRun(WorkStatus.Done, 184, "Run 41"), TapeRun(WorkStatus.Failed, 62, "Run 42")).OnRunClick(run => Open(run.Label));
```

## Related

- `uptime.md`
- `work-status.md`
- `cycle-strip.md`
- `sparkline.md`
