---
name: routing
description: The built-in lightweight hash-based Router for SPA-style navigation, route parameters, and guards. Use when setting up routing/navigation between views in a Tesserae (C#/Transpose) app.
---

# Routing

`Router` is a process-wide singleton that listens for hash URL changes
(`window.location.hash`, e.g. `#/view/details`), matches them against
registered patterns, and calls handlers with parsed parameters.

## Key APIs / patterns

Register routes once at startup (not inside `Render()`), then initialize:

- `Router.Register(string id, Action<Parameters> handler)` — map an id + path
  to a callback. A segment prefixed with `:` (e.g. `:id`) is a captured
  parameter. Leading `#`/`/` are normalized, so `"view/:id"` == `"#/view/:id"`.
  Only the **first** registration per id is kept.
- `Router.Initialize()` — start listening (call once).
- `Router.Refresh(onDone: Router.ForceMatchCurrent)` — build the match list and
  match the URL the app loaded on without changing it.

Navigate (changes the URL only — does **not** re-run the callback by itself):

- `Router.Push(path)` — push a new history entry. Returns `false` when an
  `OnBeforeNavigate` guard refused: the URL is left alone and the caller must not
  show the new view either.
- `Router.Replace(path)` — update the URL in place; same `bool` contract.
- `Router.Navigate(path, reload: true)` / `Router.ForceMatchCurrent()` — re-run
  the matcher and re-activate the matching route.

After a programmatic `Push`/`Replace`, either call `ForceMatchCurrent()` or
update your view directly in the click handler — pick one and stay consistent.

Parameters: path `:segments` are captured positionally; query-string pairs
(`?term=x&page=2`) land in the same `Parameters` collection — just read the keys.
Avoid reusing a `:segment` name as a query key (one shared collection).

Reflect view state (open panel, selected tab, filters) in the URL's query
segment so it survives refresh and can be shared as a deep link:

- `Router.GetQueryParameters()` — the current `Parameters`.
- `Router.ReplaceQueryParameters(p => p.With("preview", id))` — clone, update,
  rewrite only the hash's query segment; no-ops when nothing changed. Use
  `.Remove(key)` to clear. The route handler is **not** re-invoked — the URL
  updates silently under the running view. Default is `replaceState` (no
  history entry); pass `pushToHistory: true` for one.
- On the next navigation or page load the keys arrive in the handler's
  `Parameters` — restore the state from there.
- `Push`/`Replace` re-derive the current `Parameters` from the path you pass,
  so `GetQueryParameters()` stays in sync even without a route re-match.

## Layers in the URL

A `Modal`, `Panel`, `Drawer`, `Dialog` or any other layer can be part of the URL: it is open exactly while
the query segment names it. Back closes it **without re-rendering the page under it**, Forward, a refresh and
a shared link open it, closing it by hand takes the parameter out, and going to another page closes it.

- `Router.RegisterLayer(key, value => layer)` — for a layer built from a value (a record, a preview). Return it
  **not yet shown**, or `null` when there is nothing to show for that value.
- `Router.RegisterLayerAsync(key, async value => layer)` — the same when it has to load first; dropped if the
  user has moved on meanwhile.
- `Router.OpenLayer(key, value)` — opens it with a history entry. A link to `#/orders?order=42` does the same.
  Opening the next value under the same key replaces the one that is open, in the same history entry.
- `layer.RouteAs(key)` — for a layer built once: it registers itself, and `Show()` / `Hide()` keep the URL in step.

```csharp
Router.RegisterLayer("order", id => OrderPanel(id));
Button("Order 42").OnClick(() => Router.OpenLayer("order", "42"));   // #/orders?order=42

var filters = Panel("Filters").RouteAs("filters").Content(FilterForm());
Button("Filters").OnClick(() => filters.Show());                     // #/orders?filters=
```

A key names one layer across the application; registering it again replaces it. Register it with the page's
other setup, so a refresh finds it. A change of layers alone asks neither `OnBeforeNavigate` nor the route
handler, and raises no `OnNavigated`.

A layer that is no place of its own (a "New space" form) only has to go when the page does:
`.CloseOnNavigation()`, or `Layers.CloseOnNavigation = true` once at startup for every modal, dialog, panel and
drawer, with `.CloseOnNavigation(false)` on one that must survive. A change of the query segment alone keeps
them open.

Guards / events: `Router.OnBeforeNavigate(...)` (return `false` to cancel),
`Router.OnNavigated(...)`, `Router.OnNotMatched(...)`.

`OnBeforeNavigate` sees every navigation the router performs to another page: `Router.Navigate`,
`ForceMatchCurrent`, a hash change from a link or the address bar (and so the
browser's back/forward buttons), and `Push`/`Replace` — those two skip route
matching but still ask the guard, and report the refusal by returning `false` so
a caller that renders the new view itself can stop too:

```csharp
if (!Router.Push($"#/view/{item.Name}")) return; // guard said no
currentPage.Value = item;
```

Leaving the page altogether (tab close, reload, a link to another site) never
reaches the router — that needs a `beforeunload` listener, which is what
`UnsavedChangesGuard` installs (see `unsaved-changes-guard.md`).

## Example

```csharp
using static Tesserae.UI;

private static readonly Stack Content = Stack();

private static void Main()
{
    Router.Register("home", _ => Show(HomePage()));
    Router.Register("view/:id", p => Show(DocumentPage(p["id"])));
    Router.Register("search", p => Show(SearchPage(p.ContainsKey("term") ? p["term"] : "")));

    Router.Initialize();
    Router.Refresh(onDone: Router.ForceMatchCurrent);

    var nav = HStack().Children(
        Button("Home").OnClick((s, e) => { Router.Push("#/home"); Router.ForceMatchCurrent(); }),
        Button("Doc 42").OnClick((s, e) => { Router.Push("#/view/42"); Router.ForceMatchCurrent(); })
    );
    MountToBody(Stack().Children(nav, Content));
}

private static void Show(IComponent page) { Content.Clear(); Content.Add(page); }
```

## Notes

- Render routes into a long-lived container (clear + add), or bind an
  `Observable` and render it with `DeferSync` for reactive updates.
- The History API is unavailable inside the sandboxed docs preview iframe — real
  pages use `Router.Push`/`Replace` directly.
- `tps.json` reflection must stay enabled for the router to work.

## Related

- Core Concepts (observables, Defer) — `core-concepts.md`
- Layer, Modal, Panel, Drawer, Dialog — `layer.md`, `modal.md`, `panel.md`, `drawer.md`, `dialog.md`
- UnsavedChangesGuard (blocks navigation while an editor is dirty, via `OnBeforeNavigate`) — `unsaved-changes-guard.md`
- Full docs & API: `/tesserae/get-started/routing`
