using System;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// The edge of a column header that changes the column's width: dragged with any pointer, or moved with the arrow
    /// keys as the divider of a <see cref="SplitView"/> is (Shift for bigger steps, Home for the narrowest); a double
    /// click or Enter fits the column to what it holds.
    /// </summary>
    [Transpose.Name("tss.ColumnResizer")]
    internal static class ColumnResizer
    {
        public  const int Narrowest = 48;
        private const int Step      = 16;
        private const int LargeStep = 64;

        public static void Hook(HTMLElement handle, Func<int> getWidth, Action<int> setWidth, Action fit, Action<int> onEnd)
        {
            var dragging = false;
            var changed  = false;
            var startX   = 0d;
            var start    = 0;

            handle.tabIndex = 0;
            handle.setAttribute("aria-orientation", "vertical");
            handle.setAttribute("aria-valuemin",    Narrowest.ToString());

            void Refresh() => handle.setAttribute("aria-valuenow", getWidth().ToString());

            void Change(int width)
            {
                setWidth(Math.Max(Narrowest, width));
                changed = true;
                Refresh();
            }

            void Report()
            {
                if (!changed) return;
                changed = false;
                onEnd(getWidth());
            }

            void Fit()
            {
                fit();
                changed = true;
                Refresh();
                Report();
            }

            handle.setAttribute("aria-valuenow", Narrowest.ToString());
            DomObserver.WhenMounted(handle, Refresh);
            handle.addEventListener("focus", _ => Refresh()); // Another column, or the window, may have changed it since

            handle.addEventListener("pointerdown", ev =>
            {
                var e = ev.As<PointerEvent>();
                if (e.button != 0) return;

                e.preventDefault(); // No text selection while dragging
                RowKeys.FocusInPlace(handle);
                handle.setPointerCapture(e.pointerId);
                handle.classList.add("tss-detailslist-resizing");

                dragging = true;
                startX   = e.clientX;
                start    = getWidth();
            });

            handle.addEventListener("pointermove", ev =>
            {
                if (!dragging) return;

                var width = start + (int)Math.Round(ev.As<PointerEvent>().clientX - startX);

                if (width != getWidth()) Change(width);
            });

            void EndDrag(Event _)
            {
                if (!dragging) return;

                dragging = false;
                handle.classList.remove("tss-detailslist-resizing");
                Report();
            }

            handle.addEventListener("pointerup",          EndDrag);
            handle.addEventListener("pointercancel",      EndDrag);
            handle.addEventListener("lostpointercapture", EndDrag);

            handle.addEventListener("dblclick", _ => Fit());
            handle.addEventListener("click",    e => e.stopPropagation()); // Letting go is not a click on the header, which sorts

            handle.addEventListener("keydown", ev =>
            {
                var e = ev.As<KeyboardEvent>();
                if (e.altKey || e.ctrlKey || e.metaKey) return;

                var step = e.shiftKey ? LargeStep : Step;

                switch (e.key)
                {
                    case "ArrowRight": Change(getWidth() + step); break;
                    case "ArrowLeft":  Change(getWidth() - step); break;
                    case "Home":       Change(Narrowest); break;
                    case "Enter":      Fit(); break;
                    default:           return;
                }

                UI.StopEvent(e);
            });

            // Once the keys rest, as a drag reports once when it is let go
            handle.addEventListener("keyup", _ => { if (!dragging) Report(); });
            handle.addEventListener("blur",  _ => { if (!dragging) Report(); });
        }
    }
}
