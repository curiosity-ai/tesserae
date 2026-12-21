---
name: empty-state
description: What a list, table or panel shows when there is nothing in it - an icon, one short line and the action that fills it. Use as the empty message of any list in a Tesserae (C#/Transpose) app.
---

# EmptyState

An icon, one line, and at most one action, centred in the space the content would have used.

## Create

`EmptyState(string text, UIcons? icon = null)`. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.SetText(string)` / `.SetIcon(UIcons)` — change them later (also `.Text` and `.Icon(...)`).
- `.Action(string text, Action onClick, UIcons? icon = null)` — the button that fills the list.
- `.Action(IComponent)` — any other control in the button's place (a primary button, an upload).

## Where it goes

Every list takes one through `.WithEmptyMessage(() => EmptyState(...))`: `DetailsList`, `DataTable`, `ItemsList`,
`VirtualizedList`, `InfiniteScrollingList`, `SearchableList`, `SearchableGroupedList`, `CommitList` and
`FileExplorerList`. Anywhere else it is an ordinary component.

Say what is missing, not how the screen works. "No results" with **Clear search** for a filter that matched nothing;
"No files" with **Upload** for a list that was never filled. Leave the action out when there is nothing to do.

## Example

```csharp
using static Tesserae.UI;

DetailsList<FileRow>(columns)
    .WithEmptyMessage(() => EmptyState("No files", UIcons.FolderOpen).Action("Upload", () => PickFiles(), UIcons.Upload))
    .WithListItems(rows);
```

## Related

- Message — a notice with a title, a tone or a drawing — `message.md`
- Skeleton — while the content is still loading — `skeleton.md`
- DetailsList — `details-list.md`; ItemsList — `items-list.md`
