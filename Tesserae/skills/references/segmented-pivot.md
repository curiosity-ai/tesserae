---
name: segmented-pivot
description: A pivot styled as a connected segmented (pill) control for switching between a few closely related views, with horizontal scrolling and an overflow menu when the segments don't fit. Use when toggling related views or filters in limited space in a Tesserae (C#/Transpose) app.
---

# SegmentedPivot

A tabbed surface whose tabs render as a single connected segmented control.
Best for a small number of closely related views or filters.

When the segments are wider than the available space, the strip scrolls
horizontally (mouse wheel or the chevron buttons that appear on each side) and
an overflow (⋯) button lists every segment in a menu — the same overflow
mechanics as `Pivot`.

## Create

`SegmentedPivot()` — returns a `SegmentedPivot`. Add tabs with the
`.SegmentedPivot(...)` extension. Bring factories into scope with
`using static Tesserae.UI;`.

## Key configuration

- `.SegmentedPivot(id, titleCreator, contentCreator, cached = false)` — add a segment. `titleCreator`/`contentCreator` are `Func<IComponent>`.
- `SegmentTitle("Text")` / `SegmentTitle("Text", UIcons.Rocket)` — convenient title `Func<IComponent>`.
- `.Select(id, refresh = false)` — switch segment.
- `.OnNavigate(...)` / `.OnBeforeNavigate(...)` — callbacks; `e.Cancel()` blocks navigation. In `OnNavigate`, `e.PreviousPivot` is the tab left (null for the first shown); `CurrentPivot` and `TargetPivot` are both the new one.
- **Keyboard**: the tabs are one Tab stop; the arrow keys, Home and End move the selection.
- `.RefreshPivotSizes()` — re-evaluate the scroll/overflow controls after the container is resized in a way a `ResizeObserver` can't observe.
- `.SelectedTab` — id of the current segment.
- `.AI(bool value = true, bool strongEffect = false)` — marks the pivot as an AI one: the segmented track takes the purple-to-blue tint, the tabs the accent, and the selected tab is filled with the gradient. See `ai-variants.md`.

## Focus rings at the edge of the pane

The content pane scrolls, so it would clip a focus ring (or any shadow) that a control drawn flush
against its edge puts outside its own box. The pane is therefore padded by `--tss-focus-ring-room`
(6px, defined in `tss.common.css`) and pulled back by the same negative margin: content sits where
it always did, and a ring up to that wide shows on every side. A theme whose ring is wider than
6px sets the variable on its own root class. The pane overlaps the gap under the tab strip, not the strip itself.

## Example

```csharp
using static Tesserae.UI;

var pivot = SegmentedPivot()
    .SegmentedPivot("o", SegmentTitle("Overview"),  () => TextBlock("Overview content"))
    .SegmentedPivot("l", SegmentTitle("Logs"),      () => TextBlock("Logs content"))
    .SegmentedPivot("a", SegmentTitle("Analytics"), () => TextBlock("Analytics content"));
```

## Related

- Pivot — `pivot.md`
- CardPivot — `card-pivot.md`
- IconToggle (same look, for a plain value instead of content panes) — `icon-toggle.md`
- AI variants — the `.AI()` variant — `ai-variants.md`
- Full docs & API: `/tesserae/navigation/segmented-pivot`
