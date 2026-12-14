using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    public partial class Diagram
    {
        private const double OPEN_DURATION = 420;
        private const double BOX_INSET     = 8;

        private Shape       _openShape;
        private HTMLElement _openBox;
        private HTMLElement _openBody;
        private Diagram     _openChild;
        private Diagram     _parent;
        private string      _trailTitle;
        private double      _savedZoom;
        private double      _savedX;
        private double      _savedY;
        private bool        _animating;
        private Action<Event> _escape;

        /// <summary>True while a shape's child diagram is open inside this one.</summary>
        public bool IsChildOpen => _openShape is object;

        /// <summary>The shape whose child diagram is open, or null.</summary>
        public Shape OpenShape => _openShape;

        /// <summary>The open child diagram, or null.</summary>
        public Diagram OpenChildDiagram => _openChild;

        /// <summary>
        /// Opens a shape's child diagram: the shape grows into a box that fills the view - the diagram zooming into it at
        /// the same time - and the child is drawn inside. Does nothing for a shape without a child, or while one is open.
        /// </summary>
        public async Task OpenChild(Shape shape)
        {
            if (shape is null || shape.ChildLoader is null || _openShape is object || _animating || !_container.IsMounted()) return;

            _animating = true;
            _openShape = shape;
            _hover     = null;

            var W = _container.clientWidth;
            var H = _container.clientHeight;

            _savedZoom = _zoom;
            _savedX    = _offsetX;
            _savedY    = _offsetY;

            // Where the shape is now, and the box it becomes.
            var fx = shape.X * _zoom + _offsetX;
            var fy = shape.Y * _zoom + _offsetY;
            var fw = shape.MeasuredWidth * _zoom;
            var fh = shape.MeasuredHeight * _zoom;
            var tx = BOX_INSET;
            var ty = BOX_INSET;
            var tw = W - 2 * BOX_INSET;
            var th = H - 2 * BOX_INSET;

            BuildBox(shape);
            PlaceBox(fx, fy, fw, fh);
            _container.appendChild(_openBox);
            AddEscapeHandler();

            // The child loads while the box grows.
            var loading = shape.ChildDiagram is object ? Task.FromResult(shape.ChildDiagram) : shape.ChildLoader();

            await Animate(OPEN_DURATION, t =>
            {
                var x = fx + (tx - fx) * t;
                var y = fy + (ty - fy) * t;
                var w = fw + (tw - fw) * t;
                var h = fh + (th - fh) * t;
                PlaceBox(x, y, w, h);

                // The diagram behind zooms with the box, so the shape seems to be the box.
                var z = Clamp(_savedZoom * (w / Math.Max(1, fw)), MIN_ZOOM, MAX_ZOOM * 8);
                _zoom    = z;
                _offsetX = x - shape.X * z;
                _offsetY = y - shape.Y * z;
                SetBackdropOpacity(1 - 0.85 * t);
                RenderFrame();
            });

            Diagram child;

            try
            {
                child = await loading;
            }
            catch (Exception)
            {
                // The box says the child could not be opened and stays closable: the failure belongs to whoever loads it.
                _openBody.appendChild(Div(Att("tss-diagram-zoombox-error", text: "The diagram could not be opened.")));
                _animating = false;
                throw;
            }

            shape.ChildDiagram = child;
            _openChild         = child;
            child._parent      = this;
            child._trailTitle  = shape.ChildTitle ?? shape.Title;
            child._container.classList.add("tss-diagram-nested");
            ClearChildren(_openBody);
            _openBody.appendChild(child.Render());
            child._userPanned = false;
            child.RequestAutoArrange();

            _animating = false;
            ChildOpened?.Invoke(shape, child);
        }

        /// <summary>
        /// Closes the open child diagram: the box shrinks back into the shape and the diagram zooms back out. Any child open
        /// inside it closes with it.
        /// </summary>
        public async Task CloseChild()
        {
            if (_openShape is null || _animating) return;

            _animating = true;
            var shape = _openShape;

            if (_openChild is object && _openChild._openShape is object) _openChild.DropChildWithoutAnimation();

            var W  = _container.clientWidth;
            var H  = _container.clientHeight;
            var fx = BOX_INSET;
            var fy = BOX_INSET;
            var fw = W - 2 * BOX_INSET;
            var fh = H - 2 * BOX_INSET;
            var tx = shape.X * _savedZoom + _savedX;
            var ty = shape.Y * _savedZoom + _savedY;
            var tw = shape.MeasuredWidth * _savedZoom;
            var th = shape.MeasuredHeight * _savedZoom;

            _openBox.classList.add("tss-diagram-zoombox-closing");

            await Animate(OPEN_DURATION * 0.85, t =>
            {
                var x = fx + (tx - fx) * t;
                var y = fy + (ty - fy) * t;
                var w = fw + (tw - fw) * t;
                var h = fh + (th - fh) * t;
                PlaceBox(x, y, w, h);

                var z = Clamp(_savedZoom * (w / Math.Max(1, tw)), MIN_ZOOM, MAX_ZOOM * 8);
                _zoom    = z;
                _offsetX = x - shape.X * z;
                _offsetY = y - shape.Y * z;
                SetBackdropOpacity(0.15 + 0.85 * t);
                RenderFrame();
            });

            _zoom    = _savedZoom;
            _offsetX = _savedX;
            _offsetY = _savedY;
            SetBackdropOpacity(1);
            DropBox();
            _animating = false;
            RequestRender();
            ChildClosed?.Invoke(shape);
        }

        /// <summary>The diagrams from the outermost to this one, each with the title it is shown under.</summary>
        private List<(string Title, Diagram Diagram)> Trail()
        {
            var trail = new List<(string Title, Diagram Diagram)>();
            for (var d = this; d is object; d = d._parent) trail.Insert(0, (d._trailTitle ?? d._title ?? "Diagram", d));
            return trail;
        }

        private void BuildBox(Shape shape)
        {
            var crumbs = Div(Att("tss-diagram-zoombox-crumbs"));

            foreach (var (title, diagram) in Trail())
            {
                var crumb = Button(Att("tss-diagram-zoombox-crumb", text: title, type: "button"));
                var owner = diagram;
                crumb.addEventListener("click", e => owner.CloseChild().FireAndForget());
                crumbs.appendChild(crumb);
                crumbs.appendChild(Span(Att("tss-diagram-zoombox-sep", text: "›")));
            }

            crumbs.appendChild(Span(Att("tss-diagram-zoombox-current", text: shape.ChildTitle ?? shape.Title)));

            var back = Button(Att("tss-diagram-zoombox-back", type: "button", ariaLabel: "Back"));
            back.appendChild(I(Att($"{Tesserae.Icon.Transform(UIcons.ArrowLeft, UIconsWeight.Regular)}")));
            back.addEventListener("click", e => CloseChild().FireAndForget());

            var header = Div(Att("tss-diagram-zoombox-header"), back, crumbs);
            _openBody  = Div(Att("tss-diagram-zoombox-body"));
            _openBody.appendChild(Div(Att("tss-diagram-zoombox-loading"), Spinner.Ring()));
            _openBox   = Div(Att("tss-diagram-zoombox"), header, _openBody);

            if (shape is Card card) _openBox.classList.add(Card.KindClass(card.CardKind));
        }

        private void PlaceBox(double x, double y, double w, double h)
        {
            _openBox.style.left   = x + "px";
            _openBox.style.top    = y + "px";
            _openBox.style.width  = Math.Max(1, w) + "px";
            _openBox.style.height = Math.Max(1, h) + "px";
        }

        private void SetBackdropOpacity(double opacity)
        {
            _nodesHost.style.opacity = opacity.ToString();
            _canvas.style.opacity    = opacity.ToString();
        }

        private void DropChildWithoutAnimation()
        {
            if (_openChild is object && _openChild._openShape is object) _openChild.DropChildWithoutAnimation();

            _zoom    = _savedZoom;
            _offsetX = _savedX;
            _offsetY = _savedY;
            SetBackdropOpacity(1);
            var shape = _openShape;
            DropBox();
            ChildClosed?.Invoke(shape);
        }

        private void DropBox()
        {
            _openBox?.remove();
            _openBox   = null;
            _openBody  = null;
            _openShape = null;
            _openChild = null;
            RemoveEscapeHandler();
        }

        private void AddEscapeHandler()
        {
            if (_escape is object) return;

            // Escape closes the innermost open child only: every open level listens, and only the one whose child has
            // nothing open inside it acts.
            _escape = e =>
            {
                var ke = e.As<KeyboardEvent>();
                if (ke.key != "Escape" || _openShape is null) return;
                if (_openChild is object && _openChild._openShape is object) return;
                ke.stopPropagation();
                CloseChild().FireAndForget();
            };
            document.addEventListener("keydown", _escape);
        }

        private void RemoveEscapeHandler()
        {
            if (_escape is null) return;
            document.removeEventListener("keydown", _escape);
            _escape = null;
        }

        private static Task Animate(double duration, Action<double> step)
        {
            var tcs   = new TaskCompletionSource<bool>();
            var start = -1.0;

            // Reduced motion: the end state at once.
            if (window.matchMedia("(prefers-reduced-motion: reduce)").matches)
            {
                step(1);
                tcs.SetResult(true);
                return tcs.Task;
            }

            FrameRequestCallback frame = null;
            frame = now =>
            {
                if (start < 0) start = now;
                var t = Math.Min(1, (now - start) / duration);
                var e = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
                step(e);
                if (t < 1) window.requestAnimationFrame(frame);
                else tcs.SetResult(true);
            };
            window.requestAnimationFrame(frame);
            return tcs.Task;
        }
    }
}
