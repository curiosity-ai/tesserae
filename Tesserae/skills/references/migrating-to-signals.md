---
name: migrating-to-signals
description: Step-by-step guide to move a Tesserae screen from observables, Defer, DeferSync and DeltaComponent to signals (State, Computed, AsyncState, StateList, ForEach, Loading), one screen at a time, with a mapping table. Use when converting existing Tesserae (C#/Transpose) code to Tesserae.Signals.
---

# Migrating a screen to signals

Nothing forces a migration: observables, `Defer` and `DeltaComponent` keep their behaviour, and the list
components that take an `ObservableList` already update only the rows that changed. Move a screen when you
touch it anyway, or when it rebuilds, flickers, loses focus or scroll, or leaks.

Move **one screen at a time**. A screen that uses both models works: `obs.ToSignal()` reads an observable
in a binding, `readable.ToObservable()` hands a signal to a component that takes an `IObservable<T>`.

## Steps

1. Add `using Tesserae.Signals;` and `using Transpose.Signals;`.
2. Replace each state field with the type from the table below. Keep the field name.
3. Replace each `Defer` / `DeferSync` / `DeltaComponent` region with a binding, a `ForEach` or a
   `Loading` boundary (table below). Build the components **once**, outside the binding; the binding only
   writes the changing value into them.
4. Replace `obs.Observe(...)` / `Subscribe(...)` that update the UI with `.Bind(...)` on the component
   they update. A subscription that only does work (saves, logs) becomes a `new Watch(() => ...)` inside
   `component.Scoped(_ => ...)`, so it stops with the screen.
5. Move timers and window listeners into `component.Scoped(_ => ...)` with
   `Transpose.Signals.Signals.OnCleanup(...)`.
6. If the screen is cached and shown again (kept in a field, added back to the page), call
   `.RestartOnMount()` on its root, or `.KeepAlive()` if it must update while hidden.
7. Build, open the screen, check the console for `Tesserae.Signals:` warnings, and do the interactions once.

## Mapping

| Before | After |
| --- | --- |
| `new SettableObservable<T>(v)` | `new State<T>(v)` |
| `obs.Value` (read in a render) | `state.Value` (tracked) or `state.Peek()` (not tracked) |
| `obs.Value = x` | `state.Value = x` |
| A value computed from observables (`CombineLatest`, a manual `Observe`) | `new Computed<T>(() => a.Value + b.Value)` |
| `new ObservableList<T>(...)` | `new StateList<T>(...)` (same `Add`, `Remove`, `Insert`, `ReplaceAll`, `Clear`) |
| `DeferSync(obs, v => TextBlock(...))` | `TextBlock(() => $"... {state.Value}")` |
| `DeferSync(obs, v => component)` that changes one property | `component.Bind(() => state.Value, (c, v) => c.SetX(v))` |
| `DeferSync(list, items => Stack().Children(items.Select(Row)))` | `ForEach(list, i => i.Id, Row)` |
| `Defer(obs, async v => { var data = await Load(v); return View(data); })` | `var data = new AsyncState<D>(async ct => await Load(state.Value, ct));` then `Loading(() => View(data), () => Skeleton(...))` |
| A request counter to drop stale responses | Nothing: `AsyncState` ignores the result of a load that was replaced |
| `DeltaComponent` around streamed content | A `Bind` on the element that changes, or `ForEach` for rows |
| `selected.Value == id` in every row | `var selector = new Selector<int>(() => selected.Value);` then `selector.IsSelected(id)` |
| `textBox.OnChange(...)` + `obs.Observe(v => textBox.Text = v)` | `TextBox().Bind(state)` (two-way) |
| `ToolCall.SetProgress(observable)` | `ToolCall.SetProgress(state)` (same for `LiveProgress.Stream`) |
| `component.WhenRemoved(() => clearInterval(t))` | `component.Scoped(_ => { ...; Signals.OnCleanup(() => clearInterval(t)); })` |

## Before and after

```csharp
// Before: rebuilds the whole list on every change; focus and scroll are lost.
var tasks = new ObservableList<TaskItem>(Load());
var filter = new SettableObservable<string>("");
var view = DeferSync(tasks, items => VStack().Children(
    items.Where(t => t.Title.Contains(filter.Value)).Select(t => TaskRow(t)).ToArray()));
filter.Observe(_ => view.Refresh());

// After: one row per task, built once; a change adds, removes or moves rows.
var tasks = new StateList<TaskItem>(Load());
var filter = new State<string>("");
var view = ForEach(() => tasks.Where(t => t.Title.Contains(filter.Value)).ToArray(), t => t.Id, TaskRow);
var search = SearchBox().Bind(filter);
```

## Things that change behaviour

- **Event order.** Component events (`OnClick`, `OnInput`, `OnKeyDown`, ...) are delegated: they run after
  every direct `addEventListener` listener on the way up, a parent's included. A direct parent listener
  that calls `StopEvent` now stops a child's `OnClick`. Give the parent its handler through the parent
  component's own `OnClick` / `OnKeyDown` (also delegated, so it runs after the child's) instead of a
  bare `addEventListener` on its element.
- **A removed component stops.** Bindings stop when the component leaves the page. See "Lifetime" in
  `signals.md` for `KeepAlive` and `RestartOnMount`.
- **Items must have a stable key and value equality** for `ForEach` to keep their rows (a `record`, or
  the same objects). A list built from new, unequal objects on every run rebuilds every row.

## Related

`signals.md` · `observables.md` · `defer.md` · `delta-component.md` · `layout-stability.md`
