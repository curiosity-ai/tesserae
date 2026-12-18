using System;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Event delegation, the way SolidJS does it: one listener per event type on the document, and the
    /// handlers stored on the elements. A page with hundreds of clickable components has one click
    /// listener instead of hundreds, and an element that leaves the page takes its handlers with it.
    ///
    /// <para>
    /// The document listener walks the event's path (<c>composedPath()</c>, fixed when the event was
    /// dispatched) from the target up to the document and runs the handlers it finds, child first, the way
    /// the event bubbles. A handler that removes an element from the page does not cut the walk short. <c>event.currentTarget</c> is the element whose handler
    /// runs. <c>stopPropagation()</c> stops the walk and keeps the event from the other document listeners, as
    /// it did before the event reached the document; <c>stopImmediatePropagation()</c> also stops the other
    /// handlers of the same element. A disabled element is skipped.
    /// </para>
    ///
    /// <para>
    /// What changes against a listener on the element: a delegated handler runs when the event reaches the
    /// document, so after every listener added directly to an element on the way, also a parent's. A
    /// direct listener on a parent that should not see an event a child stopped must be delegated too.
    /// And an event that does not reach the document (dispatched without <c>bubbles: true</c>, or on an
    /// element that is not on the page) runs no delegated handler.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.DelegatedEvents")]
    internal static class DelegatedEvents
    {
        /// <summary>The event types <see cref="On"/> accepts: the ones that bubble and that components listen to.</summary>
        internal static readonly string[] Types =
        {
            "click", "dblclick", "mousedown", "mouseup", "pointerdown", "pointerup", "mouseover", "mouseout", "contextmenu",
            "focusin", "focusout", "change", "input", "keydown", "keyup", "keypress", "paste"
        };

        private static readonly Action<Event> _dispatch = Dispatch;

        /// <summary>
        /// Runs <paramref name="handler"/> when an event of <paramref name="type"/> reaches the document from
        /// <paramref name="element"/> or one of its descendants. <paramref name="type"/> must be one of
        /// <see cref="Types"/>.
        /// </summary>
        internal static void On(Element element, string type, Action<Event> handler)
        {
            if (element is null) throw new ArgumentNullException(nameof(element));
            if (handler is null) throw new ArgumentNullException(nameof(handler));
            if (Array.IndexOf(Types, type) < 0) throw new ArgumentException("Event type '" + type + "' is not delegated.", nameof(type));

            // Every type is registered the first time any handler is added, so the delegation listener comes
            // before the document listeners that popups add while they are open (Escape to close): a handler
            // that stops an event still keeps it from those.
            Transpose.Script.Write(@"(function (el, type, h, dispatch, types) {
                var key = '$$tss' + type;
                var list = el[key];
                if (!list) { list = []; Object.defineProperty(el, key, { value: list, enumerable: false, configurable: true }); }
                list.push(h);
                var doc = el.ownerDocument || document;
                if (!doc.$$tssDelegated) {
                    Object.defineProperty(doc, '$$tssDelegated', { value: true, enumerable: false, configurable: true });
                    for (var i = 0; i < types.length; i++) doc.addEventListener(types[i], dispatch);
                }
            })({0}, {1}, {2}, {3}, {4})", element, type, handler, _dispatch, Types);
        }

        /// <summary>
        /// Removes <paramref name="handler"/> (the same delegate instance given to <see cref="On"/>) from
        /// <paramref name="element"/>, like <c>removeEventListener</c>. Removing a handler that is not there does
        /// nothing. A handler removed while an event is being handled still runs for that event if it was
        /// reached before, and does not run if it was not.
        /// </summary>
        internal static void Off(Element element, string type, Action<Event> handler)
        {
            if (element is null || handler is null) return;
            Transpose.Script.Write(@"(function (el, type, h) {
                var list = el['$$tss' + type];
                if (!list) return;
                var i = list.indexOf(h);
                if (i >= 0) list.splice(i, 1);
            })({0}, {1}, {2})", element, type, handler);
        }

        /// <summary>
        /// Whether <paramref name="e"/> started on <paramref name="element"/> itself rather than on a descendant.
        /// A delegated <c>focusin</c> / <c>focusout</c> checked with this is the element's own <c>focus</c> /
        /// <c>blur</c>: those do not bubble, so they cannot be delegated as they are.
        /// </summary>
        internal static bool StartedOn(Event e, Element element)
            => Transpose.Script.Write<bool>("(function (e, el) { var p = typeof e.composedPath === 'function' ? e.composedPath() : null; return ((p && p.length ? p[0] : null) || e.target) === el; })({0}, {1})", e, element);

        private static void Dispatch(Event e)
        {
            Transpose.Script.Write(@"(function (e) {
                var key = '$$tss' + e.type;
                var path = typeof e.composedPath === 'function' ? e.composedPath() : null;
                // The path the event took when it was dispatched. It does not change when a handler removes
                // an element from the page, so the ancestors of a removed element still get the event, as
                // they do with native bubbling. Without composedPath, parentNode is the fallback.
                var at = 0;
                var node = (path && path.length ? path[0] : null) || e.target;
                var immediate = false;
                var stopImmediate = e.stopImmediatePropagation;
                e.stopImmediatePropagation = function () { immediate = true; stopImmediate.call(e); };
                Object.defineProperty(e, 'currentTarget', { configurable: true, get: function () { return node || e.target.ownerDocument || document; } });
                try {
                    while (node) {
                        var list = node[key];
                        if (list && !node.disabled) {
                            // A copy: a handler may add or remove handlers (Off) while the event runs.
                            var run = list.slice();
                            for (var i = 0; i < run.length; i++) {
                                // A handler removed by an earlier one in this event does not run.
                                if (list.indexOf(run[i]) < 0) continue;
                                // As with listeners on the element, one that throws is reported and the rest still run.
                                try { run[i](e); }
                                catch (err) { if (typeof reportError === 'function') reportError(err); else setTimeout(function () { throw err; }); }
                                if (immediate) break;
                            }
                            // A handler that stopped the event stopped it before the document, as it did when
                            // it listened on its element: the other document listeners must not see it either.
                            if (e.cancelBubble) { if (!immediate) stopImmediate.call(e); break; }
                        }
                        node = path && path.length ? (++at < path.length ? path[at] : null) : (node.parentNode || node.host || null);
                    }
                } finally {
                    node = null;
                }
            })({0})", e);
        }
    }
}
