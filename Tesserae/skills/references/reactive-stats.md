---
name: reactive-stats
description: Count what observables, Defer and DeltaComponent do while a Tesserae (C#/Transpose) app runs - writes, notifications, subscriber runs, how late they ran, and the elements a Defer throws away - and find the line of the application that causes them. Use when a screen updates too often, too late or rebuilds too much.
---

# ReactiveStats

Not a component. Counters inside the toolkit that answer three questions about a running app:

- Which observable is written to most, and how many subscriber callbacks does that run?
- How long after a write do the subscribers hear about it?
- Which `Defer` rebuilds most, and how many elements does it throw away each time?

It is off by default. While it is off it costs one boolean test at each counted point.

## Turn it on

In code:

```csharp
ReactiveStats.Enable();
// ... use the app ...
var stats = ReactiveStats.Snapshot(top: 10);
ReactiveStats.Reset();     // zero the counters, keep counting
ReactiveStats.Disable();
```

Without touching the app, in the browser console:

```js
localStorage["tss-reactive-stats"] = "1"   // then reload: start-up is counted too
window.__tssReactiveStats.reset()
// ... use the app ...
console.table(window.__tssReactiveStats.snapshot(10).Kinds)
window.__tssReactiveStats.snapshot(10).Sources
```

`window.__tssReactiveStats` has `enable()`, `disable()`, `reset()` and `snapshot(top)`. Remove the
`localStorage` key when you are done.

## What a snapshot holds

`ReactiveStatsSnapshot.Kinds` - totals for each kind (`value`, `list`, `dictionary`, `set`, `combined`,
`defer`):

| Field | Observable | Defer |
|---|---|---|
| `Count` | observables created | Defers created |
| `Writes` | writes | refresh requests |
| `Notifications` | times it told its subscribers | times it replaced its content |
| `SubscriberRuns` | subscriber callbacks run | 0 |
| `NodesDiscarded` | 0 | elements thrown away by those replacements |
| `LatencyTotalMs`, `LatencyMaxMs` | wait from the first write of a burst to the notification | wait from the refresh request to the new content |

`ReactiveStatsSnapshot.Sources` - the busiest places in the application, busiest first. Objects of one
kind created by the same code are one entry (`Objects` says how many), with the same counters and:

- `Where` - a stack trace, innermost frame first. The first frame outside the toolkit is the line to look at.
- `WhereIs` - `created`, or `first write` for an object constructed before counting was turned on.

Also on the snapshot: `DeferLoadersShown`, `DeferStaleResults` (a result dropped because a newer refresh
had started), `DeferErrors`, `DeltaPatches` and `DeltaNodesSwapped`.

## Reading the numbers

- **`Writes` far above `Notifications`** - writes are merged before the subscribers hear of them. Expected.
- **`Notifications` far above `SubscriberRuns`** - the observable notifies and nobody listens.
- **A high `LatencyMaxMs`** - subscribers ran late. A long task on the page delays them too, so compare
  with an idle page before blaming the observable.
- **A `Defer` with a high `NodesDiscarded`** - it rebuilds a large region. If only words, visibility or
  one child change, update the existing component instead (`text-block.md`, `observables.md`).

## Limits

- Every counted object keeps its trace for as long as counting is on. Do not leave it on in production.
- It counts toolkit observables. An application's own `IObservable<T>` implementation is not counted.

## Related

- Observables - `observables.md`
- Defer - `defer.md`
- DeltaComponent - `delta-component.md`
