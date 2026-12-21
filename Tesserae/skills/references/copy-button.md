---
name: copy-button
description: CopyButton copies a value to the clipboard and answers on the button itself; CopyField shows a read-only value (a link, an id, an API key) with that button beside it, optionally masked. Use whenever a Tesserae (C#/Transpose) app offers "copy" for a value.
---

# CopyButton / CopyField

The icon turns into a check for a moment when the value reached the clipboard and into a cross when the browser refused, so a
copy needs no toast.

## Create

- `UI.CopyButton(string value)` — a small icon button.
- `UI.CopyButton(Func<string> value)` — reads the value when it is clicked.
- `UI.CopyField(string value = null)` — the value in a read-only field, with the button at its end.

## CopyButton

- `.SetLabel(string what)` — what is copied: the tooltip and the accessible name become "Copy {what}". Set it when there is
  more than one on the page.
- `.SetText(string)` — show a label beside the icon. `.Bordered()` — draw the button's edge.
- `.SetValue(string)` / `.SetValue(Func<string>)`, `.Disabled(bool = true)` / `IsEnabled`.
- `.OnCopied(() => ...)` — after a copy that worked.
- `CopyAsync()` — copy from code (a keyboard shortcut); resolves to whether it worked.

A click does not reach the row or card the button sits in.

## CopyField

- `.SetValue(string)` / `Value`, `.SetLabel(string what)` (names the field and its button), `.OnCopied(...)`.
- `.Secret()` — mask the value and add a button that shows it. Copy works while it is masked.

Focusing the field selects the whole value.

`Clipboard.TryCopyAsync(string)` is the copy on its own, without a toast: a `Task<bool>`. `Clipboard.Copy(...)` shows one.

## Example

```csharp
using static Tesserae.UI;

var share = VStack().Gap(12.px()).Children(
    Label("Link").SetContent(CopyField("https://example.com/d/4821").SetLabel("link")),
    Label("API key").SetContent(CopyField("sk-51c0a9e27f").SetLabel("API key").Secret()));

var commit = HStack().AlignItemsCenter().Children(
    TextBlock("a1b2c3d"), CopyButton("a1b2c3d4e5f6").SetLabel("commit id"));
```

## Related

- Button — `.AnimateOnClick(...)` for other actions that answer in place — `button.md`
- TextBox — a value the person can edit — `text-box.md`
