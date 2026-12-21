---
name: relative-time
description: A moment written as its distance from now ("5 minutes ago", "yesterday", "in 2 hours"), kept current on its own, with the full date in the tooltip. Use for timestamps in lists, tables, activity feeds and metadata of a Tesserae (C#/Transpose) app.
---

# RelativeTime

Renders a `<time datetime="...">` element. All instances on a page share one timer, which stops when none is on the page.

## Create

`UI.RelativeTime(DateTimeOffset time)` (a `DateTime` converts implicitly).

## Key configuration

- `.Short()` — for dense rows: "now", "5m", "9h", "2d", "3w", then the date.
- `.Secondary()`, and the text helpers `.Small()`, `.SemiBold()`, ... that `TextBlock` has.
- `.SetTime(DateTimeOffset)` / `Time`.
- `.Formatter(Func<DateTimeOffset, string>)` — your own wording, called again on every tick.
- `.Now(DateTimeOffset)` — measure against a fixed moment (a printed report, a screenshot test).

## Example

```csharp
using System;
using static Tesserae.UI;

var row = HStack().Gap(8.px()).Children(
    TextBlock("Quarterly review.pptx"),
    RelativeTime(DateTimeOffset.Now.AddMinutes(-12)).Secondary());
```

## Related

- TextBlock — `text-block.md`
- ChatTimeDivider — the separator between messages — `chat-time-divider.md`
