---
name: dialog
description: A blocking modal dialog with a title, body and prebuilt action-button rows (Ok / OkCancel / YesNo / ...), plus awaitable variants. Use when prompting the user for a confirmation or quick decision in a Tesserae (C#/Transpose) app.
---

# Dialog

A blocking modal (built on `Modal`) for quick confirmations and small forms.
It can show custom command buttons or one of the prebuilt button rows, which
each have an awaitable counterpart that resolves with the user's `Response`.

## Create

`Dialog(IComponent content = null, IComponent title = null, bool centerContent = true)`,
or string overloads `Dialog(title)` / `Dialog(title, content)`. Bring factories
into scope with `using static Tesserae.UI;`.

## Key configuration

- `.Title(IComponent)` / `.Content(IComponent)` — set header / body.
- `.Commands(params IComponent[])` — custom command-button row, at the right like the prebuilt ones. The first given is the one at the right end.
- `.Ok(...)`, `.OkCancel(...)`, `.YesNo(...)`, `.YesNoCancel(...)`, `.RetryCancel(...)` — prebuilt button rows that wire up callbacks **and call `.Show()`**.
- `.OkAsync()`, `.OkCancelAsync()`, `.YesNoAsync()`, ... — awaitable variants returning `Task<Dialog.Response>` (`Ok`/`Cancel`/`Yes`/`No`/`Retry`).
- `.Show()` / `.Hide(Action onHidden = null)` — show / hide manually.
- `.SubmitOnEnter()` — Enter in a single-line field presses the primary button, and the dialog opens with the focus in
  its first field. For a dialog that is one short form.
- `.Draggable()` — drag handle. `.Dark()` / `.Light()` — the veil over the page, see `modal.md`.
- `.Height(UnitSize)` / `.MinHeight(UnitSize)` — sizing.
- `.RouteAs(key)` — part of the URL: Back closes it, a refresh or a link reopens it; `Router.RegisterLayer(key, value => ...)` for one built from a value. See `routing.md`.

## Keyboard and focus

- In a prebuilt row, Enter answers with the primary button and Escape with the last one (Cancel, or No). On a focused
  button, link, field or list, Enter does what it does there: with Cancel focused it cancels. `.SubmitOnEnter()` changes
  that for a single-line field.
- Closing it another way (`Hide()`, or light dismiss on `Ok`) runs the Escape callback, once.
- The same `Dialog` can be shown again, and a dialog can be opened from another: only the top one takes the keys, and
  the one underneath gets them back.
- A screen reader reads the title as the dialog's name and the content as its description.

## Example

```csharp
using static Tesserae.UI;

// Custom commands
Dialog dialog = null;
dialog = Dialog(TextBlock("Confirm"))
    .Content(TextBlock("Proceed with the change?"))
    .Commands(
        Button("Confirm").Primary().OnClick((c, e) => dialog.Hide()),
        Button("Cancel").OnClick((c, e) => dialog.Hide())
    );
dialog.Show();

// One short form: type, Enter
var name = TextBox().SetPlaceholder("Folder name");
Dialog(name, TextBlock("New folder")).SubmitOnEnter().OkCancel(() => Create(name.Text), btnOk: b => b.SetText("Create"));

// Awaitable prebuilt row
var answer = await Dialog("Delete?", "This cannot be undone.").YesNoAsync();
if (answer == Tesserae.Dialog.Response.Yes) { /* ... */ }
```

## Related

- Modal — `modal.md` (underlying surface)
- Panel — `panel.md`
- Full docs & API: `/tesserae/overlays/dialog`
