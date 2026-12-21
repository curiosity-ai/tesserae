using System;
using System.Collections.Generic;
using Transpose;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Lets the keyboard scroll a region that holds nothing to focus: while such an element overflows it is a Tab stop of its
    /// own, and it stops being one when it fits or gets a control the focus can land on. The <c>Scroll</c> helpers
    /// (<see cref="ScrollBar"/>) watch what they are called on, so a list or a stack in an application gets it without asking;
    /// a component whose stylesheet makes it scroll calls <see cref="Watch"/> on that element.
    /// </summary>
    /// <remarks>
    /// No scroll listener: whether an element is a stop depends on its size and its content, so one resize observer and one
    /// mutation observer cover every scroller on the page, and the work is done once per frame however much changed in it.
    /// </remarks>
    [Transpose.Name("tss.ScrollTabStop")]
    internal static class ScrollTabStop
    {
        /// <summary>Marks an element that is a Tab stop because of this helper. The focus ring is drawn from it (tss.stack.css).</summary>
        internal const string ATTRIBUTE = "data-tss-scroll-stop";

        private const string WATCHED      = "tssScrollWatched";
        private const string CHILD        = "tssScrollChild";
        private const string FOCUSABLE    = "a[href], button, input, select, textarea, summary, iframe, audio[controls], video[controls], [contenteditable], [tabindex]";

        // Less than a line hidden is a rounding or the room kept for a focus ring, not content somebody has to scroll to.
        private const double MIN_OVERFLOW = 13;

        // Content also grows without a node being added (an image or a font loading). Every child is observed where there are a
        // few; in a long list the first and the last stand for the rows, which arrive and leave through the mutation observer.
        private const int MAX_CHILDREN_OBSERVED = 8;

        private const int SETTLE_MS = 600;

        private static readonly List<HTMLElement> Queue = new List<HTMLElement>();

        private static bool             _queued;
        private static ResizeObserver   _resizes;
        private static MutationObserver _mutations;

        /// <summary>Keeps <paramref name="scroller"/> reachable by keyboard from now on. Safe to call more than once.</summary>
        internal static void Watch(HTMLElement scroller)
        {
            if (scroller is null || scroller[WATCHED].As<bool>()) return;

            scroller[WATCHED] = true;

            if (_resizes is null)
            {
                _resizes   = new ResizeObserver((entries, _) => { foreach (var entry in entries) Resized(entry.target.As<HTMLElement>()); });
                _mutations = new MutationObserver((records, _) => { foreach (var record in records) Enqueue(WatchedAround(record.target.As<HTMLElement>())); });
            }

            _resizes.observe(scroller);

            // Attributes are left out: a list moving its roving tabindex would report every arrow press.
            _mutations.observe(scroller, new MutationObserverInit { childList = true, subtree = true });
        }

        /// <summary>
        /// Looks again at a watched element after a change that neither resizes it nor adds or removes an element, such as part
        /// of it turning <c>inert</c>.
        /// </summary>
        internal static void Refresh(HTMLElement scroller)
        {
            if (scroller[WATCHED].As<bool>()) Enqueue(scroller);
        }

        private static void Resized(HTMLElement target)
        {
            var parent    = target.parentElement;
            var isWatched = target[WATCHED].As<bool>();
            var isChild   = target[CHILD].As<bool>() && parent is object && parent[WATCHED].As<bool>();

            // Let go of what left the page, so that the observer does not hold on to it.
            if (!target.isConnected || (!isWatched && !isChild))
            {
                _resizes.unobserve(target);
                target[CHILD] = false;

                if (isWatched) DomObserver.WhenMounted(target, () => _resizes.observe(target));
                return;
            }

            if (isWatched) Enqueue(target);
            if (isChild)   Enqueue(parent);
        }

        private static HTMLElement WatchedAround(HTMLElement element)
        {
            while (element is object && !element[WATCHED].As<bool>()) element = element.parentElement;

            return element;
        }

        private static void Enqueue(HTMLElement scroller)
        {
            if (scroller is null || Queue.Contains(scroller)) return;

            Queue.Add(scroller);

            if (_queued) return;

            _queued = true;

            window.requestAnimationFrame(_ =>
            {
                var scrollers = Queue.ToArray();

                Queue.Clear();
                _queued = false;

                foreach (var one in scrollers) Update(one);
            });
        }

        private static void Update(HTMLElement scroller)
        {
            if (!scroller.isConnected) return;

            ObserveChildren(scroller);

            var isStop = scroller.hasAttribute(ATTRIBUTE);

            // A tabindex somebody else put there is theirs.
            if (!isStop && scroller.hasAttribute("tabindex")) return;

            var needed = !HoldsFocusable(scroller) && Overflows(scroller);

            if (needed == isStop) return;

            if (needed)
            {
                scroller.setAttribute(ATTRIBUTE, "");
                scroller.tabIndex = 0;

                // Rows sliding in as they mount overflow until they arrive, and nothing reports that they did.
                window.setTimeout(_ => Enqueue(scroller), SETTLE_MS);
            }
            else
            {
                // Taking it from the element that has the focus would drop the focus to the page.
                if (document.activeElement == scroller) return;

                scroller.removeAttribute(ATTRIBUTE);
                scroller.removeAttribute("tabindex");
            }

            // A scroller around this one has something to focus now, or no longer has.
            Enqueue(WatchedAround(scroller.parentElement));
        }

        private static void ObserveChildren(HTMLElement scroller)
        {
            if (scroller.childElementCount > MAX_CHILDREN_OBSERVED)
            {
                ObserveChild(scroller.firstElementChild.As<HTMLElement>());
                ObserveChild(scroller.lastElementChild.As<HTMLElement>());
                return;
            }

            foreach (var child in scroller.children) ObserveChild(child.As<HTMLElement>());
        }

        // Observing an element again reports it again, so each one once.
        private static void ObserveChild(HTMLElement child)
        {
            if (child[CHILD].As<bool>()) return;

            child[CHILD] = true;
            if (!child[WATCHED].As<bool>()) _resizes.observe(child);
        }

        private static bool HoldsFocusable(HTMLElement scroller)
        {
            var candidates = scroller.querySelectorAll(FOCUSABLE);

            for (uint i = 0; i < candidates.length; i++)
            {
                var element = candidates[i].As<HTMLElement>();

                if (element.tabIndex < 0 || element.hasAttribute("disabled") || element.closest("[inert]") is object) continue;
                if (element.getClientRects().As<DOMRectList>().length == 0) continue;
                if (window.getComputedStyle(element).visibility == "hidden") continue;

                return true;
            }

            return false;
        }

        private static bool Overflows(HTMLElement scroller)
        {
            var down   = scroller.scrollHeight - scroller.clientHeight > MIN_OVERFLOW;
            var across = scroller.scrollWidth  - scroller.clientWidth  > MIN_OVERFLOW;

            if (!down && !across) return false;

            var style = window.getComputedStyle(scroller);

            return (down && Scrolls(style.overflowY)) || (across && Scrolls(style.overflowX));
        }

        private static bool Scrolls(string overflow) => overflow == "auto" || overflow == "scroll";
    }
}
