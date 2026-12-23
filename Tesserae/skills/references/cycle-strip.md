---
name: cycle-strip
description: A dot per duration on one axis, with p50, p95 and a limit, to show the tail an average hides. Use for review, build or response times in a Tesserae (C#/Transpose) app.
---

# CycleStrip

## Create

- `UI.CycleStrip(params double[] values)` — seconds, unless `.FormatValues(...)` says otherwise.

## Key configuration

- `.Limit(double limit, string label = null)` — the longest it should take; what is past it is hollow.
- `.Percentiles(false)` — without the p50 and p95 lines.
- From the charts: `.Data(double[])`, `.FormatValues(...)`, `.Colors(...)`, `.Title(...)`, `.EmptyMessage(...)`, `.DataTable()`, `.ExportButton()`.

## Example

```csharp
using static Tesserae.UI;

var strip = CycleStrip(minutes.Select(m => m * 60).ToArray()).Title("Review time").Limit(20 * 60).H(180.px()).WS();
```

## Related

- `charts.md`
- `run-tape.md`
- `flow-ribbon.md`
