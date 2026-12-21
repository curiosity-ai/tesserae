---
name: rating
description: A star-rating control for collecting or displaying a 1-to-N value. Use when capturing or showing a star score in a Tesserae (C#/Transpose) app.
---

# Rating

A row of clickable stars on a 1-to-N scale. Supports interactive selection (clicking the current value again clears it to 0), read-only display, and a custom star count and colour.

## Create

`UI.Rating(int maxStars = 5)` — returns a `Rating`. Also `new Rating(maxStars)`.
Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.SetValue(int)` / `.Value` — set/read the rating (0 = unrated, clamped to `maxStars`).
- `.OnChange(Action<int>)` — fired when the value changes; receives the new value.
- `.ReadOnly(bool = true)` / `.IsReadOnly` — non-interactive display mode.
- `.Display(double)` — show an average to the nearest half star (`Rating(5).Display(3.5)`); makes the rating read-only. `.DisplayedValue` reads it back.
- `.Color(string)` — custom fill colour for active stars.
- `.Disabled(bool = true)` / `.IsEnabled` — disable the control. Code can still change it.
- `.Validation(c => error-or-null, validator)` — a rule, its message on a reserved line below; see `validator.md`.

Keyboard: the stars are one Tab stop. Arrow keys, Home and End change the value; Space or Enter on the
current star clears it. A read-only rating is announced as an image ("4 of 5 stars").

## Example

```csharp
using static Tesserae.UI;

var rating = Rating(5)
    .SetValue(3)
    .OnChange(v => Toast().Information(v == 0 ? "Cleared" : $"Rated {v}"));

// Read-only display
var stars = Rating(5).SetValue(4).ReadOnly();
```

## Related

- Full docs & API: `/tesserae/inputs/rating`
