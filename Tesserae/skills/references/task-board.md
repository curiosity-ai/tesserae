---
name: task-board
description: A Kanban board of named columns holding draggable cards, with drag-and-drop reordering between and within columns. Use when building a Trello-style task/Kanban board in a Tesserae (C#/Transpose) app.
---

# TaskBoard

A Kanban board with draggable columns and cards. A `TaskBoard` holds
`TaskBoardColumn`s; each column holds `TaskBoardCard`s. Cards drag between and
within columns; columns can be reordered. Drag callbacks report the moves.

A board that is narrow (a phone, a side panel) switches to a compact layout by
itself: one column at a time, as wide as the board, snapping as it is swiped,
under a strip of tabs naming each column with its card count (tap one to go to
it). The board measures its own width, so nothing is needed for it — no media
query, no CSS of your own. On a touch screen a card (or a column) is picked up by
holding a finger on it; a swipe scrolls. The mouse drags as before.

Cards move from the keyboard too, with nothing to set up. Each column is one Tab stop and the arrows
walk its cards and the columns beside it; Space picks a card up, the arrows carry it, Space or Enter
drops it and Escape puts it back. Each step is announced. A dropped card raises the same column
callbacks as a dragged one, with an event that has `item`, `from`, `to`, `oldIndex` and `newIndex`.
Locked cards, read-only boards and columns that take no drops hold for the keyboard as well.
Columns are reordered with a pointer only.

## Create

- `UI.TaskBoard()` — the board.
- `UI.TaskBoardColumn(string title, string sortableGroup = "taskboard")` — a column.
- `UI.TaskBoardCard(IComponent content)` — a card wrapping any content.

Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

TaskBoard:

- `.Columns(params TaskBoardColumn[])` / `.AddColumn(col)` — set/append columns.
- `.RowMode(bool = true)` — switch to horizontal rows instead of columns. Order does not matter: columns added afterwards pick the mode up too.
- `.ReadOnly(bool = true)` — disable all drag-and-drop; the cards drop their grab cursor too.
- `.StretchColumns(bool = true)` — the columns share the board's width (each at least 220px before the board scrolls) instead of being 300px wide each, so a board with a handful of columns shows them all. No effect in row mode.
- `.ReorderColumns(bool = true)` — whether the columns themselves can be dragged into another order (on by default). `ReorderColumns(false)` for a board whose columns are a fixed workflow; cards still move between them.
- `.CompactBelow(int widthInPixels)` — the board width below which it shows one column at a time (`TaskBoard.DEFAULT_COMPACT_WIDTH`, 640, unless set; `0` never switches). Columns cannot be reordered while compact. No effect in row mode. `.IsCompact` reads it, `.OnCompactChanged(bool => ...)` reports the switch.
- `.ShowColumn(column, smooth = true)` — scrolls a column into view (in the compact layout: makes it the one on screen).
- `.GetColumns()` — the columns in the order shown (after a column drag too).
- `.OnColumnDrop(e => ...)` / `.OnColumnUpdate(e => ...)` — column move callbacks
  (`e` is a `SortableEvent` with `oldIndex` / `newIndex`).
- Size with `.Height(...)`, `.Width(...)`.

TaskBoardColumn:

- `.Cards(params TaskBoardCard[])` / `.AddCard(card)` — set/append cards. `Cards` keeps the element of a card that stays.
- `.InsertCard(int index, card)` — insert at `index` (clamped). A card in another column is moved out of it.
- `.MoveCard(card, int newIndex)` — move a card to `newIndex` (its index once moved, clamped); from another column too.
- `.RemoveCard(card)` — take one card out.
- These touch only the card they are given: the other cards keep their elements (scroll, focus, state), so move a card with them rather than calling `Cards(...)` again.
- `.GetCards()` / `.CardCount` / `.Title` — the cards in the order shown (including where a drag left them), their count, the title.
- `.AcceptDrops(bool = true)` — whether cards dragged from another column of the same group may be dropped here. `AcceptDrops(false)` makes a column cards only leave (or are only placed by code), e.g. a "Done" column the workflow moves cards into.
- `.HeaderCommands(params IComponent[])` — components on the right of the column header (a count badge, an add button). Replaces what was there.
- `.Limit(int)` — the most cards the column should hold (work in progress). The header reads "3 / 5" and is marked once
  there are more; it refuses nothing, which is what `AcceptDrops` is for. `IsOverLimit` / `CardLimit` read it.
- `.ShowCount(bool = true)` — the number of cards beside the title, on by default. Turn it off for a column that puts a
  count of its own in `HeaderCommands`.
- `.OnCardAdd` / `.OnCardRemove` / `.OnCardDrop` / `.OnCardUpdate` — card callbacks.

TaskBoardCard:

- `.Header(IComponent)` / `.Footer(IComponent)` — optional header/footer rows.
- `.Locked(bool = true)` — the card cannot be dragged (it keeps its place; the other cards of its column still move around it). Its content stays clickable. `.IsLocked` reads it back.

Identify a moved card by giving it an id (`.Id("task-42")`) and reading `e.item.id` in the destination column's `OnCardAdd` — the callback is per column, so the column is the one you registered it on.

## Example

```csharp
using static Tesserae.UI;

var inProgress = TaskBoardColumn("In Progress");

var board = TaskBoard()
    .OnColumnDrop(e => console.log($"col {e.oldIndex} -> {e.newIndex}"))
    .Columns(
        TaskBoardColumn("To Do").Cards(
            TaskBoardCard(TextBlock("Research personas"))
                .Header(Badge("Design").Primary())
                .Footer(Avatar(initials: "JD").Size(AvatarSize.XSmall)),
            TaskBoardCard(TextBlock("Draft mockups"))),
        inProgress.Cards(
            TaskBoardCard(TextBlock("Build TaskBoard").SemiBold())),
        TaskBoardColumn("Done").Cards(
            TaskBoardCard(TextBlock("Project plan"))));

var component = board.Height(600.px());

// Later, when an issue changes state: move its card, leaving the rest of the board alone.
inProgress.InsertCard(0, card);   // from whichever column it was in
done.RemoveCard(otherCard);
```

## Related

- Cards — `card.md`
- Full docs & API: `/tesserae/lists/task-board`
