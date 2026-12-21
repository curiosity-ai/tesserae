using System;
using System.Runtime.CompilerServices;
using Transpose.Signals;
using Sig = Transpose.Signals.Signals;

namespace Tesserae.Signals
{
    /// <summary>
    /// Bindings for sidebar items (<see cref="SidebarButton"/>, <see cref="SidebarNav"/>,
    /// <see cref="SidebarSectionHeader"/>, any <see cref="ISidebarItem"/>), which are not components: the sidebar
    /// draws each one twice (open and closed) and again when it opens or closes. A binding on an item belongs to
    /// the owner current when it is made (a page built in a <c>Switch</c> or <c>Lazy</c>, a <c>ForEach</c> row)
    /// and stops when that owner is disposed, as an effect does in SolidJS. With no owner it runs as long as the
    /// item does. Taking an item out of the sidebar does not stop it, so the same item can be put back.
    /// </summary>
    [Transpose.Name("tss.SigItemX")]
    public static class SidebarItemSignalExtensions
    {
        /// <summary>
        /// Runs <paramref name="apply"/> now and every time a reactive value read by <paramref name="value"/>
        /// changes. Only <paramref name="value"/> is tracked.
        /// </summary>
        /// <example><code>button.Bind(() => unread.Value, (b, n) => b.SetText(n == 0 ? "Inbox" : $"Inbox ({n})"));</code></example>
        public static TItem Bind<TItem, TValue>(this TItem item, Func<TValue> value, Action<TItem, TValue> apply,
            [CallerArgumentExpression("value")] string expression = null) where TItem : ISidebarItem
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (value is null) throw new ArgumentNullException(nameof(value));
            if (apply is null) throw new ArgumentNullException(nameof(apply));

            var name = "Bind(" + expression + ")";
            ItemLifetime.For(item).Add(() =>
            {
                new Watch(() =>
                {
                    var v = value();
                    Sig.Untrack(() => apply(item, v));
                }, name);
            });
            return item;
        }

        /// <summary><see cref="Bind{TItem, TValue}(TItem, Func{TValue}, Action{TItem, TValue}, string)"/> over a reactive value.</summary>
        public static TItem Bind<TItem, TValue>(this TItem item, IReadable<TValue> source, Action<TItem, TValue> apply,
            [CallerArgumentExpression("source")] string expression = null) where TItem : ISidebarItem
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            return item.Bind(() => source.Value, apply, expression);
        }

        // ConversationList is both a component and a sidebar item. These overloads take it by its own type, which
        // C# prefers over either generic one, and bind it as the component it is.

        /// <summary>Binds a <see cref="ConversationList"/> as a component (see <see cref="SignalExtensions"/>).</summary>
        public static ConversationList Bind<TValue>(this ConversationList list, Func<TValue> value, Action<ConversationList, TValue> apply,
            [CallerArgumentExpression("value")] string expression = null)
            => SignalExtensions.Bind(list, value, apply, expression);

        /// <summary>Binds a <see cref="ConversationList"/> as a component (see <see cref="SignalExtensions"/>).</summary>
        public static ConversationList Bind<TValue>(this ConversationList list, IReadable<TValue> source, Action<ConversationList, TValue> apply,
            [CallerArgumentExpression("source")] string expression = null)
            => SignalExtensions.Bind(list, source, apply, expression);
    }
}
