---
name: check-box
description: A two-state (checked/unchecked) labeled form control exposing its state as an observable. Use for boolean settings, opt-ins, and multi-select item lists in a Tesserae (C#/Transpose) app.
---

# CheckBox

`CheckBox` is a labeled boolean toggle. Its checked state is observable via
`AsObservable()`, so you can react to changes or bind it elsewhere.

## Create

`UI.CheckBox(string text = "")`.
Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.Checked(bool = true)` — set checked state. `.IsChecked` — get/set.
- `.Disabled(bool = true)` — disable interaction. `.IsEnabled` — get/set.
- `.SetText(string)` — label text.
- `.AsObservable()` — `IObservable<bool>` of the checked state.
- Text formatting: `.Size`, `.Weight`, `.TextAlign`.
- `.Validation(c => error-or-null, validator)` — a rule, its message on a reserved line below; see `validator.md`.

## Example

```csharp
using static Tesserae.UI;

var options = Stack().Children(
    CheckBox("Unchecked"),
    CheckBox("Checked").Checked(),
    CheckBox("Disabled").Disabled());

var remember = CheckBox("Remember me");
remember.AsObservable().Observe(isChecked => SaveSetting(isChecked));
```

## Related

- ChoiceGroup (single select) — `choice-group.md`
- Toggle — `/tesserae/inputs/toggle`
- Full docs & API: `/tesserae/inputs/check-box`
