using System;
using static Transpose.Core.dom;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// The keyboard side of a split view's divider, shared by <see cref="SplitView"/> and <see cref="HorizontalSplitView"/>: a
    /// named separator with a value, moved by the arrow keys along its axis (Shift for bigger steps) and to its limits by
    /// Home and End, as the splitters of a <see cref="DockPanel"/> are.
    /// </summary>
    [Transpose.Name("tss.SplitterKeys")]
    internal static class SplitterKeys
    {
        private const int Step      = 16;
        private const int LargeStep = 64;
        private const int Edge      = 16; //What dragging leaves of either pane

        public static void Hook(HTMLElement splitter, HTMLElement container, bool stacked, Func<bool> paneIsAfter, HTMLElement before, HTMLElement after, Action<int> onResizeEnd)
        {
            var moved = false;

            splitter.setAttribute("role",             "separator");
            splitter.setAttribute("aria-label",       "Resize".t());
            splitter.setAttribute("aria-orientation", stacked ? "horizontal" : "vertical");
            splitter.setAttribute("aria-valuemin",    "0");
            splitter.setAttribute("aria-valuemax",    "100");
            splitter.setAttribute("aria-valuenow",    "50");

            double Extent(HTMLElement element)
            {
                var rect = element.getBoundingClientRect().As<DOMRect>();
                return stacked ? rect.height : rect.width;
            }

            HTMLElement Pane() => paneIsAfter() ? after : before;

            void Refresh()
            {
                var total = Extent(container);
                if (total > 0) splitter.setAttribute("aria-valuenow", Math.Round(100 * Extent(Pane()) / total).ToString());
            }

            DomObserver.WhenMounted(splitter, Refresh);

            // A drag, or the application, may have moved it since
            splitter.addEventListener("focus", _ => Refresh());

            splitter.addEventListener("keydown", ev =>
            {
                var e = ev.As<KeyboardEvent>();
                if (e.altKey || e.ctrlKey || e.metaKey) return;

                var pane    = Pane();
                var size    = Extent(pane);
                var most    = Extent(container) - Edge;
                var step    = e.shiftKey ? LargeStep : Step;
                var forward = e.key == (stacked ? "ArrowDown" : "ArrowRight");
                var back    = e.key == (stacked ? "ArrowUp" : "ArrowLeft");

                if (e.key == "Home") size = Edge;
                else if (e.key == "End") size = most;
                else if (forward || back) size += forward == paneIsAfter() ? -step : step; //The divider follows the arrow, whichever pane is measured
                else return;

                UI.StopEvent(e);

                var pixels = Math.Min(most, Math.Max(Edge, size)) + "px";

                if (stacked) pane.style.height = pixels;
                else pane.style.width          = pixels;

                pane.style.flexGrow   = "0";
                pane.style.flexShrink = "1";

                moved = true;
                Refresh();
            });

            void Report()
            {
                if (!moved) return;
                moved = false;
                onResizeEnd((int)Math.Round(Extent(Pane())));
            }

            // Once the keys rest, as a drag reports once when it is let go
            splitter.addEventListener("keyup", _ => Report());
            splitter.addEventListener("blur",  _ => Report());
        }
    }
}
