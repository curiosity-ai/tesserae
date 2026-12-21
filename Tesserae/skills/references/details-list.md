---
name: details-list
description: A virtualised, sortable, multi-column table for typed items (Fluent-UI-style DetailsList) with column sorting, row selection, resizable columns, pagination, and an empty-state message. Use when building a data table / file-explorer-style list in a Tesserae (C#/Transpose) app.
---

# DetailsList

A multi-column table. Each row is a typed object implementing `IDetailsListItem<T>`;
columns are declared up front and can be sortable.

## Create

`DetailsList<T>(params IDetailsListColumn[] columns)` where `T : class, IDetailsListItem<T>`.
Build columns with `DetailsListColumn(...)` and `IconColumn(...)`.
Bring factories into scope with `using static Tesserae.UI;`.

`T` must implement: `CompareTo(T other, string key)`, `EnableOnListItemClickEvent`,
`OnListItemClick(int)`, and `Render(columns, cell)` yielding one `cell(column, () => component)` per column.

## Key configuration

- `DetailsListColumn(title, width, isRowHeader:, enableColumnSorting:, sortingKey:)` — text column.
- `IconColumn(Icon, width:, enableColumnSorting:, sortingKey:, title:)` — single-icon column. `title` names it for screen readers and as the header's tooltip.
- `.WithListItems(params T[])` — replace the rows (call again to refresh; an empty array clears the list). The column sort the list shows is kept.
- `.SortedBy(string sortingKey)` — initial sort (before headers exist).
- `.WithPaginatedItems(Func<Task<T[]>>)` — append more rows when scrolled to the bottom.
- `.WithEmptyMessage(Func<IComponent>)` — placeholder shown when there are no rows; hand it an `EmptyState(...)` (`empty-state.md`).
- `.Selectable(...)`, `.SelectionBar(...)`, `.ResizableColumns(...)` — see below. Call them before the list renders.
- `.Compact()` — denser row height.
- `.Height(unitSize)` — fixed height; the rows scroll inside it.
- `.MaxHeight(unitSize)` — as tall as its rows, up to the cap, then the rows scroll. Use it when the
  row count varies: a fixed `Height` either leaves blank space or hides rows.

A row click (`OnListItemClick`) is not raised by a click on a control inside the row: a button, a link, a field, a
checkbox or a component with its own `OnClick` keeps its click.

## Selection

- `.Selectable(RowSelectionMode mode = Multiple, Func<T, string> rowKey = null)` — a checkbox column at the start, and a
  select-all in the header (with a mixed state). `Single` keeps at most one row and has no select-all.
- `.SelectionBar(Func<IReadOnlyList<T>, IComponent[]> actions, IComponent toolbar = null)` — the actions for the selected
  rows. The bar takes the place of `toolbar` while anything is selected, in space reserved for it, so no row moves.
- `.OnSelectionChanged(Action<IReadOnlyList<T>>)`; `.SelectedItems`; `.SelectItems(params T[])`; `.SelectAll()`;
  `.ClearSelection()`.

**A selected row is remembered by what it is, not by where it is.** Pass `rowKey` (an id from the data) whenever the rows
are fetched again: a new object with the same key is the same row, and stays selected. Without it a row is the same
row when `Equals` says so, which for a plain class is the same instance. Sorting and loading the next page change nothing
in the selection; `WithListItems` drops the rows that are no longer in the list. Select-all covers the rows that are
loaded, not the pages still to come, and a page that arrives later is not selected.

Click a checkbox to toggle its row, Shift+click for the range from the last one, Ctrl/Cmd+click anywhere on a row to
toggle it. A plain click still opens the row.

```csharp
DetailsList<FileRow>(columns)
    .Selectable(rowKey: f => f.Id)
    .SelectionBar(files => new IComponent[] { Button("Delete").SetIcon(UIcons.Trash).OnClick(() => Delete(files)) },
                  toolbar: SearchBox("Search files").OnSearch((s, q) => Filter(q)))
    .WithListItems(rows);
```

## Resizable columns

`.ResizableColumns(Action<IDetailsListColumn, int> onResized = null)` puts a handle on the edge of every column header.
Drag it, or focus it and press Left / Right (16px, 64px with Shift); Home makes the column as narrow as it goes, Enter
or a double click fits it to its content. Only that column changes, and the table scrolls sideways when it no longer fits.
`onResized` is called once at the end with the width in pixels, to save it.

## Keyboard

- A sortable or clickable column header is a Tab stop; Enter or Space does what a click does.
  Sortable headers carry `aria-sort` (`ascending` / `descending` / `none`; `SortedBy` marks its
  column ascending).
- The rows are one Tab stop (roving tabindex): ArrowUp / ArrowDown / Home / End move between rows,
  Enter or Space clicks the row (`OnListItemClick`). Keys pressed inside a control in a cell are
  left to that control.
- With `.Selectable()`: Space toggles the row, Shift+Space and Shift+ArrowUp / ArrowDown select a range, Ctrl/Cmd+A selects
  every loaded row and Escape clears. Enter still opens the row.

## Example

```csharp
using static Tesserae.UI;

var list = DetailsList<FileRow>(
        IconColumn(Icon(UIcons.File), width: 32.px()),
        DetailsListColumn(title: "File Name", width: 280.px(), enableColumnSorting: true, sortingKey: "FileName", isRowHeader: true),
        DetailsListColumn(title: "File Size", width: 120.px(), enableColumnSorting: true, sortingKey: "FileSize"))
    .Height(400.px())
    .WithListItems(rows)
    .SortedBy("FileName");

// FileRow : IDetailsListItem<FileRow>
//   int CompareTo(FileRow o, string key) => key == "FileSize" ? Size.CompareTo(o.Size) : ...;
//   IEnumerable<IComponent> Render(IList<IDetailsListColumn> cols, Func<...> cell) {
//       yield return cell(cols[0], () => Icon(UIcons.FileWord));
//       yield return cell(cols[1], () => TextBlock(Name));
//   }
```

## Related

- EmptyState — `empty-state.md`
- DataTable — `data-table.md` (rows of components: a scorecard)
- DetailsGrid — `details-grid.md` (a handful of named fields about one thing, not a table)
- VirtualizedList — `virtualized-list.md` (untyped, very large lists)
- ItemsList — `items-list.md`
- Full docs & API: `/tesserae/lists/details-list`
