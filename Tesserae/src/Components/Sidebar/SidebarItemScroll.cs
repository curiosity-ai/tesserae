using System;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Brings the selected item of a sidebar into view. An item is often selected before its sidebar is on the page
    /// (a reload, a deep link), when there is nothing to scroll yet: that one is scrolled to once it is.
    /// </summary>
    internal static class SidebarItemScroll
    {
        public static void IntoView(ISidebarItem item, Func<bool> isSelected)
        {
            var rendered = item.CurrentRendered;

            if (rendered is null) return;

            if (rendered.IsMounted())
            {
                rendered.ScrollIntoView();
                return;
            }

            rendered.WhenMounted(() => window.requestAnimationFrame(_ =>
            {
                // Something else may have been selected in the meantime
                if (isSelected() && item.CurrentRendered is object && item.CurrentRendered.IsMounted()) item.CurrentRendered.ScrollIntoView();
            }));
        }
    }
}
