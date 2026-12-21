---
name: box-map
description: An architecture map of nested boxes that open in place, with weighted arrows bundled between them, change heat between two versions and database tables with their keys. Use when showing how the parts of a system or a codebase depend on each other in a Tesserae (C#/Transpose) app.
---

# BoxMap

A system drawn as boxes. Each box is a part (a service, a folder, a file, a
table); a box with children opens **in place** on double click and lays its
children out inside itself. Arrows go between the deepest boxes that are on
screen: while a box is closed, every arrow into anything inside it ends on the
box. Arrows between two open boxes are bundled into one thick trunk between
their outermost differing parents, with a gateway dot where the trunk crosses a
box's border and thin branches inside it, so a busy codebase still reads.

Arrows run in straight lines with right angles and go around the boxes. An open
box with more than 150 direct children draws direct lines and curves instead,
which can pass behind boxes.

It is pannable and zoomable (drag the background, wheel or pinch; `0`/`f` fits,
`+`/`-` zoom, Escape clears the selection) and boxes can be dragged; a dragged
box keeps its place across relayouts, and `.RememberPositions(key)` keeps it
across visits.

## Create

`UI.BoxMap(BoxMapNode root = null, IEnumerable<BoxMapLink> links = null)` — the root is not drawn; its children are the top level.
`UI.BoxMapNode(string id, string name, string summary = null, BoxMapKind kind = BoxMapKind.Group)` — one box. Ids are unique across the tree.
`UI.BoxMapLink(string from, string to, double weight = 1, string label = null)` — a dependency between two boxes at any depth.

```csharp
var root = BoxMapNode("root", "Shop").Add(
    BoxMapNode("user", "Customer", kind: BoxMapKind.Actor),
    BoxMapNode("web", "Website", "What customers use", BoxMapKind.Container).Add(
        BoxMapNode("f:web/cart.ts", "cart.ts", kind: BoxMapKind.File).WithMeta("212 lines")),
    BoxMapNode("db", "Database", kind: BoxMapKind.Datastore).Add(
        BoxMapNode("t:orders", "orders", kind: BoxMapKind.Table).WithColumns(
            new BoxMapColumn("id", "uuid", BoxMapColumnKey.Primary),
            new BoxMapColumn("customer_id", "uuid", BoxMapColumnKey.Foreign))));

var links = new[]
{
    BoxMapLink("user", "web", 1, "HTTPS"),
    BoxMapLink("f:web/cart.ts", "t:orders", 6, "SQL"),
};
```

`BoxMapKind` picks the shape: `Group` (default), `System`, `Container`,
`Datastore`, `Actor` (a pill), `Outside` / `External` (dashed, for what the
system calls but does not own), `File` (a compact mono chip) and `Table`
(a column list, primary and foreign keys marked; the first four rows show,
double click shows all).

`BoxMapNode` also has `Badge` (corner text; `null` = how many leaves it holds,
`""` = none), `Detail` (a mono line in the hover tip, e.g. a path), `Meta`
(small text under the name, e.g. a line count), `Quiet` (a hub everything uses,
such as shared helpers: drawn faintly and kept out of the layout's decisions),
`Columns`, `Data` (anything you want back in a callback) and read-only `Parent`,
`Children`, `IsLeaf`. The fluent `WithBadge`, `WithDetail`, `WithMeta`,
`AsQuiet`, `WithColumns`, `WithData` and `Add(params BoxMapNode[])` return the node.

## Configuration

- `.Data(root, links)` — replaces the map. Open boxes, the selection and dragged positions are kept for ids that still exist.
- `.Open(params string[] ids)` / `.Close(id)` / `.CloseAll()` / `.IsOpen(id)` — opening a box opens its ancestors too; callable before `.Data`.
- `.Select(id)` — selects a box: everything not connected to it fades, and its arrows show their labels.
- `.Fit()` — fits everything on screen. `.Tidy()` — forgets dragged positions and lays out again.
- `.RememberPositions(string key)` — keeps dragged positions in `localStorage` under that key.
- `.Footer(IComponent)` — a bar along the bottom (a timeline, version pickers).
- `.HideToolbar()` — removes the zoom / Fit / Tidy / Close all buttons.

## Changes between two versions

- `.Changes(IReadOnlyDictionary<string, BoxMapChange> leaves, IEnumerable<BoxMapLink> added = null, IEnumerable<BoxMapLink> removed = null)` — marks what changed. Keys are **leaf** ids; groups add up their leaves. A changed box glows by how much it changed (log scale) and names its change on a chip: `+added −removed`, or `new`, `gone` or `moved` when every leaf under it is. Each kind has its own hue (new green, gone red and struck through, moved blue, the rest amber), so colour is never the only signal. `added` links are drawn green, `removed` links dashed red.
- `BoxMapChange`: `new BoxMapChange(added, removed, isNew: true)` for a leaf that did not exist before, `isDeleted: true` for one that is gone (keep it in the tree so it can be shown), `{ MovedFrom = "old/path.ts" }` for one that moved or was renamed (its lines count only what changed in the move), `{ Note = "…" }` for a line in the hover card.
- `.OpenChanges(int maxLeaves = 30)` — opens what it takes to show the changed leaves; with more than `maxLeaves`, only their parents.
- `.ClearChanges()`.

### Walking through the changes

While changes are shown, the toolbar has `‹ 3 of 41 ›`, and `n` / `p` step too. Each step selects one changed leaf, opens
the boxes above it and moves the camera to it with its neighbours. The order is how a change is read: what is gone first,
then what changed or moved, then what is new; within each, the leaves most depended on (incoming link weight) first.

- `.NextChange()` / `.PreviousChange()` / `.FocusChange(int index)` — step from code; `ChangeCount` and `ChangeIndex` (-1 before the first step) say where the walk is. Each step raises `OnSelect`.
- `.Focus(string id)` — selects any box and moves the camera to it, opening what is above it (`Select` does not move the camera).

## Events

- `.OnSelect(Action<BoxMapNode>)` — a box was selected (null when the selection was cleared).
- `.OnOpenLeaf(Action<BoxMapNode>)` — a leaf was double clicked (open the file, show the table). Its cursor says so once a handler is set.
- `.OnToggle(Action<BoxMapNode, bool>)` — a box was opened (`true`) or closed.
- `.OnContextMenu(Action<BoxMapNode, MouseEvent>)` — right click on a box; show a `ContextMenu` with `ShowAt`.

## Large maps

Rendering is lazy by default, so a map of thousands of boxes stays responsive:

- Only boxes inside the viewport (plus half a viewport around it) have an element; panning past that draws the next window.
- Boxes too small to see at the current zoom are not drawn; an open box whose children are too small shows a hatch instead. At most ~900 boxes are drawn at once: past that, the smallest fold first.
- Zoomed out far enough that no text is readable, boxes are drawn without text.
- Arrows off screen, and the branches inside boxes too small to read, are not drawn.
- Very deep layered graphs are packed into a near-landscape block instead of one long strip.

- `.LazyRendering(bool lazy = true)` — `false` draws every box of every open level at every zoom (small maps, printing).
- `.DrawnBoxes` — how many boxes have an element now.

## Sizing

The map fills the box it is given, so give it a height (`.H(600.px())`, or `.S()`
inside a sized parent). The first layout fits the content on screen.

## Example

```csharp
var map = BoxMap(root, links).RememberPositions("shop-map").H(620.px());
map.OnOpenLeaf(n => Toast().Information(n.Name, n.Detail ?? ""));

var diff = new Dictionary<string, BoxMapChange>
{
    ["f:web/cart.ts"]     = new BoxMapChange(84, 12),
    ["f:web/checkout.ts"] = new BoxMapChange(3, 1) { MovedFrom = "web/pay.ts" },
};

map.Footer(HStack().Children(
    Button("Last week").OnClick(() => map.Changes(diff).OpenChanges()),
    Button("Now").OnClick(() => map.ClearChanges())));
```

## Related

- Tree map — what a hierarchy is made of, by size — `tree-map.md`
- Diagram — hand-drawn boxes and connectors — `diagram.md`
- Tree — the same hierarchy as an expandable list — `tree.md`
- Context menu — for `OnContextMenu` — `context-menu.md`
