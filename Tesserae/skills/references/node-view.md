---
name: node-view
description: An interactive node-graph editor (wraps BaklavaJS) with typed inputs/outputs, static and dynamic nodes, and save/load state; also a read-only live graph a program builds node by node, with components inside the nodes. Use when building flow/graph editors, or a live map of a running process (agents, pipelines), in a Tesserae (C#/Transpose) app.
---

# NodeView

A visual node-based editor. Define node types with typed input/output interfaces, listen for graph changes, and serialize/restore the graph as JSON. Built on BaklavaJS, so it initializes after the component mounts (calls before mount are queued).

## Create

`UI.NodeView(Action<NodeView.IViewSettings> settings = null)` — returns a `NodeView`. Usually size it to fill: `NodeView().S()`. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.DefineNode(typeName, ib => …)` — static node; use `ib.AddInput(name, () => …)` / `ib.AddOutput(name, () => …)`.
- `.DefineDynamicNode(typeName, buildBase, (inputs, outputs, ib) => …)` — outputs/inputs recomputed from current values.
- `.Register<T>()` — register a node type implementing `INodeView` (`IDynamicNodeView` for dynamic).
- `.OnChange(Action<NodeView>)` — fires (debounced) on graph edits.
- `.GetState()` / `.GetJsonState(bool formated = false)` / `.SetState(json or NodeViewGraphState)` — persistence.
- `NodeView.State()` — a `StateBuilder` to construct graphs programmatically.

In a view narrower than 640px the node palette is closed behind a `+` button, and a tap on an entry adds the node in the middle of the view. In a wider one an entry is dragged in, or added with Enter.

Interface builders (`NodeView.Interfaces`): `TextInterface`, `TextInputInterface`, `IntegerInterface`, `NumberInterface`, `CheckboxInterface`, `SelectInterface`, `SliderInterface`, `ButtonInterface`, `PortInterface(name, allowMultipleConnections = false)` (a bare port: its name, no control).

## Live graphs (a viewer the program draws)

For a graph the program builds and changes while it is on screen - a box per running job, a box per document it wrote - nothing has to be saved and reloaded. Each call changes one node or one connection; every other node keeps its element, and the view keeps the user's pan and zoom. All of them work before mount too (they are queued).

- `.ReadOnly(bool readOnly = true)` — a viewer: no palette, context menus or node menus, ports start no connections, no keyboard commands (delete, undo, copy, paste), toolbar with Zoom To Fit only. Pan, zoom, select and move still work. `IsReadOnly`.
- `.AddNode(type, id, title, x, y, width = 0, expectedHeight = 0)` — add a node of a defined type at graph coordinates. `id` is yours and names the node in every other call; `width` 0 = the type's `Width`; the type's `TwoColumn` applies. `expectedHeight` is what layout counts until the node has rendered (it renders on the next frame).
- `.RemoveNode(id)`, `.HasNode(id)`, `.SetNodeTitle(id, title)`, `.MoveNode(id, x, y)`.
- `.Connect(fromId, outputName, toId, inputName)` / `.Disconnect(...)`.
- `.SetNodeContent(id, IComponent)` — a component inside the node, under its ports (spans both columns). Rendered once and kept: update it in place (`Stack.Add` / `Remove` / `Replace`, `TextBlock.Text`) instead of setting it again. `null` removes it.
- `.SetNodeHeader(id, IComponent)` — a component in the title bar after the title (a state icon, a badge).
- `.SetNodeAccent(id, NodeView.NodeAccent)` — a coloured bar down the left edge from the theme's tokens: `None`, `Primary`, `Success`, `Danger`, `Warning`, `Neutral`. `.SetNodeClass(id, className, enabled = true)` for your own classes; both survive Baklava re-rendering the node.
- `.OnNodeClick((view, id) => …)` — a press and release on a node without dragging it (ports and menus excluded).
- `.GetNodeBounds(id)` — `NodeBounds { X, Y, Width, Height, Right, Bottom }` in graph coordinates, or null.
- `.FindFreePosition(x, y, width, height, gap = 24)` — `(x, y)` if a box that size fits there, else the first free place straight below; use it to place a new node beside the ones on screen.
- `.ZoomToFit()` (the whole graph) and `.ZoomToNodes(ids…)` (only these nodes, e.g. the ones still working) — the only calls that move the view. They do nothing while the view is off the page, so call one again when it is shown.

Keep a node's size steady while its content changes (reserve room, e.g. `.MinHeight(...)` on a list that holds the latest N rows), so nodes placed under it never overlap it.

## Example

```csharp
using static Tesserae.UI;

var nodeView = NodeView().S();

nodeView.DefineNode("SimpleNode", ib =>
{
    ib.AddInput("inp",  () => Tesserae.NodeView.Interfaces.TextInputInterface("Input", "Initial value"));
    ib.AddOutput("out", () => Tesserae.NodeView.Interfaces.TextInterface("Output", "Result"));
});

nodeView.OnChange(nv => console.log(nv.GetJsonState(true)));
```

A live, read-only view:

```csharp
var flow = NodeView().ReadOnly().S();

flow.DefineNode("Session", ib => ib.TwoColumn().Width(300)
    .AddInput("in",   () => Tesserae.NodeView.Interfaces.PortInterface("in"))
    .AddOutput("out", () => Tesserae.NodeView.Interfaces.PortInterface("out", allowMultipleConnections: true)));

var calls = VStack().WS();

flow.AddNode("Session", "lead", "Explore lead", 40, 70)
    .SetNodeContent("lead", calls)
    .SetNodeAccent("lead", Tesserae.NodeView.NodeAccent.Primary)
    .OnNodeClick((_, id) => OpenConversation(id));

// later, as the run goes on - nothing is redrawn but the new row and the new node
calls.Add(TextBlock("units 3kd9… 8fj2…").XSmall());

var lead = flow.GetNodeBounds("lead");
var at   = flow.FindFreePosition(lead.Right + 80, lead.Y, 300, 240);
flow.AddNode("Session", "agent-1", "Order checkout", at.x, at.y, expectedHeight: 240)
    .Connect("lead", "out", "agent-1", "in");
```

## Related

- Diagram — a read-mostly flow chart, laid out for you — `diagram.md`
- WorkerCard / ToolCall — the same agent work as rows in a chat — `worker-card.md`, `tool-call.md`
- SplitView (common layout for an editor + JSON pane) — `/tesserae/layout/split-view`
- Full docs & API: `/tesserae/charts/node-view`
