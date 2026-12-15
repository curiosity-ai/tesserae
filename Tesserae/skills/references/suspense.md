---
name: suspense
description: A boundary that loads its content from a Task, shows a fallback until the first content is ready, and keeps the content on screen while later loads run. Use for async or source-driven content in a Tesserae (C#/Transpose) app; it replaces Defer.
---

# Suspense

Loads content from an async function. The first load shows a fallback. Every later load keeps the
current content on screen and usable, builds the new content out of sight, and replaces the old content
in one step when the new content is ready. At that step the scroll position of each scrolled element and
the focused field, with its caret, are carried over.

The values a load depends on are passed explicitly. Nothing is tracked for you: the load runs again when
one of the sources passed to the factory changes, or when you call `Refresh()`.

## Create

Bring factories into scope with `using static Tesserae.UI;`.

- `Suspense(Func<CancellationToken, Task<IComponent>> load)`: no sources; loads once when mounted.
- `Suspense(source1, …, source4, async (v1, …, v4, cancellationToken) => …)`: up to four `IObservable<T>`
  sources; their current values are passed to the load.
- `Suspense(source1, …, source4, (v1, …, v4) => …)`: the same with a synchronous render.

Several sources that change together start one load. A load that is overtaken by a newer one is
cancelled (its token is cancelled and its result is ignored).

## Key configuration

- `.Fallback(IComponent)`: shown until the first content is ready. The default is the toolkit's spinner,
  shown only after a short delay, so a quick load shows nothing. Use a `Skeleton()` shaped like the result.
- `.ErrorFallback((exception, reset) => component)`: shown when a load throws; `reset` loads again. The
  default shows the error message and a Retry button. The error is also written to the console.
- `.ResetStateOnRefresh()`: do not carry the scroll position and focus over.
- `.IsPending`: an `IObservable<bool>`, true while a load runs with the previous content on screen. The
  boundary also has the class `tss-suspense-pending` and `aria-busy="true"` then; the stylesheet fades
  it after a short delay (`--tss-suspense-pending-opacity`, `--tss-suspense-pending-delay`).
- `.Refresh()` / `.RefreshAsync()`: load again; the task completes when the new content is on screen
  (true) or the load failed (false).

## Nested loads

A `Suspense` or `Defer` inside new content holds the swap until it has its own first content, so the new
content arrives whole. Nothing has to be declared for that: the boundary is found through the DOM. A
nested load that never finishes holds the swap for at most ten seconds.

## Example

```csharp
using static Tesserae.UI;

var filter = new SettableObservable<string>("");

var results = Suspense(filter, async (text, cancellationToken) =>
{
    var items = await LoadItemsAsync(text, cancellationToken);
    return VStack().ScrollY().Children(items.Select(i => TextBlock(i.Name)).ToArray());
})
.Fallback(Skeleton().H(200).WS());

var page = VStack().Children(
    TextBox().Bind(filter).SetPlaceholder("Filter"),
    TextBlock(results.IsPending, p => p ? "Updating" : "").Secondary(),
    results);
```

## When not to use it

- Text that changes: `TextBlock(observable, v => …)` updates one element in place.
- Content that streams or is mostly the same: `DeltaComponent` patches the DOM.
- Long work with progress: `DeferWithProgress`.

Related: `defer.md`, `skeleton.md`, `spinner.md`, `observables.md`, `delta-component.md`.
