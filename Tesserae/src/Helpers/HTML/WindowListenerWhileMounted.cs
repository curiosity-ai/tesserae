using System;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// A listener on <c>window</c> that is there only while at least one of the given elements is on the page.
    /// A window listener holds whatever its handler captures, so one added for a component and never removed
    /// keeps the component, and the page around it, alive after it is gone. Used for keyboard shortcuts.
    /// </summary>
    internal sealed class WindowListenerWhileMounted
    {
        private readonly string               _type;
        private readonly Action<Event>        _handler;
        private readonly Func<HTMLElement>[]  _elements;
        private          bool                 _listening;
        private          bool                 _disposed;

        /// <param name="element">The element, read each time, since a component can replace it.</param>
        /// <param name="other">A second form of the component (a sidebar button's closed rail), or null.</param>
        public WindowListenerWhileMounted(string type, Action<Event> handler, Func<HTMLElement> element, Func<HTMLElement> other = null)
        {
            _type     = type;
            _handler  = handler;
            //Not params: the compiler passes a single lambda to a params delegate array unwrapped.
            _elements = other is null ? new[] { element } : new[] { element, other };
            foreach (var e in _elements) Watch(e());
        }

        private void Watch(HTMLElement element)
        {
            if (element is null) return;

            DomObserver.WhenMounted(element, () =>
            {
                if (_disposed) return;
                Update();
                DomObserver.WhenRemoved(element, () =>
                {
                    if (_disposed) return;
                    Update();
                    Watch(element);
                });
            });
        }

        private void Update()
        {
            var listen = false;
            foreach (var element in _elements)
            {
                var e = element();
                if (e is object && e.IsMounted()) { listen = true; break; }
            }

            if (listen == _listening) return;
            _listening = listen;
            if (listen) window.addEventListener(_type, _handler);
            else window.removeEventListener(_type, _handler);
        }

        /// <summary>Removes the listener and stops watching the elements.</summary>
        public void Dispose()
        {
            _disposed = true;
            if (_listening) window.removeEventListener(_type, _handler);
            _listening = false;
        }
    }
}
