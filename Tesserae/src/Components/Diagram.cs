using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A diagram surface: pills (<see cref="Node"/>) and boxes with rows and ports (<see cref="Card"/>), joined by edges drawn on a
    /// canvas behind them, laid out automatically from their connections, on a pannable and zoomable dotted grid.
    /// <para>
    /// It is built for diagrams of thousands of shapes: only the shapes in view have an element in the page, and when zoomed
    /// out (or when more are in view than <see cref="MaxMountedShapes"/>) every shape is drawn on the canvas instead. A shape
    /// can open a child diagram: a click grows it into a box that fills the view, with the child diagram inside.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.Diagram")]
    public partial class Diagram : IComponent, ISpecialCaseStyling
    {
        private const double MIN_ZOOM      = 0.02;
        private const double MAX_ZOOM      = 4;
        private const double FIT_MAX_ZOOM  = 1;
        private const double GAP_LAYERS    = 90;
        private const double GAP_SHAPES    = 32;
        private const double GROUP_PADDING = 24;
        private const double GROUP_LABEL   = 26;

        private readonly HTMLElement       _container;
        private readonly HTMLCanvasElement _canvas;
        private readonly HTMLElement       _nodesHost;
        private readonly HTMLElement       _measureHost;
        private readonly List<Shape>       _shapes = new List<Shape>();
        private readonly List<Edge>        _edges  = new List<Edge>();
        private readonly List<GroupInfo>   _groups = new List<GroupInfo>();

        private ResizeObserver   _resizeObserver;
        private double           _offsetX;
        private double           _offsetY;
        private double           _zoom = 1;
        private int              _dotSpacing = 24;
        private bool             _userPanned;
        private bool             _panEnabled = true;
        private bool             _wheelZoom;
        private double           _layoutTimeout;
        private double           _renderFrame;
        private bool             _layoutPending;
        private DiagramDirection _direction = DiagramDirection.LeftToRight;
        private int              _maxMounted = 400;
        private double           _lodZoom    = 0.4;
        private bool             _canvasMode;
        private Shape            _hover;
        private Shape            _dragging;
        private HTMLElement      _controls;
        private string           _title;

        private event Action<Shape>          ShapeMoved;
        private event Action<Shape, Diagram> ChildOpened;
        private event Action<Shape>          ChildClosed;

        /// <summary>
        /// Gets the HTMLElement that should receive styling.
        /// </summary>
        public HTMLElement StylingContainer => _container;

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper => false;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Diagram()
        {
            _canvas      = Canvas(Att("tss-diagram-canvas"));
            _nodesHost   = Div(Att("tss-diagram-nodes"));
            _measureHost = Div(Att("tss-diagram-measure"));
            _container   = Div(Att("tss-diagram"), _canvas, _nodesHost, _measureHost);
            _container.setAttribute("tabindex", "0");
            _container.setAttribute("role", "application");
            _container.setAttribute("aria-roledescription", "diagram");

            ApplyDotSpacing();
            HookPointerEvents();
            HookKeyboard();

            DomObserver.WhenMounted(_container, () =>
            {
                _resizeObserver = new ResizeObserver((entries, obs) => ResizeCanvas());
                _resizeObserver.observe(_container);
                ResizeCanvas();
                RequestAutoArrange();

                CardMetrics.Changed += RemeasureCards;

                DomObserver.WhenRemoved(_container, () =>
                {
                    CardMetrics.Changed -= RemeasureCards;
                    _resizeObserver?.unobserve(_container);
                    _resizeObserver = null;
                    RemoveEscapeHandler();
                });
            });
        }

        /// <summary>The shapes, in the order they were added.</summary>
        public IReadOnlyList<Shape> Shapes => _shapes;

        /// <summary>The current zoom (1 is 100%).</summary>
        public double Zoom => _zoom;

        /// <summary>True while every shape is drawn on the canvas (zoomed out, or more in view than <see cref="MaxMountedShapes"/>).</summary>
        public bool IsDrawingOnCanvas => _canvasMode;

        /// <summary>How many shapes have an element in the page right now.</summary>
        public int MountedShapeCount => _shapes.Count(s => s.IsMounted);

        /// <summary>
        /// Adds the given nodes to the diagram.
        /// </summary>
        public Diagram Nodes(params Shape[] shapes)
        {
            foreach (var shape in shapes)
            {
                Add(shape);
            }
            return this;
        }

        /// <summary>
        /// Adds a single node or card to the diagram.
        /// </summary>
        public Diagram Add(Shape shape)
        {
            if (shape.Owner == this) return this;
            if (shape.Owner is object) shape.Owner.Remove(shape);

            shape.Owner = this;
            _shapes.Add(shape);
            RequestAutoArrange();
            return this;
        }

        /// <summary>
        /// Removes a node (and any arrows connected to it) from the diagram.
        /// </summary>
        public Diagram Remove(Shape shape)
        {
            if (_shapes.Remove(shape))
            {
                _edges.RemoveAll(e => e.From == shape || e.To == shape);
                foreach (var g in _groups) g.Shapes.Remove(shape);
                Unmount(shape);
                shape.Owner = null;
                if (_hover == shape) _hover = null;
                if (_cursor == shape) HideCursor();
                RequestAutoArrange();
            }
            return this;
        }

        /// <summary>
        /// Removes all nodes, arrows and groups from the diagram.
        /// </summary>
        public Diagram Clear()
        {
            foreach (var s in _shapes)
            {
                Unmount(s);
                s.Owner = null;
            }

            _shapes.Clear();
            _edges.Clear();
            _groups.Clear();
            _hover = null;
            HideCursor();
            RequestRender();
            return this;
        }

        /// <summary>
        /// Connects two shapes with an arrow, adding them to the diagram if needed.
        /// </summary>
        public Diagram Connect(Shape from, Shape to, string label = null, DiagramLine line = DiagramLine.Solid, DiagramArrow arrow = DiagramArrow.End, string color = null)
            => AddEdge(from, -1, to, -1, label, line, arrow, color);

        /// <summary>
        /// Connects a row of one card to a row of another: the edge leaves and enters at the rows' sides.
        /// </summary>
        public Diagram Connect(Port from, Port to, string label = null, DiagramLine line = DiagramLine.Solid, DiagramArrow arrow = DiagramArrow.End, string color = null)
            => AddEdge(from.Card, from.Row, to.Card, to.Row, label, line, arrow, color);

        /// <summary>
        /// Connects a shape to a row of a card.
        /// </summary>
        public Diagram Connect(Shape from, Port to, string label = null, DiagramLine line = DiagramLine.Solid, DiagramArrow arrow = DiagramArrow.End, string color = null)
            => AddEdge(from, -1, to.Card, to.Row, label, line, arrow, color);

        /// <summary>
        /// Connects a row of a card to a shape.
        /// </summary>
        public Diagram Connect(Port from, Shape to, string label = null, DiagramLine line = DiagramLine.Solid, DiagramArrow arrow = DiagramArrow.End, string color = null)
            => AddEdge(from.Card, from.Row, to, -1, label, line, arrow, color);

        /// <summary>
        /// Draws a labelled frame around some shapes (a system, a layer, a team) and keeps them together in the layout.
        /// </summary>
        public Diagram Group(string label, params Shape[] shapes) => Group(label, null, shapes);

        /// <summary>
        /// Draws a labelled frame, in a colour, around some shapes and keeps them together in the layout.
        /// </summary>
        public Diagram Group(string label, string color, params Shape[] shapes)
        {
            foreach (var s in shapes) Add(s);
            _groups.Add(new GroupInfo { Label = label, Color = color, Shapes = shapes.ToList() });
            RequestAutoArrange();
            return this;
        }

        /// <summary>
        /// Sets the spacing of the dotted background grid (in pixels).
        /// </summary>
        public Diagram DotSpacing(int pixels)
        {
            _dotSpacing = Math.Max(4, pixels);
            ApplyDotSpacing();
            return this;
        }

        /// <summary>
        /// Hides the dotted background grid.
        /// </summary>
        public Diagram NoDots()
        {
            _container.classList.add("tss-diagram-no-dots");
            return this;
        }

        /// <summary>
        /// Disables panning of the diagram background.
        /// </summary>
        public Diagram NotDraggable()
        {
            _panEnabled = false;
            _container.classList.add("tss-diagram-no-pan");
            return this;
        }

        /// <summary>
        /// The direction the automatic layout follows the arrows in (left to right by default).
        /// </summary>
        public Diagram Direction(DiagramDirection direction)
        {
            _direction = direction;
            RequestAutoArrange();
            return this;
        }

        /// <summary>
        /// Zooms with the mouse wheel (always with Ctrl, or a trackpad pinch, whether or not this is on). Off by default, so a
        /// diagram inside a scrolling page does not take the page's wheel.
        /// </summary>
        public Diagram WheelZoom(bool enabled = true)
        {
            _wheelZoom = enabled;
            return this;
        }

        /// <summary>
        /// Shows zoom in, zoom out and fit buttons in the bottom-right corner.
        /// </summary>
        public Diagram Controls(bool show = true)
        {
            if (show && _controls is null)
            {
                _controls = Div(Att("tss-diagram-controls"),
                    Button().SetIcon(UIcons.Plus).NoBorder().NoBackground().Tooltip("Zoom in").OnClick(() => ZoomBy(1.4)).Render(),
                    Button().SetIcon(UIcons.Minus).NoBorder().NoBackground().Tooltip("Zoom out").OnClick(() => ZoomBy(1 / 1.4)).Render(),
                    Button().SetIcon(UIcons.Expand).NoBorder().NoBackground().Tooltip("Fit to view").OnClick(() => FitToView()).Render());
                _container.appendChild(_controls);
            }
            else if (!show && _controls is object)
            {
                _controls.remove();
                _controls = null;
            }
            return this;
        }

        /// <summary>
        /// The most shapes given an element in the page at once (400 by default). With more in view, every shape is drawn on the
        /// canvas instead, which keeps panning and zooming smooth at any size.
        /// </summary>
        public Diagram MaxMountedShapes(int count)
        {
            _maxMounted = Math.Max(1, count);
            RequestRender();
            return this;
        }

        /// <summary>
        /// Below this zoom the shapes are drawn on the canvas rather than as elements (0.4 by default).
        /// </summary>
        public Diagram CanvasBelowZoom(double zoom)
        {
            _lodZoom = Math.Max(0, zoom);
            RequestRender();
            return this;
        }

        /// <summary>
        /// The diagram's name, the first step of the breadcrumb when a child diagram is open.
        /// </summary>
        public Diagram Title(string title)
        {
            _title = title;
            return this;
        }

        /// <summary>Raised when the user has dragged a shape to a new place (to persist positions).</summary>
        public Diagram OnShapeMoved(Action<Shape> onMoved)
        {
            ShapeMoved += onMoved;
            return this;
        }

        /// <summary>Raised when a shape's child diagram has opened inside it.</summary>
        public Diagram OnChildOpened(Action<Shape, Diagram> onOpened)
        {
            ChildOpened += onOpened;
            return this;
        }

        /// <summary>Raised when an open child diagram has closed.</summary>
        public Diagram OnChildClosed(Action<Shape> onClosed)
        {
            ChildClosed += onClosed;
            return this;
        }

        private void RemeasureCards()
        {
            foreach (var shape in _shapes)
            {
                if (shape is Card card) card.Remeasure();
            }
        }

        /// <summary>
        /// Re-runs the automatic layout for all nodes (including ones previously dragged or explicitly positioned)
        /// and re-centers the view.
        /// </summary>
        public Diagram AutoArrange()
        {
            foreach (var shape in _shapes)
            {
                shape.IsPinned = false;
            }
            _userPanned = false;
            RequestAutoArrange();
            return this;
        }

        /// <summary>
        /// Zooms and pans so every shape is in view (never above 100%).
        /// </summary>
        public Diagram FitToView()
        {
            var W = _container.clientWidth;
            var H = _container.clientHeight;

            if (_shapes.Count == 0 || W <= 0 || H <= 0) return this;

            GetBounds(out var minX, out var minY, out var maxX, out var maxY);

            const double pad = 32;
            var z = Math.Min(Math.Min((W - 2 * pad) / Math.Max(1, maxX - minX), (H - 2 * pad) / Math.Max(1, maxY - minY)), FIT_MAX_ZOOM);
            z = Clamp(z, MIN_ZOOM, MAX_ZOOM);

            _zoom    = z;
            _offsetX = (W - (maxX - minX) * z) / 2 - minX * z;
            _offsetY = (H - (maxY - minY) * z) / 2 - minY * z;
            RequestRender();
            return this;
        }

        /// <summary>
        /// Zooms by a factor about the centre of the view.
        /// </summary>
        public Diagram ZoomBy(double factor)
        {
            ZoomAround(_container.clientWidth / 2.0, _container.clientHeight / 2.0, factor);
            return this;
        }

        /// <summary>
        /// Sets the zoom (1 is 100%) about the centre of the view.
        /// </summary>
        public Diagram ZoomTo(double zoom) => ZoomBy(zoom / _zoom);

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;

        /// <summary>Kept for callers of the old surface: a redraw on the next frame.</summary>
        internal void Redraw() => RequestRender();

        internal void RequestAutoArrange()
        {
            _layoutPending = true;
            window.clearTimeout(_layoutTimeout);

            _layoutTimeout = window.setTimeout((_) =>
            {
                if (_container.IsMounted() && _layoutPending)
                {
                    _layoutPending = false;
                    RunAutoArrange();
                    RequestRender();
                }
            }, 16);
        }

        internal void RequestRender()
        {
            if (_renderFrame != 0) return;
            _renderFrame = window.requestAnimationFrame(_ =>
            {
                _renderFrame = 0;
                RenderFrame();
            });
        }

        // ── edges ─────────────────────────────────────────────────────────

        private Diagram AddEdge(Shape from, int fromPort, Shape to, int toPort, string label, DiagramLine line, DiagramArrow arrow, string color)
        {
            Add(from);
            Add(to);
            _edges.Add(new Edge { From = from, FromPort = fromPort, To = to, ToPort = toPort, Label = label, Line = line, Arrow = arrow, Color = color });

            RequestAutoArrange();
            return this;
        }

        internal sealed class Edge
        {
            public readonly EdgeEnd Start;
            public readonly EdgeEnd End;

            public Edge()
            {
                Start = new EdgeEnd { Edge = this, IsStart = true };
                End   = new EdgeEnd { Edge = this, IsStart = false };
            }

            public Shape        From;
            public int          FromPort;
            public Shape        To;
            public int          ToPort;
            public string       Label;
            public DiagramLine  Line;
            public DiagramArrow Arrow;
            public string       Color;
        }

        /// <summary>Where one end of an edge meets its shape, worked out again on every render.</summary>
        internal sealed class EdgeEnd
        {
            public Edge   Edge;
            public bool   IsStart;
            public int    Side;
            public bool   OnPort;
            public double BaseX;   // the anchor before ends sharing a side are spread apart
            public double BaseY;
            public double X;
            public double Y;

            public Shape   Shape => IsStart ? Edge.From : Edge.To;
            public EdgeEnd Other => IsStart ? Edge.End : Edge.Start;

            public void Set(int side, double x, double y, bool onPort)
            {
                Side   = side;
                OnPort = onPort;
                BaseX  = X = x;
                BaseY  = Y = y;
            }
        }

        private sealed class GroupInfo
        {
            public string      Label;
            public string      Color;
            public List<Shape> Shapes;
        }

        // ── viewport ─────────────────────────────────────────────────────

        private void ZoomAround(double sx, double sy, double factor)
        {
            var z = Clamp(_zoom * factor, MIN_ZOOM, MAX_ZOOM);
            var k = z / _zoom;
            _offsetX    = sx - (sx - _offsetX) * k;
            _offsetY    = sy - (sy - _offsetY) * k;
            _zoom       = z;
            _userPanned = true;
            RequestRender();
        }

        private void GetBounds(out double minX, out double minY, out double maxX, out double maxY)
        {
            minX = double.MaxValue;
            minY = double.MaxValue;
            maxX = double.MinValue;
            maxY = double.MinValue;

            foreach (var s in _shapes)
            {
                minX = Math.Min(minX, s.X);
                minY = Math.Min(minY, s.Y);
                maxX = Math.Max(maxX, s.X + s.MeasuredWidth);
                maxY = Math.Max(maxY, s.Y + s.MeasuredHeight);
            }

            if (_groups.Count > 0)
            {
                minX -= GROUP_PADDING;
                maxX += GROUP_PADDING;
                minY -= GROUP_PADDING + GROUP_LABEL;
                maxY += GROUP_PADDING;
            }
        }

        private static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;

        private void ApplyDotSpacing()
        {
            RequestRender();
        }

        private void ResizeCanvas()
        {
            var dpr = GetDevicePixelRatio();
            _canvas.width  = (uint)Math.Max(1, _container.clientWidth  * dpr);
            _canvas.height = (uint)Math.Max(1, _container.clientHeight * dpr);
            RenderFrame();
        }

        private static double GetDevicePixelRatio()
        {
            var dpr = window.devicePixelRatio;
            return dpr > 0 ? dpr : 1;
        }

        // ── the frame ────────────────────────────────────────────────────

        private void RenderFrame()
        {
            if (!_container.IsMounted()) return;

            var W = _container.clientWidth;
            var H = _container.clientHeight;
            if (W <= 0 || H <= 0) return;

            var z  = _zoom;
            var ox = _offsetX;
            var oy = _offsetY;

            // The part of the diagram in view, with a margin so a shape being panned in is already there.
            var margin = 80 / z;
            var vx0 = -ox / z - margin;
            var vy0 = -oy / z - margin;
            var vx1 = (W - ox) / z + margin;
            var vy1 = (H - oy) / z + margin;

            var visible = 0;
            foreach (var s in _shapes)
            {
                if (s.X + s.MeasuredWidth >= vx0 && s.X <= vx1 && s.Y + s.MeasuredHeight >= vy0 && s.Y <= vy1) visible++;
            }

            _canvasMode = z < _lodZoom || visible > _maxMounted;
            _container.UpdateClassIf(_canvasMode, "tss-diagram-canvas-mode");

            foreach (var s in _shapes)
            {
                var inView = s.X + s.MeasuredWidth >= vx0 && s.X <= vx1 && s.Y + s.MeasuredHeight >= vy0 && s.Y <= vy1;

                if (!_canvasMode && inView) Mount(s);
                else if (s != _dragging) Unmount(s);
            }

            _nodesHost.style.transform = $"translate({ox}px, {oy}px) scale({z})";

            var spacing = _dotSpacing * z;
            while (spacing < 10) spacing *= 4; // a coarser grid when zoomed out, rather than a grey wash of dots
            _container.style.backgroundSize     = $"{spacing}px {spacing}px";
            _container.style.backgroundPosition = $"{ox}px {oy}px";

            var ctx = _canvas.getContext("2d").As<CanvasRenderingContext2D>();
            if (ctx is null) return;

            var dpr = GetDevicePixelRatio();
            ctx.setTransform(1, 0, 0, 1, 0, 0);
            ctx.clearRect(0, 0, _canvas.width, _canvas.height);
            ctx.setTransform(dpr * z, 0, 0, dpr * z, ox * dpr, oy * dpr);

            var palette = ResolvePalette();

            foreach (var g in _groups) DrawGroup(ctx, g, palette, z, vx0, vy0, vx1, vy1);

            RouteEdges();
            foreach (var e in _edges) DrawEdge(ctx, e, palette, z, vx0, vy0, vx1, vy1, e.From == _hover || e.To == _hover || (_cursorShown && (e.From == _cursor || e.To == _cursor)));

            DrawCursor(ctx, palette, z);
            KeepFlowing(palette);

            if (_canvasMode)
            {
                foreach (var s in _shapes)
                {
                    if (s.X + s.MeasuredWidth >= vx0 && s.X <= vx1 && s.Y + s.MeasuredHeight >= vy0 && s.Y <= vy1) 
                    {
                        s.DrawOnCanvas(ctx, palette, z);
                        s.DrawState(ctx, palette, z);
                    }
                }

                if (_hover is object)
                {
                    RoundRect(ctx, _hover.X - 3 / z, _hover.Y - 3 / z, _hover.MeasuredWidth + 6 / z, _hover.MeasuredHeight + 6 / z, 10);
                    ctx.strokeStyle = palette.Primary;
                    ctx.lineWidth   = 2 / z;
                    ctx.stroke();
                }
            }
        }

        private void Mount(Shape s)
        {
            if (s.IsMounted) return;

            var el = s.Render();
            el.style.left = s.X + "px";
            el.style.top  = s.Y + "px";
            _nodesHost.appendChild(el);
            s.IsMounted = true;
        }

        private void Unmount(Shape s)
        {
            if (!s.IsMounted) return;
            s.Render().remove();
            s.IsMounted = false;
        }

        private DiagramPalette ResolvePalette()
        {
            var cs = window.getComputedStyle(_container);
            string Get(string name, string fallback)
            {
                var v = cs.getPropertyValue(name);
                return string.IsNullOrWhiteSpace(v) ? fallback : v.Trim();
            }

            return new DiagramPalette
            {
                Background        = Get("--tss-default-background-color", "#ffffff"),
                Foreground        = Get("--tss-default-foreground-color", "#1f2328"),
                Muted             = Get("--tss-secondary-foreground-color", "#6e7781"),
                Border            = Get("--tss-default-border-color", "#d0d7de"),
                Line              = Get("--tss-diagram-line-color", "#b8bcc2"),
                Primary           = Get("--tss-primary-background-color", "#0969da"),
                PrimaryForeground = Get("--tss-primary-foreground-color", "#ffffff"),
                Success           = Get("--tss-success-background-color", "#1a7f37"),
                Danger            = Get("--tss-danger-background-color", "#cf222e"),
                Warning           = Get("--tss-warning-background-color", "#9a6700"),
                Secondary         = Get("--tss-secondary-background-color", "#f6f8fa"),
                Font              = Get("--tss-sansserif-font-family", "system-ui, sans-serif"),
                Running           = Get("--tss-diagram-flow-color", Get("--tss-primary-background-color", "#0f6cbd")),
                Flows             = Get("--tss-diagram-flow", "1") != "0" && !Transpose.Script.Write<bool>("window.matchMedia('(prefers-reduced-motion: reduce)').matches"),
            };
        }

        private static void DrawGroup(CanvasRenderingContext2D ctx, GroupInfo g, DiagramPalette p, double z, double vx0, double vy0, double vx1, double vy1)
        {
            if (g.Shapes.Count == 0) return;

            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;

            foreach (var s in g.Shapes)
            {
                minX = Math.Min(minX, s.X);
                minY = Math.Min(minY, s.Y);
                maxX = Math.Max(maxX, s.X + s.MeasuredWidth);
                maxY = Math.Max(maxY, s.Y + s.MeasuredHeight);
            }

            minX -= GROUP_PADDING;
            minY -= GROUP_PADDING + GROUP_LABEL;
            maxX += GROUP_PADDING;
            maxY += GROUP_PADDING;

            if (maxX < vx0 || minX > vx1 || maxY < vy0 || minY > vy1) return;

            var color = string.IsNullOrEmpty(g.Color) ? p.Muted : g.Color;

            RoundRect(ctx, minX, minY, maxX - minX, maxY - minY, 14);
            ctx.globalAlpha = 0.06;
            ctx.fillStyle   = color;
            ctx.fill();
            ctx.globalAlpha = 0.7;
            ctx.strokeStyle = color;
            ctx.lineWidth   = Math.Max(1.2, 1 / z);
            ctx.setLineDash(new double[] { 6, 4 });
            ctx.stroke();
            ctx.setLineDash(new double[0]);
            ctx.globalAlpha = 1;

            if (z * 12 >= 5 && !string.IsNullOrEmpty(g.Label))
            {
                ctx.fillStyle    = color;
                ctx.font         = "600 12px " + p.Font;
                ctx.textAlign    = "left";
                ctx.textBaseline = "middle";
                ctx.fillText(g.Label.ToUpper(), minX + 14, minY + GROUP_LABEL / 2 + 4);
            }
        }

        // ── layout ───────────────────────────────────────────────────────

        /// <summary>
        /// Lays the diagram out in two levels: every group is laid out on its own as a block, then the blocks and the shapes
        /// in no group are laid out along the arrows between them, so a group's frame never overlaps another and the flow
        /// between groups still reads in the diagram's direction. A long flow wraps into bands.
        /// </summary>
        private void RunAutoArrange()
        {
            if (_shapes.Count == 0) return;

            MeasureShapes();

            var n       = _shapes.Count;
            var indexOf = new Dictionary<Shape, int>();
            for (int i = 0; i < n; i++) indexOf[_shapes[i]] = i;

            var unitOf = new int[n];
            for (int i = 0; i < n; i++) unitOf[i] = -1;

            // A unit is a group (its first one, for a shape in several) or a shape on its own.
            var units = new List<List<int>>();
            var unitIsGroup = new List<bool>();
            foreach (var g in _groups)
            {
                var members = new List<int>();
                foreach (var s in g.Shapes)
                {
                    if (indexOf.TryGetValue(s, out var i) && unitOf[i] < 0)
                    {
                        unitOf[i] = units.Count;
                        members.Add(i);
                    }
                }
                if (members.Count == 0) continue;
                units.Add(members);
                unitIsGroup.Add(true);
            }

            for (int i = 0; i < n; i++)
            {
                if (unitOf[i] >= 0) continue;
                unitOf[i] = units.Count;
                units.Add(new List<int> { i });
                unitIsGroup.Add(false);
            }

            var edges = new List<int[]>();
            foreach (var e in _edges)
            {
                if (indexOf.TryGetValue(e.From, out var a) && indexOf.TryGetValue(e.To, out var b) && a != b) edges.Add(new[] { a, b });
            }

            var horizontal = _direction == DiagramDirection.LeftToRight;
            var unitW = new double[units.Count];
            var unitH = new double[units.Count];
            var localX = new double[n];
            var localY = new double[n];

            // 1. Inside each group.
            for (int u = 0; u < units.Count; u++)
            {
                var members = units[u];

                if (!unitIsGroup[u])
                {
                    unitW[u] = _shapes[members[0]].MeasuredWidth;
                    unitH[u] = _shapes[members[0]].MeasuredHeight;
                    continue;
                }

                var local = new Dictionary<int, int>();
                for (int k = 0; k < members.Count; k++) local[members[k]] = k;

                var inner = new List<int[]>();
                foreach (var ed in edges) if (unitOf[ed[0]] == u && unitOf[ed[1]] == u) inner.Add(new[] { local[ed[0]], local[ed[1]] });

                var w = members.Select(i => _shapes[i].MeasuredWidth).ToArray();
                var h = members.Select(i => _shapes[i].MeasuredHeight).ToArray();
                Layered(w, h, inner, horizontal, false, out var xs, out var ys);

                double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
                for (int k = 0; k < members.Count; k++)
                {
                    minX = Math.Min(minX, xs[k]);
                    minY = Math.Min(minY, ys[k]);
                    maxX = Math.Max(maxX, xs[k] + w[k]);
                    maxY = Math.Max(maxY, ys[k] + h[k]);
                }

                // The block includes the frame and its label, so blocks placed side by side never overlap.
                for (int k = 0; k < members.Count; k++)
                {
                    localX[members[k]] = xs[k] - minX + GROUP_PADDING;
                    localY[members[k]] = ys[k] - minY + GROUP_PADDING + GROUP_LABEL;
                }

                unitW[u] = maxX - minX + 2 * GROUP_PADDING;
                unitH[u] = maxY - minY + 2 * GROUP_PADDING + GROUP_LABEL;
            }

            // 2. The units, along the arrows between them.
            var seen = new HashSet<long>();
            var outer = new List<int[]>();
            foreach (var ed in edges)
            {
                var a = unitOf[ed[0]];
                var b = unitOf[ed[1]];
                if (a == b || !seen.Add((long)a * units.Count + b)) continue;
                outer.Add(new[] { a, b });
            }

            Layered(unitW, unitH, outer, horizontal, true, out var ux, out var uy);

            for (int u = 0; u < units.Count; u++)
            {
                foreach (var i in units[u])
                {
                    var s = _shapes[i];
                    if (s.IsPinned) continue;
                    if (unitIsGroup[u]) s.MoveTo(ux[u] + localX[i], uy[u] + localY[i]);
                    else s.MoveTo(ux[u], uy[u]);
                }
            }

            if (!_userPanned) FitToView();
        }

        /// <summary>
        /// A layered layout of boxes: layers along the arrows (longest path, cycles broken), each layer ordered by its parents,
        /// a very tall layer wrapped into several columns, and - with <paramref name="band"/> - a long run of layers folded into
        /// bands, so the result keeps a readable aspect ratio.
        /// </summary>
        private static void Layered(double[] w, double[] h, List<int[]> edges, bool horizontal, bool band, out double[] x, out double[] y)
        {
            var n = w.Length;
            x = new double[n];
            y = new double[n];
            if (n == 0) return;

            var incoming = new List<int>[n];
            var outgoing = new List<int>[n];
            for (int i = 0; i < n; i++)
            {
                incoming[i] = new List<int>();
                outgoing[i] = new List<int>();
            }

            foreach (var e in edges)
            {
                outgoing[e[0]].Add(e[1]);
                incoming[e[1]].Add(e[0]);
            }

            // Kahn's algorithm with longest-path layers; when only cycles are left, the node with the fewest open inputs
            // starts again as if it were a root.
            var layer   = new int[n];
            var pending = new int[n];
            var done    = new bool[n];
            var queue   = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                pending[i] = incoming[i].Count;
                if (pending[i] == 0) queue.Enqueue(i);
            }

            var processed = 0;
            while (processed < n)
            {
                if (queue.Count == 0)
                {
                    var best = -1;
                    for (int i = 0; i < n; i++) if (!done[i] && (best < 0 || pending[i] < pending[best])) best = i;
                    queue.Enqueue(best);
                }

                var v = queue.Dequeue();
                if (done[v]) continue;
                done[v] = true;
                processed++;

                foreach (var t in outgoing[v])
                {
                    if (done[t]) continue;
                    layer[t] = Math.Max(layer[t], layer[v] + 1);
                    if (--pending[t] == 0) queue.Enqueue(t);
                }
            }

            var layerCount = 0;
            for (int i = 0; i < n; i++) layerCount = Math.Max(layerCount, layer[i] + 1);

            var layers = new List<int>[layerCount];
            for (int l = 0; l < layerCount; l++) layers[l] = new List<int>();
            for (int i = 0; i < n; i++) layers[layer[i]].Add(i);

            var order = new double[n];
            for (int l = 0; l < layerCount; l++)
            {
                var list = layers[l];

                if (l > 0)
                {
                    var bary = new double[n];
                    foreach (var v in list) bary[v] = incoming[v].Count == 0 ? order[v] : incoming[v].Average(p => order[p]);
                    list.Sort((a, b) => { var c = bary[a].CompareTo(bary[b]); return c != 0 ? c : a.CompareTo(b); });
                }

                for (int i = 0; i < list.Count; i++) order[list[i]] = i;
            }

            // The columns (layers, wrapped when a layer is very tall), each with its thickness along the flow and its length across.
            var perColumn = Math.Max(8, (int)Math.Ceiling(Math.Sqrt(n) * 1.2));
            var columns   = new List<List<int>>();
            foreach (var list in layers)
            {
                for (int start = 0; start < list.Count; start += perColumn) columns.Add(list.GetRange(start, Math.Min(perColumn, list.Count - start)));
            }

            double Along(int i)  => horizontal ? w[i] : h[i];
            double Across(int i) => horizontal ? h[i] : w[i];

            var thickness = columns.Select(c => c.Max(Along)).ToArray();
            var length    = columns.Select(c => c.Sum(Across) + GAP_SHAPES * (c.Count - 1)).ToArray();

            // Bands: fold the columns so the flow is at most about twice as long as the diagram is wide.
            double area = 0;
            for (int i = 0; i < n; i++) area += (w[i] + GAP_SHAPES) * (h[i] + GAP_SHAPES);
            // A short flow is left as it is: folding pays off only once there are many columns.
            var maxAlong = band && columns.Count > 6 ? Math.Max(Math.Sqrt(area) * 2.2, thickness.Max()) : double.MaxValue;

            double along = 0, bandStart = 0, bandLength = 0;
            var columnAlong  = new double[columns.Count];
            var columnAcross = new double[columns.Count];
            var bandOf       = new int[columns.Count];
            var bandLengths  = new List<double>();

            for (int c = 0; c < columns.Count; c++)
            {
                if (along > 0 && along + thickness[c] > maxAlong)
                {
                    bandLengths.Add(bandLength);
                    bandStart += bandLength + GAP_LAYERS;
                    along      = 0;
                    bandLength = 0;
                }

                columnAlong[c]  = along;
                columnAcross[c] = bandStart;
                bandOf[c]       = bandLengths.Count;
                bandLength      = Math.Max(bandLength, length[c]);
                along          += thickness[c] + GAP_LAYERS;
            }
            bandLengths.Add(bandLength);

            for (int c = 0; c < columns.Count; c++)
            {
                // Centred across its band.
                double across = columnAcross[c] + (bandLengths[bandOf[c]] - length[c]) / 2;

                foreach (var i in columns[c])
                {
                    var a = columnAlong[c] + (thickness[c] - Along(i)) / 2;
                    if (horizontal)
                    {
                        x[i] = a;
                        y[i] = across;
                    }
                    else
                    {
                        x[i] = across;
                        y[i] = a;
                    }
                    across += Across(i) + GAP_SHAPES;
                }
            }
        }

        /// <summary>Measures every shape whose size is not computed: all at once, off-screen, so the page lays out once.</summary>
        private void MeasureShapes()
        {
            var toMeasure = new List<Shape>();

            foreach (var s in _shapes)
            {
                if (!s.NeedsMeasuring) s.ComputeSize();
                else toMeasure.Add(s);
            }

            if (toMeasure.Count == 0) return;

            var borrowed = new List<Shape>();
            foreach (var s in toMeasure)
            {
                if (!s.IsMounted)
                {
                    _measureHost.appendChild(s.Render());
                    borrowed.Add(s);
                }
            }

            foreach (var s in toMeasure) s.ComputeSize();
            foreach (var s in borrowed) s.Render().remove();
        }

        // ── edges ────────────────────────────────────────────────────────

        private const int SIDE_RIGHT  = 0;
        private const int SIDE_LEFT   = 1;
        private const int SIDE_BOTTOM = 2;
        private const int SIDE_TOP    = 3;

        /// <summary>The radius of a port's dot (.tss-diagram-port is 8px): an arrow's tip stops at its rim.</summary>
        private const double PORT_RADIUS = 4;

        /// <summary>
        /// Decides where every edge meets its shapes: the side it leaves and enters by, the port's row when it has one, and,
        /// where several edges share a side without ports, a spread along that side in the order of their other ends, so
        /// they neither meet in one point nor cross on the way in. It also tells each card which of its dots are in use.
        /// </summary>
        private void RouteEdges()
        {
            foreach (var s in _shapes)
            {
                for (int i = 0; i < 4; i++) s.Sides[i]?.Clear();
                s.BeginPorts();
            }

            foreach (var e in _edges)
            {
                Route(e);
                Attach(e.Start);
                Attach(e.End);
            }

            foreach (var s in _shapes)
            {
                for (int i = 0; i < 4; i++)
                {
                    var ends = s.Sides[i];
                    if (ends is object && ends.Count > 1) Spread(s, i, ends);
                }

                s.EndPorts();
            }
        }

        private static void Route(Edge e)
        {
            var from = e.From;
            var to   = e.To;

            var fromCenterX = from.X + from.MeasuredWidth  / 2;
            var fromCenterY = from.Y + from.MeasuredHeight / 2;
            var toCenterX   = to.X   + to.MeasuredWidth    / 2;
            var toCenterY   = to.Y   + to.MeasuredHeight   / 2;

            double fromPortY = 0, toPortY = 0;
            var fromPort = e.FromPort >= 0 && from.TryGetPortY(e.FromPort, out fromPortY);
            var toPort   = e.ToPort   >= 0 && to.TryGetPortY(e.ToPort, out toPortY);

            var dx = toCenterX - fromCenterX;
            var dy = toCenterY - fromCenterY;

            if (fromPort || toPort || Math.Abs(dx) >= Math.Abs(dy))
            {
                var fy = fromPort ? fromPortY : fromCenterY;
                var ty = toPort   ? toPortY   : toCenterY;

                int fromSide, toSide;

                if ((fromPort || toPort) && Math.Abs(dx) < (from.MeasuredWidth + to.MeasuredWidth) / 2)
                {
                    // One above the other: leave and enter on the right, as a bracket.
                    fromSide = SIDE_RIGHT;
                    toSide   = SIDE_RIGHT;
                }
                else
                {
                    fromSide = dx >= 0 ? SIDE_RIGHT : SIDE_LEFT;
                    toSide   = dx >= 0 ? SIDE_LEFT  : SIDE_RIGHT;
                }

                // A port end is the centre of its dot; any other end is on the box's outline.
                var fromInset = fromPort ? from.PortInset : 0;
                var toInset   = toPort   ? to.PortInset   : 0;
                e.Start.Set(fromSide, fromSide == SIDE_RIGHT ? from.X + from.MeasuredWidth - fromInset : from.X + fromInset, fy, fromPort);
                e.End.Set(toSide,     toSide   == SIDE_RIGHT ? to.X + to.MeasuredWidth - toInset       : to.X + toInset,     ty, toPort);
            }
            else
            {
                var down = dy >= 0;
                e.Start.Set(down ? SIDE_BOTTOM : SIDE_TOP, fromCenterX, down ? from.Y + from.MeasuredHeight : from.Y, false);
                e.End.Set(down ? SIDE_TOP : SIDE_BOTTOM,   toCenterX,   down ? to.Y : to.Y + to.MeasuredHeight,       false);
            }
        }

        private static void Attach(EdgeEnd end)
        {
            var shape = end.Shape;

            if (end.OnPort)
            {
                shape.UsePort(end.IsStart ? end.Edge.FromPort : end.Edge.ToPort, end.Side == SIDE_RIGHT);
                return;
            }

            var ends = shape.Sides[end.Side];
            if (ends is null) shape.Sides[end.Side] = ends = new List<EdgeEnd>();
            ends.Add(end);
        }

        private static void Spread(Shape shape, int side, List<EdgeEnd> ends)
        {
            var vertical = side == SIDE_LEFT || side == SIDE_RIGHT;

            // Ordered by where the other end is, so the edges fan out without crossing each other.
            ends.Sort((a, b) => vertical ? a.Other.BaseY.CompareTo(b.Other.BaseY) : a.Other.BaseX.CompareTo(b.Other.BaseX));

            var length = vertical ? shape.MeasuredHeight : shape.MeasuredWidth;
            var step   = Math.Min(18, length * 0.7 / (ends.Count - 1));
            var first  = -step * (ends.Count - 1) / 2;

            for (int i = 0; i < ends.Count; i++)
            {
                var offset = first + i * step;
                if (vertical) ends[i].Y = ends[i].BaseY + offset;
                else          ends[i].X = ends[i].BaseX + offset;
            }
        }

        /// <summary>The point <paramref name="distance"/> out from the shape on the end's side.</summary>
        private static void Outwards(EdgeEnd end, double distance, out double x, out double y)
        {
            x = end.X;
            y = end.Y;

            switch (end.Side)
            {
                case SIDE_RIGHT:  x += distance; break;
                case SIDE_LEFT:   x -= distance; break;
                case SIDE_BOTTOM: y += distance; break;
                default:          y -= distance; break;
            }
        }

        private static void DrawEdge(CanvasRenderingContext2D ctx, Edge edge, DiagramPalette p, double z, double vx0, double vy0, double vx1, double vy1, bool highlighted)
        {
            var arrowLength = Math.Max(7, 4 / z);
            var endArrow    = edge.Arrow != DiagramArrow.None;
            var startArrow  = edge.Arrow == DiagramArrow.Both;

            // A line leaves from the centre of a port's dot (drawn over it), or from a little off the box. An arrowhead is
            // never under a dot: its tip stops at the dot's rim.
            var startGap = startArrow ? (edge.Start.OnPort ? PORT_RADIUS + 1 : 4) + arrowLength : edge.Start.OnPort ? 0 : 4;
            var endGap   = endArrow   ? (edge.End.OnPort   ? PORT_RADIUS + 1 : 4) + arrowLength : edge.End.OnPort   ? 0 : 4;

            Outwards(edge.Start, startGap, out var sx, out var sy);
            Outwards(edge.End, endGap, out var ex, out var ey);

            double c1x, c1y, c2x, c2y;

            if (edge.Start.Side == SIDE_RIGHT && edge.End.Side == SIDE_RIGHT)
            {
                // The bracket of two boxes one above the other.
                var reach = Math.Max(sx, ex) + 40 + Math.Abs(ey - sy) * 0.15;
                c1x = reach;
                c1y = sy;
                c2x = reach;
                c2y = ey;
            }
            else
            {
                var span = edge.Start.Side == SIDE_LEFT || edge.Start.Side == SIDE_RIGHT ? Math.Abs(ex - sx) : Math.Abs(ey - sy);
                var bend = Math.Min(80, Math.Max(24, span / 2));
                Outwards(edge.Start, startGap + bend, out c1x, out c1y);
                Outwards(edge.End, endGap + bend, out c2x, out c2y);
            }

            // Culled when the curve's control box misses the view.
            var minX = Math.Min(Math.Min(sx, ex), Math.Min(c1x, c2x)) - arrowLength;
            var maxX = Math.Max(Math.Max(sx, ex), Math.Max(c1x, c2x)) + arrowLength;
            var minY = Math.Min(Math.Min(sy, ey), Math.Min(c1y, c2y)) - arrowLength;
            var maxY = Math.Max(Math.Max(sy, ey), Math.Max(c1y, c2y)) + arrowLength;
            if (maxX < vx0 || minX > vx1 || maxY < vy0 || minY > vy1) return;

            var color = highlighted ? p.Primary : string.IsNullOrEmpty(edge.Color) ? p.Line : edge.Color;

            var progress = ProgressOf(edge);

            // Between two shapes with a status the edge says how far the work has come; a colour of the caller's is kept
            if (progress != EdgeProgress.None && !highlighted && string.IsNullOrEmpty(edge.Color))
            {
                color = progress == EdgeProgress.Flowing ? p.Running : progress == EdgeProgress.Passed ? p.Muted : p.Line;
            }

            ctx.strokeStyle = color;
            ctx.fillStyle   = color;
            ctx.lineWidth   = Math.Max(highlighted || progress == EdgeProgress.Flowing || progress == EdgeProgress.Passed ? 2.2 : 1.5, 1 / z);

            if (progress == EdgeProgress.Flowing)
            {
                ctx.setLineDash(new double[] { 8, 6 });
                ctx.lineDashOffset = p.Flows ? -(Transpose.Script.Write<double>("performance.now()") / 40 % 14) : 0;
            }
            else if (progress == EdgeProgress.Waiting && edge.Line == DiagramLine.Solid)
            {
                ctx.setLineDash(new double[] { 3, 5 });
            }
            else switch (edge.Line)
            {
                case DiagramLine.Dashed: ctx.setLineDash(new double[] { 6, 4 }); break;
                case DiagramLine.Dotted: ctx.setLineDash(new double[] { 2, 3 }); break;
                default:                 ctx.setLineDash(new double[0]); break;
            }

            ctx.beginPath();
            ctx.moveTo(sx, sy);
            ctx.bezierCurveTo(c1x, c1y, c2x, c2y, ex, ey);
            ctx.stroke();
            ctx.setLineDash(new double[0]);
            ctx.lineDashOffset = 0;

            // The head points along the side's normal, so it meets the box square whatever the curve did on the way.
            if (endArrow) DrawArrowhead(ctx, ex, ey, InwardAngle(edge.End.Side), arrowLength);
            if (startArrow) DrawArrowhead(ctx, sx, sy, InwardAngle(edge.Start.Side), arrowLength);

            if (!string.IsNullOrEmpty(edge.Label) && z * 11 >= 6)
            {
                // The label sits on the curve's midpoint, on a plate of the background so the line does not run through it.
                var mx = 0.125 * sx + 0.375 * c1x + 0.375 * c2x + 0.125 * ex;
                var my = 0.125 * sy + 0.375 * c1y + 0.375 * c2y + 0.125 * ey;
                ctx.font = "11px " + p.Font;
                var tw = ctx.measureText(edge.Label).width;
                RoundRect(ctx, mx - tw / 2 - 6, my - 9, tw + 12, 18, 9);
                ctx.fillStyle = p.Background;
                ctx.fill();
                ctx.lineWidth   = 1 / z;
                ctx.strokeStyle = p.Border;
                ctx.stroke();
                ctx.fillStyle    = highlighted ? p.Primary : p.Muted;
                ctx.textAlign    = "center";
                ctx.textBaseline = "middle";
                ctx.fillText(edge.Label, mx, my + 0.5);
            }
        }

        /// <summary>The direction pointing into a shape through <paramref name="side"/>.</summary>
        private static double InwardAngle(int side)
        {
            switch (side)
            {
                case SIDE_RIGHT:  return Math.PI;
                case SIDE_LEFT:   return 0;
                case SIDE_BOTTOM: return -Math.PI / 2;
                default:          return Math.PI / 2;
            }
        }

        private static void DrawArrowhead(CanvasRenderingContext2D ctx, double x, double y, double angle, double length)
        {
            var tipX = x + Math.Cos(angle) * length;
            var tipY = y + Math.Sin(angle) * length;

            ctx.beginPath();
            ctx.moveTo(tipX, tipY);
            ctx.lineTo(tipX - Math.Cos(angle - Math.PI / 6) * length, tipY - Math.Sin(angle - Math.PI / 6) * length);
            ctx.lineTo(tipX - Math.Cos(angle + Math.PI / 6) * length, tipY - Math.Sin(angle + Math.PI / 6) * length);
            ctx.closePath();
            ctx.fill();
        }

        // ── pointer ──────────────────────────────────────────────────────

        private Shape HitTest(double wx, double wy)
        {
            for (int i = _shapes.Count - 1; i >= 0; i--)
            {
                if (_shapes[i].Contains(wx, wy)) return _shapes[i];
            }
            return null;
        }

        private bool IsOutsideSurface(EventTarget target)
        {
            var node = target.As<Transpose.Core.dom.Node>();
            if (_openBox is object && _openBox.contains(node)) return true;
            if (_controls is object && _controls.contains(node)) return true;
            return false;
        }

        private void LocalPoint(MouseEvent e, out double x, out double y)
        {
            var r = _container.getBoundingClientRect().As<DOMRect>();
            x = e.clientX - r.left;
            y = e.clientY - r.top;
        }

        private void HookPointerEvents()
        {
            double startX = 0, startY = 0, origX = 0, origY = 0;
            bool   moved  = false, panning = false, pressed = false;
            Shape  target = null;

            _container.addEventListener("pointerdown", (Action<Event>)(ev =>
            {
                var me = ev.As<MouseEvent>();
                if (me.button != 0 || IsOutsideSurface(ev.target)) return;

                LocalPoint(me, out var lx, out var ly);
                target  = HitTest((lx - _offsetX) / _zoom, (ly - _offsetY) / _zoom);
                panning = target is null && _panEnabled;
                if (target is null && !panning) return;

                pressed = true;
                moved   = false;
                startX  = me.clientX;
                startY  = me.clientY;
                origX   = target is object ? target.X : _offsetX;
                origY   = target is object ? target.Y : _offsetY;

                Transpose.Script.Write("try { {0}.setPointerCapture({1}.pointerId); } catch (e) { }", _container, ev);
                if (panning) _container.classList.add("tss-diagram-panning");
                me.preventDefault();
            }));

            _container.addEventListener("pointermove", (Action<Event>)(ev =>
            {
                var me = ev.As<MouseEvent>();

                if (!pressed)
                {
                    if (IsOutsideSurface(ev.target)) return;
                    LocalPoint(me, out var hx, out var hy);
                    var over = HitTest((hx - _offsetX) / _zoom, (hy - _offsetY) / _zoom);
                    if (over != _hover)
                    {
                        _hover = over;
                        _container.UpdateClassIf(over is object && over.HasChild, "tss-diagram-over-opens");
                        RequestRender();
                    }
                    return;
                }

                var dx = me.clientX - startX;
                var dy = me.clientY - startY;

                if (!moved && Math.Abs(dx) + Math.Abs(dy) > 3)
                {
                    moved = true;
                    if (target is object)
                    {
                        _dragging = target;
                        target.IsPinned = true;
                        if (target.IsBuilt) target.Render().classList.add("tss-diagram-node-dragging");
                    }
                }

                if (!moved) return;

                if (target is object)
                {
                    target.MoveTo(origX + dx / _zoom, origY + dy / _zoom);
                }
                else
                {
                    _offsetX    = origX + dx;
                    _offsetY    = origY + dy;
                    _userPanned = true;
                }

                RequestRender();
            }));

            Action<Event> release = ev =>
            {
                if (!pressed) return;
                pressed = false;
                _container.classList.remove("tss-diagram-panning");

                var shape = target;
                target = null;

                if (shape is object)
                {
                    if (shape.IsBuilt) shape.Render().classList.remove("tss-diagram-node-dragging");
                    _dragging = null;

                    if (moved)
                    {
                        ShapeMoved?.Invoke(shape);
                    }
                    else if (ev.type == "pointerup")
                    {
                        shape.RaiseClick(ev.As<MouseEvent>());
                        if (shape.HasChild) OpenChild(shape).FireAndForget();
                    }
                }

                RequestRender();
            };

            _container.addEventListener("pointerup", release);
            _container.addEventListener("pointercancel", release);

            _container.addEventListener("pointerleave", (Action<Event>)(ev =>
            {
                if (pressed || _hover is null) return;
                _hover = null;
                RequestRender();
            }));

            _container.addEventListener("contextmenu", (Action<Event>)(ev =>
            {
                if (IsOutsideSurface(ev.target)) return;
                var me = ev.As<MouseEvent>();
                LocalPoint(me, out var cx, out var cy);
                HitTest((cx - _offsetX) / _zoom, (cy - _offsetY) / _zoom)?.RaiseContextMenu(me);
            }));

            _container.addEventListener("dblclick", (Action<Event>)(ev =>
            {
                if (IsOutsideSurface(ev.target)) return;
                var me = ev.As<MouseEvent>();
                LocalPoint(me, out var cx, out var cy);
                if (HitTest((cx - _offsetX) / _zoom, (cy - _offsetY) / _zoom) is null)
                {
                    _userPanned = false;
                    FitToView();
                }
            }));

            _container.addEventListener("wheel", (Action<Event>)(ev =>
            {
                if (IsOutsideSurface(ev.target)) return;
                var we = ev.As<WheelEvent>();
                if (!_wheelZoom && !we.ctrlKey) return;

                we.preventDefault();
                LocalPoint(we, out var wx, out var wy);
                var scale = we.deltaMode == 1 ? 0.05 : we.deltaMode == 2 ? 1 : 0.002;
                ZoomAround(wx, wy, Math.Pow(2, -we.deltaY * scale * (we.ctrlKey ? 3 : 1)));
            }), new AddEventListenerOptions { passive = false });
        }
    }
}
