---
name: layer
description: A technical container that renders its content at the end of the document so it escapes overflow:hidden and z-index stacking. Use as the projection primitive behind menus, tooltips and overlays in a Tesserae (C#/Transpose) app.
---

# Layer

Renders content outside the normal DOM tree (appended at the end of the
document) so it always overlays the rest of the UI without z-index tricks. It's
the base used by surfaces like `Modal`, `Panel` and `ContextMenu`; reach for it
directly only when building a custom overlay.

## Create

`Layer()` — returns a non-derivable `Layer`. `LayerHost()` creates an optional
host to confine layers to a sub-tree. Bring factories into scope with
`using static Tesserae.UI;`.

## Key configuration

- `.Content(IComponent)` — set the projected content.
- `.IsVisible` — get/set visibility.
- `.Host` — assign a `LayerHost` to control where content projects.

- `.RouteAs(key)` — part of the URL: Back closes it, a refresh or a link reopens it — see `routing.md`.

A layer that shows itself some other way than through the base class overrides `IsOnScreen` and calls
`NotifyShown()` / `NotifyHidden()`, which is how the router learns of it.

## Stacking

`Layers` hands out the z-indices. A custom overlay appended to the body yourself takes one with
`Layers.PushLayer(element)`; `Layers.AboveCurrent()` is the value to sit just above whatever is
showing (that is what popovers use). `Layers.PushAlwaysOnTop(element)` is for page chrome that lives
outside the body box — an edge-to-edge `Toast().Banner()` — and keeps it above layers pushed later.
Don't invent a z-index of your own.

## Example

```csharp
using static Tesserae.UI;

var layer = Layer();
layer.Content(
    HStack().Children(
        TextBlock("Rendered in a Layer."),
        Button("Toggle").Primary().OnClick((s, e) => layer.IsVisible = !layer.IsVisible)
    )
);
layer.IsVisible = true;
```

## Blocking the page behind a layer

A layer that blocks the page overrides `LocksPageScroll` (`protected virtual bool`, `false` by
default) and the base class stops the page behind it scrolling for as long as it is shown:

```csharp
protected override bool LocksPageScroll => !IsNonBlocking;   // what Modal and Panel do
```

`false` is the default because most layers are not blocking — a dropdown, a context menu, a toast
or a picker's suggestion list must leave the page scrollable. Call `UpdatePageScrollLock()` if a
property of yours changes the answer while the layer is already open.

**Never write `document.body.style.overflow` from a component.** `Layers` owns the lock: it
remembers whatever the application had on the body and restores exactly that once the last locking
layer has gone, so several overlays can be open at once, in any closing order, and an app shell
that declares "the body never scrolls" keeps that declaration.

## Back and links

`Layers.CloseOnNavigation = true;`, set once before `Router.Initialize()`, makes the browser's Back close the topmost
open `Modal`, `Dialog`, `Panel` or `Drawer` and stay on the page, and a link to another route close all of them. It is
off by default. A surface the user cannot dismiss and a non-blocking one stay open, as does one that called
`.KeepOnNavigation()`; an editor `UnsavedChangesGuard` tracks is asked about first. Leave it off where an open modal is
a route of its own; one named with `.RouteAs(key)` follows the URL either way.

## Related

- Modal — `modal.md`
- Dialog — `dialog.md`
- Full docs & API: `/tesserae/overlays/layer`
