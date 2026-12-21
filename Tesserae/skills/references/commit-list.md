---
name: commit-list
description: A repository's commit history as a code host draws it - commits grouped by day ("Commits on Dec 10, 2026"), each with title, author avatar and name, relative time, short SHA with a copy button, optional verified and checks badges, branch/tag labels and a browse-at-this-commit action, paged with a load-more hook - for a Tesserae (C#/Transpose) app. Use when showing a history, a pull request's commits or a comparison.
---

# CommitList

A repository's history: commits grouped under the day they were made, newest first.
Each row has the title (the message's first line; a `…` button opens the rest), the
author's avatar and name, how long ago, the short id with a copy button and, when you
set them, a **Verified** badge, a checks icon (pending / passed / failed, with a
tooltip), branch and tag labels and a "browse the files at this commit" action.

- Commits are added **a page at a time**: `Add` appends, and a page whose first commit
  was made on the last group's day joins that group. Nothing drawn is touched.
- `LoadMore` adds a "Load more" button that asks for the next page (with a spinner);
  with `onScroll: true` it also loads when the end of the list scrolls into view. An
  empty page ends the list.
- Titles are the tab stop; ↑/↓, Home/End move between commits.
- Responsive by its own width: under 600px the id and actions wrap under the title and
  the title wraps to two lines.

## Create

```csharp
using static Tesserae.UI;

var history = CommitList(
    CommitListEntry("8f07a7b27ffb…", "Split the run console into its own view", "Ana Lima", time)
       .WithAvatar("https://…/ana.png")
       .Verified()
       .WithChecks(CommitCheckState.Success, "4 of 4 checks passed")
       .WithRefs("main"));
```

`UI.CommitList(params CommitListEntry[])` / `new CommitList()`;
`UI.CommitListEntry(string sha, string message, string author, DateTime time)`.

## The entry (`CommitListEntry`)

Properties: `Sha`, `Message` (whole message; `Title` / `Body` / `ShortSha` derived),
`Author`, `AuthorAvatar` (initials without one), `Time`, `IsVerified`, `Checks`
(`CommitCheckState.None | Pending | Success | Failure`), `ChecksText`, `Refs`, `Data`.
Fluent: `.WithAvatar(url)`, `.Verified(bool = true)`, `.WithChecks(state, text)`,
`.WithRefs(params string[])`, `.WithData(obj)`.

## Key configuration

Set the row options **before** adding commits; they are read when a row is drawn.

- `.Add(IEnumerable<CommitListEntry>)` / `.Add(params …)` — append (newest first); `.Clear()`.
- `.Href(Func<CommitListEntry, string>)` — the title and the short id link to the commit.
- `.OnOpen(Action<CommitListEntry>)` — the title or id was opened (also with `Href`, except a modified click).
- `.AuthorHref(Func<…, string>)` — the author's name a link.
- `.BrowseHref(Func<…, string>)` / `.OnBrowse(Action<…>)` — the browse-at-this-commit action.
- `.OnCopy(Action<…>)` — after the full id was copied (the button shows a check, or a cross when the browser refused, by itself; the callback runs only after a copy that worked).
- `.LoadMore(Func<Task<IEnumerable<CommitListEntry>>> next, bool onScroll = false)` / `.NoMore()`.
- `.Header(IComponent)` — a branch picker or a path filter above the list.
- `.Now(DateTime)`, `.TimeFormatter(Func<DateTime, string>)`, `.GroupTitle(Func<DateTime, string>)` — the clock and the wording.
- `.EmptyMessage(text)` / `.WithEmptyMessage(Func<IComponent>)` (an `EmptyState`); `.Items` — the commits in display order.

## Example: paged history

```csharp
string cursor = null;

var history = new CommitList()
   .Href(c => $"#/repo/{org}/{name}/commit/{c.Sha}")
   .BrowseHref(c => $"#/repo/{org}/{name}/tree/{c.Sha}")
   .Header(branchPicker);

history.LoadMore(async () =>
{
    var page = await API.Repos.CommitsAsync(repo, branch, cursor);
    cursor   = page.Next;
    return page.Commits.Select(c => CommitListEntry(c.Id, c.Message, c.Author.Name, c.Author.Time).WithAvatar(c.Author.AvatarUrl));
}, onScroll: true);
```

With `onScroll` the first page loads as soon as the list is on screen; without it, `Add`
the first page yourself and let the button ask for the rest.

## Related

- `file-explorer-list.md` — a folder of a repository with each entry's last commit.
- `code-diff.md` — the diff of a commit.
- `timeline.md`, `conversation.md` — other event lists.
- `infinite-scrolling-list.md` — generic paging of arbitrary components.
