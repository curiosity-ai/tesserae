using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Transpose.Signals;
using Sig = Transpose.Signals.Signals;

namespace Tesserae.Signals
{
    /// <summary>
    /// Binds components to reactive values from Transpose.Signals (<see cref="State{T}"/>,
    /// <see cref="Computed{T}"/>, <see cref="AsyncState{T}"/>). A binding is a <see cref="Watch"/> that
    /// writes into the component it was made for, so a change updates that element in place and nothing is
    /// rebuilt.
    ///
    /// <para>
    /// Lifetime: the bindings of a component stop for good when its element leaves the page (and a warning is
    /// logged if it is mounted again), unless the component says otherwise with <see cref="KeepAlive{T}"/> or
    /// <see cref="RestartOnMount{T}"/>. Content that is only hidden, such as a cached <see cref="Pivot"/>
    /// tab, stays on the page and keeps updating. A component created inside a <see cref="Scope"/>, a list
    /// row of <see cref="UI.ForEach{T, TKey}(Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, IComponent})"/>
    /// or a boundary also stops when that owner is disposed.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.SigX")]
    public static class SignalExtensions
    {
        /// <summary>
        /// Runs <paramref name="apply"/> now and every time the result of <paramref name="value"/> changes, with
        /// the component and the new result. A reactive value read by <paramref name="value"/> that changes runs
        /// <paramref name="value"/> again; <paramref name="apply"/> runs only when the result is not equal to the
        /// last one (by <see cref="EqualityComparer{T}.Default"/>). Only <paramref name="value"/> is tracked:
        /// <paramref name="apply"/> may read other values without subscribing to them. Changes are batched,
        /// so several writes in a row cause one update. Works on any <see cref="IComponent"/>.
        /// </summary>
        /// <example><code>label.Bind(() => user.Value.Name, (l, name) => l.Text = name);</code></example>
        public static TComponent Bind<TComponent, TValue>(this TComponent component, Func<TValue> value, Action<TComponent, TValue> apply,
            [CallerArgumentExpression("value")] string expression = null) where TComponent : IComponent
            => component.Bind(value, apply, null, expression);

        /// <summary>
        /// <see cref="Bind{TComponent, TValue}(TComponent, Func{TValue}, Action{TComponent, TValue}, string)"/>
        /// with the comparer that decides when the result changed. A null comparer is
        /// <see cref="EqualityComparer{T}.Default"/>.
        /// </summary>
        /// <example><code>label.Bind(() => query.Value, (l, q) => l.Text = q, StringComparer.OrdinalIgnoreCase);</code></example>
        public static TComponent Bind<TComponent, TValue>(this TComponent component, Func<TValue> value, Action<TComponent, TValue> apply,
            IEqualityComparer<TValue> comparer, [CallerArgumentExpression("value")] string expression = null) where TComponent : IComponent
        {
            if (component == null) throw new ArgumentNullException(nameof(component));
            if (value is null) throw new ArgumentNullException(nameof(value));
            if (apply is null) throw new ArgumentNullException(nameof(apply));

            var name   = "Bind(" + expression + ")";
            var equals = comparer ?? EqualityComparer<TValue>.Default;
            ComponentLifetime.For(component).Add(() =>
            {
                // Declared per run of the binder, so a restart on mount applies its first result again.
                var hasLast = false;
                var last    = default(TValue);
                new Watch(() =>
                {
                    var v = value();
                    if (hasLast && equals.Equals(last, v)) return;
                    hasLast = true;
                    last    = v;
                    Sig.Untrack(() => apply(component, v));
                }, name);
            });
            return component;
        }

        /// <summary>
        /// <see cref="Bind{TComponent, TValue}(TComponent, Func{TValue}, Action{TComponent, TValue}, string)"/>
        /// over a <see cref="State{T}"/>, <see cref="Computed{T}"/> or <see cref="AsyncState{T}"/>.
        /// </summary>
        public static TComponent Bind<TComponent, TValue>(this TComponent component, IReadable<TValue> source, Action<TComponent, TValue> apply,
            [CallerArgumentExpression("source")] string expression = null) where TComponent : IComponent
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            return component.Bind(() => source.Value, apply, null, expression);
        }

