---
name: file-selector-and-drop-area
description: Two file-input components — FileSelector (dialog-style picker, validatable) and FileDropArea (drag-and-drop zone). Use when users need to pick or drop files in a Tesserae (C#/Transpose) app.
---

# FileSelector & FileDropArea

`FileSelector` is a text-box-styled single-file picker that supports validation. `FileDropArea` is a drag-and-drop zone that also opens the file dialog on click and can accept multiple files (including dropped directories).

## Create

- `UI.FileSelector()` — returns a `FileSelector`.
- `UI.FileDropArea()` or `UI.FileDropArea(IComponent component)` — returns a `FileDropArea` (the overload wraps your own content as the drop target).

Bring factories into scope with `using static Tesserae.UI;`.

## FileSelector configuration

- `.SetPlaceholder(text)` — text shown when empty.
- `.SetAccepts(accepts)` — accepted types, e.g. `".zip,.rar"` or `"image/*"`.
- `.OnFileSelected((fs, e) => …)` — handler; read `fs.SelectedFile` (`.name`, `.size`).
- `.Disabled(bool = true)` / `.IsEnabled` — disable the box and its button.
- `.Required()` / `.NoTextBox()` / `.Reset()`. Implements `ICanValidate` (`Error`, `IsInvalid`, `IsRequired`).

## FileDropArea configuration

- `.Multiple()` — accept multiple files.
- `.SetAccepts(accepts)` — accepted types.
- `.OnFilesDropped((sender, File[] files) => …)` — handler. It is called **once per drop** (or once per file-dialog selection) with every file in it, in drop order, so a handler that opens a dialog or starts a batch runs once. Dropped folders are read completely, subfolders included. Without `.Multiple()` the handler gets only the first file.
- `.Disabled(bool = true)` / `.IsEnabled` — takes no click and no file. A file dropped on it does nothing, rather than having the browser open it.
- `.Validation(...)` — runs after files were taken; the message has a line inside the area.
- `.SetContent(IComponent)` / `.OpenFileSelection()` / `.Reset()`.

Both overloads open the file dialog on click. With `FileDropArea(component)`, a click that lands on an interactive element of your own content (`a`, `button`, `input`, `select`, `textarea`, `label`, `[role=button]`, `[role=link]`, `[contenteditable=true]`) runs that element's handler instead, so wrapped content can keep its own buttons.

## Example

```csharp
using static Tesserae.UI;

var selector = FileSelector()
    .SetPlaceholder("Select an image")
    .SetAccepts("image/*")
    .OnFileSelected((fs, e) => console.log($"Selected: {fs.SelectedFile.name}"));

var drop = FileDropArea()
    .Multiple()
    .OnFilesDropped((sender, files) =>
    {
        foreach (var f in files) console.log($"Dropped: {f.name}");
    });
```

## Related

- Validator (form validation) — `validator.md`
- Full docs & API: `/tesserae/inputs/file-selector-and-drop-area`
