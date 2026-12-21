using Transpose;
using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Provides extension methods for configuring scrollbars on components.
    /// </summary>
    [Transpose.Name("tss.ScrollBar")]
    public static class ScrollBar
    {
        /// <summary>Enables automatic vertical scrolling.</summary>
        public static T Scroll<T>(this T component) where T : IComponent => SetOverflow(component, "auto", null);

        /// <summary>Enables automatic vertical scrolling and hides horizontal scrolling.</summary>
        public static T ScrollY<T>(this T component) where T : IComponent => SetOverflow(component, "auto", "hidden");

        /// <summary>Enables automatic horizontal scrolling and hides vertical scrolling.</summary>
        public static T ScrollX<T>(this T component) where T : IComponent => SetOverflow(component, "hidden", "auto");

        /// <summary>Enables automatic scrolling in both directions.</summary>
        public static T ScrollBoth<T>(this T component) where T : IComponent => SetOverflow(component, "auto", "auto");

        //Written on the rendered element straight away, not only once it is mounted: an element that is
        //reconciled into one already on screen (DeltaComponent, Defer(...).InPlace()) is never mounted
        //itself, and its attributes are what the one on screen is patched to - an overflow that only
        //arrived on mount was patched away, and the scroller lost its scroll position and its scrollbar.
        //A component placed in a SectionStack is wrapped by the time it mounts, so there the overflow
        //moves to the wrapper, which is the box that is sized.
        private static T SetOverflow<T>(T component, string overflowY, string overflowX) where T : IComponent
        {
            var element = component.Render();

            Apply(element, overflowY, overflowX);

            DomObserver.WhenMounted(element, () =>
            {
                var targetElement = Stack.GetItem(component);

                if (targetElement == element) return;

                Apply(targetElement, overflowY, overflowX);

                if (element.style.overflowY == overflowY) element.style.overflowY = "";
                if (overflowX is object && element.style.overflowX == overflowX) element.style.overflowX = "";
            });

            return component;
        }

        private static void Apply(HTMLElement element, string overflowY, string overflowX)
        {
            element.style.overflowY = overflowY;
            if (overflowX is object) element.style.overflowX = overflowX;
        }
    }
}