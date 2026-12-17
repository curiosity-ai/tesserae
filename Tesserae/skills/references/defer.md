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

Every refresh unmounts the old content and mounts the new one, with the loading message in
between. A region with no size collapses to the loading message while it refreshes and grows
back afterwards, so everything below it jumps. Give it `.Height(...)` when the content has a known
size, or `.MinHeight(...)` plus a `loadMessage` (a `Skeleton`) sized like a typical result when it
varies, and place it below what it should not move. See `layout-stability.md`.

## Updating in place

`.InPlace()` keeps the first result on screen and reconciles every later one into it, the way
`DeltaComponent` does (see `delta-component.md`): elements that did not change are kept with
their scroll position, focus and selection, only what differs is patched, and the loading
message is not shown again between refreshes. The first load still shows it. Use it for a
region that refreshes often and mostly stays the same (a detail pane that follows a
selection, a result list that follows a filter, content re-rendered as it streams).

```csharp
Defer(filter, async f => await RenderResultsAsync(f), loadMessage: Skeleton().H(240))
   .InPlace();                    // .InPlace(animated: true) fades in what an update adds

DeferSync(counter, n => VStack().Children(TextBlock($"{n} items"), RenderList(n)))
   .InPlace();
```

It applies to the components `Defer`, `DeferSync` and `DeferWithProgress` create, and replaces
the `DeltaComponent` you would otherwise hold inside the deferred region and call
`ReplaceContent` on by hand. Nodes are only reconciled with nodes of the same component, so a
result whose shape changes is swapped, as it would be without `.InPlace()`.

An element that is kept keeps the event listeners of the render that first drew it. So a
click handler inside the region must not capture the observed value (read it from the
observable when the click happens), and content that draws itself after it is mounted (a
code editor, a chart) does not belong in an in-place region. A `Tooltip(string)` is handled:
an element whose tooltip text changed is swapped rather than kept.

## Key configuration

`IDefer` members:
- `.Refresh()` / `.RefreshAsync()` — re-run the generator.
- `.Debounce(delayInMs, millisecondsForLoadingMessage = 1000)` and `.Debounce(delayInMs, maxDelayInMs, …)` — coalesce rapid refreshes.
- `.DoNotWaitForComponentMountingBeforeRendering()` — skip the mount wait (cheaper when many items render and immediate mounting is known).
- `.InPlace(animated = false)` (extension) — reconcile each refresh into what is on screen instead of remounting (see above).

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
- DeltaComponent (what `.InPlace()` reconciles with) — `delta-component.md`
- Spinner / ProgressIndicator — `/tesserae/feedback/spinner`, `/tesserae/feedback/progress-indicator`
- Full docs & API: `/tesserae/behaviors/defer`
