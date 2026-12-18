using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Tesserae.Signals;
using Transpose.Signals;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Utilities, Order = 15, Icon = UIcons.SignalStream, Description = "Fine-grained reactive state that updates in place")]
    public class SignalsSample : IComponent, ISample
    {
        private readonly IComponent _content;

        private sealed class Todo
        {
            public readonly string        Id;
            public readonly State<string> Title;
            public readonly State<bool>   Done;

            public Todo(string id, string title, bool done = false)
            {
                Id    = id;
                Title = new State<string>(title, name: "Todo.Title");
                Done  = new State<bool>(done, name: "Todo.Done");
            }
        }

        private static readonly string[] Cities =
        {
            "Amsterdam", "Athens", "Barcelona", "Berlin", "Bern", "Brussels", "Budapest", "Copenhagen", "Dublin", "Helsinki",
            "Lisbon", "Ljubljana", "London", "Luxembourg", "Madrid", "Oslo", "Paris", "Prague", "Riga", "Rome", "Sofia",
            "Stockholm", "Tallinn", "Vienna", "Vilnius", "Warsaw", "Zagreb", "Zurich"
        };

        public SignalsSample()
        {
            var random = new SampleRandom(1515);

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(SignalsSample), UIcons.SignalStream, "Fine-grained reactive state that updates in place")
               .FlatSection(Card(Counter()).SetTitle("State and Computed"))
               .FlatSection(Card(TwoWay()).SetTitle("Two-way binding"))
               .FlatSection(Card(KeyedList(random)).SetTitle("Keyed list"))
               .FlatSection(Card(Selection()).SetTitle("Selection"))
               .FlatSection(Card(Linked()).SetTitle("Writable derived value"))
               .FlatSection(Card(ByPosition()).SetTitle("List by position"))
               .FlatSection(Card(ProjectionDemo()).SetTitle("Projection"))
               .FlatSection(Card(Async()).SetTitle("Async state, Loading and Errored"))
               .FlatSection(Card(LazyDemo()).SetTitle("Lazy"))
               .FlatSection(Card(Lifetime()).SetTitle("Lifetime"))
               .FlatSection(Card(Adapters()).SetTitle("Adapters to observables"))
               .SeeAlso(typeof(BindingSample), typeof(DeferSample), typeof(DeltaComponentSample));
        }

        private static IComponent Counter()
        {
            var count   = new State<int>(0, name: "count");
            var doubled = new Computed<int>(() => count.Value * 2, name: "doubled");
            var parity  = new Computed<string>(() => count.Value % 2 == 0 ? "even" : "odd", name: "parity");
            var updates = 0;

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).AlignItemsCenter().Children(
                    Button("+1").Id("sig-inc").OnClick(() => count.Value++),
                    Button("+1 three times").Id("sig-inc3").Tooltip("Three writes, one update").OnClick(() =>
                    {
                        count.Value++;
                        count.Value++;
                        count.Value++;
                    }),
                    Button("Reset").OnClick(() => count.Value = 0)),
                TextBlock(() => $"count {count.Value}, doubled {doubled.Value}, {parity.Value}").Id("sig-count").SemiBold(),
                TextBlock().Id("sig-updates").Secondary().Bind(() => count.Value, (tb, _) => tb.Text = $"updates {++updates}"));
        }

        private static IComponent TwoWay()
        {
            var name    = new State<string>("Ada", name: "name");
            var enabled = new State<bool>(true, name: "enabled");
            var volume  = new State<int>(40, name: "volume");

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).Children(
                    TextBox().Id("sig-name-a").Width(200.px()).Bind(name),
                    TextBox().Id("sig-name-b").Width(200.px()).Bind(name),
                    Button("Grace").OnClick(() => name.Value = "Grace")),
                HStack().Gap(8.px()).AlignItemsCenter().Children(
                    Toggle().Id("sig-toggle").Bind(enabled),
                    CheckBox("Enabled").Id("sig-check").Bind(enabled),
                    Slider(val: 40, min: 0, max: 100, step: 1).Id("sig-slider").MinWidth(200.px()).Bind(volume),
                    NumberPicker(40).Id("sig-number").Width(80.px()).Bind(volume)),
                TextBlock(() => $"Hello, {name.Value}. {(enabled.Value ? "On" : "Off")}, volume {volume.Value}").Id("sig-hello").SemiBold(),
                Dropdowns());
        }

        // A Dropdown binds its selected item(s). The items are the dropdown's own Dropdown.Item objects.
        private static IComponent Dropdowns()
        {
            var red   = new Dropdown.Item("Red");
            var green = new Dropdown.Item("Green");
            var blue  = new Dropdown.Item("Blue");
            var color = new State<Dropdown.Item>(green, name: "color");

            var small  = new Dropdown.Item("S");
            var medium = new Dropdown.Item("M");
            var large  = new Dropdown.Item("L");
            var sizes  = new State<IReadOnlyList<Dropdown.Item>>(new[] { small, large }, name: "sizes");

            return HStack().Gap(8.px()).AlignItemsCenter().Children(
                Dropdown().Id("sig-color").Width(120.px()).Items(red, green, blue).Bind(color),
                Button("Blue").Id("sig-color-blue").OnClick(() => color.Value = blue),
                Dropdown().Id("sig-sizes").Multi().Width(160.px()).Items(small, medium, large).BindList(sizes),
                Button("Clear").Id("sig-sizes-clear").OnClick(() => sizes.Value = Array.Empty<Dropdown.Item>()),
                TextBlock(() => $"{color.Value?.Text ?? "none"}, sizes {string.Join(" ", sizes.Value.Select(i => i.Text))}").Id("sig-dropdowns"));
        }

        private static IComponent KeyedList(SampleRandom random)
        {
            var next  = 4;
            var built = new State<int>(0, name: "built");
            var todos = new StateList<Todo>(new[]
            {
                new Todo("1", "Write the spec", done: true),
                new Todo("2", "Review the spec"),
                new Todo("3", "Ship it"),
            }, name: "todos");

            IComponent Row(Todo todo)
            {
                built.Update(v => v + 1);
                return HStack().Gap(8.px()).AlignItemsCenter().Class("sig-row").Children(
                    CheckBox().Bind(todo.Done),
                    TextBox().Width(220.px()).Bind(todo.Title),
                    TextBlock(() => todo.Done.Value ? "done" : "open").Secondary().Width(48.px()),
                    Button().SetIcon(UIcons.Trash).Tooltip("Remove").OnClick(() => todos.Remove(todo)));
            }

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).Wrap().Children(
                    Button("Add").Id("sig-add").OnClick(() => todos.Add(new Todo((next++).ToString(), "Task " + (next - 1)))),
                    Button("Shuffle").Id("sig-shuffle").OnClick(() => todos.ReplaceAll(todos.Peek().OrderBy(_ => random.Next(1000)).ToArray())),
                    Button("Reverse").Id("sig-reverse").OnClick(() => todos.ReplaceAll(todos.Peek().Reverse().ToArray())),
                    Button("Sort").Id("sig-sort").OnClick(() => todos.Sort((a, b) => string.Compare(a.Title.Peek(), b.Title.Peek(), StringComparison.Ordinal))),
                    Button("Clear").Id("sig-clear").OnClick(() => todos.Clear()),
                    Button("Add a duplicate key").Id("sig-dup").Tooltip("Two rows with one key are an error").OnClick(() => todos.Add(new Todo("1", "Duplicate")))),
                Errored(() => ForEach(todos, t => t.Id, Row).Id("sig-list").Gap(4.px()),
                    (ex, retry) => Message("Cannot show the list", ex.Message).Variant(MessageVariant.Error)
                       .Action(Button("Remove duplicates").Id("sig-dedupe").OnClick(() =>
                        {
                            todos.ReplaceAll(todos.Peek().GroupBy(t => t.Id).Select(g => g.First()).ToArray());
                            retry();
                        }))),
                TextBlock(() => $"{todos.Count(t => t.Done.Value)} of {todos.Count} done, {built.Value} rows built").Id("sig-summary").Secondary());
        }

        private static IComponent Selection()
        {
            var selected    = new State<int>(0, name: "selected");
            var selector    = new Selector<int>(() => selected.Value);
            var useSelector = new State<bool>(true, name: "useSelector");
            var lastRuns    = new State<int>(0, name: "lastRuns");
            var runs        = 0;

            IComponent Row(int id)
                => TextBlock("Row " + id).Class("sig-pick").PaddingLeft(8.px()).Height(24.px()).NoShrink()
                   .OnClick((_, __) =>
                    {
                        runs = 0;
                        selected.Value = id;
                        window.setTimeout(_ => lastRuns.Value = runs, 0); // after the flush
                    })
                   .Bind(() =>
                    {
                        runs++; // counts the getter: what runs again on a change of selection
                        return useSelector.Value ? selector.IsSelected(id) : selected.Value == id;
                    }, (row, on) =>
                    {
                        var style = row.Render().style;
                        style.background = on ? "var(--tss-primary-background-color)" : "";
                        style.color      = on ? "var(--tss-primary-foreground-color)" : "";
                    });

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(16.px()).AlignItemsCenter().Children(
                    CheckBox("Use Selector").Id("sig-use-selector").Bind(useSelector)
                       .Tooltip("selector.IsSelected(id) instead of selected.Value == id"),
                    TextBlock(() => $"{lastRuns.Value} bindings ran on the last click").Id("sig-runs").Secondary()),
                VStack().Id("sig-pick-list").WS().Height(200.px()).ScrollY()
                   .Children(Enumerable.Range(0, 300).Select(Row).ToArray()));
        }

        private static IComponent Linked()
        {
            var lists = new Dictionary<string, string[]>
            {
                ["Fruit"]  = new[] { "Apple", "Pear", "Plum" },
                ["Colour"] = new[] { "Red", "Green", "Blue" },
            };
            var list   = new State<string>("Fruit", name: "list");
            var picked = new LinkedState<string>(() => lists[list.Value][0], name: "picked");

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).Children(lists.Keys.Select(k =>
                    (IComponent)Button(k).Class("sig-linked-list").OnClick(() => list.Value = k)
                       .Bind(() => list.Value == k, (b, on) => b.IsPrimary = on)).ToArray()),
                ForEach(() => lists[list.Value], v => v, v =>
                    Button(v).Class("sig-linked-item").Tooltip("Write the derived value")
                       .OnClick(() => picked.Value = v)
                       .Bind(() => picked.Value == v, (b, on) => b.IsPrimary = on))
                   .Horizontal().Gap(8.px()),
                TextBlock(() => $"picked {picked.Value}" + (picked.IsOverridden ? ", written" : ", from the list")).Id("sig-linked").Secondary());
        }

        private static IComponent ByPosition()
        {
            var tags  = new StateList<string>(new[] { "red", "green", "blue" }, name: "tags");
            var built = new State<int>(0, name: "builtByPosition");
            var next  = 0;
            var extra = new[] { "cyan", "magenta", "yellow", "black" };

            IComponent Row(IReadable<string> tag, int index)
            {
                built.Update(v => v + 1);
                return HStack().Gap(8.px()).AlignItemsCenter().Class("sig-tag").Children(
                    TextBlock((index + 1) + ".").Secondary().Width(24.px()),
                    TextBlock(() => tag.Value).SemiBold());
            }

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).Wrap().Children(
                    Button("Upper case").Id("sig-tags-upper").Tooltip("Every value changes, every row stays")
                       .OnClick(() => tags.ReplaceAll(tags.Peek().Select(t => t.ToUpperInvariant()).ToArray())),
                    Button("Reverse").Id("sig-tags-reverse").OnClick(() => tags.ReplaceAll(tags.Peek().Reverse().ToArray())),
                    Button("Add").Id("sig-tags-add").OnClick(() => tags.Add(extra[next++ % extra.Length])),
                    Button("Remove last").Id("sig-tags-remove").OnClick(() => { if (tags.Peek().Count > 0) tags.RemoveAt(tags.Peek().Count - 1); })),
                ForIndex(tags, Row).Id("sig-tags").Gap(4.px()),
                TextBlock(() => $"{built.Value} rows built").Id("sig-tags-built").Secondary());
        }

        private static IComponent ProjectionDemo()
        {
            var progress = new StateList<int>(new[] { 0, 25, 50, 75, 100, 0 }, name: "progress");
            var status = new Projection<int, string>(draft =>
            {
                for (var i = 0; i < progress.Count; i++)
                    draft[i] = progress[i] >= 100 ? "done" : progress[i] > 0 ? "running" : "waiting";
            }, name: "status");
            var lastRuns = new State<int>(0, name: "projectionRuns");
            var runs     = 0;
            var turn     = 0;

            IComponent Row(int id)
                => HStack().Gap(8.px()).AlignItemsCenter().Class("sig-job").Children(
                    TextBlock("Job " + (id + 1)).Width(60.px()),
                    TextBlock(() => progress[id] + "%").Secondary().Width(48.px()),
                    TextBlock().Class("sig-job-status").SemiBold().Bind(() => { runs++; return status[id]; }, (t, s) => t.Text = s));

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(16.px()).AlignItemsCenter().Children(
                    Button("Advance a job").Id("sig-advance").Tooltip("+25% on the next job; its status reruns only when it changes")
                       .OnClick(() =>
                        {
                            runs = 0;
                            var i = turn++ % progress.Peek().Count;
                            progress[i] = Math.Min(100, progress.Peek()[i] + 25);
                            window.setTimeout(_ => lastRuns.Value = runs, 0); // after the flush
                        }),
                    TextBlock(() => $"{lastRuns.Value} status bindings ran on the last change").Id("sig-proj-runs").Secondary()),
                VStack().Gap(4.px()).Children(Enumerable.Range(0, 6).Select(Row).ToArray()));
        }

        private static IComponent Async()
        {
            var query    = new State<string>("", name: "query");
            var latency  = new State<int>(700, name: "latency");
            var failNext = false;

            IComponent Results()
            {
                var results = new AsyncState<IReadOnlyList<string>>(async ct =>
                {
                    var q     = query.Value.Trim();
                    var delay = latency.Value;
                    await Task.Delay(delay);
                    ct.ThrowIfCancellationRequested();
                    if (failNext)
                    {
                        failNext = false;
                        throw new Exception("The server did not answer.");
                    }
                    return Cities.Where(c => c.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                }, initial: Array.Empty<string>(), name: "results");

                return Loading(() => VStack().WS().Gap(8.px()).Children(
                        HStack().Gap(8.px()).AlignItemsCenter().Children(
                            TextBlock(() => $"{results.Value.Count} cities").Id("sig-results-count").SemiBold(),
                            Spinner().Id("sig-reloading").Bind(() => results.IsLoading, (s, loading) => s.Render().style.visibility = loading ? "visible" : "hidden"),
                            Button("Reload").Id("sig-refetch").OnClick(results.Refetch)),
                        ForEach(results, c => c, c => TextBlock(c)).Id("sig-results").MaxHeight(160.px()).ScrollY()),
                    () => Skeleton(SkeletonType.Rect).Height(200.px()).Id("sig-results-skeleton"));
            }

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).AlignItemsCenter().Wrap().Children(
                    SearchBox("City").Id("sig-query").Width(220.px()).SearchAsYouType().OnSearch((_, v) => query.Value = v),
                    Button("Fail the next load").Id("sig-fail").OnClick(() => failNext = true),
                    Button("Slow").Id("sig-slow").Tooltip("3 s per load").OnClick(() => latency.Value = 3000),
                    Button("Fast").Id("sig-fast").Tooltip("0.7 s per load").OnClick(() => latency.Value = 700)),
                Errored(Results).Id("sig-async"));
        }

        // Referenced only through Lazy<LazyPanel>(): a Release build keeps it out of the first payload.
        public sealed class LazyPanel : IComponent
        {
            public HTMLElement Render() => HStack().Gap(8.px()).AlignItemsCenter().Children(
                Icon(UIcons.Box), TextBlock("LazyPanel").SemiBold()).Id("sig-lazy-panel").Render();
        }

        private static IComponent LazyDemo()
        {
            // A fixed height, so what arrives fills a box instead of growing one.
            var host = VStack().WS().Height(48.px()).Id("sig-lazy-host");

            void Show(IComponent region) { host.Clear(); host.Add(region); }

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).Children(
                    Button("Load LazyPanel").Id("sig-lazy-type").Tooltip("Lazy<LazyPanel>(): constructs the type, after fetching its module if it is not loaded")
                       .OnClick(() => Show(Lazy<LazyPanel>().WS())),
                    Button("Load in 1.5 s").Id("sig-lazy-slow").Tooltip("Lazy(async () => ...) with a 1.5 s delay")
                       .OnClick(() => Show(Lazy(async () => { await Task.Delay(1500); return (IComponent)new LazyPanel(); }).WS()))),
                host);
        }

        private static IComponent Lifetime()
        {
            var tick      = new State<int>(0, name: "tick");
            var observers = new State<int>(0, name: "observers");
            var auto      = 0;

            var plain   = TextBlock(() => $"tick {tick.Value}").Id("sig-life-plain");
            var kept    = TextBlock(() => $"tick {tick.Value}").Id("sig-life-kept").KeepAlive();
            var restart = TextBlock(() => $"tick {tick.Value}").Id("sig-life-restart").RestartOnMount();

            IComponent Slot(string label, IComponent component, string id)
            {
                var host    = HStack().Gap(8.px()).AlignItemsCenter().MinHeight(32.px());
                var mounted = true;
                host.Add(component);
                return HStack().Gap(8.px()).AlignItemsCenter().Children(
                    TextBlock(label).Width(120.px()),
                    Button("Remove / add back").Id(id).OnClick(() =>
                    {
                        if (mounted) host.Remove(component);
                        else host.Add(component);
                        mounted = !mounted;
                    }),
                    host);
            }

            var page = VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).AlignItemsCenter().Children(
                    Button("Tick").Id("sig-tick").OnClick(() => tick.Value++),
                    Toggle("Tick every 100 ms").Id("sig-auto").OnChange((t, _) =>
                    {
                        if (auto != 0) window.clearInterval(auto);
                        auto = t.IsChecked ? (int)window.setInterval(_ => tick.Value++, 100) : 0;
                    }),
                    Button("Open a modal").Id("sig-modal").OnClick(() =>
                        Modal("Bound to tick").Id("sig-modal-dialog").LightDismiss()
                           .Content(VStack().Gap(8.px()).Children(
                                TextBlock(() => $"tick {tick.Value}").Id("sig-modal-tick"),
                                TextBlock(() => tick.Value % 2 == 0 ? "even" : "odd"),
                                ForEach(() => Enumerable.Range(0, tick.Value % 5).ToArray(), i => i, i => TextBlock(() => $"row {i}, tick {tick.Value}"))))
                           .Show()),
                    TextBlock(() => $"{observers.Value} bindings read tick").Id("sig-observers").Secondary()),
                Slot("Default", plain, "sig-slot-plain"),
                Slot("KeepAlive()", kept, "sig-slot-kept"),
                Slot("RestartOnMount()", restart, "sig-slot-restart"),
                Pivot().Id("sig-pivot")
                   .Pivot("cached",     PivotTitle("Cached"),     () => TextBlock(() => $"cached tab, tick {tick.Value}").Id("sig-tab-cached"),         cached: true)
                   .Pivot("not-cached", PivotTitle("Not cached"), () => TextBlock(() => $"not cached tab, tick {tick.Value}").Id("sig-tab-not-cached"), cached: false));

            // The count is read off the state, not bound to it, so the read-out is not one of the bindings it counts.
            var poll = 0;
            page.WhenMounted(() =>
            {
                poll = (int)window.setInterval(_ => observers.Value = tick.ObserverCount, 100);
                observers.Value = tick.ObserverCount;
            });
            page.WhenRemoved(() =>
            {
                window.clearInterval(poll);
                if (auto != 0) window.clearInterval(auto);
            });
            return page;
        }

        private static IComponent Adapters()
        {
            var legacy = new SettableObservable<string>("from an observable");
            var modern = new State<int>(1, name: "modern");

            return VStack().WS().Gap(8.px()).Children(
                HStack().Gap(8.px()).AlignItemsCenter().Children(
                    TextBox("from an observable").Id("sig-legacy").Width(220.px()).Bind(legacy),
                    TextBlock(legacy.ToSignal(), v => $"signal: {v}").Id("sig-legacy-out")),
                HStack().Gap(8.px()).AlignItemsCenter().Children(
                    Button("x2").Id("sig-modern").OnClick(() => modern.Value *= 2),
                    TextBlock(modern.ToObservable(), v => $"observable: {v}").Id("sig-modern-out")));
        }

        public HTMLElement Render() => _content.Render();
    }
}
