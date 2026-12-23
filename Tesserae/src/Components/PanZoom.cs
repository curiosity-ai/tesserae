using System;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A window onto any component larger than it: drag to pan, pinch or Ctrl and the wheel to zoom, double-click or 0 to fit.
    /// It starts fitted and stays fitted as the content or the window changes size, until the reader moves it. Buttons and
    /// links in the content work as usual. <see cref="Diagram"/>, <see cref="BoxMap"/> and <see cref="NodeView"/> pan and zoom by themselves.
    /// </summary>
    [Transpose.Name("tss.PanZoom")]
    public sealed class PanZoom : ComponentBase<PanZoom, HTMLElement>
    {
        private const double STEP      = 1.4;
        private const double PAN_STEP  = 60;
        private const double THRESHOLD = 4;

        private readonly HTMLElement _plane;
        private          HTMLElement _controls;
        private          double      _x;
        private          double      _y;
        private          double      _zoom    = 1;
        private          double      _minimum = 0.1;
        private          double      _maximum = 4;
        private          double      _padding = 16;
        private          bool        _wheelNeedsCtrl = true;
        private          bool        _moved;
        private          Action<double> _onZoomed;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public PanZoom(IComponent content)
        {
            _plane       = Div(Att("tss-panzoom-plane"), content.Render());
            InnerElement = Div(Att("tss-panzoom", role: "group"), _plane);
            InnerElement.tabIndex = 0;
            InnerElement.setAttribute("aria-label", "Pan and zoom".t());

            HookPointers();
            InnerElement.addEventListener("keydown", e => OnKeyDown(e.As<KeyboardEvent>()));

            // The browser scrolls a clipped box to show what gets the focus inside it. That is panning too.
            InnerElement.addEventListener("scroll", _ =>
            {
                var left = InnerElement.scrollLeft;
                var top  = InnerElement.scrollTop;
                if (left == 0 && top == 0) return;

                InnerElement.scrollLeft = 0;
                InnerElement.scrollTop  = 0;
                PanBy(-left, -top);
            });

            var resizeObserver = new ResizeObserver((entries, obs) => { if (!_moved) Fit(); });
            DomObserver.WhenMounted(InnerElement, () =>
            {
                resizeObserver.observe(InnerElement);
                resizeObserver.observe(_plane);
                DomObserver.WhenRemoved(InnerElement, () =>
                {
                    resizeObserver.unobserve(InnerElement);
                    resizeObserver.unobserve(_plane);
                });
            });

            Controls();
        }

        /// <summary>The current zoom: 1 is the content's own size.</summary>
        public double Zoom => _zoom;

        /// <summary>Replaces the content, and fits it unless the reader has moved the view.</summary>
        public PanZoom Content(IComponent content)
        {
            ClearChildren(_plane);
            _plane.appendChild(content.Render());
            if (!_moved) Fit();
            return this;
        }

        /// <summary>Sets how far out and in the view goes. Defaults to 0.1 and 4.</summary>
        public PanZoom ZoomLimits(double minimum, double maximum)
        {
            _minimum = Math.Max(0.01, minimum);
            _maximum = Math.Max(_minimum, maximum);
            SetZoom(_zoom);
            return this;
        }

        /// <summary>Sets the room left around fitted content, in pixels. Defaults to 16.</summary>
        public PanZoom FitPadding(int pixels)
        {
            _padding = Math.Max(0, pixels);
            if (!_moved) Fit();
            return this;
        }

        /// <summary>
        /// Lets the wheel zoom without Ctrl. For a view that fills its page: in a page that scrolls it would hold the page back.
        /// </summary>
        public PanZoom WheelZoom(bool enabled = true)
        {
            _wheelNeedsCtrl = !enabled;
            return this;
        }

        /// <summary>Shows or hides the zoom buttons in the corner. Shown by default.</summary>
        public PanZoom Controls(bool show = true)
        {
            if (show && _controls is null)
            {
                _controls = Div(Att("tss-diagram-controls tss-panzoom-controls"),
                    Button().SetIcon(UIcons.Plus).NoBorder().NoBackground().Tooltip("Zoom in".t()).OnClick(() => ZoomBy(STEP)).Render(),
                    Button().SetIcon(UIcons.Minus).NoBorder().NoBackground().Tooltip("Zoom out".t()).OnClick(() => ZoomBy(1 / STEP)).Render(),
                    Button().SetIcon(UIcons.Expand).NoBorder().NoBackground().Tooltip("Fit to view".t()).OnClick(() => FitToView()).Render());
                InnerElement.appendChild(_controls);
            }
            else if (!show && _controls is object)
            {
                _controls.remove();
                _controls = null;
            }

            return this;
        }

        /// <summary>Calls <paramref name="onZoomed"/> with the zoom whenever it changes.</summary>
        public PanZoom OnZoomed(Action<double> onZoomed)
        {
            _onZoomed = onZoomed;
            return this;
        }

        /// <summary>Shows all of the content, no larger than its own size, and goes back to following its size.</summary>
        public PanZoom FitToView()
        {
            _moved = false;
            Fit();
            return this;
        }

        /// <summary>Multiplies the zoom, around the middle of the view.</summary>
        public PanZoom ZoomBy(double factor)
        {
            ZoomAround(InnerElement.clientWidth / 2.0, InnerElement.clientHeight / 2.0, factor);
            return this;
        }

        /// <summary>Sets the zoom, around the middle of the view.</summary>
        public PanZoom ZoomTo(double zoom) => ZoomBy(zoom / _zoom);

        /// <summary>Moves the content by this many pixels.</summary>
        public PanZoom PanBy(double x, double y)
        {
            _moved = true;
            _x += x;
            _y += y;
            Apply();
            return this;
        }

        private void Fit()
        {
            // offsetWidth is the content's own size, whatever it is scaled to
            var width  = _plane.offsetWidth;
            var height = _plane.offsetHeight;
            var roomX  = InnerElement.clientWidth;
            var roomY  = InnerElement.clientHeight;
            if (width <= 0 || height <= 0 || roomX <= 0 || roomY <= 0) return;

            var zoom = Math.Min(1, Math.Min((roomX - _padding * 2) / width, (roomY - _padding * 2) / height));
            SetZoom(zoom);

            _x = (roomX - width * _zoom) / 2;
            _y = (roomY - height * _zoom) / 2;
            Apply();
        }

        private void ZoomAround(double x, double y, double factor)
        {
            var before = _zoom;
            _moved = true;
            SetZoom(_zoom * factor);

            var ratio = _zoom / before;
            _x = x - (x - _x) * ratio;
            _y = y - (y - _y) * ratio;
            Apply();
        }

        private void SetZoom(double zoom)
        {
            zoom = Math.Max(_minimum, Math.Min(_maximum, zoom));
            if (zoom == _zoom) return;

            _zoom = zoom;
            Apply();
            _onZoomed?.Invoke(zoom);
        }

        // Some of the content always stays in view, so it cannot be lost by throwing it over the edge
        private void Apply()
        {
            var width  = InnerElement.clientWidth;
            var height = InnerElement.clientHeight;

            if (width > 0 && height > 0)
            {
                var keepX = Math.Min(40, _plane.offsetWidth * _zoom);
                var keepY = Math.Min(40, _plane.offsetHeight * _zoom);
                _x = Math.Max(keepX - _plane.offsetWidth * _zoom, Math.Min(width - keepX, _x));
                _y = Math.Max(keepY - _plane.offsetHeight * _zoom, Math.Min(height - keepY, _y));
            }

            _plane.style.transform = $"translate({_x}px, {_y}px) scale({_zoom})";
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            // A field or a list inside the content keeps its keys
            if (e.target != InnerElement || e.ctrlKey || e.metaKey || e.altKey) return;

            switch (e.key)
            {
                case "ArrowRight": PanBy(-PAN_STEP, 0); break;
                case "ArrowLeft":  PanBy(PAN_STEP, 0);  break;
                case "ArrowDown":  PanBy(0, -PAN_STEP); break;
                case "ArrowUp":    PanBy(0, PAN_STEP);  break;
                case "+":
                case "=":          ZoomBy(STEP);        break;
                case "-":          ZoomBy(1 / STEP);    break;
                case "0":          FitToView();         break;
                default:           return;
            }

            StopEvent(e);
        }

        private static int PointerId(Event e) => Transpose.Script.Write<int>("({0}.pointerId || 0)", e);

        private static bool TakesTheDrag(EventTarget target) => Transpose.Script.Write<bool>("!!({0}.closest && {0}.closest('input, textarea, select, [contenteditable=\"\"], [contenteditable=true]'))", target);

        // Its own handlers rather than the gesture extensions: those capture the pointer when it goes down, which sends the
        // click of a button in the content to this box. Here it is captured only once it has moved.
        private void HookPointers()
        {
            int    first = -1, second = -1;
            double ax = 0, ay = 0, bx = 0, by = 0, startX = 0, startY = 0;
            var    dragging = false;
            var    dropClick = false;

            void Local(MouseEvent e, out double x, out double y)
            {
                var r = InnerElement.getBoundingClientRect().As<DOMRect>();
                x = e.clientX - r.left;
                y = e.clientY - r.top;
            }

            void Capture(int id) => Transpose.Script.Write("try { {0}.setPointerCapture({1}); } catch (e) { }", InnerElement, id);

            InnerElement.addEventListener("pointerdown", ev =>
            {
                var me = ev.As<MouseEvent>();
                dropClick = false;
                if (me.button != 0 || TakesTheDrag(ev.target) || (_controls is object && _controls.contains(ev.target.As<Node>()))) return;

                var id = PointerId(ev);

                if (first == -1)
                {
                    first = id;
                    Local(me, out ax, out ay);
                    startX   = ax;
                    startY   = ay;
                    dragging = false;
                }
                else if (second == -1 && id != first)
                {
                    second = id;
                    Local(me, out bx, out by);
                    dragging = true;
                    Capture(first);
                    Capture(second);
                }
            });

            InnerElement.addEventListener("pointermove", ev =>
            {
                var id = PointerId(ev);
                if (id != first && id != second) return;

                Local(ev.As<MouseEvent>(), out var x, out var y);

                if (second == -1)
                {
                    if (!dragging)
                    {
                        if (Math.Abs(x - startX) + Math.Abs(y - startY) < THRESHOLD) return;
                        dragging = true;
                        Capture(id);
                        InnerElement.classList.add("tss-panzoom-panning");
                    }

                    PanBy(x - ax, y - ay);
                    ax = x;
                    ay = y;
                    return;
                }

                var beforeX = (ax + bx) / 2;
                var beforeY = (ay + by) / 2;
                var apart   = Math.Max(1, Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by)));

                if (id == first) { ax = x; ay = y; }
                else             { bx = x; by = y; }

                PanBy((ax + bx) / 2 - beforeX, (ay + by) / 2 - beforeY);
                ZoomAround((ax + bx) / 2, (ay + by) / 2, Math.Max(1, Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by))) / apart);
            });

            Action<Event> release = ev =>
            {
                var id = PointerId(ev);
                if (id != first && id != second) return;

                dropClick = dragging;

                // The finger that stays goes on panning from where it is
                if (id == first)
                {
                    first = second;
                    ax    = bx;
                    ay    = by;
                }

                second = -1;

                if (first == -1)
                {
                    dragging = false;
                    InnerElement.classList.remove("tss-panzoom-panning");
                }
            };

            InnerElement.addEventListener("pointerup", release);
            InnerElement.addEventListener("pointercancel", release);

            // Letting go over a button after a drag is not a click on it
            InnerElement.addEventListener("click", ev =>
            {
                if (!dropClick) return;
                dropClick = false;
                StopEvent(ev);
            }, true);

            // An image or a link would be picked up by the browser's own drag instead
            InnerElement.addEventListener("dragstart", ev => { if (first != -1) ev.preventDefault(); });

            InnerElement.addEventListener("dblclick", ev =>
            {
                if (Transpose.Script.Write<bool>("!!({0}.closest && {0}.closest('button, a, input, textarea, select, [role=button]'))", ev.target)) return;
                FitToView();
            });

            InnerElement.addEventListener("wheel", (Action<Event>)(ev =>
            {
                var we = ev.As<WheelEvent>();
                if (_wheelNeedsCtrl && !we.ctrlKey && !we.metaKey) return;

                we.preventDefault();
                Local(we, out var x, out var y);
                var scale = we.deltaMode == 1 ? 0.05 : we.deltaMode == 2 ? 1 : 0.002;
                ZoomAround(x, y, Math.Pow(2, -we.deltaY * scale * (we.ctrlKey ? 3 : 1)));
            }), new AddEventListenerOptions { passive = false });
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
