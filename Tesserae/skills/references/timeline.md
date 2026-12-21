---
name: timeline
description: A vertical timeline that arranges items in sequence, alternating left/right by default or pinned to one side, with an optional per-item marker color. Use when visualising events or steps in chronological order in a Tesserae (C#/Transpose) app.
---

# Timeline

Renders items down a vertical line. By default consecutive items alternate left/right of
the line; you can pin all items to one side and constrain the timeline width.

## Create

`Timeline()` — returns a `Timeline`. Add items with `.Add(component)`.
Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.Add(IComponent)` — append an item (alternating side).
- `.Add(IComponent, string color)` — append with a custom marker-circle color.
- `.SameSide()` — render every item on the same (left) side instead of alternating.
- `.SameSideIf(int minWidthPixels)` — the timeline's own width at or below which it switches to one side by itself.
  The default is 520px (`Timeline.DEFAULT_SAME_SIDE_WIDTH`); `0` always alternates.
- `.TimelineWidth(UnitSize)` — set the timeline's max width.
- `.Clear()` / `.Replace(new, old)` — mutate items; a replacement keeps the old item's place and side.
- `.Background` / `.Margin` / `.Padding` — CSS string properties.

## Example

```csharp
using static Tesserae.UI;

var timeline = Timeline()
    .TimelineWidth(600.px())
    .SameSide();

for (int i = 1; i <= 5; i++)
{
    timeline.Add(TextBlock($"Event {i}: details about the event."));
}

return timeline.Render();
```

## Related

- Stack — `stack.md`
- Conversation (issue-style thread on a rail) — `conversation.md`
- CommitList (a repository's history, grouped by day) — `commit-list.md`
- Grid — `/tesserae/layout/grid`
- Full docs & API: `/tesserae/lists/timeline`
