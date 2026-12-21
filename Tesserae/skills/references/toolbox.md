---
name: toolbox
description: A column of tools to click or drag into a work area, in titled folding groups, open (icon, label, description) or closed to a rail of icons with the labels in tooltips, with optional search. Use when building the component palette of a page builder, document editor or diagram tool in a Tesserae (C#/Transpose) app.
---

# Toolbox

What can be added to a work area - the components of a page builder, the blocks of a document
editor, the nodes of a diagram - in titled groups that fold. Two states:

- **Open**: a header (title, toggle), an optional search box, then each tool as a row with its
  icon, label and a one-line description.
- **Closed**: a narrow rail of the same icons. Group headers become dividers and each label
  (and description) is the icon's tooltip.

## Create

```csharp
using static Tesserae.UI;

var toolbox = Toolbox(
        ToolboxGroup("Basic",
            ToolboxItem(UIcons.Paragraph, "Paragraph", "A block of prose"),
            ToolboxItem(UIcons.Heading,   "Heading",   "A section title")),
        ToolboxGroup("Data",
            ToolboxItem(UIcons.Table, "Data grid", "Rows and columns").SetKeywords("table")))
   .Title("Components")
   .Searchable("Find a component…")
   .OnItemClick(item => Insert(item.Key ?? item.Label))
   .Height(100.percent());
```

- `Toolbox(params ToolboxGroup[])`, `ToolboxGroup(title, params ToolboxItem[])` (a null title
  is a group with no header), `ToolboxItem(UIcons icon, string label, string description = null)`.

## Toolbox

- `.Title(string)` - shown in the header while open; also the toolbar's accessible name.
- `.Searchable(placeholder)` - a search box while open: filters by label, description and
  keywords as you type; Enter uses the first match, Escape clears. Closing clears the filter.
- `.Closed(bool = true)` / `.Open()` / `.IsClosed` - the state. `.OnToggle((toolbox, closed) => …)`
  fires when it changes (also from the header toggle). Persist it there if it should survive a reload.
- `.Collapsible(false)` - hides the header toggle (the state can still be set in code).
- `.Compact()` - one line per tool, no descriptions.
- `.OnItemClick(item => …)` - any tool clicked or activated with Enter / Space.
- `.Add(params ToolboxGroup[])`, `.Add(params ToolboxItem[])` (loose tools, in an untitled
  group), `.Clear()` - rebuild it when what can be added changes.
- `.EmptyMessage(string)` - the line shown with no tools ("No matches" while a search finds none).
- `.Footer(IComponent)` - a hint or status line under the tools, open only.
- `.Groups`, `.Items` - what it holds.
- Width: `--tss-toolbox-width` (260px) open, `--tss-toolbox-closed-width` (52px) closed; it fills
  its height and scrolls the tools. Give it a height (`.Height(...)`, or a stretched parent).

## ToolboxGroup

- `.Collapsed(bool = true)` - folded to its header (a search still shows its matches; closed,
  every group is unfolded).

## ToolboxItem

- `.SetKey(string)` - a value of your own (an element name, a command id); read it back as `.Key`.
- `.SetKeywords(params string[])` - extra words the search matches.
- `.OnClick(item => …)` - this tool only.
- `.DragData(data, format = "text/plain")` - draggable, carrying `data` (copy effect).
  `.OnDragStart((item, DragEvent e) => …)` / `.OnDragEnd(...)` for anything else a drop target needs.
- `.Preview(() => component)` - a tooltip beside the toolbox showing what the tool makes (built
  once, on first use); closed, it is shown under the label.
- `.Disabled(bool = true)` - faded, not clickable, not draggable, skipped by Enter in the search.

## Notes

- Every tool is a focusable button (`role="button"`) named by its label, so it works from the
  keyboard and is found by its name in tests.
- Closed, the icon is all there is: pick icons that read on their own.

## Related

- `command-palette` - search and run commands from the keyboard.
- `sidenav` - an icon rail for navigation rather than tools.
- `icon-tile` - the tinted square tile used to mark a row elsewhere.
