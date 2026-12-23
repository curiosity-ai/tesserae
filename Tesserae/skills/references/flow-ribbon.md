---
name: flow-ribbon
description: A left-to-right funnel whose losses peel off with their number. Use for conversion or drop-out between stages in a Tesserae (C#/Transpose) app.
---

# FlowRibbon

## Create

- `UI.FlowRibbon(params FlowStage[] stages)`
- `UI.FlowStage(string label, double count)`

## Key configuration

- `.Stages(params FlowStage[])` — replace them.
- From the charts: `.FormatValues(...)`, `.Colors(...)`, `.Title(...)`, `.EmptyMessage(...)`, `.DataTable()`, `.ExportButton()`.

## Example

```csharp
using static Tesserae.UI;

var funnel = FlowRibbon(FlowStage("Opened", 1_240), FlowStage("Started", 620), FlowStage("Released", 512)).H(260.px()).WS();
```

## Related

- `charts.md`
- `cycle-strip.md`
- `contribution-bar.md`
