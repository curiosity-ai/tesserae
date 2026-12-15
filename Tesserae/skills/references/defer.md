---
name: defer
description: A placeholder that asynchronously loads its real content from a Task, optionally observing observables to refresh. Use when rendering heavy or async content without blocking initial UI in a Tesserae (C#/Transpose) app.
---

# Defer

> **Obsolete.** Use `Suspense` (`suspense.md`) in new code. Defer still works as before, but a refresh
> shows the loading message between two versions of the content and loses scroll and focus. Suspense keeps
> the content on screen until the new content is ready and carries scroll and focus over.

Renders a loading placeholder, then swaps in content produced by an async function. The task runs on first render (when the container mounts). Overloads can observe one or more `IObservable<T>` values and re-run the generator when they change.

## Create

`UI.Defer(Func<Task<IComponent>> asyncGenerator)` or `UI.Defer(asyncGenerator, IComponent loadMessage)` — returns an `IDefer`. Bring factories into scope with `using static Tesserae.UI;`.

Observable overloads: `UI.Defer(observable, async val => …, loadMessage)` (up to 10 observables) re-render on change. (`DeferSync` exists for synchronous generators.)

Each re-render builds a new component and swaps its element in. For text that changes, that
remounts the block and flickers: use `TextBlock(observable, v => …)` instead, which updates the
one element in place (see `text-block.md`). Use `Defer` when the structure changes, not the words.

## Key configuration

`IDefer` members:
- `.Refresh()` / `.RefreshAsync()` — re-run the generator.
- `.Debounce(delayInMs, millisecondsForLoadingMessage = 1000)` and `.Debounce(delayInMs, maxDelayInMs, …)` — coalesce rapid refreshes.
- `.DoNotWaitForComponentMountingBeforeRendering()` — skip the mount wait (cheaper when many items render and immediate mounting is known).

The `loadMessage` is any `IComponent` (ideally a `Skeleton()` shaped like the result, or a `Spinner(...)`); shown after a short delay. Without one, Defer shows the toolkit's spinner labelled "Loading..." once the delay has passed (see `spinner.md`). If the task faults, an error block is rendered.

## Example

```csharp
using static Tesserae.UI;

var content = Defer(async () =>
{
    await Task.Delay(1000);
    return TextBlock("Loaded!").Success();
},
loadMessage: Spinner("Loading content..."));
```

## Related

- DeferWithProgress (progress-reporting variant) — `defer-with-progress.md`
- Spinner / ProgressIndicator — `/tesserae/feedback/spinner`, `/tesserae/feedback/progress-indicator`
- Full docs & API: `/tesserae/behaviors/defer`
