---
name: choice-group
description: A radio-style group where exactly one Choice can be selected, in vertical or horizontal layout, exposing the selection as an observable. Use for 2–7 mutually exclusive options that should all stay visible in a Tesserae (C#/Transpose) app.
---

# ChoiceGroup

`ChoiceGroup` presents mutually exclusive options as radio buttons. Each option is a
nested `ChoiceGroup.Choice`. The selected choice is observable via `AsObservable()`.

## Create

`UI.ChoiceGroup(string label = "")` — the group with a header label.
`new ChoiceGroup.Choice(string text)` — each option (constructed inline).
Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

ChoiceGroup:

- `.Choices(params ChoiceGroup.Choice[])` — add options.
- `.Horizontal()` / `.Vertical()` — layout (default vertical).
- `.Required()` — mark the group required.
- `.Disabled(bool = true)` / `.IsEnabled` — disable the whole group. An option disabled on its own stays disabled when the group is enabled again.
- `.Validation(g => g.SelectedOption is null ? "Choose a plan" : null, validator)` — a rule, its message on a reserved line below; see `validator.md`.
- `.SelectedOption` — the currently selected `Choice`. Setting `choice.IsSelected` from code moves it too, without raising `OnChange`.
- `.AsObservable()` — `IObservable<Choice>` of the selection. It notifies a moment after the change, also for one made in code, so save from `.OnChange` and not from here.
- `.OnChange((group, e) => …)` — the user picked another option; not raised by a bound observable writing its value.

Choice:

- `.Selected()` / `.SelectedIf(bool)` — initial selection.
- `.Disabled(bool = true)` — disable a single option.
- `.OnSelect(choice => ...)` (or `.OnSelected`, the same) — per-option callback, when the user picks it.
- Text formatting — `.Tiny()` … `.Mega()`, `.SemiBold()` / `.Bold()`: a `Choice` is an
  `ITextFormating`, and the radio scales with the label.

## Example

```csharp
using static Tesserae.UI;

var group = ChoiceGroup("Pick one")
    .Required()
    .Choices(
        new ChoiceGroup.Choice("Option A").Selected(),
        new ChoiceGroup.Choice("Option B"),
        new ChoiceGroup.Choice("Option C").Disabled());

group.AsObservable().Observe(choice => Toast().Information(choice?.Text));
```

## Related

- CheckBox (multi-select) — `check-box.md`
- Questionnaire — the one-shot, inline form for a chat — `questionnaire.md`
- Full docs & API: `/tesserae/inputs/choice-group`
