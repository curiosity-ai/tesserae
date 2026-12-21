using System;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Marks an <see cref="OmniResult{T}"/> row that is too narrow to keep its title, its badge and its pages side by
    /// side with <c>tss-omniresult-narrow</c>, from the row's own width rather than the window's: a list in a side panel is
    /// as narrow as one on a phone. (A container query would do the same, but it makes the row's width independent of its
    /// content, which collapses a row in a content-sized box.) One observer is shared by every row.
    /// </summary>
    [Transpose.Name("tss.OmniResultWidth")]
    internal static class OmniResultWidth
    {
        private const double NarrowBelow = 480;

        private static readonly ResizeObserver Resizes = new ResizeObserver((entries, _) =>
        {
            foreach (var entry in entries)
            {
                var row = entry.target.As<HTMLElement>();

                // Let go of a row that left the page, so one thrown away is not kept alive; picked up again if it returns.
                if (!row.isConnected)
                {
                    Unwatch(row);
                    continue;
                }

                double width = row.offsetWidth;

                if (width > 0) row.UpdateClassIf(width < NarrowBelow, "tss-omniresult-narrow");
            }
        });

        public static void Watch(HTMLElement row) => Resizes.observe(row);

        private static void Unwatch(HTMLElement row)
        {
            Resizes.unobserve(row);
            DomObserver.WhenMounted(row, () => Resizes.observe(row));
        }
    }
}
