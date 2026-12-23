using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Tesserae.Signals;
using Transpose.Signals;

namespace Tesserae
{
    public static partial class UI
    {
        /// <summary>
        /// A vertical <see cref="Tesserae.Stack"/> that shows one component per item of <paramref name="items"/>.
        /// <paramref name="render"/> runs once per key and its component is kept while the key stays in the
        /// list: a change adds, removes and moves rows, and never rebuilds the ones that stay. Each row has a
        /// <see cref="Scope"/> of its own, so the row's bindings stop when its key leaves the list. Two items
        /// with the same key are an error (reported to the nearest <see cref="Errored"/> boundary). The stack
        /// holds only the list: anything else added to it is removed at the next change.
        /// </summary>
        /// <example><code>ForEach(() => todos, t => t.Id, t => TextBlock(t.Title))</code></example>
        public static Stack ForEach<T, TKey>(Func<IReadOnlyList<T>> items, Func<T, TKey> key, Func<T, IComponent> render,
            [CallerArgumentExpression("items")] string expression = null)
            => KeyedList.Fill(VStack(), items, key, render, "ForEach(" + expression + ")");

        /// <summary>
        /// <see cref="ForEach{T, TKey}(Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, IComponent}, string)"/>
        /// over a <see cref="StateList{T}"/>.
        /// </summary>
        public static Stack ForEach<T, TKey>(StateList<T> list, Func<T, TKey> key, Func<T, IComponent> render,
            [CallerArgumentExpression("list")] string expression = null)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            return KeyedList.Fill(VStack(), () => list, key, render, "ForEach(" + expression + ")");
        }

