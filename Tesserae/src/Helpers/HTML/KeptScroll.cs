using System;
using System.Collections.Generic;
using static Transpose.Core.dom;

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
        /// Scrolls the elements of the new content to where the old ones were. Call it with the new content's
        /// element <b>before</b> that element is added to <paramref name="container"/>.
        /// </summary>
        /// <remarks>
        /// An element can become scrollable only once it is mounted: <c>ScrollY()</c> sets its overflow from
        /// <see cref="DomObserver.WhenMounted"/>, and a position set before that does not hold. So this waits for
        /// the same moment. Registered before the element is added and after the content registered its own
        /// callbacks, it runs behind them in the one animation frame the observer fires them all in, which is
        /// still ahead of the frame being drawn: the content is never seen at the top first.
        /// </remarks>
        public void RestoreOnceMounted(HTMLElement container, HTMLElement content)
        {
            DomObserver.WhenMounted(content, () => Restore(container));
        }

        private void Restore(HTMLElement container)
        {
            foreach (var position in _positions)
            {
                var element = Find(container, position.Path);

                if (element == null || element.tagName != position.Tag) continue;

                element.scrollTop  = position.Top;
                element.scrollLeft = position.Left;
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

        private sealed class Position
        {
            public int[]  Path;
            public string Tag;
            public double Top;
            public double Left;
        }
    }
}
