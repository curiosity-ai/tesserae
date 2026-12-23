using System;
using System.Linq;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    public partial class Diagram
    {
        private const double PAN_STEP = 60;

        private HTMLElement _live;
        private Shape       _cursor;
        private bool        _cursorShown;
        private double      _flowTimeout;

        private enum EdgeProgress { None, Passed, Flowing, Waiting }

        // Only an edge between two shapes that say where their work stands says anything about it
        private static EdgeProgress ProgressOf(Edge edge)
        {
            if (!edge.From.State.HasValue || !edge.To.State.HasValue) return EdgeProgress.None;

            switch (edge.To.State.Value)
            {
                case WorkStatus.Running: return EdgeProgress.Flowing;
                case WorkStatus.Idle:
                case WorkStatus.Queued:  return EdgeProgress.Waiting;
                default:                 return edge.From.State == WorkStatus.Done ? EdgeProgress.Passed : EdgeProgress.Waiting;
            }
        }

        // An edge into running work moves, a few frames a second, and only while the diagram is on screen to be seen.
        private void KeepFlowing(DiagramPalette palette)
        {
            if (_flowTimeout != 0 || !palette.Flows || !_edges.Any(e => ProgressOf(e) == EdgeProgress.Flowing)) return;

            _flowTimeout = window.setTimeout(_ => Flow(), 60);
        }

        private void Flow()
        {
            _flowTimeout = 0;
            if (!_container.IsMounted()) return;

            var r = _container.getBoundingClientRect().As<DOMRect>();

            if (r.bottom < 0 || r.right < 0 || r.top > window.innerHeight || r.left > window.innerWidth)
            {
                _flowTimeout = window.setTimeout(_ => Flow(), 500);
                return;
            }

            RequestRender();
        }

        // One tab stop for the whole diagram, as in a chart: a shape out of view has no element to give the focus to. The
        // arrows move a cursor from shape to shape and the live region says the one it is on.
        private void HookKeyboard()
        {
            _live = Div(Att("tss-diagram-live"));
            _live.setAttribute("aria-live", "polite");
            _container.appendChild(_live);

            _container.addEventListener("focus", _ =>
            {
                if (string.IsNullOrEmpty(_container.getAttribute("aria-label"))) _container.setAttribute("aria-label", string.IsNullOrEmpty(_title) ? "Diagram".t() : _title);
            });

            _container.addEventListener("blur", _ => HideCursor());
            _container.addEventListener("pointerdown", _ => HideCursor());
            _container.addEventListener("keydown", e => OnKeyDown(e.As<KeyboardEvent>()));
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            // A button in the diagram, or a child diagram opened inside it, has its own keys
            if (e.target != _container || e.ctrlKey || e.metaKey || e.altKey) return;

            var handled = true;

            switch (e.key)
            {
                case "ArrowRight": Move(1, 0, e.shiftKey);  break;
                case "ArrowLeft":  Move(-1, 0, e.shiftKey); break;
                case "ArrowDown":  Move(0, 1, e.shiftKey);  break;
                case "ArrowUp":    Move(0, -1, e.shiftKey); break;
                case "Home":       MoveTo(_shapes.OrderBy(s => s.X + s.Y).FirstOrDefault()); break;
                case "End":        MoveTo(_shapes.OrderByDescending(s => s.X + s.Y).FirstOrDefault()); break;
                case "+":
                case "=":          ZoomBy(1.4); break;
                case "-":          ZoomBy(1 / 1.4); break;
                case "0":          _userPanned = false; FitToView(); break;
                case "Escape":
                    handled = _cursorShown;
                    HideCursor();
                    break;
                case "Enter":
                case " ":
                    handled = _cursorShown && !e.repeat;
                    if (handled)
                    {
                        _cursor.RaiseClick(MouseEventAt(_cursor, "click"));
                        if (_cursor is object && _cursor.HasChild) OpenChild(_cursor).FireAndForget();
                    }
                    break;
                case "ContextMenu":
                    handled = _cursorShown;
                    if (handled) _cursor.RaiseContextMenu(MouseEventAt(_cursor, "contextmenu"));
                    break;
                default:
                    handled = false;
                    break;
            }

            if (handled) StopEvent(e);
        }

        private MouseEvent MouseEventAt(Shape shape, string type)
        {
            var r = _container.getBoundingClientRect().As<DOMRect>();
            var x = r.left + _offsetX + (shape.X + shape.MeasuredWidth / 2) * _zoom;
            var y = r.top + _offsetY + (shape.Y + shape.MeasuredHeight / 2) * _zoom;

            return Transpose.Script.Write<MouseEvent>("new MouseEvent({0}, { bubbles: true, cancelable: true, clientX: {1}, clientY: {2} })", type, x, y);
        }

        private void Move(int dx, int dy, bool pan)
        {
            if (pan)
            {
                if (!_panEnabled) return;
                _offsetX   -= dx * PAN_STEP;
                _offsetY   -= dy * PAN_STEP;
                _userPanned = true;
                RequestRender();
                return;
            }

            if (_cursor is null || !_cursorShown)
            {
                MoveTo(_cursor ?? _shapes.OrderBy(s => s.X + s.Y).FirstOrDefault());
                return;
            }

            // The nearest shape that way, where being off to the side counts double, so a row or a column is followed first
            var cx   = _cursor.X + _cursor.MeasuredWidth / 2;
            var cy   = _cursor.Y + _cursor.MeasuredHeight / 2;
            var best = double.MaxValue;
            Shape next = null;

            foreach (var s in _shapes)
            {
                if (s == _cursor) continue;

                var ox     = s.X + s.MeasuredWidth / 2 - cx;
                var oy     = s.Y + s.MeasuredHeight / 2 - cy;
                var ahead  = dx != 0 ? ox * dx : oy * dy;
                var beside = Math.Abs(dx != 0 ? oy : ox);
                if (ahead <= 1) continue;

                var distance = ahead + beside * 2;
                if (distance >= best) continue;

                best = distance;
                next = s;
            }

            if (next is object) MoveTo(next);
        }

        private void MoveTo(Shape shape)
        {
            if (shape is null) return;

            _cursor      = shape;
            _cursorShown = true;

            // Brought into view with a margin, and moved no further than that
            const double margin = 24;
            var left   = _offsetX + shape.X * _zoom;
            var top    = _offsetY + shape.Y * _zoom;
            var right  = left + shape.MeasuredWidth * _zoom;
            var bottom = top + shape.MeasuredHeight * _zoom;

            if (right > _container.clientWidth - margin)   _offsetX -= right - _container.clientWidth + margin;
            if (bottom > _container.clientHeight - margin) _offsetY -= bottom - _container.clientHeight + margin;
            if (_offsetX + shape.X * _zoom < margin)       _offsetX  = margin - shape.X * _zoom;
            if (_offsetY + shape.Y * _zoom < margin)       _offsetY  = margin - shape.Y * _zoom;

            var said = shape.Title;
            if (shape.State.HasValue) said += ", " + shape.State.Value.ToText();

            var leads = _edges.Where(e => e.From == shape && e.To != shape).Select(e => e.To.Title).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToArray();
            if (leads.Length > 0) said += ". " + string.Format("Leads to {0}".t(), string.Join(", ", leads));

            _live.textContent = said;
            RequestRender();
        }

        private void HideCursor()
        {
            if (!_cursorShown) return;

            _cursorShown = false;
            if (_cursor is object && !_shapes.Contains(_cursor)) _cursor = null;
            _live.textContent = "";
            RequestRender();
        }

        // On the canvas, around the shape rather than on its element, so it is there however the shape is drawn
        private void DrawCursor(CanvasRenderingContext2D ctx, DiagramPalette p, double z)
        {
            if (!_cursorShown || _cursor is null) return;

            var gap = 5 / z;
            var radius = _cursor is Node ? _cursor.MeasuredHeight / 2 + gap : 10 + gap;

            RoundRect(ctx, _cursor.X - gap, _cursor.Y - gap, _cursor.MeasuredWidth + gap * 2, _cursor.MeasuredHeight + gap * 2, radius);
            ctx.setLineDash(new double[0]);
            ctx.strokeStyle = p.Foreground;
            ctx.lineWidth   = 2.5 / z;
            ctx.stroke();
        }
    }
}
