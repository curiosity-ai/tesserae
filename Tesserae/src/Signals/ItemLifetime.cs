using System;
using Transpose.Signals;
using Sig = Transpose.Signals.Signals;

namespace Tesserae.Signals
{
    /// <summary>
    /// The reactive lifetime of something that is not an <see cref="IComponent"/>, such as a sidebar item, which
    /// the sidebar draws twice (open and closed) and draws again when it opens or closes, so no one element
    /// says when it is gone. Its bindings belong to the owner that was current at the first binding (a page in a
    /// <c>Switch</c> or <c>Lazy</c>, a <c>ForEach</c> row) and stop when that owner is disposed. With no owner
    /// they run as long as the item does, like a root. Taking an item out of the sidebar does not stop them: an
    /// application puts the same items back (the gallery swaps its rail and page contents on a layout change).
    /// </summary>
    internal sealed class ItemLifetime
    {
        private readonly Scope _scope;
        private bool           _warned;

        private ItemLifetime(string name)
        {
            _scope = new Scope(name);
        }

        internal static ItemLifetime For(object item)
        {
            if (item is null) throw new ArgumentNullException(nameof(item));

            var existing = Find(item);
            if (existing != null) return existing;

            var created = new ItemLifetime(item.GetType().Name);
            Transpose.Script.Write("Object.defineProperty({0}, '__tssItemSignals', { value: {1}, enumerable: false, configurable: true })", item, created);
            return created;
        }

        internal static ItemLifetime Find(object item)
            => item is null ? null : Transpose.Script.Write<ItemLifetime>("{0}.__tssItemSignals || null", item);

        internal bool IsRunning => !_scope.IsDisposed;

        internal void Add(Action binder)
        {
            if (_scope.IsDisposed)
            {
                if (!_warned)
                {
                    _warned = true;
                    Sig.Warn("A binding was added to " + _scope.Name + " after its owner was disposed. It does not run.");
                }
                return;
            }

            _scope.Run(binder);
        }
    }
}
