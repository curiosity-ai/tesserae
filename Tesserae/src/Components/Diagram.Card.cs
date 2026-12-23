using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    public partial class Diagram
    {
        /// <summary>
        /// A box on a <see cref="Diagram"/>: a header (icon, title, subtitle, badge) over rows, each row with a port on either
        /// side that an edge can start or end at - a class with its members, a table with its columns, an application with
        /// its interfaces. Its size is computed from its rows, not measured, and its element is built only when it first
        /// comes into view, so a diagram can hold thousands.
        /// </summary>
        [Transpose.Name("tss.DiagramCard")]
        public sealed class Card : Shape
        {
            internal const double ROW_HEIGHT         = 24;
            internal const double HEADER_HEIGHT      = 40;
            internal const double HEADER_WITH_SUB    = 52;
            internal const double ROWS_PADDING       = 6;
            internal const double CARD_BORDER        = 1;  // .tss-diagram-card's border
            internal const double ROWS_RULE          = 1;  // .tss-diagram-card-rows' border-top
            internal const double MIN_WIDTH          = 160;
            internal const double MAX_WIDTH          = 440;
            internal const double CARD_ICON          = 16; // .tss-diagram-card-icon
            internal const double OPENS_ICON         = 12; // .tss-diagram-card-opens
            internal const double SLACK              = 4;  // a web font that arrives after the measurement draws a little wider
            internal const int    DEFAULT_MAX_ROWS   = 14;

            private readonly List<Row> _rows = new List<Row>();
            private          HTMLElement _element;
            private          string      _title;
            private          string      _subtitle;
            private          string      _badge;
            private          UIcons?     _icon;
            private          string      _accent;
            private          DiagramCardKind _kind;
            private          double?     _fixedWidth;
            private          int         _maxRows = DEFAULT_MAX_ROWS;
            // The rows with an edge on their left or right dot, as the last routing pass attached them; the next pass collects into the second pair.
            private readonly HashSet<int>  _portsLeft      = new HashSet<int>();
            private readonly HashSet<int>  _portsRight     = new HashSet<int>();
            private readonly HashSet<int>  _nextPortsLeft  = new HashSet<int>();
            private readonly HashSet<int>  _nextPortsRight = new HashSet<int>();
            private          HTMLElement[] _leftDots       = new HTMLElement[0];
            private          HTMLElement[] _rightDots      = new HTMLElement[0];

            /// <summary>One row of a card.</summary>
            public sealed class Row
            {
                internal Row(string text, string detail, string marker, string key)
                {
                    Text   = text;
                    Detail = detail;
                    Marker = marker;
                    Key    = key;
                }

                /// <summary>The row's main text (a member, a column).</summary>
                public string Text   { get; }

                /// <summary>The text at the row's right edge (a type).</summary>
                public string Detail { get; }

                /// <summary>A short mark before the text: <c>PK</c>, <c>FK</c>, <c>+</c>, <c>-</c>, <c>#</c>.</summary>
                public string Marker { get; }

                /// <summary>The name a port of this row is found by (the text when not given).</summary>
                public string Key    { get; }
            }

            /// <summary>Initializes a card with a title and what it stands for (<see cref="CardKind"/>).</summary>
            public Card(string title, DiagramCardKind kind = DiagramCardKind.Default)
            {
                _title = title ?? "";
                _kind  = kind;
                OverflowTooltip.EnsureListening();
                MoveTo(0, 0);
                ComputeSize();
            }

            /// <inheritdoc />
            public override string Title => _title;

            /// <summary>What the card stands for.</summary>
            public DiagramCardKind CardKind => _kind;

            /// <summary>The rows, in order.</summary>
            public IReadOnlyList<Row> Rows => _rows;

            internal override bool IsBuilt => _element is object;

            internal override bool NeedsMeasuring => false;

            /// <summary>Sets the title.</summary>
            public Card SetTitle(string title)
            {
                _title = title ?? "";
                return Changed(true);
            }

            /// <summary>A second line under the title (a technology, a path, a stereotype).</summary>
            public Card Subtitle(string subtitle)
            {
                _subtitle = subtitle;
                return Changed(true);
            }

            /// <summary>A short tag at the header's right edge (a language, a status).</summary>
            public Card Badge(string badge)
            {
                _badge = badge;
                return Changed(true);
            }

            /// <summary>What the card stands for: sets the default icon and accent.</summary>
            public Card Kind(DiagramCardKind kind)
            {
                _kind = kind;
                return Changed(false);
            }

            /// <summary>The header icon, instead of the kind's.</summary>
            public Card Icon(UIcons icon)
            {
                _icon = icon;
                return Changed(false);
            }

            /// <summary>The accent colour of the header band and of the card when drawn small, instead of the kind's.</summary>
            public Card Accent(string color)
            {
                _accent = color;
                return Changed(false);
            }

            /// <summary>
            /// Fixes the card's width in diagram pixels. By default it is as wide as its header and rows need, between 160 and
            /// 440; text past that is cut short with an ellipsis and shown whole in a tooltip.
            /// </summary>
            public Card CardWidth(double width)
            {
                _fixedWidth = Math.Max(80, width);
                return Changed(true);
            }

            /// <summary>How many rows are shown before the rest are summed up as "+N more" (14 by default).</summary>
            public Card MaxRows(int rows)
            {
                _maxRows = Math.Max(0, rows);
                return Changed(true);
            }

            /// <summary>Adds a row: its text, the detail at its right edge, a marker before it, and the key its port is found by.</summary>
            public Card AddRow(string text, string detail = null, string marker = null, string key = null)
            {
                _rows.Add(new Row(text ?? "", detail, marker, key));
                return Changed(true);
            }

            /// <summary>The port of a row, by its key or text (case-insensitive), to connect an edge to.</summary>
            public Port Port(string keyOrText)
            {
                for (int i = 0; i < _rows.Count; i++)
                {
                    var r = _rows[i];

                    if (string.Equals(r.Key ?? r.Text, keyOrText, StringComparison.OrdinalIgnoreCase) || string.Equals(r.Text, keyOrText, StringComparison.OrdinalIgnoreCase))
                    {
                        return new Port(this, i);
                    }
                }

                throw new ArgumentException($"The card '{_title}' has no row '{keyOrText}'.");
            }

            /// <summary>The port of a row, by its index.</summary>
            public Port Port(int row)
            {
                if (row < 0 || row >= _rows.Count) throw new ArgumentOutOfRangeException(nameof(row));
                return new Port(this, row);
            }

            /// <summary>
            /// Pins the card to an explicit position (in diagram coordinates), excluding it from the automatic layout.
            /// </summary>
            public Card At(double x, double y)
            {
                SetPinned(x, y);
                return this;
            }

            /// <summary>Makes a click on the card open <paramref name="child"/> inside it.</summary>
            public Card Opens(string title, Diagram child) => Opens(title, () => Task.FromResult(child));

            /// <summary>Makes a click on the card open a child diagram, built (or fetched) the first time it is opened.</summary>
            public Card Opens(string title, Func<Task<Diagram>> child)
            {
                SetChild(title, child);
                return Changed(true);
            }

            /// <summary>Registers a callback invoked when the card is clicked (not fired after dragging).</summary>
            public Card OnClick(ComponentEventHandler<Card, MouseEvent> onClick)
            {
                AddClick(onClick);
                return this;
            }

            /// <summary>Registers a callback invoked when the card is clicked (not fired after dragging).</summary>
            public Card OnClick(Action action) => OnClick((_, e) => action.Invoke());

            /// <summary>Registers a callback invoked when the context menu event fires on the card.</summary>
            public Card OnContextMenu(ComponentEventHandler<Card, MouseEvent> onContextMenu)
            {
                AddContextMenu(onContextMenu);
                return this;
            }

            /// <summary>
            /// Says where the work the shape stands for is, with an icon on its corner. The edges between two shapes that have
            /// one show progress: solid behind what is done, moving into what runs, dashed ahead of what has not begun. Call it
            /// again as the work goes on. Null takes it away.
            /// </summary>
            public Card Status(WorkStatus? status)
            {
                SetState(status);
                return this;
            }

            /// <summary>Renders the card's element, building it the first time.</summary>
            public override HTMLElement Render()
            {
                if (_element is null) Build();
                return _element;
            }

            internal int ShownRows => _rows.Count <= _maxRows ? _rows.Count : _maxRows;

            internal bool HasMoreRow => _rows.Count > _maxRows;

            internal double HeaderHeight => string.IsNullOrEmpty(_subtitle) ? HEADER_HEIGHT : HEADER_WITH_SUB;

            internal override void ComputeSize()
            {
                var lines = ShownRows + (HasMoreRow ? 1 : 0);
                MeasuredWidth  = _fixedWidth ?? AutoWidth();
                MeasuredHeight = CARD_BORDER * 2 + HeaderHeight + (lines > 0 ? ROWS_RULE + lines * ROW_HEIGHT + ROWS_PADDING * 2 : 0);
                HasSize        = true;
            }

            /// <summary>The width the header and the shown rows need, from their texts in the theme's fonts, clamped to MIN_WIDTH..MAX_WIDTH.</summary>
            private double AutoWidth()
            {
                // .tss-diagram-card-header: 12px left and 10px right padding, 8px gaps, the icon, the titles, the badge (6px padding a side), the opens icon
                var titles = Math.Max(CardMetrics.Width(CardMetrics.Part.Title, _title), CardMetrics.Width(CardMetrics.Part.Subtitle, _subtitle));
                var header = 12 + CARD_ICON + 8 + titles + 10;

                if (!string.IsNullOrEmpty(_badge)) header += 8 + CardMetrics.Width(CardMetrics.Part.Badge, _badge) + 12;
                if (ChildLoader is object)         header += 8 + OPENS_ICON;

                var width = header;

                for (int i = 0; i < ShownRows; i++)
                {
                    // .tss-diagram-card-row: 12px padding a side, 6px gaps, a marker at least 16px wide, the detail at most 45% of the row
                    var r      = _rows[i];
                    var detail = CardMetrics.Width(CardMetrics.Part.Detail, r.Detail);
                    var row    = 24 + CardMetrics.Width(CardMetrics.Part.Text, r.Text);

                    if (!string.IsNullOrEmpty(r.Marker)) row += Math.Max(16, CardMetrics.Width(CardMetrics.Part.Marker, r.Marker)) + 6;
                    if (detail > 0)                      row  = Math.Max(row + 6 + detail, 24 + detail / 0.45);

                    width = Math.Max(width, row);
                }

                return Math.Ceiling(Math.Min(MAX_WIDTH, Math.Max(MIN_WIDTH, width + CARD_BORDER * 2 + SLACK)));
            }

            internal override bool TryGetPortY(int port, out double y)
            {
                if (port < 0 || port >= _rows.Count)
                {
                    y = 0;
                    return false;
                }

                // A port behind the "+N more" row ends at that row.
                var line = port < ShownRows ? port : ShownRows;
                y = Y + CARD_BORDER + HeaderHeight + ROWS_RULE + ROWS_PADDING + line * ROW_HEIGHT + ROW_HEIGHT / 2;
                return true;
            }

            // A port's dot hangs off its row, which sits inside the card's border.
            internal override double PortInset => CARD_BORDER;

            internal override void BeginPorts()
            {
                _nextPortsLeft.Clear();
                _nextPortsRight.Clear();
            }

            internal override void UsePort(int port, bool right)
            {
                // A port behind the "+N more" row is drawn on that row.
                var line = port < ShownRows ? port : ShownRows;
                if (right) _nextPortsRight.Add(line);
                else       _nextPortsLeft.Add(line);
            }

            /// <summary>Lights the dots the edges are attached to now; only the dots that changed are touched.</summary>
            internal override void EndPorts()
            {
                Sync(_portsLeft,  _nextPortsLeft,  _leftDots);
                Sync(_portsRight, _nextPortsRight, _rightDots);
            }

            private static void Sync(HashSet<int> current, HashSet<int> next, HTMLElement[] dots)
            {
                if (current.SetEquals(next)) return;

                foreach (var i in current)
                {
                    if (!next.Contains(i) && i < dots.Length) dots[i].classList.remove("tss-diagram-port-connected");
                }

                foreach (var i in next)
                {
                    if (!current.Contains(i) && i < dots.Length) dots[i].classList.add("tss-diagram-port-connected");
                }

                current.Clear();
                foreach (var i in next) current.Add(i);
            }

            internal override void OnChildChanged() => Changed(false);

            internal static UIcons IconOf(DiagramCardKind kind)
            {
                switch (kind)
                {
                    case DiagramCardKind.Application: return UIcons.Apps;
                    case DiagramCardKind.Service:     return UIcons.Cube;
                    case DiagramCardKind.Component:   return UIcons.Box;
                    case DiagramCardKind.Database:    return UIcons.Database;
                    case DiagramCardKind.Table:       return UIcons.Table;
                    case DiagramCardKind.Class:       return UIcons.BracketsCurly;
                    case DiagramCardKind.Interface:   return UIcons.Link;
                    case DiagramCardKind.Queue:       return UIcons.Inbox;
                    case DiagramCardKind.External:    return UIcons.Globe;
                    case DiagramCardKind.Actor:       return UIcons.User;
                    case DiagramCardKind.Note:        return UIcons.Note;
                    default:                          return UIcons.Layers;
                }
            }

            internal static string KindClass(DiagramCardKind kind) => "tss-diagram-card-" + kind.ToString().ToLower();

            /// <summary>The accent drawn on the canvas: the caller's, or the kind's from the palette.</summary>
            private string CanvasAccent(DiagramPalette p)
            {
                if (!string.IsNullOrEmpty(_accent)) return _accent;

                switch (_kind)
                {
                    case DiagramCardKind.Application: return p.Primary;
                    case DiagramCardKind.Database:
                    case DiagramCardKind.Table:       return p.Success;
                    case DiagramCardKind.External:
                    case DiagramCardKind.Actor:       return p.Warning;
                    case DiagramCardKind.Queue:       return p.Danger;
                    default:                          return p.Muted;
                }
            }

            /// <summary>Sizes the card again from its texts, after the fonts they are measured in changed.</summary>
            internal void Remeasure() => Changed(true);

            private Card Changed(bool resized)
            {
                if (resized)
                {
                    ComputeSize();
                    Owner?.RequestAutoArrange();
                }

                if (_element is object) Build();
                Owner?.RequestRender();
                return this;
            }

            private void Build()
            {
                var header = Div(Att("tss-diagram-card-header"));
                header.appendChild(I(Att($"tss-diagram-card-icon {Tesserae.Icon.Transform(_icon ?? IconOf(_kind), UIconsWeight.Regular)}")));

                var titles = Div(Att("tss-diagram-card-titles"));
                titles.appendChild(Div(Att("tss-diagram-card-title " + OverflowTooltip.OptInClass, text: _title)));
                if (!string.IsNullOrEmpty(_subtitle)) titles.appendChild(Div(Att("tss-diagram-card-subtitle " + OverflowTooltip.OptInClass, text: _subtitle)));
                header.appendChild(titles);

                if (!string.IsNullOrEmpty(_badge)) header.appendChild(Span(Att("tss-diagram-card-badge", text: _badge)));
                if (ChildLoader is object) header.appendChild(I(Att($"tss-diagram-card-opens {Tesserae.Icon.Transform(UIcons.Expand, UIconsWeight.Regular)}")));

                var el = Div(Att($"tss-diagram-shape tss-diagram-card {KindClass(_kind)}"));
                el.appendChild(header);

                if (_rows.Count > 0)
                {
                    var rows  = Div(Att("tss-diagram-card-rows"));
                    var lines = ShownRows + (HasMoreRow ? 1 : 0);
                    _leftDots  = new HTMLElement[lines];
                    _rightDots = new HTMLElement[lines];

                    for (int i = 0; i < ShownRows; i++)
                    {
                        var r   = _rows[i];
                        var row = Div(Att("tss-diagram-card-row"));
                        row.appendChild(_leftDots[i] = Dot(_portsLeft.Contains(i), right: false));
                        if (!string.IsNullOrEmpty(r.Marker)) row.appendChild(Span(Att("tss-diagram-card-marker", text: r.Marker)));
                        row.appendChild(Span(Att("tss-diagram-card-text " + OverflowTooltip.OptInClass, text: r.Text)));
                        if (!string.IsNullOrEmpty(r.Detail)) row.appendChild(Span(Att("tss-diagram-card-detail " + OverflowTooltip.OptInClass, text: r.Detail)));
                        row.appendChild(_rightDots[i] = Dot(_portsRight.Contains(i), right: true));
                        rows.appendChild(row);
                    }

                    if (HasMoreRow)
                    {
                        var more = Div(Att("tss-diagram-card-row tss-diagram-card-more", text: $"+{_rows.Count - _maxRows} more"));
                        more.appendChild(_leftDots[ShownRows] = Dot(_portsLeft.Contains(ShownRows), right: false));
                        more.appendChild(_rightDots[ShownRows] = Dot(_portsRight.Contains(ShownRows), right: true));
                        rows.appendChild(more);
                    }

                    el.appendChild(rows);
                }

                if (!string.IsNullOrEmpty(_accent)) el.style.setProperty("--tss-diagram-accent", _accent);
                el.UpdateClassIf(ChildLoader is object, "tss-diagram-shape-opens");
                el.style.width  = MeasuredWidth + "px";
                el.style.height = MeasuredHeight + "px";
                el.style.left   = X + "px";
                el.style.top    = Y + "px";

                if (_element is object && _element.parentElement is object) _element.parentElement.replaceChild(el, _element);
                _element = el;
                ApplyState();
            }

            private static HTMLElement Dot(bool connected, bool right)
                => Span(Att("tss-diagram-port " + (right ? "tss-diagram-port-right" : "tss-diagram-port-left") + (connected ? " tss-diagram-port-connected" : "")));

            internal override void DrawOnCanvas(CanvasRenderingContext2D ctx, DiagramPalette p, double zoom)
            {
                var accent = CanvasAccent(p);
                var w = MeasuredWidth;
                var h = MeasuredHeight;
                var hh = CARD_BORDER + HeaderHeight;

                RoundRect(ctx, X, Y, w, h, 8);
                ctx.fillStyle = p.Background;
                ctx.fill();
                ctx.strokeStyle = p.Border;
                ctx.lineWidth   = 1 / zoom;
                ctx.stroke();

                // The header band in the kind's accent, so a zoomed-out diagram still says what each box is.
                ctx.save();
                RoundRect(ctx, X, Y, w, h, 8);
                ctx.clip();
                ctx.fillStyle   = accent;
                ctx.globalAlpha = 0.16;
                ctx.fillRect(X, Y, w, hh);
                ctx.globalAlpha = 1;
                ctx.fillRect(X, Y, 4, hh);
                ctx.restore();

                if (zoom * 14 >= 5)
                {
                    ctx.fillStyle    = p.Foreground;
                    ctx.font         = "600 14px " + p.Font;
                    ctx.textAlign    = "left";
                    ctx.textBaseline = "middle";
                    ctx.fillText(Fit(ctx, _title, w - 24), X + 14, Y + (string.IsNullOrEmpty(_subtitle) ? hh / 2 : 18));
                }

                if (zoom * ROW_HEIGHT >= 6 && _rows.Count > 0)
                {
                    ctx.font      = "12px " + p.Font;
                    ctx.fillStyle = p.Muted;
                    var lines = ShownRows;

                    for (int i = 0; i < lines; i++)
                    {
                        var ry = Y + hh + ROWS_RULE + ROWS_PADDING + i * ROW_HEIGHT + ROW_HEIGHT / 2;
                        ctx.fillText(Fit(ctx, _rows[i].Text, w - 28), X + 14, ry);
                    }
                }
                else if (_rows.Count > 0)
                {
                    // Too small to read: the rows are a few grey bars, so a tall card still reads as one with members.
                    ctx.fillStyle = p.Border;
                    var bars = Math.Min(ShownRows, 6);
                    var step = (h - hh - ROWS_PADDING * 2) / Math.Max(1, bars);

                    for (int i = 0; i < bars; i++)
                    {
                        ctx.fillRect(X + 12, Y + hh + ROWS_PADDING + i * step + step * 0.35, (w - 24) * (0.45 + 0.4 * ((i * 37) % 10) / 10.0), Math.Max(1 / zoom, step * 0.3));
                    }
                }
            }

            private static string Fit(CanvasRenderingContext2D ctx, string text, double width)
            {
                if (string.IsNullOrEmpty(text) || ctx.measureText(text).width <= width) return text;

                var lo = 0;
                var hi = text.Length;

                while (lo < hi)
                {
                    var mid = (lo + hi + 1) / 2;
                    if (ctx.measureText(text.Substring(0, mid) + "…").width <= width) lo = mid;
                    else hi = mid - 1;
                }

                return text.Substring(0, lo) + "…";
            }
        }

        /// <summary>A row of a <see cref="Card"/> that an edge can start or end at.</summary>
        public sealed class Port
        {
            internal Port(Card card, int row)
            {
                Card = card;
                Row  = row;
            }

            /// <summary>The card the port is on.</summary>
            public Card Card { get; }

            /// <summary>The row index.</summary>
            public int  Row  { get; }
        }
    }
}
