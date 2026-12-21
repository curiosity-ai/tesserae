---
name: file-explorer-list
description: One folder of a code repository as a code host draws it - a row per folder and file with its icon, name, last commit message and relative time, folders first, keyboard navigable, drawn a page at a time - for a Tesserae (C#/Transpose) app. Use when building a repository browser or any file listing that shows the last change per entry.
---

# FileExplorerList

The listing of one folder of a repository: a row per folder and file with an icon, the
name, the message of the last commit that changed it and how long ago that was.
Folders and submodules come first, then names in natural order (`file2` before
`file10`), case ignored. A `Header` slot sits above the rows for the path, a branch
picker or the latest commit; a README below the list is the application's to draw.

- Rows are **links** when `Href` is given (Ctrl/Cmd-click opens a new tab) and buttons
  otherwise; a click anywhere on the row opens it.
- Keyboard: one row is the tab stop; ↑/↓, Page Up/Down, Home/End move between rows,
  typing a name jumps to it, Enter opens.
- Rows are plain elements drawn **a page at a time** (150) as the list scrolls into
  view, so a folder of thousands of entries costs what is on screen. Keyboard moves draw
  ahead as needed.
- Responsive by its **own** width (a container query): under 560px the commit message
  (and size) column is hidden.

## Create

```csharp
using static Tesserae.UI;

var list = FileExplorerList(
    FileExplorerEntry("src", isFolder: true).WithCommit("Move the cluster settings", lastWeek),
    FileExplorerEntry("README.md").WithCommit("Document the tiers", yesterday).WithSize(4_312),
    FileExplorerEntry("vendor/rocksdb").Submodule("9f4c2a17d0e5"),
    FileExplorerEntry("latest").Symlink("docs/changelog.md"));
```

`UI.FileExplorerList(params FileExplorerEntry[])` / `new FileExplorerList()`;
`UI.FileExplorerEntry(string name, bool isFolder = false)`.

## The entry (`FileExplorerEntry`)

Properties: `Name`, `IsFolder`, `Message` (first line shown, whole message in the
tooltip), `Time` (`DateTime?`), `Size` (`long?`), `IsSubmodule`, `IsSymlink`, `Target`
(symlink target / submodule commit), `Icon` (`UIcons?`), `Data` (yours).
Fluent: `.WithCommit(message, time)`, `.WithSize(bytes)`, `.Submodule(commit)`,
`.Symlink(target)`, `.SetIcon(icon)`, `.WithData(obj)`.

## Key configuration

- `.Entries(IEnumerable<FileExplorerEntry>)` / `.Entries(params …)` — replace the rows (sorted unless `.KeepOrder()`).
- `.Update(entry)` — redraw one entry in place after it changed (its last commit arrived): no other row, scroll or focus moves.
- `.Header(IComponent)` — the slot above the rows (null removes it).
- `.OnOpen(Action<FileExplorerEntry>)` — click / Enter. With `Href`, the browser also follows the link (not called for a modified click).
- `.Href(Func<FileExplorerEntry, string>)` — every row a link.
- `.MessageHref(Func<FileExplorerEntry, string>)` — the commit message a link to its commit.
- `.ParentFolder(string href)` / `.ParentFolder(Action)` / `.NoParentFolder()` — a ".." row first.
- `.ShowSize(bool = true)` — a size column (files only).
- `.Now(DateTime)` — the clock relative times are measured against (default `DateTime.Now`); `.TimeFormatter(Func<DateTime, string>)` replaces the wording.
- `.Loading(int rows = 6)` — placeholder rows until `Entries` is called.
- `.Select(name)` — mark the current entry (`aria-current`); `.Focus()` — focus it (or the first row).
- `.EmptyMessage(text)` / `.WithEmptyMessage(Func<IComponent>)` (an `EmptyState`); `.Items` — the entries in display order.

## Example: listing first, last commits after

```csharp
var list = new FileExplorerList()
   .Header(Breadcrumb().Items(Crumb("stage").OnClick((s, e) => Show("")), Crumb("src")))
   .Href(e => "#/repo/stage/tree/main/src/" + e.Name)
   .ParentFolder("#/repo/stage/tree/main")
   .Loading();

var entries = await api.ListAsync("src");            // names only: fast
list.Entries(entries);

foreach (var (entry, commit) in await api.LastCommitsAsync("src"))
{
    entry.WithCommit(commit.Message, commit.Time);
    list.Update(entry);                               // the row fills in place
}
```

## Related

- `commit-list.md` — the history of a repository or a path.
- `tree.md` — a hierarchical, expandable file tree (a side pane).
- `breadcrumb.md` — the path in the header.
- `details-list.md` — a sortable table of arbitrary columns.
