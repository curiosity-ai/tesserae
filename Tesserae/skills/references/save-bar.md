---
name: save-bar
description: A bar at the foot of a settings page that says how many changes have not been saved, with Save and Discard. Use where several settings are saved together in a Tesserae (C#/Transpose) app.
---

# SaveBar

The one place a page of settings is saved from. It sticks to the bottom edge of what scrolls, and its place is kept
while there is nothing to save, so nothing moves when it appears. While it is on the page it tracks itself in
`UnsavedChangesGuard`, so leaving with changes asks first (once the guard is wired into `Router.OnBeforeNavigate`).

## Create

`UI.SaveBar(string name, Func<Task<bool>> onSave, Action onDiscard)`: `name` is used in the question asked on the way
out, `onSave` answers whether the save went through (and says itself what went wrong), `onDiscard` puts back what was
saved last. Add it as the last child of the page. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.Changes(int count)` — how many changes have not been saved; 0 puts the bar away. Compare with what was saved rather than counting edits, so undoing one by hand counts.
- `.Count` — the number shown.

A save that answers `false` or throws keeps the changes. What changes while a save is under way stays unsaved.

## Example

```csharp
using static Tesserae.UI;

var name = TextBox(saved.Name);

var bar = SaveBar("Workspace",
    onSave:    async () => { saved.Name = name.Text; return await SaveAsync(saved); },
    onDiscard: () => name.Text = saved.Name);

name.OnInput((_, __) => bar.Changes(name.Text != saved.Name ? 1 : 0));
```

## Related

- UnsavedChangesGuard — `unsaved-changes-guard.md`
- SettingRow — `setting-row.md`
- SaveButton — one button for one save — `save-button.md`
