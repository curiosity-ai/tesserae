---
name: data-table
description: A table whose cells are components, with a header band and an optional state-coloured edge on each row. Use for KPI scorecards and dashboard panels of a dozen rows in a Tesserae (C#/Transpose) app.
---

# DataTable

A header band over rows that hold whatever the columns call for: a label, a `Sparkline`, a `TrendBadge`,
a `TargetBar`. A row can carry a coloured accent on its leading edge. Rows are just the components you hand
it; there is no sorting or paging (use `DetailsList` for those), but rows can be selected. Below its minimum width (640px,
`--tss-datatable-min-width`) the table scrolls sideways, and when it is also narrower than 560px, as on a phone, it is
drawn as a list: the first column is the row's title, the others a line each after their heading, and a last column
without a heading (the actions) sits at the end.

## Create

`UI.DataTable()`. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.Column(string title, UnitSize width = null, DataTableAlign align = Start)` — add every column first; no width shares the remainder (`3.fr()`, `120.px()`).
- `.Row(params IComponent[] cells)` / `.Row(string accent, params IComponent[] cells)` — one component per column; `accent` is any CSS colour.
- `.KeyedRow(string key, params IComponent[] cells)` / `.KeyedRow(key, accent, cells)` — a row known by an id. Adding the
  same key again replaces the row in place. `.RemoveRow(key)` removes one.
- `.Clear()` — remove the rows, keep the columns.
- `.WithEmptyMessage(Func<IComponent>)` — shown while there are no rows, e.g. an `EmptyState(...)`.
- `.Selectable(RowSelectionMode mode = Multiple)` — a checkbox per row and a select-all with a mixed state. Shift+click
  selects a range; Space, Shift+Arrow, Ctrl/Cmd+A and Escape work on the focused row. When the table is drawn as a list
  the checkbox sits beside the row's title and the select-all above the rows.
- `.SelectionBar(Func<IReadOnlyList<string>, IComponent[]> actions, IComponent toolbar = null)` — the actions for the
  selected keys, in the toolbar's place so no row moves.
- `.OnSelectionChanged(Action<IReadOnlyList<string>>)`; `.SelectedKeys`; `.SelectKeys(params string[])`; `.SelectAll()`;
  `.ClearSelection()`. Selection is kept by key, so replacing a row keeps it selected and removing it drops it. Add
  rows with `KeyedRow` in a selectable table: a plain `Row` only gets a key that lasts until `Clear()`.
- `.StackWhenNarrow(false)` — always scroll sideways, never the list.
- `.Compact()` — tighter padding.

## Example

```csharp
using static Tesserae.UI;

DataTable()
    .Column("Metric", 3.fr())
    .Column("Trend (52wk)", 2.fr(), DataTableAlign.Center)
    .Column("This week", 1.fr(), DataTableAlign.End)
    .Column("WoW", 1.fr(), DataTableAlign.Center)
    .Column("vs run rate", 2.fr())
    .Row(Theme.Colors.Orange600,
        TextBlock("Net revenue per customer").Small(),
        Sparkline(series, 200, 36, Theme.Colors.Orange600).EndMarker().ReferenceLine().WS(),
        TextBlock("\u00a32,918").SemiBold(),
        Tesserae.TrendBadge.For(-31, "\u00a331", higherIsBetter: false),
        TargetBar(84).Warning().Label("Watch").ValueText("84%"));
```

```csharp
DataTable members = null;
members = DataTable().Column("Name", 2.fr()).Column("Role", 1.fr())
    .Selectable()
    .SelectionBar(ids => new IComponent[] { Button("Remove").OnClick(() => { foreach (var id in ids) members.RemoveRow(id); }) })
    .WithEmptyMessage(() => EmptyState("No members", UIcons.Users));
foreach (var m in team) members.KeyedRow(m.Id, TextBlock(m.Name), TextBlock(m.Role));
```

## Related

- Sparkline, TrendBadge, TargetBar — `sparkline.md`, `trend-badge.md`, `target-bar.md`
- DetailsList — `details-list.md`
- EmptyState — `empty-state.md`
- Badge/Chip (`.Dot(...)` for count pills) — `badge.md`