        /// <summary>
        /// Two-way binding: what the user enters is written to <paramref name="state"/>, and a change of
        /// <paramref name="state"/> is shown in the component. The component starts with the state's value.
        /// A value the component already shows is not written back to it, so typing keeps the caret where
        /// it is. Works with every input that implements <see cref="IBindableComponent{T}"/>
        /// (<see cref="TextBox"/>, <see cref="Toggle"/>, <see cref="CheckBox"/>, <see cref="Slider"/>, ...).
        /// </summary>
        public static TComponent Bind<TComponent, T>(this TComponent component, State<T> state,
            [CallerArgumentExpression("state")] string expression = null) where TComponent : IComponent, IBindableComponent<T>
        {
            if (component == null) throw new ArgumentNullException(nameof(component));
            if (state is null) throw new ArgumentNullException(nameof(state));

            var name       = "Bind(" + expression + ")";
            var comparer   = EqualityComparer<T>.Default;
            var observable = component.AsObservable();

            ComponentLifetime.For(component).Add(() =>
            {
                new Watch(() =>
                {
                    var v = state.Value;
                    Sig.Untrack(() =>
                    {
                        if (!comparer.Equals(observable.Value, v)) component.SetBoundValue(v);
                    });
                }, name);

                ObservableEvent.ValueChanged<T> fromComponent = v => state.Value = v;
                observable.ObserveFutureChanges(fromComponent);
                Sig.OnCleanup(() => observable.StopObserving(fromComponent));
            });
            return component;
        }

        /// <summary>
        /// Two-way binding for a list-shaped input (<see cref="IBindableListComponent{T}"/>, such as a
        /// multi-select <see cref="ChoiceGroup"/> or <see cref="TagsInput"/>). See
        /// <see cref="Bind{TComponent, T}(TComponent, State{T}, string)"/>.
        /// </summary>
        public static TComponent BindList<TComponent, T>(this TComponent component, State<IReadOnlyList<T>> state,
            [CallerArgumentExpression("state")] string expression = null) where TComponent : IComponent, IBindableListComponent<T>
        {
            if (component == null) throw new ArgumentNullException(nameof(component));
            if (state is null) throw new ArgumentNullException(nameof(state));

            var name       = "BindList(" + expression + ")";
            var observable = component.AsObservable();

            ComponentLifetime.For(component).Add(() =>
            {
                new Watch(() =>
                {
                    var v = state.Value;
                    Sig.Untrack(() =>
                    {
                        if (!SameItems(observable.Value, v)) component.SetBoundValues(v);
                    });
                }, name);

                // A copy: a component can report its own live list (ObservableList does), and writing the same
                // object again would compare equal to the state's value and notify nobody.
                ObservableEvent.ValueChanged<IReadOnlyList<T>> fromComponent = v => state.Value = v is null ? null : v.ToArray();
                observable.ObserveFutureChanges(fromComponent);
                Sig.OnCleanup(() => observable.StopObserving(fromComponent));
            });
            return component;
        }

        /// <summary>
        /// Keeps the component's bindings running while it is off the page, so it can be removed and added
        /// again and still show current values. The bindings then stop only with the owner they were created
        /// in (if any); a component kept alive outside any owner lives as long as the values it reads.
        /// </summary>
        public static TComponent KeepAlive<TComponent>(this TComponent component) where TComponent : IComponent
        {
            ComponentLifetime.For(component).SetMode(LifetimeMode.KeepAlive);
            return component;
        }

        /// <summary>
        /// Stops the component's bindings when it leaves the page and starts them again, from the current
        /// values, every time it is mounted again. Use it for a component that is removed and added back
        /// (a panel that is shown again, a view that is cached by the application).
        /// </summary>
        public static TComponent RestartOnMount<TComponent>(this TComponent component) where TComponent : IComponent
        {
            ComponentLifetime.For(component).SetMode(LifetimeMode.RestartOnMount);
            return component;
        }

