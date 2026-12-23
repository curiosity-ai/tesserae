---
name: card-pivot
description: A pivot whose tabs render as connected cards with a shared border, suited to dashboard-style metric switching. Use when selectable metric cards control the view below them in a Tesserae (C#/Transpose) app.
---

# CardPivot

A tabbed surface where each tab is a card with a shared border. Typically used
for dashboard metrics that, when clicked, switch the panel shown below.

## Create

`CardPivot()` — returns a `CardPivot`. Add tabs with the `.CardPivot(...)`
extension. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.CardPivot(id, titleCreator, contentCreator, cached = false)` — add a tab. `titleCreator`/`contentCreator` are `Func<IComponent>` (the title is usually a `Metric(...)` card).
- `.Select(id, refresh = false)` — switch tabs.
- `.OnNavigate(...)` / `.OnBeforeNavigate(...)` — callbacks; `e.Cancel()` blocks navigation. In `OnNavigate`, `e.PreviousPivot` is the tab left (null for the first shown); `CurrentPivot` and `TargetPivot` are both the new one.
- **Keyboard**: the tabs are one Tab stop; the arrow keys, Home and End move the selection.

## Sizing tab content

The content area lays out the active tab like a `Stack` with a single child, so
panel-filling content expands to the full available height instead of collapsing.
Size the content to fill with `.S()` / `.HS()`, `.Grow()`, or its own
`height: 100%`; fixed- or intrinsic-height content keeps its natural height and
the pane scrolls.

## Focus rings at the edge of the pane

The content pane scrolls, so it would clip a focus ring (or any shadow) that a control drawn flush
against its edge puts outside its own box. The pane is therefore padded by `--tss-focus-ring-room`
(6px, defined in `tss.common.css`) and pulled back by the same negative margin: content sits where
it always did, and a ring up to that wide shows on every side. A theme whose ring is wider than
6px sets the variable on its own root class. The pane overlaps the gap under the tab strip, not the strip itself.

## Example

```csharp
using static Tesserae.UI;

var pivot = CardPivot()
    .CardPivot("req",  () => Metric("Requests", "1.1k"),  () => Card(TextBlock("Requests").P(32)))
    .CardPivot("tok",  () => Metric("Tokens", "196.97k"), () => Card(TextBlock("Tokens").P(32)))
    .CardPivot("cost", () => Metric("Cost", "$0.09"),     () => Card(TextBlock("Cost").P(32)));
```

## Related

- Pivot — `pivot.md`
- SegmentedPivot — `segmented-pivot.md`
- Full docs & API: `/tesserae/navigation/card-pivot`
