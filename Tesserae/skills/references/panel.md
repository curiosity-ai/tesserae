---
name: panel
description: A side-anchored slide-in drawer with a title, content, footer and configurable size/side, light-dismiss and blocking modes. Use for property inspectors, detail views and side forms in a Tesserae (C#/Transpose) app.
---

# Panel

A drawer that slides in from one side of the screen. Has a title bar with close
button, a content area and a footer, with several preset sizes and a near/far
side.

## Create

`Panel(string title = null)` or `Panel(IComponent title)`. Bring factories into
scope with `using static Tesserae.UI;`.

## Key configuration

- `.Content(IComponent)` (also a settable property) / `.SetFooter(IComponent)` (or `.Footer` property).
- Sizes: `.Small()`, `.Medium()`, `.Large()`, `.LargeFixed()`, `.ExtraLarge()`, `.FullWidth()` (or the `.Size` property with `PanelSize`, or `.Size(ComponentSize)` for the first three and `ExtraLarge`).
- Side: `.Far()` / `.Near()` (or `.Side` with `PanelSide`).
- `.LightDismiss()` / `.NoLightDismiss()` — click-outside to close.
- `.Blocking()` / `.NonBlocking()` — block or allow page interaction.
- `.HideCloseButton()`. `.Dark()` / `.Light()` — the veil over the page, see `modal.md`.
- `.Show()` / `.Hide(Action onHidden = null)` / `.OnHide(...)`.
- `.RouteAs(key)` — part of the URL: Back closes it, a refresh or a link reopens it; `Router.RegisterLayer(key, value => ...)` for one built from a value. See `routing.md`.
- `.KeepOnNavigation()` — stay open on Back and on a link to another page, in an app that set `Layers.CloseOnNavigation` (see `layer.md`).

## Keyboard and focus

- Opening moves the focus into the panel (its first control, usually the close button, which is
  named "Close"; else the panel itself) and Tab stays inside it.
- Escape closes the panel while it shows a close button; on close the focus returns to the element
  that had it when the panel opened. While a menu, popover or another layer is open above the panel,
  Escape closes that first and leaves the panel open (`Layers.IsCovered`), as `ModalStack` does.

## Example

```csharp
using static Tesserae.UI;

Panel panel = null;
panel = Panel("Details").LightDismiss()
    .Content(Stack().Children(TextBlock("Panel content.")))
    .SetFooter(HStack().Children(
        Button("Cancel").OnClick((s, e) => panel.Hide()),
        Button("Save").Primary().OnClick((s, e) => panel.Hide())
    ));
panel.Medium().Far();
panel.Show();
```

## Related

- Modal — `modal.md`
- Dialog — `dialog.md`
- Full docs & API: `/tesserae/overlays/panel`