        /// <summary>
        /// Runs <paramref name="body"/> as part of the component's reactive lifetime: what it creates
        /// (watches, computeds, async states, components with bindings) stops when the component stops, and
        /// <see cref="Transpose.Signals.Signals.OnCleanup"/> inside it registers on the component.
        /// </summary>
        public static TComponent Scoped<TComponent>(this TComponent component, Action<TComponent> body) where TComponent : IComponent
        {
            if (body is null) throw new ArgumentNullException(nameof(body));
            ComponentLifetime.For(component).Add(() => body(component));
            return component;
        }

        /// <summary>
        /// Keeps the items of a host that draws each item in an element of its own (<see cref="IItemsHost{T}"/>:
        /// <see cref="Conversation"/>, <see cref="ChatArea"/>, <see cref="ContextCards"/>, <see cref="SidebarNav"/>)
        /// in step with <paramref name="items"/>: <paramref name="render"/> runs once per key, and the host gets the
        /// current list on every change, keeping the items whose key stayed. What an item binds stops when its key
        /// leaves the list. Use it where <see cref="UI.ForEach{T, TKey}(Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, IComponent}, string)"/>
        /// would put every row into one element of the host.
        /// </summary>
        /// <example><code>conversation.ForEach(comments, c => c.Id, c => new ConversationComment(c.Author, c.Text))</code></example>
        public static THost ForEach<THost, TItem, T, TKey>(this THost host, Func<IReadOnlyList<T>> items, Func<T, TKey> key, Func<T, TItem> render,
            [CallerArgumentExpression("items")] string expression = null) where THost : IItemsHost<TItem>
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            if (items is null) throw new ArgumentNullException(nameof(items));
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (render is null) throw new ArgumentNullException(nameof(render));

            var name = "ForEach(" + expression + ")";

            Action fill = () =>
            {
                var rows = Sig.MapKeyed(items, key, render, name);
                new Watch(() =>
                {
                    var current = rows.Value;
                    Sig.Untrack(() => host.ReplaceItems(current));
                }, name + ".Replace");
            };

            // A component host stops with its element, like any binding on it; anything else (a sidebar nav)
            // stops with the owner it was bound in.
            if (host is IComponent component) ComponentLifetime.For(component).Add(fill);
            else ItemLifetime.For(host).Add(fill);

            return host;
        }

        /// <summary>
        /// <see cref="ForEach{THost, TItem, T, TKey}(THost, Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, TItem}, string)"/>
        /// over a <see cref="StateList{T}"/>.
        /// </summary>
        public static THost ForEach<THost, TItem, T, TKey>(this THost host, StateList<T> list, Func<T, TKey> key, Func<T, TItem> render,
            [CallerArgumentExpression("list")] string expression = null) where THost : IItemsHost<TItem>
        {
            if (list is null) throw new ArgumentNullException(nameof(list));
            return host.ForEach(() => list, key, render, expression);
        }

        /// <summary>
        /// <see cref="ForEach{THost, TItem, T, TKey}(THost, Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, TItem}, string)"/>
        /// over a reactive list value (a <see cref="State{T}"/>, <see cref="Computed{T}"/> or <see cref="AsyncState{T}"/>).
        /// </summary>
        public static THost ForEach<THost, TItem, T, TKey>(this THost host, IReadable<IReadOnlyList<T>> source, Func<T, TKey> key, Func<T, TItem> render,
            [CallerArgumentExpression("source")] string expression = null) where THost : IItemsHost<TItem>
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            return host.ForEach(() => source.Value, key, render, expression);
        }

        /// <summary>Whether the component has bindings that are running now. False when it has none, or
        /// after they stopped.</summary>
        public static bool HasRunningBindings(this IComponent component)
            => ComponentLifetime.Find(component)?.IsRunning ?? false;

        private static bool SameItems<T>(IReadOnlyList<T> a, IReadOnlyList<T> b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Count != b.Count) return false;
            var comparer = EqualityComparer<T>.Default;
            for (var i = 0; i < a.Count; i++)
                if (!comparer.Equals(a[i], b[i])) return false;
            return true;
        }
    }
}
