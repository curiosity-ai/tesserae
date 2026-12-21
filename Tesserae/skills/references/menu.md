---
name: menu
description: A popover menu of clickable items, headers, dividers and arbitrarily deep submenus, anchored to a trigger element. Use when building dropdown or action menus opened on an explicit click in a Tesserae (C#/Transpose) app.
---

# Menu

A menu surface built on the `Popover` primitive (so positioning, click-outside
dismissal and animation are inherited). Use it for dropdown / action menus shown
on a button click. For right-click context menus use `ContextMenu` instead.

## Create

`Menu()` — an empty menu; add entries with `.Items(...)`. Build entries with the
factories:

- `MenuItem(string text)` / `MenuItem(string text, UIcons icon)` — a clickable row.
- `MenuHeader(string text)` — a non-interactive section header.
- `MenuDivider()` — a thin separator.

Bring the factories into scope with `using static Tesserae.UI;`.

## Key configuration

Menu:
- `.Items(params Item[])` — add entries in order.
- `.ShowFor(IComponent anchor)` / `.ShowFor(HTMLElement)` — open anchored to a trigger.
- `.Hide()` / `.IsVisible` — close / query state.
- `.Placement(TooltipPlacement)` — default `BottomStart`.
- `.OnHidden(Action)` — callback after dismissal.

Item:
- `.OnClick(Action)` — activation handler (closes the whole menu stack).
- `.SubMenu(Menu submenu)` — nested submenu, opened on hover, ArrowRight or Enter; nest arbitrarily deep.
- `.Disabled(bool = true)` — non-interactive row.
- `.Danger(bool = true)` / `.Warning(bool = true)` / `.Primary(bool = true)` / `.Success(bool = true)` — draw the row in that tone (label, icon and hover wash): danger for the entry that deletes or removes something, warning for one that needs care but is not destructive (Archive, Overwrite), primary for the one the menu exists for, success for one that confirms or enables. One tone at a time; the last call wins, and passing `false` takes it back.

## Behaviour

- **Submenus follow the pointer's intent.** A pointer heading from a row into the submenu it opened
  may cross the rows below it without switching; one that comes to rest on another row switches
  (or closes the submenu, if that row has none) after about 300ms. Coming back over the row that
  opened the submenu leaves it, and anything open below it, exactly as it was.
- **Keyboard**: ArrowUp/ArrowDown move between rows of the deepest open level, Home/End jump,
  ArrowRight or Enter open a submenu and focus its first row, ArrowLeft closes one level and
  returns to the row that opened it, Escape closes one level (the whole menu when at the top). Typing
  goes to the next row starting with what was typed. Opened from the keyboard the first row has the focus,
  and closing returns it to the control the menu was opened from.
- The submenu is placed start-aligned with its row and touching the menu it comes out of, flipping
  to the left when there is no room on the right.

## Example

```csharp
using static Tesserae.UI;

var menu = Menu().Items(
    MenuHeader("File"),
    MenuItem("New",  UIcons.AddDocument).OnClick(() => New()),
    MenuItem("Open", UIcons.FolderOpen).OnClick(() => Open()),
    MenuDivider(),
    MenuItem("Publish", UIcons.Upload).Primary().OnClick(() => Publish()),
    MenuItem("Approve", UIcons.Check).Success().OnClick(() => Approve()),
    MenuItem("Delete", UIcons.Trash).Danger().OnClick(() => Delete()),
    MenuDivider(),
    MenuItem("Export").SubMenu(Menu().Items(
        MenuItem("PDF").OnClick(() => ExportPdf()),
        MenuItem("CSV").OnClick(() => ExportCsv())))
);

Button trigger = null;
trigger = Button("File").OnClick(() => menu.ShowFor(trigger));
```

## Related

- Popover — `/tesserae/overlays/popover`
- ContextMenu — `/tesserae/commands/context-menu`
- Full docs & API: `/tesserae/commands/menu`
