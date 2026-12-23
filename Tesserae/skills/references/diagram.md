---
name: diagram
description: A zoomable diagram surface of pill nodes and cards (a header over rows, each row with ports), joined by labelled arrows, laid out automatically from the connections, with groups and child diagrams that open inside a shape. Scales to thousands of shapes. Use to show an architecture, a class or table diagram, a pipeline or any box-and-arrow flow in a Tesserae (C#/Transpose) app.
---

# Diagram

`Diagram` draws boxes and arrows. You declare the *flow* - what connects to what - and the layout is computed from it:
layers follow the arrows, every group is laid out as its own block, and a long flow folds into bands. Arrows are drawn on
a canvas behind the shapes and follow panning, zooming, dragging and resizing.

Two kinds of shape:

- **`Node`** - a pill with an optional icon and text (a step, a junction). A node with no text is a circle.
- **`Card`** - a box with a header (icon, title, subtitle, badge) over rows. Each row has a port on either side, so an
  edge can start or end at a row: a class with its members, a table with its columns, an application with its interfaces.
  Its kind (`DiagramCardKind`) picks the icon and accent: `Application`, `Service`, `Component`, `Database`, `Table`,
  `Class`, `Interface`, `Queue`, `External`, `Actor`, `Note`.

**It scales.** Only the shapes in view have an element in the page; when zoomed out below 40%, or when more than 400 are in
view, every shape is drawn on the canvas instead (cards keep their accent band, title and row bars). Cards compute their
size from their rows, so thousands are never measured.

**Shapes open child diagrams.** `.Opens(title, child)` on a shape: a click grows the shape into a box that fills the view
while the diagram zooms into it, and the child diagram is drawn inside, with a breadcrumb. Escape, the back button or a
crumb goes back. Children open inside children.

For an editable node graph with typed inputs and outputs, use `NodeView` (`node-view.md`); for a static two-axis
layout, `Grid`.

## Create

`UI.Diagram()` - the surface. `UI.DiagramNode(string text = "")` - a pill. `UI.DiagramCard(string title, DiagramCardKind kind = Default)`
- a card. Bring factories into scope with `using static Tesserae.UI;`.

Give it a height (`.H(400.px())`); it fills the width it is given.

## Key configuration

Diagram:

- `.Connect(from, to, label = null, DiagramLine line = Solid, DiagramArrow arrow = End, string color = null)` - an arrow,
  adding either shape if needed. `from` and `to` are each a shape or a **`Port`** (`card.Port("ID")`, `card.Port(0)`).
  `DiagramLine`: `Solid`, `Dashed`, `Dotted`. `DiagramArrow`: `End`, `None`, `Both`. Labels sit on the curve's middle.
- `.Group(label, params Shape[])` / `.Group(label, color, params Shape[])` - a dashed frame around shapes that belong
  together; the layout keeps a group together and never overlaps two.
- `.Direction(DiagramDirection.LeftToRight | TopToBottom)` - the direction the arrows are laid out in.
- `.Nodes(params Shape[])` / `.Add(shape)` / `.Remove(shape)` / `.Clear()`.
- `.AutoArrange()` - lay everything out again, including shapes the user dragged, and fit the view.
- `.FitToView()`, `.ZoomBy(factor)`, `.ZoomTo(zoom)`, `.Zoom`.
- `.WheelZoom()` - the wheel zooms (off by default so a diagram in a scrolling page leaves the wheel to the page;
  Ctrl+wheel and trackpad pinch always zoom). `.Controls()` - zoom in, zoom out and fit buttons in the corner.
- `.MaxMountedShapes(int)` (400) and `.CanvasBelowZoom(double)` (0.4) - when shapes are drawn on the canvas instead.
- `.Title(string)` - the first crumb when a child is open.
- `.OnShapeMoved(shape => ...)` - after the user dragged a shape (persist `shape.PositionX` / `PositionY`; `shape.Key` is
  yours to map it back to your data). `.OnChildOpened((shape, child) => ...)`, `.OnChildClosed(shape => ...)`.
- `.OpenChild(shape)` / `.CloseChild()` (both `Task`), `.IsChildOpen`, `.OpenShape`, `.OpenChildDiagram`.
- `.Status(WorkStatus?)` on a `Node` or `Card` - an icon on its corner. Edges between two shapes with a status show
  progress: solid after what is done, moving into what runs, dashed ahead of the rest. See `work-status.md`.
- `.DotSpacing(int)` / `.NoDots()` / `.NotDraggable()` - the background.
- Double-click the background to fit the view.

Card:

- `.Subtitle(string)`, `.Badge(string)`, `.Kind(DiagramCardKind)`, `.Icon(UIcons)`, `.Accent(color)`, `.SetTitle(string)`.
- `.AddRow(text, detail = null, marker = null, key = null)` - a row: its text, the detail at the right edge (a type), a
  short marker before it (`PK`, `FK`, `+`, `-`, `#`) and the key its port is found by.
- `.Port(keyOrText)` / `.Port(index)` - a row's port, for `Connect`.
- `.CardWidth(double)` fixes the width; by default a card is as wide as its header and rows need (measured in the theme's fonts, without building it), 160 to 440. Text cut short past that shows whole in a tooltip on hover. `.MaxRows(int)` (14; the rest is "+N more", and their ports end there).
- `.At(x, y)`, `.Opens(title, Diagram)` / `.Opens(title, Func<Task<Diagram>>)` (built the first time it opens),
  `.OnClick(...)`, `.OnContextMenu(...)`.

Node:

- `.SetText(string)` / `.Text`, `.SetIcon(UIcons icon, string color = "", TextSize size = Small, UIconsWeight weight = Regular)`
  / `.SetIcon(Emoji, TextSize)` / `.SetImage(url)` / `.ClearIcon()`.
- `.Default()` / `.Primary()` / `.Secondary()` / `.Success()` / `.Warning()` / `.Danger()`, `.Color(background, foreground, border)`.
- `.At(x, y)`, `.Opens(...)`, `.OnClick(...)` / `.OnContextMenu(...)` - a click is not raised after a drag.

## Keyboard

The diagram is one tab stop. The arrow keys move from shape to shape and a live region says each one, its status and
where it leads; Enter clicks it (and opens its child), the menu key raises its context menu, Shift and an arrow pans, `+` `-` `0` zoom
and fit, Escape lets go. Set `.Title(...)` or `.AriaLabel(...)` so the diagram has a name.
## Example: an architecture that opens into a class diagram

```csharp
using static Tesserae.UI;

var portal  = DiagramCard("Customer portal", DiagramCardKind.Application).Subtitle("Java").Badge("Web");
var billing = DiagramCard("Billing", DiagramCardKind.Application).Subtitle("COBOL · batch")
    .AddRow("Invoice run", "nightly", key: "run").AddRow("Print export", "AFP", key: "print");
var db      = DiagramCard("BILLDB", DiagramCardKind.Database).AddRow("INVOICE").AddRow("CUSTOMER");
var events  = DiagramCard("invoice-events", DiagramCardKind.Queue);

billing.Opens("Billing", () => Task.FromResult(BillingClasses()));

var estate = Diagram().Title("Estate").Controls().WheelZoom()
    .Group("Finance", billing, db)
    .Connect(portal, billing.Port("run"), "requests a re-run")
    .Connect(billing.Port("run"), db.Port("INVOICE"), "writes")
    .Connect(billing.Port("print"), events, "publishes", DiagramLine.Dashed)
    .WS().H(520.px());

Diagram BillingClasses()
{
    var run   = DiagramCard("InvoiceRun", DiagramCardKind.Class).AddRow("run(date)", "void", "+").AddRow("price(c)", "Invoice", "-");
    var rules = DiagramCard("TaxRules", DiagramCardKind.Class).AddRow("rateFor(region)", "Rate", "+");
    return Diagram().Connect(run.Port("price(c)"), rules.Port("rateFor(region)"), "calls");
}
```

## Related

- NodeView - an editable node graph with typed interfaces - `node-view.md`
- Tree - hierarchy rather than flow - `tree.md`
- BoxMap - nested boxes that open in place, with dependency arrows - `box-map.md`
- Plan - a task list with progress, when the steps are sequential - `plan.md`
- Grid - for a layout rather than a graph - `grid.md`
- Full docs & API: `/tesserae/charts/diagram`
