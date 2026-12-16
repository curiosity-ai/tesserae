---
name: bottom-navigation
description: A phone app's bottom tab bar (three to five destinations, icon over label, count badges, one selected) for a Tesserae (C#/Transpose) app. Use when building the top-level navigation of a phone layout.
---

# BottomNavigation

The row of three to five top-level destinations at the foot of a phone app. Each
item is an icon over a short label, a **link** when it has an `href` (the browser
navigates, Ctrl/Cmd-click opens a new tab) and a **button** otherwise, and can carry
a count badge or a dot. One item is selected at a time.

- The bar is a `<nav>` landmark; name it with `.AriaLabel("Main")`.
- The selected item carries `aria-current` (`page` on a link).
- Each item's accessible name is its label plus its count (`"Inbox, 3"`), so it
  stays findable by role and name with labels hidden.
- Arrow keys, Home and End move focus between items.
- The bar pads itself by `env(safe-area-inset-bottom)` (and the side insets). A
  page only receives those once its viewport meta has `viewport-fit=cover`.
- Selection and badges change in place: nothing is rebuilt.

## Create

`UI.BottomNavigation(params BottomNavigationItem[] items)` and
`UI.BottomNavigationItem(string id, UIcons icon, string text, string href = null)`
(or `new BottomNavigationItem(id, icon, text, href, UIconsWeight weight)`). Bring
factories into scope with `using static Tesserae.UI;`.

## Key configuration

BottomNavigation:

- `.Add(params items)` / `.Remove(id)` / `.Clear()` / `.Find(id)` / `.Items`.
- `.Select(id)` — selects an item (null or an unknown id: none). Does **not** call
  `OnSelect`; call it from your router so the bar follows the back button and
  pages reached from elsewhere.
- `.OnSelect(Action<BottomNavigationItem>)` — the user picked an item (also when
  re-tapping the selected one).
- `.Bind(SettableObservable<string>)` — two-way binding of the selected id
  (`IBindableComponent<string>`); `.AsObservable()`, `.SelectedId`.
- `.FixedToViewport()` — `position: fixed` at the bottom of the screen.
- `.FixedToContainer()` — `position: absolute` at the bottom of the nearest
  positioned ancestor (e.g. a `Stack` with `.Relative()`).
- By default the bar sits in the flow (the last child of a column `Stack`).
- `.MobileOnly()` — shown only while the body has `tss-mobile`
  (`Theme.EnableMobileDetection`), so one frame can hold a sidebar and this bar.
- `.HideLabels()` — icons only; labels stay as accessible names and tooltips.

BottomNavigationItem:

- `.Badge(int count)` — hidden at 0, `99+` above 99.
- `.Badge(IObservable<int> count)` — follows the observable while the item is on
  the page (subscribes on mount, drops it on removal).
- `.Dot(bool = true)` — a dot with no number (a count wins).
- `.BadgeWarning()` / `.BadgePrimary()` — badge colour (default: danger).
- `.SetText(text)`, `.SetIcon(icon)`, `.OnClick(action)`.
- `.Id`, `.Text`, `.Count`, `.IsSelected`.

## Example

```csharp
using static Tesserae.UI;

var inboxCount = new SettableObservable<int>(0);

var tabs = BottomNavigation(
        BottomNavigationItem("board",   UIcons.TableColumns, "Board",  "#/board"),
        BottomNavigationItem("inbox",   UIcons.Inbox,        "Inbox",  "#/inbox").Badge(inboxCount).BadgeWarning(),
        BottomNavigationItem("runs",    UIcons.PlayCircle,   "Runs",   "#/runs"),
        BottomNavigationItem("reviews", UIcons.ShieldCheck,  "Review", "#/reviews"),
        BottomNavigationItem("more",    UIcons.MenuDots,     "More",   "#/more"))
   .AriaLabel("Main")
   .FixedToViewport()
   .MobileOnly();

// In the router: select the tab of the page being shown; pages without a tab select "more".
tabs.Select(isUnderMore ? "more" : section);

inboxCount.Value = 3; // rewrites the badge only
```

A bar fixed to the viewport covers the end of the page: give the scrolling content
bottom padding of about 72px plus `env(safe-area-inset-bottom)`.

## Guidance

- Three to five items with one-word labels. Put the rest behind a "More" item and
  select "More" for every page it leads to.
- Use it for top-level destinations, not for actions (a "New" button) or for
  switching views inside one page (use `SegmentedPivot` / `Pivot`).

## Related

- `sidenav.md` — the vertical icon rail for wide layouts.
- `sidebar.md` — `Sidebar.AsPage()` for a phone layout driven from a sidebar.
- `segmented-pivot.md`, `pivot.md` — tabs inside a page.
- `accessibility.md` — accessible names and icons.
