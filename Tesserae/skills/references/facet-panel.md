---
name: facet-panel
description: The fields a list of results can be narrowed by, one group per field with its values, counts and check boxes, kept in step with a FilterBar. Use beside search results, a table or a list in a Tesserae (C#/Transpose) app when people should see what they can filter by and how much each choice would leave.
---

# FacetPanel

A column of groups ("Type", "Owner"), each with its values and how many results have them. The panel keeps
what is ticked; your code runs the search and hands back new counts.

## Create

`UI.FacetPanel(params Facet[] facets)` and `UI.Facet(string id, string name)`.
Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

Facet:

- `.Values(params (string value, int count)[])` / `.Values(params FacetValue[])` — the values. `new FacetValue(value, count, label)`
  when the user reads something else than the value; a `null` count draws no number. Call it again with every new result: the
  numbers change in place, the order stays, and a ticked value stays even at 0.
- `.ValuesAsync(Func<string, Task<FacetValue[]>>)` — fetches them: with `""` when the group is first seen, and with the typed
  text when it is searchable. Placeholders while it waits, "Could not load" with Retry when it throws. `.Refresh()` fetches again.
- `.ShowFirst(int)` — how many are shown before "Show N more" (5). Ticked values are always shown.
- `.Searchable()` — a search box over the values, for a long list.
- `.Single()` — one value at a time. Without it the ticked values add up (OR within a field, AND between fields is the usual reading).
- `.Collapsed()` — starts folded; the header then says how many are ticked.
- `.SelectedValues`, `.IsCollapsed`, `.Id`, `.Name`.

FacetPanel:

- `.BindTo(FilterBar)` — ticking a value adds its chip, removing the chip (or "Clear all") unticks it. The chip's id is
  `facetId:value`, or just `facetId` for a `.Single()` facet; filters already in the bar under those ids are ticked. Other
  filters of the bar are left alone.
- `.OnChange(panel => ...)` — after any change, from the user, code or the bar. Run the search from here.
- `.SelectedValues(facetId)`, `.Select(facetId, params values)`, `.Clear()`, `.Add(Facet)`, `.Facets`.

It fills the width it is given: `.W(240)` beside the results.

## Example

```csharp
using static Tesserae.UI;

var type  = Facet("type",  "Type");
var owner = Facet("owner", "Owner").Searchable();
var panel = FacetPanel(type, owner).W(240);
var bar   = FilterBar();

panel.BindTo(bar).OnChange(_ => Search());
Search();

void Search()
{
    var found = Find(types: panel.SelectedValues("type"), owners: panel.SelectedValues("owner"));

    type.Values(found.TypeCounts);     // (string value, int count)[]
    owner.Values(found.OwnerCounts);
    results.Children(found.Rows);
}
```

Count a field without its own ticks: "Slides 280" should say what ticking Slides as well would bring.

## Related

- FilterBar — `filter-bar.md`
- SearchBox — `search-box.md`
- CheckBox — `check-box.md`
