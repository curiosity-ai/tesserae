---
name: signals
description: Fine-grained reactive state for Tesserae from Transpose.Signals (State, Computed, LinkedState, AsyncState, StateList, Selector, Projection) bound to components with Bind, ForEach, ForIndex, Show, Switch, Loading, Errored and Lazy, so a change updates one element in place. Use for state that changes on screen in a Tesserae (C#/Transpose) app.
---

# Signals (`Tesserae.Signals`)

Reactive values from the **Transpose.Signals** package, bound to components. A binding writes
into the element it was made for, so a change updates that element and nothing is rebuilt: focus,
caret and scroll stay where they are. **Use it for all new code.** `IObservable` / `SettableObservable` /
`Defer` (see `observables.md`) are legacy: they keep their behaviour, and the two meet through the
adapters below. To move an existing screen, see `migrating-to-signals.md`.

```csharp
using Tesserae;
using Tesserae.Signals;      // Bind, KeepAlive, RestartOnMount, Scoped, adapters
using Transpose.Signals;     // State, Computed, LinkedState, AsyncState, StateList, Selector, Projection, Scope, Watch
using static Tesserae.UI;
```

Inside a namespace that starts with `Tesserae` (`Tesserae.MyApp`), the name `Signals` means the
namespace `Tesserae.Signals`: write `Transpose.Signals.Signals.Untrack(...)` there.

## The values

| Type | What it is |
| --- | --- |
| `new State<T>(initial)` | A value. `.Value` reads (and tracks), a write is readable at once. `.Peek()` reads without tracking. |
| `new Computed<T>(() => ...)` | A derived value: lazy, cached, never stale. |
| `new LinkedState<T>(() => ...)` | A writable derived value: follows its source like a `Computed`, can be written like a `State`, and a write holds until a value the source reads changes. `.Reset()`, `.IsOverridden`. |
| `new AsyncState<T>(async ct => ...)` | A loaded value. Reloads when what the loader read before its first `await` changes, keeps the last value while it reloads (`.IsLoading`), cancels stale loads, `.Refetch()`. |
| `new StateList<T>(items)` | A list whose reads are tracked: `Add`, `Insert`, `Remove`, `Move`, `Sort`, `ReplaceAll`, `Clear`. |

What is tracked, so you do not have to guess:

- **`StateList<T>`**: every read tracks the whole list: `Count`, `list[i]`, `IndexOf`, `Contains`, `ToArray()`
  and `foreach`. A `Computed` that counts the done items reruns on any change of the list.
- **`AsyncState<T>`**: `.Value` and `.IsLoading` are both reactive. A spinner bound to `IsLoading` needs nothing else.
- **Stale loads are dropped for you.** When a new load starts, the previous one's token is cancelled and its
  result is ignored, even if it arrives later. A "newest wins" detail pane needs no request counter:

```csharp
var selectedId = new State<int>(0);
var details = new AsyncState<Details>(async ct => await Api.LoadDetails(selectedId.Value, ct)); // read before the await: tracked
TextBlock(() => details.IsLoading ? "Loading..." : details.Value?.Title)
```
| `IReadable<T>` | `State`, `Computed`, `LinkedState` or `AsyncState`, for a parameter that takes any of them. |

Writes are batched: several writes in one event cause one update, in a microtask, before the
browser paints.

## Bind a component

```csharp
var count = new State<int>(0);

TextBlock(() => $"{count.Value} items")                 // text that follows reactive values
TextBlock(count, n => $"{n} items")                     // the same from one IReadable<T>
Button("Add").OnClick(() => count.Value++)

// Any component, any property: only the first lambda is tracked.
Badge().Bind(() => count.Value, (b, n) => b.SetText(n.ToString()))
```

Two-way, for every input that implements `IBindableComponent<T>` (`TextBox`, `TextArea`,
`SearchBox`, `Toggle`, `CheckBox`, `Slider`, `NumberPicker`, `Rating`, the date pickers, ...):

```csharp
var name = new State<string>("Ada");
TextBox().Bind(name)            // typing writes name; name.Value = "x" updates the box
TagsInput().BindList(tags)      // list inputs: State<IReadOnlyList<T>>
```

A `Dropdown` binds its own `Dropdown.Item` objects: `Bind(State<Dropdown.Item>)` for the selected item
(null for none), `BindList(State<IReadOnlyList<Dropdown.Item>>)` for a multi-select. An item that is not
in the dropdown is ignored.

```csharp
var green = new Dropdown.Item("Green");
var color = new State<Dropdown.Item>(green);
Dropdown().Items(new Dropdown.Item("Red"), green).Bind(color);
```

A value the box already shows is not written back, so typing keeps the caret.

## Lists: `ForEach`

```csharp
var todos = new StateList<Todo>(...);
ForEach(todos, t => t.Id, t => HStack().Children(
    CheckBox().Bind(t.Done),
    TextBox().Bind(t.Title)))
```

Returns a vertical `Stack` (`.Horizontal()`, `.Gap(...)`, sizing helpers as usual). The row
function runs **once per key**; a change adds, removes and moves rows and never rebuilds the ones
that stay, and a focused field keeps its focus while the list reorders around it. Each row has its
own scope: its bindings stop when its key leaves. Two items with one key are an error (sent to the
nearest `Errored`). Also takes `Func<IReadOnlyList<T>>` or `IReadable<IReadOnlyList<T>>` (for
example an `AsyncState`). The stack holds only the list.

A list that scrolls inside a fixed height is the stack with a size and `.ScrollY()`. The rows that stay keep
their elements, so adding, removing or reordering does not move the scroll position:

```csharp
ForEach(tasks, t => t.Id, t => TaskRow(t)).H(400).ScrollY()
```

A row stays while its key stays **and its item is equal** to the one before. An item that is a new,
unequal object under the same key gets a new row, so a list built from scratch on every run (a
`Func` that creates its items) needs items with value equality: a `record`, or the same objects.

## Lists in a component: `host.ForEach`

`Conversation`, `ChatArea`, `ContextCards` and `SidebarNav` hold their items themselves. They implement
`IItemsHost<T>`, and `host.ForEach(list, key, render)` keeps their items equal to the list:

```csharp
var comments = new StateList<Comment>(...);
Conversation().ForEach(comments, c => c.Id, c => ConversationComment(c.Author, c.Text));

var messages = new StateList<Msg>(...);
ChatArea().ForEach(messages, m => m.Id, m => ChatMessage(TextBlock(m.Text)));
```

- `render` runs once per key and item, as in `ForEach`. Each item has its own scope.
- The host keeps the element of an item that stays. `ChatArea` adds new items at the end as `Add`
  adds them (the transcript follows), new items at the start as `PrependRange` adds them (the reader
  does not move), and rebuilds with the scroll kept for any other change.
- `Add` / `Remove` on a bound host still work, but the next change of the list replaces the items.
- A consumer's component takes part by implementing `IItemsHost<T>.ReplaceItems(IReadOnlyList<T>)`.
  An `IComponent` host gets the component's lifetime; any other host gets the owner it is bound in.

`Scheduler` redraws from a list: `Scheduler().Appointments(stateList)`.

## Selection: `Selector`

```csharp
var selected = new State<int>(0);
var selector = new Selector<int>(() => selected.Value);

ForEach(rows, r => r.Id, r => TextBlock(r.Name)
    .OnClick((_, __) => selected.Value = r.Id)
    .Bind(() => selector.IsSelected(r.Id), (t, on) => t.Render().classList.toggle("is-selected", on)))
```

- `selected.Value == r.Id` in every row makes every row depend on `selected`: a click reruns all
  of them. `selector.IsSelected(r.Id)` depends on that row's key only, so a click reruns two rows.
- The answer is always current. The two rows are notified in the next flush.
- Create the selector where the list is built, so it stops with that owner.
- Style the selected row with a class of your own and `UpdateClassIf` (it writes only on a change), and give
  the class a theme token so it follows light, dark and custom themes:

```csharp
.Bind(() => selector.IsSelected(r.Id), (t, on) => t.Render().UpdateClassIf(on, "my-row-selected"))
```

```css
.my-row-selected { background: color-mix(in srgb, var(--tss-highlight-color) 15%, transparent); }
```

## Searchable lists: `SearchableList(stateList)`

`SearchableList` and `SearchableGroupedList` take a `StateList<T>` or an `IReadable<IReadOnlyList<T>>` (an `AsyncState`, a
`Computed`, the result of `Signals.MapKeyed`) beside an `ObservableList<T>`. The item's `Render()` is
called again on every filter. A row that keeps its component and has bindings leaves the page when it is filtered out, so
call `.RestartOnMount()` on the component that is bound; without it the row comes back with a warning and stale values.

## Lists by position: `ForIndex`

```csharp
var tags = new StateList<string>(new[] { "red", "green" });
ForIndex(tags, (tag, i) => TextBlock(() => (i + 1) + ". " + tag.Value))
```

One row per **position**, like SolidJS's `Index`. The row function runs once per position and gets
the item there as an `IReadable<T>`: when the value at a position changes, the row stays and only
what reads `tag.Value` updates. Rows are added and removed at the end. Use it for items with no
identity of their own (strings, numbers, values that are replaced rather than edited); where items
have keys, use `ForEach`, which keeps a row with its item when the list reorders.

## A value the user can override: `LinkedState`

```csharp
var options = new State<string[]>(new[] { "Apple", "Pear" });
var picked  = new LinkedState<string>(() => options.Value[0]);   // starts at the first option

Button("Pear").OnClick(() => picked.Value = "Pear");          // the user's choice holds...
options.Value = new[] { "Red", "Green" };                    // ...until the options change: "Red"
```

The value is the source's result until it is written; a write holds until a value the source reads
changes, then the source's new result replaces it. `.Reset()` drops a write. Use it for a selection
that resets when its list changes, or a form field that starts from the record and resets when
another record opens.

## Many keys, each with its own value: `Projection`

```csharp
var status = new Projection<int, string>(draft =>
{
    foreach (var job in jobs) draft[job.Id] = job.Progress.Value >= 100 ? "done" : "running";
});
ForEach(jobs, j => j.Id, j => TextBlock().Bind(() => status[j.Id], (t, s) => t.Text = s))
```

A keyed map derived by changing it in place, like SolidJS's `createProjection`. The update runs
again when what it read changes, and starts from the values of its previous run (`draft[key]`,
`draft.Remove(key)`, `draft.Keys`). `status[id]` depends on that key only, so a row reruns only when
its own value changes. A `Selector` is the one-key-true case of a projection; use `Selector` for a
single selection and `Projection` for any other per-key value.

## Structure changes: `Show` and `Switch`

`Bind` updates an element in place. When a value decides **which** components are on screen, use
`Switch` or `Show`. Only the key (or condition) is tracked. The content is built without tracking,
so it is built again only when the key changes, and the previous content's bindings stop with it.

```csharp
var mode = new State<ViewMode>(ViewMode.Grid);

Switch(() => mode.Value, m => m == ViewMode.Grid ? GridView() : ListView())

Show(() => user.Value != null, () => Profile(user), () => Button("Sign in"))
```

- `Switch(key, build, comparer)` compares keys with `comparer` (default: `Equals`). `build` may
  return `null` for nothing.
- `Show(when, content, fallback)` is a `Switch` over a `bool`. With no fallback it shows nothing
  while the condition is false.
- A value read inside `build` does not build it again. Bind that value inside the content.
- A switch that leaves the page and comes back as the same object (a dropdown item drawn in the
  list and in the closed box) builds its content again on the next mount.
- To start over on purpose (a Reload button), make the round a key:
  `Switch(() => round.Value, _ => Content())` and `round.Value++`.
- A text, a colour or a count is a `Bind` or `TextBlock(() => ...)`, not a `Switch`: a rebuild loses
  focus, caret and scroll inside the region.


## Async: `Loading` and `Errored`

```csharp
Errored(() =>
{
    var users = new AsyncState<User[]>(async ct => await Api.Users(query.Value, ct));
    return Loading(() => ForEach(users, u => u.Id, u => TextBlock(u.Name)),
                   () => Skeleton(SkeletonType.Rect).Height(240.px()));
})
```

- `Loading(content, fallback)` shows `fallback` (default: one skeleton) while an `AsyncState`
  read inside `content` loads **for the first time**. Reloads keep the content and its last
  values; show `IsLoading` yourself if you want a hint (a small `Spinner` bound to it).
- `Errored(content, (ex, retry) => component)` shows the error view when building the content,
  a binding, or a load throws. `retry` disposes the content and builds it again, so create the
  `AsyncState` inside `content` and a retry loads again. Default view: a `Message` with Retry.
- Both draw content and placeholder in one grid cell: the boundary keeps the larger size and
  nothing around it moves. The hidden layer stays on the page (`inert`), its bindings keep running.

## Load a component on demand: `Lazy`

```csharp
Lazy<ReportView>()                                   // construct the type when the region mounts
Lazy<ReportView>(v => v.ForYear(2026))               // configure it after construction
Lazy(async () => await BuildChartAsync(),            // any async factory
     () => Skeleton(SkeletonType.Rect).Height(320.px()))
```

- `Lazy<T>()` builds `T` with `Activator.CreateInstanceAsync<T>()`. In a build with module output
  (Release, `"outputBy": "Module"`) that fetches the module of `T` first, if it is not loaded, and
  the call does not pin `T` into the caller's chunk. In a Debug build it constructs at once.
- The region is a `Loading` boundary: `fallback` (default: one skeleton) shows until the
  component arrives. Wrap it in `Errored` to show a failed load. The load runs once, and reads
  inside it are not tracked.
- Give the region a size (`.Height(...)` on it or its host), so the arrival fills a box.

## Lifetime

A component's bindings **stop for good when its element leaves the page**. Mounting it again
logs a warning (`... was mounted again after it was removed ...`) and it shows stale values.
Say what you want instead:

| Call | Off the page | Mounted again |
| --- | --- | --- |
| (nothing) | stopped | stays stopped, warning |
| `.KeepAlive()` | keeps updating | current |
| `.RestartOnMount()` | stopped | starts again from current values |

- Content that is only hidden stays on the page and keeps updating: a cached `Pivot` tab
  (`cached: true`), the hidden layer of `Loading` / `Errored`. A non-cached tab is built again on
  every visit, so it needs nothing.
- A move inside one event (remove and add in the same click handler) is not a removal.
- A component created inside a `ForEach` row, a boundary or a `Scope` also stops when that owner
  is disposed, `KeepAlive` or not.
- `component.Scoped(c => { ... })` runs code as part of the component's lifetime: watches,
  `AsyncState`s and `Transpose.Signals.Signals.OnCleanup(...)` created there stop with it, which is when
  the element leaves the page (or, with `.RestartOnMount()`, at each removal, and the code runs again on
  the next mount). Use it for a timer that must stop when the user leaves the screen:

```csharp
panel.RestartOnMount().Scoped(_ =>
{
    var timer = window.setInterval(__ => tick.Value++, 1000);
    Transpose.Signals.Signals.OnCleanup(() => window.clearInterval(timer));
});
```
- `component.HasRunningBindings()` says whether its bindings run (for tests and diagnostics).

A component that is bound and never mounted lives as long as the values it reads.

Sidebar items (`SidebarButton`, `SidebarCommand`, `SidebarNav`, ...) are not components: the sidebar
renders them again for the open and the closed state. `item.Bind(read, apply)` belongs to the **owner
scope** it is called in (a `ForEach` row, a `Scope`, or nothing, as in SolidJS) and does not stop when
the item leaves the sidebar, so an item can be removed and added again:

```csharp
themeButton.Bind(() => selectedTheme.Value == "dark", (b, on) => b.IsSelected = on);
```

## Toolkit state

Some of the toolkit's own state is a signal too, so a binding follows it without an event handler:

| Signal | Type | Changes with |
|---|---|---|
| `Theme.IsDarkSignal` | `IReadable<bool>` | `Theme.Dark()` / `Light()` / `IsDark` |
| `Theme.CustomThemeSignal` | `IReadable<ICustomTheme>` | `SetCustomTheme` once the theme is applied |
| `sidebar.IsClosedSignal` | `IReadable<bool>` | `Toggle()`, `Closed()`, `IsClosed`, the burger and the backdrop |
| `companion.IsWorkingSignal` | `IReadable<bool>` | `PixelAvatarCompanion.Working(...)` |

```csharp
var toggle = new SidebarCommand(UIcons.Sun)
   .OnClick(() => Theme.IsDark = !Theme.IsDark)
   .Bind(() => Theme.IsDarkSignal.Value, (c, dark) => c.SetIcon(dark ? UIcons.Moon : UIcons.Sun));
```

## Adapters

```csharp
IReadable<string> s = settableObservable.ToSignal();    // follows the observable
IObservable<int>  o = state.ToObservable();             // for an API that takes IObservable<T>
```

Both end with the current owner (a scope, a component's `Scoped`); created outside any owner they
last as long as their source.

## Errors and cycles

An exception in a binding goes to the nearest `Errored`, else to `console.error` (replace with
`Transpose.Signals.Signals.SetUnhandledErrorHandler`). The binding keeps its last output and runs
again on the next change. A binding that writes a value it reads is stopped after 100 runs in one
flush and reported the same way.

## Reactive objects

A member is reactive when its type says so: `State<T>` or `StateList<T>`. Every other member is a
plain value that nothing can depend on. There is no attribute and no generated code.

```csharp
class Card  { public int Id; public State<string> Title = new(""); }
class Board { public State<Card> Current = new(null); }

TextBlock(() => board.Current.Value.Title.Value);
// a new Title updates it; a new Current updates it too, with the new card's title
```

Read through the chain inside the function. `TextBlock(board.Current.Value.Title)` binds the `Title`
of the card that is current now, and does not follow a new `Current`.

Such a class reads straight from a server response. `Transpose.Newtonsoft.Json` and
`Transpose.System.Text.Json` read a `State<T>` member from a plain `T` and a `StateList<T>` member from
an array, and write them back the same way. The `State` a member already holds is kept and gets the
new value, so its bindings update.

```csharp
var board = JsonConvert.DeserializeObject<Board>(json);  // {"Current": {"Id": 1, "Title": "milk"}}
JsonConvert.PopulateObject(newJson, board);              // same State objects, new values
```

## No server rendering

Tesserae renders in the browser only. Components are C# objects built on the client, so there is
no server-side rendering, no streaming HTML and no hydration, and none is planned. Signals need
nothing for it: a value has no server copy to serialize or resume.

## Related

`observables.md` (the legacy observable model) · `migrating-to-signals.md` · `text-block.md` · `defer.md` · `delta-component.md` ·
`layout-stability.md` · `skeleton.md` · `pivot.md`
