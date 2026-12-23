---
name: pan-zoom
description: A window onto any component larger than it, to pan, zoom and fit. Use for large boards, images or drawings in a Tesserae (C#/Transpose) app.
---

# PanZoom

Buttons and links in the content keep working; a drag that starts on one does not click it. `Diagram`, `BoxMap`,
`NodeView`, `TreeMap` and `Mermaid` pan and zoom by themselves.

## Create

- `UI.PanZoom(IComponent content)` — give it a height. The content takes its own size.

## Key configuration

- `.FitToView()`, `.ZoomBy(double)`, `.ZoomTo(double)`, `.PanBy(x, y)`, `.Zoom`. It stays fitted until it is moved.
- `.ZoomLimits(double minimum, double maximum)` (0.1 and 4), `.FitPadding(int)` (16).
- `.WheelZoom()` — the wheel zooms without Ctrl, for a view that fills its page.
- `.Controls(false)` — without the buttons. `.OnZoomed(Action<double>)`. `.Content(IComponent)`.

Drag, pinch, Ctrl and the wheel, double-click to fit. With the focus: the arrow keys, `+`, `-` and `0`.

## Example

```csharp
using static Tesserae.UI;

var board = PanZoom(largeBoard).H(480.px()).WS();
```

## Related

- `diagram.md`
- `box-map.md`
- `node-view.md`
