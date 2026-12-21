---
name: calendar
description: A month grid for picking a date or a range of dates, drawn by the theme, with names and week start from the browser's locale. Use when dates are what a page is about, or to replace the browser's popup on DatePicker, DateRangePicker and DateTimePicker in a Tesserae (C#/Transpose) app.
---

# Calendar

A month grid that picks one date or a range. It stands on a page by itself, and
`.Calendar()` on `DatePicker`, `DateRangePicker` and `DateTimePicker` opens one from the
field in place of the browser's popup.

## Create

`UI.Calendar(DateTime? date = null)` - optionally with a date already picked.
Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.OnChange(Action<Calendar>)` - the user picked. A range calls it for both picks; `To` is null after the first.
- `.SelectedDate` - the picked `DateTime?`. `.From` / `.To` - the range.
- `.Range()` - the first pick is the start and the second the end, in either order.
- `.VisibleMonths(int)` - months side by side (1).
- `.SetDate(DateTime?)`, `.SetRange(from, to)` - pick or clear from code, without `OnChange`. `.GoTo(date)` only shows its month.
- `.SetMin(DateTime?)`, `.SetMax(DateTime?)` - limits; the arrows stop at them.
- `.DisabledDays(Func<DateTime, bool>)` - days that cannot be picked. A range may span them.
- `.FirstDayOfWeek(DayOfWeek)`, `.Locale("de-DE")` - instead of the browser's.
- `.Today(DateTime)` - the day marked as today, when it is not the browser's.
- `.Disabled()`, `.Focus()`.
- `.Bind(observable)` takes a `SettableObservable<DateTime?>`, or a `SettableObservable<(DateTime? from, DateTime? to)>` for a range.

Keyboard: arrows by day and week, Home / End within the week, PageUp / PageDown by month
(with Shift, by year), Enter or Space picks. The grid keeps six rows, so nothing below it
moves from one month to the next.

## In a field

```csharp
DatePicker().SetMin(DateTime.Today).Calendar();

DatePicker()
   .Calendar(c => c.DisabledDays(IsWeekend))
   .Validation(p => p.Text != "" && IsWeekend(p.Date) ? "Choose a weekday" : null);

DateRangePicker().Calendar(); // one popup for both dates
```

- The field stays the browser's: a date can be typed, and its min, max and step apply to the calendar.
- A typed date is not held to `DisabledDays`: check those in `Validation` too.
- The button in the field, Space, F4 and Alt+Down open it. Escape closes it.
- On a phone or tablet `.Calendar()` does nothing and the browser's picker opens.

## Example

```csharp
using static Tesserae.UI;

var nights = Calendar().Range().VisibleMonths(2)
   .SetMin(DateTime.Today)
   .OnChange(c => { if (c.To is DateTime to) ShowPrice(c.From.Value, to); });
```

## Related

- DatePicker - `date-picker.md`
- DateRangePicker - `date-range-picker.md`
- DateTimePicker - `date-time-picker.md`
- Scheduler (appointments on a calendar) - `scheduler.md`
