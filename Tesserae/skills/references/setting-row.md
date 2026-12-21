---
name: setting-row
description: One setting as a line to read - its name, the value in force and where it came from - with the controls that change it opening under the row. Use for settings pages, inherited values and overrides in a Tesserae (C#/Transpose) app.
---

# SettingRow

A page of `SettingRow`s says what is set. The controls stay out of sight until asked for, so the page can be read
before it is edited. Rows stacked on each other draw a line between them, and their values line up. In a container
under 520px the value goes under the name.

## Create

`UI.SettingRow(string title, string description = null)`. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.Value(string)` / `.Value(IComponent)` — the value in force, in words or as a component (a quiet `Badge`).
- `.From(string source)` — where an inherited value comes from (drawn as "From Acme"); `null` for one set here.
- `.Editor(Func<IComponent> editor, string text = null)` — the controls, built each time they are opened, and the button that opens them ("Change").
- `.Reset(string text, Action onReset)` — the way back to the inherited value; `.Reset(null, null)` removes it.
- `.Action(IComponent)` — something of its own at the end of the row: a menu, a link.
- `.Open()` / `.Close()` / `.IsOpen` / `.OnOpen(Action<SettingRow>)` — opening focuses the first control, closing gives the focus back to the button. Call `.Close()` once a save went through.

## Example

```csharp
using static Tesserae.UI;

var row = SettingRow("Model", "What new work starts with").Value("Large").From("Acme");

void Inherit() => row.Value("Large").From("Acme").Reset(null, null);

row.Editor(() => ChoiceGroup().Horizontal().Choices(Choice("Large"), Choice("Small")).OnChange((group, _) =>
{
    row.Value(group.SelectedOption.Text).From(null).Reset("Use Acme's", Inherit).Close();
}), "Override");
```

## Related

- SaveBar — several settings saved together — `save-bar.md`
- PropertyGrid — an editor built from an object — `property-grid.md`
- Badge — `badge.md`
