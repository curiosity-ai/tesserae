---
name: filter-bar
description: The filters in force above a list of results, one removable chip per filter ("Type PDF ×"), with a slot for the control that adds one and "Clear all". Use when a search page, a table or a list in a Tesserae (C#/Transpose) app can be filtered and people must see and undo what is applied.
---

# FilterBar

A line of chips, one per applied filter. The bar shows and removes filters; your code applies them,
in `.OnChange(...)`.

## Create

`UI.FilterBar(params FilterBarItem[] items)` and
`UI.FilterBarItem(string id, string field, string value, UIcons? icon = null)`. `field` may be `null` for a filter
that has none (the search text).

## Key configuration

- `.Add(params FilterBarItem[])` — add filters. An item with the `id` of one that is already there takes its place, so a
  changed filter does not jump to the end.
- `.SetItems(...)` / `.Remove(id)` / `.Clear()` / `.Items`.
- `.OnChange(items => ...)` — after any change, including one made from code. Filter the results here.
- `.OnRemove(item => ...)` / `.OnClear(() => ...)` — only for what the person did.
- `.AsObservable()` — the filters as an `IObservable<IReadOnlyList<FilterBarItem>>`.
- `.AddFilterControl(IComponent)` — the control that adds a filter (usually a button that opens a menu), after the chips.
- `.CollapseWhenEmpty()` — take no space without filters. By default the bar keeps its line, so the results below do not
  move when the first filter is added.

On an item: `.OnClick(item => ...)` makes the chip's text a button, for changing the filter (open a menu anchored to
`item`); `.SetData(object)` / `.Data` carries your own filter object.

"Clear all" appears from the second filter on.

## Keyboard

Left / Right move between the chips, Delete or Backspace removes the focused one, and the focus then goes to the next chip.
Each cross is named "Remove {field}: {value}", and a removal is announced to screen readers.

## Example

```csharp
using static Tesserae.UI;

var bar = FilterBar();
var add = Button("Add filter").SetIcon(UIcons.Plus).Compact();

add.OnClick((_, __) => ContextMenu().Items(
    ContextMenuItem("Type: PDF").OnClick((a, b) => bar.Add(FilterBarItem("type", "Type", "PDF", UIcons.File))),
    ContextMenuItem("Year: 2024").OnClick((a, b) => bar.Add(FilterBarItem("year", "Year", "2024", UIcons.Calendar)))).ShowFor(add));

bar.AddFilterControl(add)
   .OnChange(filters => Search(filters));
```

## Related

- FacetPanel — the choices with counts beside the results, bound to this bar — `facet-panel.md`
- SearchBox — `search-box.md`
- OmniBox — filters typed into the search input itself — `omni-box.md`
- Badge / Tag / Chip — `badge.md`
- TagsInput — free-form values in a form — `tags-input.md`
