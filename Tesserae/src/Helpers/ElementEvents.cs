using System;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// The one place components attach their events. The listener is on the element itself, so it runs in the
    /// browser's own order: a child before its parent, and before a listener an application put on a container.
    ///
    /// <para>
    /// It is deliberately not a delegated listener on the document (as SolidJS does it). There, every handler
    /// runs after every listener added directly to an element on the way up, so an application that stops a
    /// click on a container (a row that must not be selected by its buttons) silences every component inside it.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.ElementEvents")]
    internal static class ElementEvents
    {
        internal static void On(Element element, string type, Action<Event> handler)
        {
            if (element is null) throw new ArgumentNullException(nameof(element));
            if (handler is null) throw new ArgumentNullException(nameof(handler));

            Transpose.Script.Write("{0}.addEventListener({1}, {2})", element, type, handler);
        }

        /// <summary>Removes <paramref name="handler"/>, which must be the delegate instance given to <see cref="On"/>.</summary>
        internal static void Off(Element element, string type, Action<Event> handler)
        {
            if (element is null || handler is null) return;

            Transpose.Script.Write("{0}.removeEventListener({1}, {2})", element, type, handler);
        }
    }
}
