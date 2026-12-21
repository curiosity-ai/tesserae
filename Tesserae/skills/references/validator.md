---
name: validator
description: Coordinates validation across multiple form components, tracking user interaction and updating visual state. Use when validating forms or groups of inputs in a Tesserae (C#/Transpose) app.
---

# Validator

Centralizes validation for components implementing `ICanValidate`, which every input that holds a value does: text boxes and areas, `Dropdown`, `Picker`, `CheckBox`, `Toggle`, `ChoiceGroup`, `IconToggle`, `Slider`, `StepsSlider`, `Rating`, `TagsInput`, `NumberPicker`, `ColorPicker`, the date and time pickers, `DateRangePicker`, `TimeHistogramPicker`, `GridPicker`, `CronEditor`, `EditableLabel` / `EditableArea`, `FileSelector`, `FileDropArea`, `SquireEditor` and `AnnotatedTextEditor`. It only shows errors for fields the user has touched — until a full revalidation (form submit) is forced. Register rules via each component's `.Validation(...)` method passing the validator.

## Create

`UI.Validator()` — returns a `Validator`. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- Register via the input's fluent method: `textBox.Validation(tb => error-or-null, validator)`.
- `.OnValidation(validity => …)` — fires with a `ValidationState` (`Invalid` / `NoInvalidComponentFoundSoFar` / `EveryComponentIsValid`); use to enable/disable submit.
- `.AreCurrentValuesAllValid()` — check all components without showing errors (good for initial submit-button state).
- `.Revalidate()` / `.IsValid` — force-validate everything (shows errors), returns bool.
- `.ResetState()` — clear all validation state.
- `.RegisterFromCallback(Func<bool> isInvalid, Action onRevalidation)` — rule not tied to a component.
- `.Debounce(delayInMs)` / `.Debounce(delayInMs, maxDelayInMs)`.
- A component given `.Validation(...)` reserves the line for its error message from the start (root class `tss-has-validation`), so a message appearing or clearing never moves the fields below it. The line is one line: a longer message is ellipsized, with the full text as its tooltip. An error set by hand with `.Error()` + `.IsInvalid()` only takes its line while it shows.

- A rule runs when the user, or a setter called from code, changes the value. A value written by `.Bind(...)` does not start one, but it does run it again while a message is showing.
- An invalid control says so to assistive technology (`aria-invalid`, described by its message). Disabled looks the same on every input: `.Disabled()` / `.IsEnabled`.

Built-in rule helpers live on `Validation` (e.g. `Validation.NonZeroPositiveInteger(tb)`).

## Example

```csharp
using static Tesserae.UI;

var validator = Validator().OnValidation(v =>
    console.log(v == ValidationState.Invalid ? "Invalid!" : "Valid!"));

var name = TextBox("").Required();
name.Validation(tb => string.IsNullOrWhiteSpace(tb.Text) ? "Name cannot be empty" : null, validator);

var age = TextBox("").Required();
age.Validation(tb => Validation.NonZeroPositiveInteger(tb) ?? "Age must be a positive integer", validator);

var plan = ChoiceGroup("Plan").Choices(Choice("Free"), Choice("Team")).Required()
    .Validation(g => g.SelectedOption is null ? "Choose a plan" : null, validator);

var submit = Button("Validate").OnClick((s, b) => validator.Revalidate());
```

## Related

- TextBox — `/tesserae/inputs/text-box`
- Dropdown — `/tesserae/inputs/dropdown`
- Full docs & API: `/tesserae/forms/validator`
