using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The scroll positions inside a piece of content, taken before the content is replaced and put back on the
    /// content that replaces it. A component that rebuilds its content on a change uses it so the user stays where
    /// they were.
    /// </summary>
    /// <remarks>
    /// The new content is made of new elements, so each remembered position is found again by where its element
    /// sat: the chain of child indexes from the container down. It is put back only when the element found there
    /// has the same tag. Content that changed shape gets no position at all rather than one on the wrong element.
    /// </remarks>
    [Transpose.Name("tss.KeptScroll")]
    internal sealed class KeptScroll
    {
        private readonly List<Position> _positions;
        private          List<Restored> _restored;

        private KeptScroll(List<Position> positions) => _positions = positions;

        /// <summary>
        /// Remembers every scrolled element inside <paramref name="container"/>, or returns null when nothing in
        /// it is scrolled, which is the ordinary case and costs the caller nothing afterwards.
        /// </summary>
        public static KeptScroll Capture(HTMLElement container)
        {
            List<Position> positions = null;

            var all = container.querySelectorAll("*");

            for (uint i = 0; i < all.length; i++)
            {
                var element = all[i].As<HTMLElement>();

                if (element.scrollTop == 0 && element.scrollLeft == 0) continue;

                if (positions == null) positions = new List<Position>();

                positions.Add(new Position
                {
                    Path = PathFrom(container, element),
                    Tag  = element.tagName,
                    Top  = element.scrollTop,
                    Left = element.scrollLeft,
                });
            }

            return positions == null ? null : new KeptScroll(positions);
        }

        /// <summary>
        /// Scrolls the elements of the new content in <paramref name="container"/> to where the old ones were.
        /// Call it once the new content is mounted.
        /// </summary>
        /// <remarks>
        /// An element can become scrollable only once it is mounted: <c>ScrollY()</c> sets its overflow from
        /// <see cref="DomObserver.WhenMounted"/>, and a position set before that does not hold. The caller runs
        /// this from a callback registered on the new content before it was added, which runs behind the
        /// content's own callbacks in the one animation frame the observer fires them all in, still ahead of the
        /// frame being drawn: the content is never seen at the top first.
        /// </remarks>
        public void Restore(HTMLElement container)
        {
            _restored = new List<Restored>();

            foreach (var position in _positions)
            {
                var element = Find(container, position.Path);

                if (element == null || element.tagName != position.Tag) continue;

                element.scrollTop  = position.Top;
                element.scrollLeft = position.Left;

                _restored.Add(new Restored { Element = element, Top = position.Top });
            }
        }

        /// <summary>
        /// Keeps every restored element that is too short for its position as tall as it needs to be, with an
        /// empty element at its end, and at the position, until <see cref="ReleaseHeight"/>. For content that is
        /// still loading parts of itself: the element shows what it showed before instead of stopping at its end.
        /// </summary>
        /// <remarks>
        /// An element and not padding: padding taller than the scroller's own height makes the scroller grow
        /// instead of its content. It goes after every child, so the paths the positions were found by do not
        /// change, and the content that is still loading grows in front of it.
        /// The rest of the content can still change size while it waits (a loading message is replaced by
        /// something smaller, say), so the empty element is sized again on every change of size, before the frame
        /// is drawn. Once the user has scrolled the element somewhere else, it is left where they put it.
        /// </remarks>
        public void HoldHeight()
        {
            if (_restored == null) return;

            foreach (var restored in _restored)
            {
                var element = restored.Element;

                if (restored.Top - element.scrollTop < 1) continue;

                var spacer = DIV();

                spacer.setAttribute("aria-hidden", "true");
                spacer.style.height        = "0px";
                spacer.style.flex          = "none";
                spacer.style.gridColumn    = "1 / -1";
                spacer.style.visibility    = "hidden";
                spacer.style.pointerEvents = "none";

                element.appendChild(spacer);

                restored.Spacer = spacer;
                Fit(restored);

                var observer = new ResizeObserver((entries, obs) => Fit(restored));

                observer.observe(element);

                for (var child = element.firstElementChild; child != null; child = child.nextElementSibling)
                {
                    if (child != spacer) observer.observe(child);
                }

                restored.Observer = observer;
            }
        }

        // Sizes the empty element so the element can scroll exactly to the position, and scrolls it there.
        private static void Fit(Restored restored)
        {
            var element = restored.Element;
            var spacer  = restored.Spacer;

            if (spacer == null || restored.LeftByUser) return;

            //Anywhere but the position, or the end the content was cut short at, was put there by the user.
            var end = element.scrollHeight - element.clientHeight;

            if (Math.Abs(element.scrollTop - restored.Top) >= 1 && Math.Abs(element.scrollTop - end) >= 1)
            {
                restored.LeftByUser = true;
                return;
            }

            //scrollHeight is never less than clientHeight, so a first guess can come out short: measured twice.
            for (var i = 0; i < 2; i++)
            {
                var missing = restored.Top + element.clientHeight - element.scrollHeight;
                var height  = Math.Max(0, spacer.offsetHeight + missing);

                spacer.style.height = height + "px";
            }

            element.scrollTop = restored.Top;
        }

        /// <summary>
        /// Takes away the empty elements <see cref="HoldHeight"/> added. Where the content has grown into their
        /// place, the position stays; where it has not, the browser moves it back to the end of the content.
        /// </summary>
        public void ReleaseHeight()
        {
            if (_restored == null) return;

            foreach (var restored in _restored)
            {
                if (restored.Spacer == null) continue;

                restored.Observer.disconnect();
                restored.Spacer.remove();

                restored.Observer = null;
                restored.Spacer   = null;
            }
        }

        // The index of the element among its parent's children, for each step from the container down.
        private static int[] PathFrom(HTMLElement container, HTMLElement element)
        {
            var path = new List<int>();

            for (var current = element; current != null && current != container; current = current.parentElement)
            {
                var index = 0;

                for (var sibling = current.previousElementSibling; sibling != null; sibling = sibling.previousElementSibling) index++;

                path.Add(index);
            }

            path.Reverse();

            return path.ToArray();
        }

        private static HTMLElement Find(HTMLElement container, int[] path)
        {
            var current = container;

            foreach (var index in path)
            {
                if (index >= current.children.length) return null;

                current = current.children[(uint)index].As<HTMLElement>();
            }

            return current;
        }

        private sealed class Restored
        {
            public HTMLElement    Element;
            public double         Top;
            public HTMLElement    Spacer;
            public ResizeObserver Observer;
            public bool           LeftByUser;
        }

        private sealed class Position
        {
            public int[]  Path;
            public string Tag;
            public double Top;
            public double Left;
        }
    }
}
