---
name: observables
description: Lightweight reactive state containers (single values, constants, lists, dictionaries) that notify subscribers on change to drive UI updates. Use when wiring reactive state into components in a Tesserae (C#/Transpose) app.
---

# Observables

> **Legacy, kept working.** New code uses signals (`signals.md`): a binding updates one element in place
> and stops with its component, where `Defer` rebuilds its region. Existing observable code keeps its
> behaviour, and the list components that take an `ObservableList` (`ItemsList`, `SearchableList`,
> `SearchableGroupedList`) already update only the rows that changed. To move a screen over, see
> `migrating-to-signals.md`.

Not a visual component — a family of state containers that raise change notifications.
Components and `Defer`/`ObservableStack`/`ItemsList` subscribe to them and re-render when
values change.

For text that follows an observable, pass it to the `TextBlock`:
`TextBlock(obs, v => $"…{v}")` (or `.Text(obs, …)` on an existing block). It updates the one element in place.
Do not use `DeferSync(obs, v => TextBlock(...))` for this: it rebuilds and remounts the block on
every change, which flickers. See `text-block.md`.

## The observable types

- `SettableObservable<T>` — mutable single value. `SettableObservable.For(value)` creates one (type inferred).
- `ConstantObservable<T>` — fixed value wrapped as an `IObservable<T>`; emits once, never changes. `new ConstantObservable<T>(value)`.
- `ObservableList<T>` — observable ordered collection; implements `IList<T>` and `IObservable<IReadOnlyList<T>>`. `new ObservableList<T>(initialValues: …)`.
- `ObservableDictionary<TKey,TValue>` — observable keyed collection; implements `IDictionary<…>` and `IObservable<IReadOnlyDictionary<…>>`.

Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

Read / subscribe / set:

- `.Value` — get (and, for `SettableObservable`, set) the current value.
- `.Observe(callback)` — subscribe; called immediately with the current value, then on each change.
- `.ObserveFutureChanges(callback)` — subscribe to changes only (no immediate call).
- `.StopObserving(callback)` — unsubscribe.
- `SettableObservable.Update(Action<T>)` — mutate a reference value in place and force a notification.
- `ObservableList`: `.Add`, `.AddRange`, `.Insert`, `.Remove`, `.RemoveAt`, `.RemoveAll`, `.ReplaceAll`, `.Clear`; `.Delay` debounces notifications.
- `ObservableDictionary`: `.Add`, `.AddRange`, indexer assignment, `.Remove`, `.Clear`.

## Example

```csharp
using static Tesserae.UI;

var status = SettableObservable.For("Idle");
var items  = new ObservableList<string>("Alpha", "Beta");

var output = TextBlock(status, s => $"Status: {s}");       // updates in place on change

var addButton = Button("Add item").OnClick(() =>
{
    items.Add($"Item {items.Count + 1}");
    status.Value = $"{items.Count} items";                  // notifies subscribers
});

return Stack().Children(output, addButton).Render();
```

## Related

- ObservableStack — `observable-stack.md` (renders an `ObservableList`)
- KeyedObservableStack — the keyed, reorder-friendly variant — `keyed-observable-stack.md`
- Defer — `/tesserae/behaviors/defer`
- Signals — fine-grained reactive state beside these observables (`ToSignal()` / `ToObservable()` connect the two) — `signals.md`
- Full docs & API: `/tesserae/behaviors/observables`
