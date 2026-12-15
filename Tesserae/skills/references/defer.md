---
name: defer
description: A placeholder that asynchronously loads its real content from a Task, optionally observing observables to refresh. Use when rendering heavy or async content without blocking initial UI in a Tesserae (C#/Transpose) app.
---

# Defer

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
- `.ResetStateOnRefresh()` — the content of each refresh starts at the top (see "What a refresh keeps").

The `loadMessage` is any `IComponent` (ideally a `Skeleton()` shaped like the result, or a `Spinner(...)`); shown after a short delay. Without one, Defer shows the toolkit's spinner labelled "Loading..." once the delay has passed (see `spinner.md`).

If the generator fails, the Defer shows "Error rendering async element" with the exception the generator threw, writes it to the console, and a pending `RefreshAsync()` completes. The next successful run replaces the error.

## What a refresh keeps

A refresh replaces the content with new elements. The scroll position of every scrolled element inside the old
content is put back on the new one, so a list that reloads stays where the user was, also when the loading
message was shown in between. An element is found again by its place in the content and its tag; content that
changed shape gets no position.

A refresh is complete when its content is in and every `Defer` inside that content has its first result. Until
then the new content is shorter than it will be, so the Defer holds what it had: a scrolled element keeps the height
its position needs, and a Defer inside a scrolled page keeps its own height. Nothing moves while the inner parts
load. This works for any `Defer` nested in the content, with nothing to declare.

Call `.ResetStateOnRefresh()` when the new content is a different thing and should start at the top:

```csharp
Defer(step, async s => await LoadStep(s)).ResetStateOnRefresh()
```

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