        /// <summary>
        /// <see cref="ForEach{T, TKey}(Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, IComponent}, string)"/>
        /// over a reactive list value (a <see cref="State{T}"/>, <see cref="Computed{T}"/> or <see cref="AsyncState{T}"/>).
        /// </summary>
        public static Stack ForEach<T, TKey>(IReadable<IReadOnlyList<T>> source, Func<T, TKey> key, Func<T, IComponent> render,
            [CallerArgumentExpression("source")] string expression = null)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            return KeyedList.Fill(VStack(), () => source.Value, key, render, "ForEach(" + expression + ")");
        }

        /// <summary>
        /// A vertical <see cref="Tesserae.Stack"/> with one component per position of <paramref name="items"/>,
        /// like SolidJS's <c>Index</c>. <paramref name="render"/> runs once per position and gets the item there as
        /// a reactive value: when the item at a position changes, the row stays and only what reads the value
        /// updates. Rows are added and removed at the end only.
        ///
        /// <para>
        /// Use it for items without an identity of their own (strings, numbers, values that are replaced rather
        /// than edited): a list of text inputs keeps its inputs, and their focus and caret, while the values
        /// change. Where items have keys, <see cref="ForEach{T, TKey}(Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, IComponent}, string)"/>
        /// keeps each row with its item instead.
        /// </para>
        /// </summary>
        /// <example><code>ForIndex(() => tags, (tag, i) => TextBlock(() => (i + 1) + ". " + tag.Value))</code></example>
        public static Stack ForIndex<T>(Func<IReadOnlyList<T>> items, Func<IReadable<T>, int, IComponent> render,
            [CallerArgumentExpression("items")] string expression = null)
            => KeyedList.FillIndexed(VStack(), items, render, "ForIndex(" + expression + ")");

        /// <summary>
        /// <see cref="ForIndex{T}(Func{IReadOnlyList{T}}, Func{IReadable{T}, int, IComponent}, string)"/> over a
        /// <see cref="StateList{T}"/>.
        /// </summary>
        public static Stack ForIndex<T>(StateList<T> list, Func<IReadable<T>, int, IComponent> render,
            [CallerArgumentExpression("list")] string expression = null)
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            return KeyedList.FillIndexed(VStack(), () => list, render, "ForIndex(" + expression + ")");
        }

        /// <summary>
        /// Shows <paramref name="fallback"/> (by default one skeleton the size of the content) while an
        /// <see cref="AsyncState{T}"/> read inside <paramref name="content"/> loads for the first time, and the
        /// content once every first load has finished. Later reloads keep the content and its last values on
        /// screen. <paramref name="content"/> runs once; the content stays on the page while it is hidden, so
        /// the boundary keeps the larger of the two sizes and nothing around it moves.
        /// </summary>
        public static SignalBoundary Loading(Func<IComponent> content, Func<IComponent> fallback = null)
            => SignalBoundary.CreateLoading(content, fallback);

        /// <summary>
        /// Shows the component <paramref name="load"/> returns, once it has returned, and
        /// <paramref name="fallback"/> (by default one skeleton) until then: a <see cref="Loading"/> boundary
        /// around a load that runs once. Signals read inside <paramref name="load"/> are not tracked, so it never
        /// loads again. A load that fails goes to the nearest <see cref="Errored"/> boundary.
        /// </summary>
        /// <example><code>Lazy(async () => new ReportView(await api.LoadReportAsync()))</code></example>
        public static SignalBoundary Lazy(Func<Task<IComponent>> load, Func<IComponent> fallback = null,
            [CallerArgumentExpression("load")] string expression = null)
        {
            if (load is null) throw new ArgumentNullException(nameof(load));

            return Loading(() =>
            {
                var component = new AsyncState<IComponent>(() => Transpose.Signals.Signals.Untrack(load), name: "Lazy(" + expression + ")");

                // The host exists at once, so the boundary has its content element before the load finishes.
                return VStack().S().Class("tss-lazy").Bind(() => component.Value, (host, loaded) =>
                {
                    var element = host.Render();
                    element.innerHTML = "";
                    if (loaded != null) element.appendChild(loaded.Render());
                }, expression);
            }, fallback);
        }

        /// <summary>
        /// <see cref="Lazy(Func{Task{IComponent}}, Func{IComponent}, string)"/> for a component type: constructs
        /// <typeparamref name="T"/> with <see cref="Activator.CreateInstanceAsync{T}"/>. In a build with module output
        /// this fetches the type's module the first time, so the type's code stays out of the first payload.
        /// <paramref name="configure"/> runs on the new instance.
        /// </summary>
        /// <example><code>Lazy&lt;ReportView&gt;()</code></example>
        [Transpose.LoadsTypeArguments]
        public static SignalBoundary Lazy<T>(Func<T, IComponent> configure = null, Func<IComponent> fallback = null) where T : IComponent
            => Lazy(async () =>
            {
                var component = await Activator.CreateInstanceAsync<T>();
                return configure != null ? configure(component) : component;
            }, fallback, typeof(T).Name);

        /// <summary>
        /// Shows <paramref name="error"/> in place of <paramref name="content"/> when building the content, one
        /// of its bindings, or an <see cref="AsyncState{T}"/> it reads throws. The action passed to
        /// <paramref name="error"/> retries: it disposes the content and builds it again. By default the error
        /// is a <see cref="Message"/> with a Retry button.
        /// </summary>
        public static SignalBoundary Errored(Func<IComponent> content, Func<Exception, Action, IComponent> error = null)
            => SignalBoundary.CreateErrored(content, error);

        /// <summary>
        /// Shows the component <paramref name="build"/> makes for the current value of <paramref name="key"/>, and
        /// builds it again only when the key changes. Only <paramref name="key"/> is tracked: a value read inside
        /// <paramref name="build"/> does not build it again (bind that value inside the content instead). The previous
        /// content's bindings stop when it is replaced. <paramref name="build"/> may return <c>null</c> for nothing.
        /// </summary>
        /// <example><code>Switch(() => mode.Value, m => m == ViewMode.Grid ? GridView() : TableView())</code></example>
        public static Switch<TKey> Switch<TKey>(Func<TKey> key, Func<TKey, IComponent> build, IEqualityComparer<TKey> comparer = null,
            [CallerArgumentExpression("key")] string expression = null)
            => new Switch<TKey>(key, build, comparer, "Switch(" + expression + ")");

        /// <summary>
        /// Shows <paramref name="content"/> while <paramref name="when"/> is true and <paramref name="fallback"/>
        /// (by default nothing) while it is false. Only the condition is tracked, so the content is built again only
        /// when the condition flips.
        /// </summary>
        /// <example><code>Show(() => user.Value != null, () => Profile(user), () => Button("Sign in"))</code></example>
        public static Switch<bool> Show(Func<bool> when, Func<IComponent> content, Func<IComponent> fallback = null,
            [CallerArgumentExpression("when")] string expression = null)
        {
            if (content is null) throw new ArgumentNullException(nameof(content));
            return new Switch<bool>(when, on => on ? content() : fallback?.Invoke(), null, "Show(" + expression + ")");
        }

        /// <summary>
        /// Creates a <see cref="Tesserae.TextBlock"/> whose text follows <paramref name="text"/>: the text is
        /// written into the same element every time a reactive value it reads changes.
        /// </summary>
        /// <example><code>TextBlock(() => $"{count.Value} items")</code></example>
        // Named, so the overloads that existed before keep their numbered JS names: packages compiled against an older Tesserae call those.
        [Transpose.Name("TextBlock$signal")]
        public static TextBlock TextBlock(Func<string> text, bool selectable = false, TextSize textSize = TextSize.Small, TextWeight textWeight = TextWeight.Regular,
            [CallerArgumentExpression("text")] string expression = null)
            => new TextBlock(string.Empty, false, selectable, textSize, textWeight).Bind(text, (tb, v) => tb.Text = v ?? string.Empty, expression);

        /// <summary>
        /// Creates a <see cref="Tesserae.TextBlock"/> that shows <paramref name="source"/> (a
        /// <see cref="State{T}"/>, <see cref="Computed{T}"/> or <see cref="AsyncState{T}"/>), formatted by
        /// <paramref name="format"/> or by <c>ToString()</c>.
        /// </summary>
        [Transpose.Name("TextBlock$readable")]
        public static TextBlock TextBlock<T>(IReadable<T> source, Func<T, string> format = null, bool selectable = false, TextSize textSize = TextSize.Small, TextWeight textWeight = TextWeight.Regular,
            [CallerArgumentExpression("source")] string expression = null)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            return new TextBlock(string.Empty, false, selectable, textSize, textWeight)
               .Bind(() => source.Value, (tb, v) => tb.Text = (format != null ? format(v) : v?.ToString()) ?? string.Empty, expression);
        }
    }
}
