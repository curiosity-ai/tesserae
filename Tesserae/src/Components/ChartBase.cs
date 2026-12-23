using System;
using System.Collections.Generic;
using System.Linq;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// Where a chart draws its legend.
    /// </summary>
    [Transpose.Name("tss.ChartLegendPosition")]
    public enum ChartLegendPosition
    {
        /// <summary>A horizontal row of swatches above the plot.</summary>
        Top,
        /// <summary>A horizontal row of swatches below the plot.</summary>
        Bottom,
        /// <summary>A vertical column of swatches to the left of the plot.</summary>
        Left,
        /// <summary>A vertical column of swatches to the right of the plot.</summary>
        Right
    }

    /// <summary>
    /// How a cartesian chart draws its category X labels. Whatever the choice, a label longer than its room
    /// is cut with "…" and shows its full text in a tooltip.
    /// </summary>
    [Transpose.Name("tss.ChartCategoryLabels")]
    public enum ChartCategoryLabels
    {
        /// <summary>Level, centred under the slot; a label wider than its slot is cut. The default.</summary>
        Horizontal,
        /// <summary>Turned -45°, the label area growing to fit them, up to 40% of the chart's height.</summary>
        Angled,
        /// <summary>Turned 90°, the label area growing to fit them, up to 40% of the chart's height.</summary>
        Vertical,
        /// <summary>Horizontal when every label fits its slot, angled when one does not.</summary>
        Auto
    }

    /// <summary>
    /// The visible X range of a cartesian chart, reported when the user zooms or pans.
    /// </summary>
    [Transpose.Name("tss.ChartRange")]
    public sealed class ChartRange
    {
        /// <summary>The lowest visible X value.</summary>
        public double Min { get; set; }

        /// <summary>The highest visible X value.</summary>
        public double Max { get; set; }

        /// <summary>True when the chart is back to fitting its data instead of showing an explicit range.</summary>
        public bool IsAutoRange { get; set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="ChartRange"/> class.
        /// </summary>
        public ChartRange(double min, double max, bool isAutoRange)
        {
            Min         = min;
            Max         = max;
            IsAutoRange = isAutoRange;
        }
    }

    /// <summary>
    /// A single named data series for a chart, with an optional explicit color (falling back to the chart palette).
    /// </summary>
    [Transpose.Name("tss.ChartSeries")]
    public sealed class ChartSeries
    {
        /// <summary>The series display name, used in the legend, tooltips and accessibility summary.</summary>
        public string Name { get; set; }

        /// <summary>The series values, one per category/point. <see cref="double.NaN"/> marks a missing sample.</summary>
        public double[] Values { get; set; }

        /// <summary>An optional explicit CSS color; when null the chart assigns a palette color by index.</summary>
        public string Color { get; set; }

        /// <summary>
        /// Optional X positions for this series' values, one per entry in <see cref="Values"/>. Setting these on
        /// any series switches the chart to a continuous X scale, which lets each series carry its own X positions
        /// (irregular sampling, differing time windows, differing point counts) instead of sharing one category list.
        /// </summary>
        public double[] XValues { get; set; }

        /// <summary>The stroke width of this series' line, in pixels (line and area charts).</summary>
        public double LineWidth { get; set; } = 2;

        /// <summary>The opacity of this series' area fill at its peak, fading to near-transparent at the baseline (area charts).</summary>
        public double FillOpacity { get; set; } = 0.45;

        /// <summary>
        /// Initializes a new instance of the <see cref="ChartSeries"/> class.
        /// </summary>
        public ChartSeries(string name, double[] values, string color = null)
        {
            Name   = name;
            Values = values ?? new double[0];
            Color  = color;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ChartSeries"/> class with explicit X positions,
        /// putting the chart on a continuous X scale.
        /// </summary>
        public ChartSeries(string name, double[] xValues, double[] values, string color = null)
        {
            Name    = name;
            Values  = values ?? new double[0];
            Color   = color;
            XValues = xValues;
        }
    }

    /// <summary>The colours of data that has none of its own, shared by everything that draws series.</summary>
    internal static class ChartPalette
    {
        internal static string[] Series() => new[]
        {
            Entry(1, Theme.Colors.Blue600),
            Entry(2, Theme.Colors.Green600),
            Entry(3, Theme.Colors.Orange600),
            Entry(4, Theme.Colors.Purple600),
            Entry(5, Theme.Colors.Red600),
            Entry(6, Theme.Colors.Teal600),
            Entry(7, Theme.Colors.Yellow600),
            Entry(8, Theme.Colors.Neutral600)
        };

        private static string Entry(int index, string fallback) => "var(--tss-chart-series-" + index + ", " + fallback + ")";
    }

    /// <summary>
    /// Shared base for Tesserae's lightweight, dependency-free SVG charts. Handles the responsive SVG surface
    /// (sized 1:1 to its container via a <see cref="ResizeObserver"/>), the series/palette model, observable-driven
    /// re-rendering, theme colors, tooltips (reusing tippy), PNG export and the role="img" accessibility summary.
    /// Mirrors <see cref="Sparkline"/>'s SVG rendering style.
    /// </summary>
    [Transpose.Name("tss.ChartBase")]
    public abstract class ChartBase<T> : IComponent where T : ChartBase<T>
    {
        /// <summary>The SVG namespace used for every chart element.</summary>
        protected const string SvgNs = "http://www.w3.org/2000/svg";

        /// <summary>
        /// Above this many points in a series, per-point markers (and their tooltips) are suppressed: one DOM
        /// node plus one tooltip per sample stops being readable long before it stops being expensive. Use the
        /// spikeline readout instead of markers for dense series.
        /// </summary>
        protected const int MaxMarkersPerSeries = 300;

        /// <summary>The default theme-aware palette (CSS variables that adapt to light/dark mode).</summary>
        /// <remarks>
        /// Each entry reads <c>--tss-chart-series-1</c> … <c>--tss-chart-series-8</c> first and falls back to the
        /// toolkit colour it always was, so a custom theme (see <see cref="ICustomTheme"/>) can recolour every
        /// chart's default series without touching a series an app coloured itself.
        /// </remarks>
        protected static readonly string[] DefaultPalette = ChartPalette.Series();

        /// <summary>The root container element.</summary>
        protected readonly HTMLElement _container;

        /// <summary>The SVG surface that the chart draws into.</summary>
        protected readonly Element _svg;

        /// <summary>The chart's series.</summary>
        protected readonly List<ChartSeries> _series = new List<ChartSeries>();

        private readonly ResizeObserver _resizeObserver;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();

        /// <summary>The active color palette.</summary>
        protected string[] _palette = DefaultPalette;

        /// <summary>Whether to render per-element tippy + native &lt;title&gt; tooltips.</summary>
        protected bool _showTooltips = true;

        /// <summary>Whether to render the legend.</summary>
        protected bool _showLegend = false;

        /// <summary>Where the legend is drawn.</summary>
        protected ChartLegendPosition _legendPosition = ChartLegendPosition.Top;

        /// <summary>Whether a line/area series draws straight across a <see cref="double.NaN"/> gap instead of breaking.</summary>
        protected bool _connectGaps = true;

        /// <summary>An optional caption used as the accessibility summary; falls back to a generated description.</summary>
        protected string _title;

        private string _emptyMessage;

        /// <summary>Optional formatter for values shown in tooltips / axis labels.</summary>
        protected Func<double, string> _valueFormatter = FormatValueCompact;

        /// <summary>
        /// The default value format: large magnitudes are abbreviated with an SI prefix, because an axis of byte
        /// counts or token totals is unreadable at full length. Small values are left alone. Override with
        /// <see cref="FormatValues"/>.
        /// </summary>
        protected static string FormatValueCompact(double value)
        {
            var abs = Math.Abs(value);

            if (abs >= 1e12) return (value / 1e12).ToString("0.##") + "T";
            if (abs >= 1e9) return (value / 1e9).ToString("0.##") + "G";
            if (abs >= 1e6) return (value / 1e6).ToString("0.##") + "M";
            if (abs >= 1e4) return (value / 1e3).ToString("0.##") + "k";

            return value.ToString("0.##");
        }

        /// <summary>The element subclasses draw their series into; clipped to the plot rectangle on cartesian charts.</summary>
        protected Element _plotSurface;

        /// <summary>Space the legend claimed at the top of the surface, in pixels.</summary>
        protected double _legendInsetTop;

        /// <summary>Space the legend claimed at the bottom of the surface, in pixels.</summary>
        protected double _legendInsetBottom;

        /// <summary>Space the legend claimed on the left of the surface, in pixels.</summary>
        protected double _legendInsetLeft;

        /// <summary>Space the legend claimed on the right of the surface, in pixels.</summary>
        protected double _legendInsetRight;

        private bool _renderQueued;
        private Button _exportButton;
        private HTMLElement _actions;
        private ChartDataView _dataView;
        private bool _dataChanged;
        private bool _formatsValues;

        /// <summary>
        /// Initializes a new instance of the <see cref="ChartBase{T}"/> class.
        /// </summary>
        protected ChartBase(double minWidth = 120, double minHeight = 80)
        {
            _container = Div(Att("tss-chart"));
            _container.style.width     = "100%";
            _container.style.height    = "100%";
            _container.style.minWidth  = minWidth + "px";
            _container.style.minHeight = minHeight + "px";
            _container.style.position  = "relative";
            //The drawing carries the role and the name, not this box: the box also holds the export button, and an
            //image may not have a control inside it.
            _container.setAttribute("role", "group");
            _svg = document.createElementNS(SvgNs, "svg");
            _svg.setAttribute("width", "100%");
            _svg.setAttribute("height", "100%");
            _svg.As<HTMLElement>().style.display = "block";
            _container.appendChild(_svg);
            _plotSurface = _svg;
            AttachKeyboard();
            _resizeObserver = new ResizeObserver((entries, obs) => QueueLayout());
            _resizeObserver.observe(_container);
            DomObserver.WhenMounted(_container, QueueRender);
            DomObserver.WhenRemoved(_container, () =>
            {
                _resizeObserver.unobserve(_container);
                foreach (var s in _subscriptions) s.Dispose();
                _subscriptions.Clear();
            });
        }

        private T Self => (T)this;

        /// <summary>Replaces the chart's series with a single unnamed series of plain values.</summary>
        public T Data(double[] values) => Series(new ChartSeries(null, values));

        /// <summary>Replaces the chart's series.</summary>
        public T Series(params ChartSeries[] series)
        {
            _series.Clear();
            if (series != null) _series.AddRange(series);
            QueueRender();
            return Self;
        }

        /// <summary>Appends a single named series of plain values.</summary>
        public T Series(string name, double[] values, string color = null)
        {
            _series.Add(new ChartSeries(name, values, color));
            QueueRender();
            return Self;
        }

        /// <summary>
        /// Binds a single series to an observable sequence of values: the chart re-renders whenever the
        /// observable changes. The subscription is released when the chart leaves the DOM.
        /// </summary>
        public T Series(IObservable<double[]> values, string name = null, string color = null)
        {
            var series = new ChartSeries(name, values?.Value ?? new double[0], color);
            _series.Add(series);

            if (values != null)
            {
                _subscriptions.Add(values.Subscribe(v =>
                {
                    series.Values = v ?? new double[0];
                    QueueRender();
                }, fireImmediately: false));
            }

            QueueRender();
            return Self;
        }

        /// <summary>Binds the chart to an observable list of series, re-rendering on every change.</summary>
        public T Series(IObservable<ChartSeries[]> series)
        {
            if (series != null)
            {
                _subscriptions.Add(series.Subscribe(s =>
                {
                    _series.Clear();
                    if (s != null) _series.AddRange(s);
                    QueueRender();
                }, fireImmediately: true));
            }
            return Self;
        }

        /// <summary>Sets the series color palette (used for series without an explicit color).</summary>
        public T Colors(params string[] palette)
        {
            if (palette != null && palette.Length > 0) _palette = palette;
            QueueRender();
            return Self;
        }

        /// <summary>
        /// Sets the text drawn in the middle of the chart while it has no values, so an empty chart reads as one with
        /// nothing to show rather than one that failed. Without it an empty chart draws its bare axes.
        /// </summary>
        public T EmptyMessage(string message) { _emptyMessage = message; QueueRender(); return Self; }

        /// <summary>
        /// Enables or disables the tooltips of the points, bars, slices and cells. With them on the chart is also a tab
        /// stop: the arrow keys step through the same marks, showing and announcing what a hover would.
        /// </summary>
        public T Tooltips(bool show = true) { _showTooltips = show; QueueRender(); return Self; }

        /// <summary>Enables or disables the legend.</summary>
        public T Legend(bool show = true) { _showLegend = show; QueueRender(); return Self; }

        /// <summary>Sets which edge of the chart the legend is drawn on (and enables it).</summary>
        public T Legend(ChartLegendPosition position)
        {
            _legendPosition = position;
            _showLegend     = true;
            QueueRender();
            return Self;
        }

        /// <summary>
        /// When true (the default) a line or area series draws straight across a <see cref="double.NaN"/> value;
        /// when false the line breaks, leaving the gap visible.
        /// </summary>
        public T ConnectGaps(bool connect = true) { _connectGaps = connect; QueueRender(); return Self; }

        /// <summary>Sets an accessibility caption / summary for the chart.</summary>
        public T Title(string title) { _title = title; QueueRender(); return Self; }

        /// <summary>Sets the formatter used for values in tooltips and labels.</summary>
        public T FormatValues(Func<double, string> formatter) { if (formatter != null) { _valueFormatter = formatter; _formatsValues = true; } QueueRender(); return Self; }

        /// <summary>
        /// Shows a small download button in the chart's top-right corner (revealed on hover) that saves the
        /// chart as a PNG.
        /// </summary>
        public T ExportButton(bool show = true, string fileName = null)
        {
            if (!show)
            {
                if (_exportButton is object)
                {
                    _exportButton.Render().remove();
                    _exportButton = null;
                }
                return Self;
            }

            if (_exportButton is object) return Self;

            //Bound through a local so the click handler keeps this chart as its receiver.
            var chart = this;

            _exportButton = Button().Compact().SetIcon(UIcons.Download).Tooltip("Save as PNG").OnClick(() => chart.ExportPng(fileName));

            var el = _exportButton.Render();
            el.classList.add("tss-chart-export");
            EnsureActions().appendChild(el);
            return Self;
        }

        //One group for every button in the corner. It lies over the chart, so its arrival moves nothing.
        private HTMLElement EnsureActions()
        {
            if (_actions is null)
            {
                _actions = Div(Att("tss-chart-actions"));
                _container.appendChild(_actions);
            }

            return _actions;
        }

        /// <summary>
        /// Shows a button in the chart's top-right corner (beside the one of <see cref="ExportButton"/>, revealed on hover)
        /// that puts a table of the chart's data in place of the drawing, with a button to save it as CSV. The chart
        /// keeps its size either way.
        /// </summary>
        public T DataTable(bool show = true, string fileName = null)
        {
            if (!show)
            {
                _dataView?.Remove();
                _dataView = null;
                return Self;
            }

            if (_dataView is object) return Self;

            //Bound through a local so the handlers keep this chart as their receiver.
            var chart = this;

            _dataView = new ChartDataView(_container, EnsureActions(), () => chart.ReadData(), () => string.IsNullOrEmpty(chart._title) ? "Chart" : chart._title, () => chart.ExportCsv(fileName));
            return Self;
        }

        /// <summary>
        /// Saves the chart's data as a CSV file: a row per category or X position and a column per series, all of it
        /// whatever the zoom, with numbers in full rather than as the chart formats them.
        /// </summary>
        public void ExportCsv(string fileName = null)
        {
            ReadData().Download(string.IsNullOrEmpty(fileName) ? (string.IsNullOrEmpty(_title) ? "chart" : _title) : fileName);
        }

        /// <summary>The chart's data as the table and the CSV file show it: a row per point, a column per series.</summary>
        internal virtual ChartDataRows ReadData()
        {
            var rows = _series.Count == 0 ? 0 : _series.Max(s => s.Values.Length);
            return SeriesRows("", rows, r => "#" + (r + 1));
        }

        /// <summary>A row per position in the series, named by the given function, and a column per series.</summary>
        internal ChartDataRows SeriesRows(string rowHeader, int rowCount, Func<int, string> rowName)
        {
            var series = _series.ToArray();

            return new ChartDataRows(SeriesColumns(rowHeader), rowCount,
                (r, c) => c == 0 ? rowName(r) : SeriesValue(series[c - 1], r),
                (r, c) => c == 0 ? rowName(r) : TableText(SeriesValue(series[c - 1], r)));
        }

        internal string[] SeriesColumns(string rowHeader)
        {
            var columns = new string[_series.Count + 1];
            columns[0] = rowHeader;

            for (int i = 0; i < _series.Count; i++)
            {
                columns[i + 1] = !string.IsNullOrEmpty(_series[i].Name) ? _series[i].Name : _series.Count == 1 ? "Value" : "Series " + (i + 1);
            }

            return columns;
        }

        internal static object SeriesValue(ChartSeries series, int index)
        {
            if (index < 0 || index >= series.Values.Length || double.IsNaN(series.Values[index])) return null;
            return series.Values[index];
        }

        /// <summary>A value as the table shows it: as the application formats it, or in full, where the axis would abbreviate it.</summary>
        internal string TableText(object value)
        {
            if (value is null) return "";
            var number = Script.Write<double>("{0}", value);
            return _formatsValues ? _valueFormatter(number) : Script.Write<string>("{0}.toLocaleString('en-US', { maximumFractionDigits: 6 })", number);
        }

        /// <summary>
        /// Saves the chart as a PNG. CSS-variable colors are resolved to concrete values first, so the exported
        /// image matches the theme the chart is currently rendered in.
        /// </summary>
        public void ExportPng(string fileName = null)
        {
            var name = string.IsNullOrEmpty(fileName)
                ? (string.IsNullOrEmpty(_title) ? "chart" : _title)
                : fileName;

            if (!name.EndsWith(".png")) name = name + ".png";

            var (w, h)     = LayoutSize();
            var width      = Math.Max(1, w);
            var height     = Math.Max(1, h);
            var background = Color.EvalVar(Theme.Default.Background);

            //Through a local: the template below runs inside an IIFE, so a substituted `this._svg` would
            //resolve `this` to undefined.
            var surface = _svg;

            //Serialising a live SVG needs the var(--tss-*) colors flattened and the result rasterised through an
            //Image, neither of which has a typed binding here.
            Script.Write(@"(function () {
                var svg = {0}.cloneNode(true);
                //Read off the live elements, not worked out from the attributes: a series colour is a var() with a
                //var() for its fallback, and a theme's stylesheet also has a say in the colours and the type.
                var live  = [{0}].concat(Array.prototype.slice.call({0}.querySelectorAll('*')));
                var clone = [svg].concat(Array.prototype.slice.call(svg.querySelectorAll('*')));
                var properties = ['fill', 'fill-opacity', 'stroke', 'stroke-opacity', 'stroke-width', 'stroke-dasharray', 'stop-color', 'stop-opacity', 'opacity', 'font-family', 'font-size', 'font-weight', 'letter-spacing', 'text-transform', 'paint-order'];
                live.forEach(function (element, index) {
                    var computed = window.getComputedStyle(element);
                    properties.forEach(function (property) { clone[index].style.setProperty(property, computed.getPropertyValue(property)); });
                });
                svg.querySelectorAll('.tss-chart-cursor').forEach(function (e) { e.parentNode.removeChild(e); });
                svg.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
                svg.setAttribute('width', {1});
                svg.setAttribute('height', {2});
                var serialized = new XMLSerializer().serializeToString(svg);
                var image = new Image();
                image.onload = function () {
                    var scale = window.devicePixelRatio > 1 ? 2 : 1;
                    var canvas = document.createElement('canvas');
                    canvas.width = {1} * scale;
                    canvas.height = {2} * scale;
                    var ctx = canvas.getContext('2d');
                    ctx.scale(scale, scale);
                    ctx.fillStyle = {3};
                    ctx.fillRect(0, 0, {1}, {2});
                    ctx.drawImage(image, 0, 0);
                    canvas.toBlob(function (blob) {
                        var url = URL.createObjectURL(blob);
                        var link = document.createElement('a');
                        link.href = url;
                        link.download = {4};
                        document.body.appendChild(link);
                        link.click();
                        document.body.removeChild(link);
                        window.setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
                    });
                };
                image.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(serialized);
            })();", surface, width, height, background, name);
        }

        /// <summary>Returns the color for the series at the given index (explicit color or palette by index).</summary>
        protected string ColorFor(int index, ChartSeries series) => series.Color ?? _palette[index % _palette.Length];

        /// <summary>Creates an SVG element in the SVG namespace.</summary>
        protected Element El(string name) => document.createElementNS(SvgNs, name);

        /// <summary>Sets an attribute on an SVG element (double values are invariant-formatted).</summary>
        protected static void Attr(Element el, string name, double value) => el.setAttribute(name, Coordinate(value));

        /// <summary>
        /// A pixel coordinate as SVG reads it: rounded to three decimals, invariant, never in exponent notation.
        /// The precision <c>ToString("0.###")</c> gives, without its custom-format parser, which a path of a few
        /// thousand points runs twice per point on every frame of a pan.
        /// </summary>
        protected static string Coordinate(double value)
        {
            var rounded = Math.Round(value * 1000) / 1000;

            if (double.IsNaN(rounded) || double.IsInfinity(rounded) || Math.Abs(rounded) >= 1e21) return value.ToString("0.###");

            return Script.Write<string>("String({0} === 0 ? 0 : {0})", rounded);
        }

        /// <summary>Sets an attribute on an SVG element.</summary>
        protected static void Attr(Element el, string name, string value) => el.setAttribute(name, value);

        /// <summary>Shows the given text in a tooltip while the element is hovered, when tooltips are enabled.</summary>
        protected void AttachPointTooltip(Element el, string content)
        {
            //No <title> beside it: the browser shows that as a second, native tooltip over this one, and nothing else
            //reads it, since the drawing is one element to assistive technology.
            if (string.IsNullOrEmpty(content) || !_showTooltips) return;

            el[TooltipContentProperty] = content;
            EnsureTooltipDelegate();
        }

        /// <summary>
        /// Shows the given text while the element is hovered, and makes the element a stop for the arrow keys at the
        /// given row (its series) and column (its position in the series).
        /// </summary>
        protected void AttachPointTooltip(Element el, string content, int row, int column)
        {
            AttachPointTooltip(el, content);
            _marks[MarkKey(row, column)] = new Mark { Element = el, Text = content };
        }

        /// <summary>Attaches a tooltip naming a label that had to be cut short, regardless of <see cref="Tooltips"/>.</summary>
        protected void AttachLabelTooltip(Element el, string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            el[TooltipContentProperty] = text;
            EnsureTooltipDelegate();
        }

        // ===================================================================
        //                          KEYBOARD READING
        // ===================================================================

        /// <summary>One thing drawn from the data that the arrow keys can stop at: a point, a bar, a slice, a cell.</summary>
        protected sealed class Mark
        {
            /// <summary>What it stands for, as the tooltip words it.</summary>
            public string Text;
            /// <summary>The element drawn for it, or null when it is only a position.</summary>
            public Element Element;
            /// <summary>Its horizontal centre, when it has no element.</summary>
            public double X;
            /// <summary>Its vertical centre, when it has no element.</summary>
            public double Y;
        }

        private readonly Dictionary<string, Mark> _marks = new Dictionary<string, Mark>();
        private HTMLElement _live;
        private Element     _cursor;
        private bool        _cursorShown;
        private int         _cursorRow    = -1;
        private int         _cursorColumn = -1;

        private static string MarkKey(int row, int column) => row + ":" + column;

        /// <summary>How many rows of marks the Up and Down keys move through: the series of the chart.</summary>
        protected virtual int MarkRows => _series.Count;

        /// <summary>How many marks a row can hold, which is what the Left and Right keys move through.</summary>
        protected virtual int MarkColumns => _series.Count == 0 ? 0 : _series.Max(s => s.Values.Length);

        /// <summary>The mark at a position, or null when nothing is drawn there (a gap, a point outside the zoomed range).</summary>
        protected virtual Mark MarkAt(int row, int column) => _marks.TryGetValue(MarkKey(row, column), out var mark) ? mark : null;

        /// <summary>Whether Enter and Space click the mark the cursor is on.</summary>
        protected virtual bool MarksAreClickable => false;

        /// <summary>Lets a chart answer a key of its own (zooming, panning) before the cursor does. True when it did.</summary>
        protected virtual bool HandleKey(KeyboardEvent e) => false;

        private void AttachKeyboard()
        {
            _live = Div(Att("tss-chart-live"));
            _live.setAttribute("aria-live", "polite");
            _container.appendChild(_live);

            _svg.addEventListener("keydown", (Action<Event>)(e => OnKeyDown(e.As<KeyboardEvent>())));
            _svg.addEventListener("blur",    (Action<Event>)(_ => HideCursor()));
        }

        private void DescribeForAssistiveTechnology()
        {
            var readable = (_showTooltips || MarksAreClickable) && MarkRows > 0 && MarkColumns > 0;

            //An application is what makes a screen reader hand the arrow keys over instead of using them itself.
            _svg.setAttribute("role", readable ? "application" : "img");

            if (readable)
            {
                _svg.setAttribute("tabindex", "0");
                _svg.setAttribute("aria-roledescription", "chart");
            }
            else
            {
                _svg.removeAttribute("tabindex");
                _svg.removeAttribute("aria-roledescription");
            }

            //.AriaLabel(...) writes to the box, and a name the application gave says more than the summary.
            var given = _container.getAttribute("aria-label");
            _svg.setAttribute("aria-label", string.IsNullOrEmpty(given) ? BuildAriaLabel() : given);
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            //A label that is a control of its own (HeatMap.OnXLabelClick) keeps its keys
            if (e.target != _svg) return;

            if (HandleKey(e))
            {
                StopEvent(e);
                return;
            }

            if (e.ctrlKey || e.metaKey || e.altKey) return;

            var moved = false;

            switch (e.key)
            {
                case "ArrowRight": moved = MoveCursor(0, 1);  break;
                case "ArrowLeft":  moved = MoveCursor(0, -1); break;
                case "ArrowDown":  moved = MoveCursor(1, 0);  break;
                case "ArrowUp":    moved = MoveCursor(-1, 0); break;
                case "PageDown":   moved = MoveCursor(0, 1,  Math.Max(1, MarkColumns / 10)); break;
                case "PageUp":     moved = MoveCursor(0, -1, Math.Max(1, MarkColumns / 10)); break;
                case "Home":       moved = SeekCursor(Math.Max(0, _cursorRow), 0, 1); break;
                case "End":        moved = SeekCursor(Math.Max(0, _cursorRow), MarkColumns - 1, -1); break;
                case "Escape":
                {
                    if (!_cursorShown) return; // not ours: it may be closing the Modal the chart is in
                    HideCursor();
                    moved = true;
                    break;
                }
                case "Enter":
                case " ":
                {
                    var mark = _cursorShown && MarksAreClickable ? MarkAt(_cursorRow, _cursorColumn) : null;
                    if (mark is null || mark.Element is null) return;
                    Script.Write("{0}.dispatchEvent(new MouseEvent('click', { bubbles: true }))", mark.Element);
                    moved = true;
                    break;
                }
            }

            //At the end of a chart with one series Up and Down did nothing, so they stay the page's
            if (moved) StopEvent(e);
        }

        private bool MoveCursor(int rows, int columns, int by = 1)
        {
            if (_cursorRow < 0 || _cursorColumn < 0 || MarkAt(_cursorRow, _cursorColumn) is null)
            {
                for (int row = 0; row < MarkRows; row++)
                {
                    if (SeekCursor(row, 0, 1)) return true;
                }

                return false;
            }

            if (!_cursorShown) return ShowCursor(announce: true);

            if (rows != 0)
            {
                for (int row = _cursorRow + rows; row >= 0 && row < MarkRows; row += rows)
                {
                    if (MarkAt(row, _cursorColumn) is null) continue;
                    _cursorRow = row;
                    return ShowCursor(announce: true);
                }

                return false;
            }

            var target = Math.Max(0, Math.Min(MarkColumns - 1, _cursorColumn + columns * by));

            //The last mark is a wall, not a way out: the arrow is still the chart's, so the page does not scroll
            return target == _cursorColumn || SeekCursor(_cursorRow, target, columns) || SeekCursor(_cursorRow, target, -columns);
        }

        private bool SeekCursor(int row, int from, int step)
        {
            for (int column = from; column >= 0 && column < MarkColumns; column += step)
            {
                if (MarkAt(row, column) is null) continue;
                _cursorRow    = row;
                _cursorColumn = column;
                return ShowCursor(announce: true);
            }

            return false;
        }

        private bool ShowCursor(bool announce)
        {
            RemoveCursorElement();

            var mark = MarkAt(_cursorRow, _cursorColumn);
            _cursorShown = mark is object;
            if (!_cursorShown) return false;

            //Two outlines, one of the text colour on a wider one of the background: either alone disappears on a
            //mark, or on a page, of its own colour.
            _cursor = El("g");
            _cursor.setAttribute("class", "tss-chart-cursor");
            _cursor.appendChild(CursorOutline(mark, "tss-chart-cursor-halo"));
            _cursor.appendChild(CursorOutline(mark, "tss-chart-cursor-line"));
            _svg.appendChild(_cursor);

            if (_showTooltips && !string.IsNullOrEmpty(mark.Text))
            {
                _hasCreatedTooltip = true;
                Script.Write("tippy({0}, { content: {1}, allowHTML: false, trigger: 'manual', showOnCreate: true, duration: 0, appendTo: document.body, zIndex: {2} });", _cursor, mark.Text, TooltipZIndex());
            }

            if (announce) _live.textContent = mark.Text;

            return true;
        }

        private Element CursorOutline(Mark mark, string className)
        {
            Element outline;

            if (mark.Element is object)
            {
                outline = mark.Element.cloneNode(false).As<Element>();
            }
            else
            {
                outline = El("circle");
                Attr(outline, "cx", mark.X);
                Attr(outline, "cy", mark.Y);
                Attr(outline, "r", 6);
            }

            outline.setAttribute("class", className);
            return outline;
        }

        private void HideCursor()
        {
            _cursorShown = false;
            RemoveCursorElement();
            _live.textContent = "";
        }

        private void RemoveCursorElement()
        {
            if (_cursor is null) return;
            Script.Write("if ({0}._tippy) {0}._tippy.destroy();", _cursor);
            _cursor.parentElement?.removeChild(_cursor);
            _cursor = null;
        }

        //Into the application z-index lane, like every other tippy here: a chart in a Modal would
        //otherwise hand its tooltips tippy's fixed 9999 and draw them behind the Layer above it.
        private static int TooltipZIndex() => int.TryParse(Layers.AboveCurrent(), out var zIndex) ? zIndex : 9999;

        private const string TooltipContentProperty = "_tssChartTooltip";

        private bool _tooltipDelegateAttached;

        private bool _hasCreatedTooltip;

        private void EnsureTooltipDelegate()
        {
            if (_tooltipDelegateAttached) return;
            _tooltipDelegateAttached = true;

            _svg.addEventListener("mouseover", (Action<Event>)(e =>
            {
                var target = e.As<MouseEvent>().target.As<Element>();

                while (target is object && target != _svg)
                {
                    if (target.HasOwnProperty(TooltipContentProperty)) break;
                    target = target.parentElement;
                }

                if (target is null || target == _svg || !target.HasOwnProperty(TooltipContentProperty)) return;
                if (target.HasOwnProperty("_tippy")) return;

                _hasCreatedTooltip = true;

                //A point's or a label's tooltip is built from series names, categories and formatted values: data, so
                //tippy shows it as text (allowHTML: false) and never parses it.
                var content = target[TooltipContentProperty].As<string>();

                Script.Write("tippy({0}, { content: {1}, allowHTML: false, delay: [100, 0], appendTo: document.body, zIndex: {2} });", target, content, TooltipZIndex());

                //The mouseenter that would normally open it has already gone by, so replay it against the
                //instance we just built — tippy then applies its own show delay, as it would on any hover.
                Script.Write("{0}.dispatchEvent(new MouseEvent('mouseenter'));", target);
            }));
        }

        /// <summary>Removes every child of the SVG surface.</summary>
        protected void ClearSvg()
        {
            //Tippy keeps its instances alive independently of the DOM, so a chart that re-renders (on
            //resize, or whenever its data changes) would otherwise strand one popover per hovered point.
            //Charts re-render on every resize, so only pay for the scan once something was hovered.
            if (_hasCreatedTooltip)
            {
                Script.Write(@"{0}.querySelectorAll('*').forEach(function (e) { if (e._tippy) e._tippy.destroy(); });", _svg);
                _hasCreatedTooltip = false;
            }

            while (_svg.firstChild != null) _svg.removeChild(_svg.firstChild);

            _marks.Clear();
            _cursor = null;
        }

        /// <summary>Schedules a render on the next animation frame, coalescing bursts of changes.</summary>
        protected void QueueRender()
        {
            _dataChanged = true;
            QueueLayout();
        }

        //Drawn again for its size alone: the table over the chart, when there is one, stays as it is
        private void QueueLayout()
        {
            if (_renderQueued) return;
            _renderQueued = true;
            window.requestAnimationFrame(_ =>
            {
                _renderQueued = false;
                Render(force: true);
            });
        }

        private void Render(bool force)
        {
            if (_dataChanged)
            {
                _dataChanged = false;
                _dataView?.Refresh();
            }

            var (w, h) = LayoutSize();

            if (w < 1 || h < 1) return; // not laid out yet; a later resize/mount will trigger us

            _svg.setAttribute("viewBox", $"0 0 {w.ToString("0.##")} {h.ToString("0.##")}");
            _svg.setAttribute("preserveAspectRatio", "none");

            ClearSvg();
            _plotSurface = _svg;
            ResetLegendInsets();
            RenderChart(w, h);
            DrawEmptyMessage(w, h);
            DescribeForAssistiveTechnology();
            if (_cursorShown) ShowCursor(announce: false);
            //Labels are measured as drawn; a web font still loading would widen them after the measure.
            if (!_waitingForFonts && Script.Write<bool>("!!(document.fonts && document.fonts.status === 'loading')"))
            {
                _waitingForFonts = true;
                Script.Write("document.fonts.ready.then({0})", (Action)(() => { _waitingForFonts = false; QueueRender(); }));
            }
        }

        private bool _waitingForFonts;

        private void DrawEmptyMessage(double width, double height)
        {
            if (string.IsNullOrEmpty(_emptyMessage)) return;

            foreach (var series in _series)
            {
                foreach (var value in series.Values)
                {
                    if (!double.IsNaN(value)) return;
                }
            }

            var text = El("text");
            Attr(text, "x", width / 2);
            Attr(text, "y", height / 2);
            Attr(text, "text-anchor", "middle");
            Attr(text, "font-size", "11");
            Attr(text, "fill", Theme.Secondary.Foreground);
            Attr(text, "class", "tss-chart-empty");
            text.textContent = _emptyMessage;
            _svg.appendChild(text);
        }

        //The layout size, not getBoundingClientRect's: that one includes CSS transforms, so a chart measured while an
        //ancestor scales in (a Modal opening) was drawn at the scaled size, and no ResizeObserver fires when the
        //transform ends. offsetWidth is whole pixels, so the rect's fractional size is kept when the two agree.
        private (double Width, double Height) LayoutSize()
        {
            var rect = _container.getBoundingClientRect().As<DOMRect>();
            var w    = Math.Abs(rect.width - _container.offsetWidth) < 1 ? rect.width : _container.offsetWidth;
            var h    = Math.Abs(rect.height - _container.offsetHeight) < 1 ? rect.height : _container.offsetHeight;
            return (w, h);
        }

        //A pointer position in the chart's own pixels, undoing any transform scale on the way.
        protected double ToLocalX(double clientX)
        {
            var rect  = _container.getBoundingClientRect().As<DOMRect>();
            var scale = rect.width > 0 ? _container.offsetWidth / rect.width : 1;
            return (clientX - rect.left) * scale;
        }

        /// <summary>Draws the chart into the SVG surface at the given pixel dimensions.</summary>
        protected abstract void RenderChart(double width, double height);

        /// <summary>Builds the accessibility summary describing the chart's data.</summary>
        protected virtual string BuildAriaLabel()
        {
            if (!string.IsNullOrEmpty(_title)) return _title;

            var kind = GetType().Name.Replace("Chart", " chart");

            if (_series.Count == 0) return kind + " with no data";

            //Plain loops: this runs on every render, and a monitoring series holds tens of thousands of samples
            var parts = new List<string>();

            foreach (var s in _series)
            {
                var name  = string.IsNullOrEmpty(s.Name) ? "series" : s.Name;
                var count = 0;
                var min   = double.MaxValue;
                var max   = double.MinValue;

                for (int i = 0; i < s.Values.Length; i++)
                {
                    var v = s.Values[i];

                    if (double.IsNaN(v)) continue;

                    count++;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }

                parts.Add(count == 0 ? name + " (empty)" : $"{name}: {count} points, from {_valueFormatter(min)} to {_valueFormatter(max)}");
            }

            return $"{kind}. " + string.Join("; ", parts);
        }

        /// <summary>Clears the space reserved for the legend, before a fresh render measures it again.</summary>
        protected void ResetLegendInsets()
        {
            _legendInsetTop    = 0;
            _legendInsetBottom = 0;
            _legendInsetLeft   = 0;
            _legendInsetRight  = 0;
        }

        /// <summary>Renders the legend for the chart's series, recording the space it consumed in the legend insets.</summary>
        protected void RenderLegend(double width, double height)
        {
            if (_series.Count == 0) return;

            var labels = new string[_series.Count];
            var colors = new string[_series.Count];

            for (int i = 0; i < _series.Count; i++)
            {
                labels[i] = string.IsNullOrEmpty(_series[i].Name) ? $"Series {i + 1}" : _series[i].Name;
                colors[i] = ColorFor(i, _series[i]);
            }

            RenderLegend(labels, colors, width, height);
        }

        /// <summary>
        /// Renders a legend of the given labels and colors on the configured edge, recording the space it
        /// consumed in <see cref="_legendInsetTop"/> and friends so the caller can lay the plot out around it.
        /// </summary>
        protected void RenderLegend(string[] labels, string[] colors, double width, double height)
        {
            if (!_showLegend || labels == null || labels.Length == 0) return;

            const double swatch  = 10;
            const double gap     = 6;
            const double itemGap = 16;
            const double rowStep = 18;

            if (_legendPosition == ChartLegendPosition.Left || _legendPosition == ChartLegendPosition.Right)
            {
                var columnWidth = labels.Max(l => MeasureLabel(l, LEGEND_FONT_SIZE)) + swatch + gap + 16;
                columnWidth     = Math.Min(columnWidth, Math.Max(40, width * 0.4));

                var x    = _legendPosition == ChartLegendPosition.Left ? 8 : width - columnWidth + 8;
                var y    = Math.Max(8, height / 2 - labels.Length * rowStep / 2);
                var room = columnWidth - swatch - gap - 8;

                for (int i = 0; i < labels.Length; i++)
                {
                    DrawLegendEntry(labels[i], colors[i], x, y, swatch, gap, room);
                    y += rowStep;
                }

                if (_legendPosition == ChartLegendPosition.Left) _legendInsetLeft = columnWidth;
                else _legendInsetRight = columnWidth;
                return;
            }

            //Laid out before it is drawn: entries that do not fit the width wrap, and a legend below the plot has to
            //know how many rows it takes to start at the right height.
            var widest = Math.Max(swatch, width - 16);
            var lefts  = new double[labels.Length];
            var rows   = new int[labels.Length];
            var row    = 0;
            double cursor = 8;

            for (int i = 0; i < labels.Length; i++)
            {
                var entry = Math.Min(widest, swatch + gap + MeasureLabel(labels[i], LEGEND_FONT_SIZE));

                if (cursor > 8 && cursor + entry > width - 8)
                {
                    cursor = 8;
                    row++;
                }

                lefts[i] = cursor;
                rows[i]  = row;
                cursor  += entry + itemGap;
            }

            var inset = 4 + rowStep * (row + 1);
            var top   = _legendPosition == ChartLegendPosition.Top ? 6 : height - inset + 6;

            for (int i = 0; i < labels.Length; i++)
            {
                DrawLegendEntry(labels[i], colors[i], lefts[i], top + rows[i] * rowStep, swatch, gap, widest - swatch - gap);
            }

            if (_legendPosition == ChartLegendPosition.Top) _legendInsetTop = inset;
            else _legendInsetBottom = inset;
        }

        private const double LEGEND_FONT_SIZE = 11;

        /// <summary>The width a text takes in the chart, measured as the theme draws it.</summary>
        protected double MeasureLabel(string text, double fontSize = 10)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            var probe = El("text");
            Attr(probe, "font-size", fontSize);
            probe.textContent = text;
            _svg.appendChild(probe);
            var length = TextLength(probe);
            _svg.removeChild(probe);
            return length;
        }

        /// <summary>Cuts a drawn label wider than its room with "…" and names the full text on hover.</summary>
        protected void FitLabel(Element label, string text, double room)
        {
            if (string.IsNullOrEmpty(text) || TextLength(label) <= room) return;

            var keep = text.Length - 1;
            while (keep > 0)
            {
                label.textContent = text.Substring(0, keep).TrimEnd() + "…";
                if (TextLength(label) <= room) break;
                keep--;
            }

            if (keep == 0) label.textContent = "…";
            AttachLabelTooltip(label, text);
        }

        protected static double TextLength(Element text) => Script.Write<double>("{0}.getComputedTextLength()", text);

        private void DrawLegendEntry(string label, string color, double x, double y, double swatch, double gap, double room)
        {
            var rect = El("rect");
            Attr(rect, "x", x);
            Attr(rect, "y", y);
            Attr(rect, "width", swatch);
            Attr(rect, "height", swatch);
            Attr(rect, "rx", 2);
            Attr(rect, "fill", color);
            _svg.appendChild(rect);

            var text = El("text");
            Attr(text, "x", x + swatch + gap);
            Attr(text, "y", y + swatch);
            Attr(text, "font-size", "11");
            Attr(text, "fill", Theme.Default.Foreground);
            text.textContent = label;
            _svg.appendChild(text);
            FitLabel(text, label, room);
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;
    }

    /// <summary>
    /// Base for cartesian (x/y) charts — line, bar and area. Draws the value (Y) gridlines and labels, the
    /// category (X) axis labels, the axis lines, and computes the plot rectangle and value-to-pixel scale that
    /// subclasses use to plot their series. Also owns the continuous X scale, tick thinning, zoom/pan and the
    /// spikeline readout.
    /// </summary>
    [Transpose.Name("tss.CartesianChartBase")]
    public abstract class CartesianChartBase<T> : ChartBase<T> where T : CartesianChartBase<T>
    {
        /// <summary>Category labels along the X axis.</summary>
        protected string[] _categories = new string[0];

        /// <summary>Whether to draw horizontal gridlines.</summary>
        protected bool _showGrid = true;

        /// <summary>Whether to draw the axes and their labels.</summary>
        protected bool _showAxes = true;

        /// <summary>Optional X axis title.</summary>
        protected string _xAxisTitle;

        /// <summary>Optional Y axis title.</summary>
        protected string _yAxisTitle;

        // Plot rectangle + value scale, populated before RenderSeries is called.
        /// <summary>Left edge of the plot area, in pixels.</summary>
        protected double _plotLeft;
        /// <summary>Top edge of the plot area, in pixels.</summary>
        protected double _plotTop;
        /// <summary>Width of the plot area, in pixels.</summary>
        protected double _plotWidth;
        /// <summary>Height of the plot area, in pixels.</summary>
        protected double _plotHeight;
        /// <summary>The minimum value mapped to the bottom of the plot.</summary>
        protected double _minValue;
        /// <summary>The maximum value mapped to the top of the plot.</summary>
        protected double _maxValue;
        /// <summary>The number of categories/points along the X axis.</summary>
        protected int _pointCount;

        /// <summary>True when the chart plots against a continuous X scale rather than evenly spaced categories.</summary>
        protected bool _continuousX;

        /// <summary>The lowest visible X value on a continuous scale.</summary>
        protected double _viewXMin;

        /// <summary>The highest visible X value on a continuous scale.</summary>
        protected double _viewXMax;

        private readonly List<double> _valueTicks = new List<double>();
        private double[] _sharedX;
        private Func<double, string> _xFormatter;
        private bool _xIsTime;
        private string _xTimeFormat;
        private double _lastTimeStep;
        private int _maxXTicks;

        private sealed class TargetLineInfo
        {
            public double Value;
            public string Label;
            public string Color;
        }

        private readonly List<TargetLineInfo> _targets = new List<TargetLineInfo>();

        /// <summary>Whether the name of each series is written where its line ends.</summary>
        protected bool _showSeriesNames;

        private ChartCategoryLabels _categoryLabels = ChartCategoryLabels.Horizontal;
        private int                 _labelAngle;        // resolved per render: 0, 45 or 90
        private double              _labelExtent;       // height the turned labels take below the axis
        private double              _labelMaxLength;    // longest a turned label may run before it is cut
        private bool _hasExplicitRange;
        private double _rangeMin;
        private double _rangeMax;
        private bool? _zeroBaseline;
        private bool _zoomable;
        private bool _wheelNeedsCtrl = true;
        private HTMLElement _wheelHint;
        private double _wheelHintTimeout;
        private bool _showSpikes;
        private bool _interactionsAttached;
        private Action<ChartRange> _onRangeChanged;
        private Element _overlay;
        private double _dataXMin;
        private double _dataXMax;
        private bool _hasDataExtent;
        private double _minXSpan;
        private double _maxXSpan;
        private Action _endPan;
        private readonly string _clipId = "tss-chart-clip-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        /// <summary>
        /// Initializes a new instance of the <see cref="CartesianChartBase{T}"/> class.
        /// </summary>
        protected CartesianChartBase(double minWidth = 200, double minHeight = 120) : base(minWidth, minHeight) { }

        private T Self => (T)this;

        /// <summary>Sets the category labels along the X axis.</summary>
        public T XAxis(params string[] categories) { _categories = categories ?? new string[0]; QueueRender(); return Self; }

        /// <summary>
        /// Sets shared X positions for every series, putting the chart on a continuous X scale so points sit at
        /// their real distance apart instead of being evenly spaced. Per-series positions
        /// (<see cref="ChartSeries.XValues"/>) win over these.
        /// </summary>
        public T XValues(double[] values) { _sharedX = values; QueueRender(); return Self; }

        /// <summary>Sets the formatter used for continuous X axis tick labels (and the spikeline readout).</summary>
        public T FormatXAxis(Func<double, string> formatter) { _xFormatter = formatter; QueueRender(); return Self; }

        /// <summary>
        /// Formats continuous X values as local times, treating them as Unix timestamps in seconds. With no
        /// format the labels adapt to the visible span — seconds when zoomed into a minute, dates when showing
        /// months — and the ticks land on whole seconds, minutes, hours or days rather than on powers of ten.
        /// </summary>
        public T XAxisTime(string format = null)
        {
            _xIsTime      = true;
            _xTimeFormat  = format;
            QueueRender();
            return Self;
        }

        /// <summary>
        /// Sets how category X labels are drawn: level (the default), angled, vertical, or angled only when a
        /// level label would not fit its slot. A label longer than its room is cut with "…" and shows its full
        /// text in a tooltip.
        /// </summary>
        public T CategoryLabels(ChartCategoryLabels labels) { _categoryLabels = labels; QueueRender(); return Self; }

        /// <summary>
        /// Caps how many X axis tick labels are drawn; categories beyond the cap are skipped evenly. Pass 0
        /// (the default) to derive the cap from the available width, which keeps dense axes readable.
        /// </summary>
        public T MaxXTicks(int count) { _maxXTicks = Math.Max(0, count); QueueRender(); return Self; }

        /// <summary>Writes a title centred under the X axis, for example its unit. Null or empty removes it.</summary>
        public T XAxisTitle(string title) { _xAxisTitle = title; QueueRender(); return Self; }

        /// <summary>Writes a title along the Y axis, turned on its side, for example its unit. Null or empty removes it.</summary>
        public T YAxisTitle(string title) { _yAxisTitle = title; QueueRender(); return Self; }

        /// <summary>Shows or hides the horizontal gridlines.</summary>
        public T Grid(bool show = true) { _showGrid = show; QueueRender(); return Self; }

        /// <summary>Shows or hides the axes and their labels.</summary>
        public T Axes(bool show = true) { _showAxes = show; QueueRender(); return Self; }

        /// <summary>
        /// Allows the user to zoom the X axis with the wheel, pan it by dragging, and reset to the full data
        /// range by double-clicking. From the keyboard, + and - zoom, 0 resets and Shift with an arrow pans. On a
        /// touch screen two fingers zoom, one moving sideways pans and a double tap resets; one moving up or down
        /// scrolls the page as it does anywhere else.
        /// Only meaningful on a continuous X scale.
        /// <para>
        /// The wheel zooms only while Ctrl (Cmd on a Mac) is held; a plain wheel is left to whatever is
        /// scrolling behind the chart, because a full-width chart that swallowed it traps the page under the
        /// cursor. A trackpad pinch arrives as a Ctrl wheel, so it zooms too. Pass
        /// <paramref name="wheelNeedsCtrl"/> as false for a chart that owns its surface - one filling a tile
        /// or a dashboard cell that scrolls nowhere.
        /// </para>
        /// </summary>
        public T Zoomable(bool enable = true, bool wheelNeedsCtrl = true)
        {
            _zoomable       = enable;
            _wheelNeedsCtrl = wheelNeedsCtrl;

            if (enable) EnsureInteractions();
            return Self;
        }

        /// <summary>
        /// Bounds how far the wheel may zoom the X axis, as the smallest and largest visible span. Pass 0 for
        /// either to keep the default, which is a fraction (and a multiple) of the data's own X extent. A chart
        /// that loads its data to match the visible range wants an explicit maximum: the widest span the user
        /// can reach is what decides how much has to be fetched.
        /// </summary>
        public T ZoomLimits(double minSpan, double maxSpan)
        {
            _minXSpan = minSpan > 0 ? minSpan : 0;
            _maxXSpan = maxSpan > 0 ? maxSpan : 0;
            return Self;
        }

        /// <summary>
        /// Draws a vertical spikeline that follows the cursor across the plot, with a readout of the X position
        /// and each series' nearest value. The readable alternative to a marker per sample on a dense series.
        /// </summary>
        public T Spikelines(bool enable = true)
        {
            _showSpikes = enable;
            if (enable) EnsureInteractions();
            return Self;
        }

        /// <summary>
        /// Pins the visible X range on a continuous scale. Setting the range does not raise
        /// <see cref="OnRangeChanged"/>, so charts can be kept in sync with each other without a re-entrancy guard.
        /// </summary>
        public T XRange(double min, double max)
        {
            if (max <= min) return Self;

            _hasExplicitRange = true;
            _rangeMin         = min;
            _rangeMax         = max;

            //Apply to the visible range now rather than waiting for the queued render: TryGetXRange and the
            //range reported to OnRangeChanged both read these, and a zoom that published the pre-zoom range
            //would hand a sibling chart the range it already had.
            _viewXMin = min;
            _viewXMax = max;

            QueueRender();
            return Self;
        }

        /// <summary>Returns the chart to fitting the full X extent of its data, undoing any zoom or pan.</summary>
        public T AutoRangeX()
        {
            _hasExplicitRange = false;
            QueueRender();
            return Self;
        }

        /// <summary>Gets the X range the chart is currently showing. False when the chart has no continuous X data yet.</summary>
        public bool TryGetXRange(out double min, out double max)
        {
            min = _viewXMin;
            max = _viewXMax;
            return _continuousX && _viewXMax > _viewXMin;
        }

        /// <summary>True when the visible X range came from a zoom / pan rather than fitting the data.</summary>
        public bool IsXRangePinned => _hasExplicitRange;

        /// <summary>
        /// Raised when the user zooms, pans or resets the X axis — not when <see cref="XRange"/> is called, so a
        /// handler that pushes the range onto sibling charts cannot loop.
        /// </summary>
        public T OnRangeChanged(Action<ChartRange> handler) { _onRangeChanged = handler; return Self; }

        /// <summary>
        /// Draws a dashed line across the chart at <paramref name="value"/> - a target, a budget, a limit - with
        /// <paramref name="label"/> written on it ("Target 16"). The value axis always reaches it. Call it again for a
        /// second line.
        /// </summary>
        public T TargetLine(double value, string label = null, string color = null)
        {
            _targets.Add(new TargetLineInfo { Value = value, Label = label, Color = color });
            QueueRender();
            return Self;
        }

        /// <summary>Removes every line added with <see cref="TargetLine"/>.</summary>
        public T ClearTargetLines() { _targets.Clear(); QueueRender(); return Self; }

        // Over the series, since a target hidden under a bar is no target, and outside the clipped plot so that its label
        // may sit at the very top.
        private void DrawTargetLines()
        {
            foreach (var target in _targets)
            {
                var y     = PixelY(target.Value);
                var color = target.Color ?? Theme.Default.Foreground;

                var line = El("line");
                Attr(line, "class", "tss-chart-target");
                Attr(line, "x1", _plotLeft);
                Attr(line, "x2", _plotLeft + _plotWidth);
                Attr(line, "y1", y);
                Attr(line, "y2", y);
                Attr(line, "style", "--tss-chart-target-color: " + color);
                _svg.appendChild(line);

                if (string.IsNullOrEmpty(target.Label)) continue;

                var label = El("text");
                Attr(label, "class", "tss-chart-target-label");
                Attr(label, "x", _plotLeft + 4);
                Attr(label, "y", y - 5 < _plotTop + 8 ? y + 13 : y - 5);
                Attr(label, "font-size", "11");
                Attr(label, "fill", color);
                label.textContent = target.Label;
                _svg.appendChild(label);
                FitLabel(label, target.Label, _plotWidth - 8);
            }
        }

        private const double SERIES_NAME_GAP = 8;
        private const double SERIES_NAME_ROW = 13;

        // The names at the line ends take a margin of their own, up to a third of the chart.
        private double SeriesNamesWidth(double width)
        {
            if (!_showSeriesNames) return 0;

            var widest = _series.Where(s => !string.IsNullOrEmpty(s.Name)).Select(s => MeasureLabel(s.Name, 11)).DefaultIfEmpty(0).Max();
            return widest <= 0 ? 0 : Math.Min(widest + SERIES_NAME_GAP, width / 3);
        }

        private void DrawSeriesNames(double room)
        {
            if (room <= 0) return;

            var ends = new List<(int Series, double Y)>();

            for (int s = 0; s < _series.Count; s++)
            {
                if (string.IsNullOrEmpty(_series[s].Name)) continue;

                for (int i = _series[s].Values.Length - 1; i >= 0; i--)
                {
                    if (double.IsNaN(_series[s].Values[i]) || SeriesPointX(_series[s], i) > _plotLeft + _plotWidth + 0.5) continue;

                    ends.Add((s, Math.Max(_plotTop, Math.Min(_plotTop + _plotHeight, PixelY(_series[s].Values[i])))));
                    break;
                }
            }

            // Lines that end close together would write over each other: from the top each name is pushed below the last,
            // and then all of them back up as far as the bottom of the plot asks for.
            var placed = ends.OrderBy(e => e.Y).ToArray();
            var ys     = placed.Select(e => e.Y).ToArray();

            for (int i = 1; i < ys.Length; i++) ys[i] = Math.Max(ys[i], ys[i - 1] + SERIES_NAME_ROW);

            for (int i = ys.Length - 1; i >= 0; i--)
            {
                var lowest = i == ys.Length - 1 ? _plotTop + _plotHeight : ys[i + 1] - SERIES_NAME_ROW;
                ys[i] = Math.Min(ys[i], lowest);
            }

            for (int i = 0; i < placed.Length; i++)
            {
                var series = _series[placed[i].Series];
                var label  = El("text");
                Attr(label, "class", "tss-chart-series-name");
                Attr(label, "x", _plotLeft + _plotWidth + SERIES_NAME_GAP);
                Attr(label, "y", ys[i] + 4);
                Attr(label, "font-size", "11");
                Attr(label, "style", "--tss-chart-series-name-color: " + ColorFor(placed[i].Series, series));
                label.textContent = series.Name;
                _svg.appendChild(label);
                FitLabel(label, series.Name, room - SERIES_NAME_GAP + PlotMarginRight - 2);
            }
        }

        /// <inheritdoc />
        protected override string BuildAriaLabel()
        {
            var summary = base.BuildAriaLabel();
            if (_targets.Count == 0) return summary;

            return summary + ". " + string.Join(", ", _targets.Select(t => string.IsNullOrEmpty(t.Label) ? "Target " + _valueFormatter(t.Value) : t.Label));
        }

        /// <summary>
        /// Overrides whether the value axis includes zero, regardless of the chart type's default. An area chart
        /// of a metric that hovers far from zero reads better fitted to its data, with the fill still running to
        /// the bottom of the plot.
        /// </summary>
        public T ZeroBaseline(bool include = true) { _zeroBaseline = include; QueueRender(); return Self; }

        /// <summary>The chart type's default: true when the value axis should always include zero as a baseline.</summary>
        protected virtual bool DefaultIncludeZeroBaseline => true;

        /// <summary>Whether the value axis includes zero, honouring <see cref="ZeroBaseline"/> over the type default.</summary>
        protected bool IncludeZeroBaseline => _zeroBaseline ?? DefaultIncludeZeroBaseline;

        /// <summary>Maps a value to its pixel Y coordinate within the plot area.</summary>
        protected double PixelY(double value)
        {
            var range = _maxValue - _minValue;
            if (range <= 0) range = 1;
            return _plotTop + _plotHeight - ((value - _minValue) / range) * _plotHeight;
        }

        /// <summary>Maps a continuous X value to its pixel X coordinate within the plot area.</summary>
        protected double PixelXForValue(double x)
        {
            var range = _viewXMax - _viewXMin;
            if (range <= 0) range = 1;
            return _plotLeft + ((x - _viewXMin) / range) * _plotWidth;
        }

        /// <summary>Returns the X position of point <paramref name="index"/> of a series on a continuous scale.</summary>
        protected double XOf(ChartSeries series, int index)
        {
            if (series.XValues != null) return index < series.XValues.Length ? series.XValues[index] : index;
            if (_sharedX != null) return index < _sharedX.Length ? _sharedX[index] : index;
            return index;
        }

        /// <summary>
        /// Returns the pixel X coordinate for point <paramref name="index"/> of <paramref name="series"/>, using
        /// the continuous scale when the chart has X values and evenly spaced slots otherwise.
        /// </summary>
        protected double SeriesPointX(ChartSeries series, int index) => _continuousX ? PixelXForValue(XOf(series, index)) : PointX(index);

        private const double POINT_RADIUS     = 3;
        private const double POINT_HIT_RADIUS = 10;

        /// <summary>The text of a point's tooltip: its series, its position and its value.</summary>
        protected string PointTooltip(ChartSeries series, int index)
        {
            var label = _continuousX
                ? FormatXValue(XOf(series, index))
                : (index < _categories.Length ? _categories[index] : "#" + (index + 1));
            var name = string.IsNullOrEmpty(series.Name) ? "" : series.Name + " — ";
            return $"{name}{label}: {_valueFormatter(series.Values[index])}";
        }

        /// <summary>
        /// Draws the marker of every point of every series, each under an invisible target larger than the marker,
        /// since a 6px dot is hard to put a pointer on. A series with more than <see cref="ChartBase{T}.MaxMarkersPerSeries"/>
        /// points gets none.
        /// </summary>
        protected void DrawPoints()
        {
            var targets = El("g");

            for (int s = 0; s < _series.Count; s++)
            {
                var series = _series[s];
                if (series.Values.Length > MaxMarkersPerSeries) continue;

                for (int i = 0; i < series.Values.Length; i++)
                {
                    if (double.IsNaN(series.Values[i])) continue;

                    var x = SeriesPointX(series, i);
                    var y = PixelY(series.Values[i]);

                    var circle = El("circle");
                    Attr(circle, "cx", x);
                    Attr(circle, "cy", y);
                    Attr(circle, "r", POINT_RADIUS);
                    Attr(circle, "fill", ColorFor(s, series));
                    _plotSurface.appendChild(circle);

                    if (!_showTooltips) continue;

                    var target = El("circle");
                    Attr(target, "cx", x);
                    Attr(target, "cy", y);
                    Attr(target, "r", HitRadius(s, i, x, y));
                    Attr(target, "class", "tss-chart-hit");
                    AttachPointTooltip(target, PointTooltip(series, i));
                    targets.appendChild(target);
                }
            }

            _plotSurface.appendChild(targets);
        }

        // Half way to the nearest point that could be meant instead, so that neither covers the other.
        private double HitRadius(int s, int i, double x, double y)
        {
            var nearest = POINT_HIT_RADIUS * 2;

            for (int other = 0; other < _series.Count; other++)
            {
                var values = _series[other].Values;

                for (int n = i - 1; n <= i + 1; n++)
                {
                    if ((other == s && n == i) || n < 0 || n >= values.Length || double.IsNaN(values[n])) continue;

                    var dx = SeriesPointX(_series[other], n) - x;
                    var dy = PixelY(values[n]) - y;
                    nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dy * dy));
                }
            }

            return Math.Max(POINT_RADIUS, nearest / 2);
        }

        /// <summary>The point of a series as a stop for the arrow keys, whether or not it is drawn as a marker.</summary>
        protected Mark PointMarkAt(int row, int column)
        {
            if (row < 0 || row >= _series.Count) return null;

            var series = _series[row];
            if (column < 0 || column >= series.Values.Length || double.IsNaN(series.Values[column])) return null;

            var x = SeriesPointX(series, column);
            if (x < _plotLeft - 0.5 || x > _plotLeft + _plotWidth + 0.5) return null;

            return new Mark { Text = PointTooltip(series, column), X = x, Y = PixelY(series.Values[column]) };
        }

        /// <inheritdoc />
        internal override ChartDataRows ReadData()
        {
            var header = !string.IsNullOrEmpty(_xAxisTitle) ? _xAxisTitle : _xIsTime ? "Time" : "";

            if (_sharedX is null && !_series.Any(s => s.XValues != null))
            {
                var categories = _categories;
                var count      = _series.Count == 0 ? 0 : _series.Max(s => s.Values.Length);
                return SeriesRows(header, count, r => r < categories.Length ? categories[r] : "#" + (r + 1));
            }

            //Series on a continuous scale each have X positions of their own: a row per position any of them has. A
            //position a series has twice takes two rows.
            var series   = _series.ToArray();
            var rowOf    = new Dictionary<string, int>();
            var xs       = new List<double>();
            var pointsOf = new List<int[]>();

            for (int s = 0; s < series.Length; s++)
            {
                for (int i = 0; i < series[s].Values.Length; i++)
                {
                    var x   = XOf(series[s], i);
                    var key = Script.Write<string>("String({0})", x);

                    while (rowOf.TryGetValue(key, out var taken) && pointsOf[taken][s] >= 0) key += "'";

                    if (!rowOf.TryGetValue(key, out var row))
                    {
                        var points = new int[series.Length];
                        for (int p = 0; p < points.Length; p++) points[p] = -1;

                        row        = xs.Count;
                        rowOf[key] = row;
                        xs.Add(x);
                        pointsOf.Add(points);
                    }

                    pointsOf[row][s] = i;
                }
            }

            var order = Enumerable.Range(0, xs.Count).OrderBy(r => xs[r]).ToArray();

            return new ChartDataRows(SeriesColumns(header), order.Length,
                (r, c) =>
                {
                    if (c > 0) return SeriesValue(series[c - 1], pointsOf[order[r]][c - 1]);
                    return _xIsTime ? (object)LocalTimeText(xs[order[r]], "yyyy-MM-dd HH:mm:ss") : xs[order[r]];
                },
                (r, c) =>
                {
                    if (c > 0) return TableText(SeriesValue(series[c - 1], pointsOf[order[r]][c - 1]));
                    var x = xs[order[r]];
                    return _xIsTime ? LocalTimeText(x, _xTimeFormat ?? (x % 60 == 0 ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd HH:mm:ss")) : FormatXValue(x);
                });
        }

        /// <inheritdoc />
        protected override bool HandleKey(KeyboardEvent e)
        {
            if (!_zoomable || !_continuousX || e.ctrlKey || e.metaKey || e.altKey) return false;

            var span   = _viewXMax - _viewXMin;
            var middle = _viewXMin + span / 2;

            switch (e.key)
            {
                case "+":
                case "=": ZoomAround(middle, 0.8);  return true;
                case "-": ZoomAround(middle, 1.25); return true;
                case "0":
                {
                    if (_hasExplicitRange) ResetXRange();
                    return true;
                }
                case "ArrowLeft":
                case "ArrowRight":
                {
                    if (!e.shiftKey) return false;
                    var by = e.key == "ArrowLeft" ? -span / 10 : span / 10;
                    XRange(_viewXMin + by, _viewXMax + by);
                    RaiseRangeChanged(isAutoRange: false);
                    return true;
                }
            }

            return false;
        }

        private void ResetXRange()
        {
            AutoRangeX();
            ResolveXRange(); // so the reported range is the data extent, not the range we just dropped
            RaiseRangeChanged(isAutoRange: true);
        }

        /// <summary>
        /// Splits a series into runs of consecutive plottable points, breaking at <see cref="double.NaN"/> gaps.
        /// Returns a single run covering every non-gap point when gaps are connected.
        /// </summary>
        protected List<List<int>> SeriesRuns(ChartSeries series)
        {
            var runs    = new List<List<int>>();
            var current = new List<int>();

            for (int i = 0; i < series.Values.Length; i++)
            {
                if (double.IsNaN(series.Values[i]))
                {
                    if (!_connectGaps && current.Count > 0)
                    {
                        runs.Add(current);
                        current = new List<int>();
                    }
                    continue;
                }

                current.Add(i);
            }

            if (current.Count > 0) runs.Add(current);
            return runs;
        }

        /// <summary>
        /// The runs of a series as they are drawn. On a continuous X scale whose X values never decrease, only the
        /// points inside the visible window are kept, plus the plotted neighbour across each edge so the line still
        /// enters and leaves the plot, and a pixel column holding more than one point keeps only its first, lowest,
        /// highest and last (M4). The stroke covers the same pixels either way, so the picture does not change; what
        /// changes is that a series of a hundred thousand samples is drawn with a few points per pixel of width.
        /// Anything else (a category axis, unordered X values) gets <see cref="SeriesRuns"/> unchanged.
        /// </summary>
        protected List<List<int>> DrawnSeriesRuns(ChartSeries series)
        {
            if (!TryGetVisibleSlice(series, out var start, out var end)) return SeriesRuns(series);

            var runs    = new List<List<int>>();
            var current = new List<int>();

            for (int i = start; i <= end; i++)
            {
                if (double.IsNaN(series.Values[i]))
                {
                    if (!_connectGaps && current.Count > 0)
                    {
                        runs.Add(Decimate(series, current));
                        current = new List<int>();
                    }
                    continue;
                }

                current.Add(i);
            }

            if (current.Count > 0) runs.Add(Decimate(series, current));
            return runs;
        }

        // Below two points per pixel column there is nothing to merge, and the run is drawn as it is.
        private List<int> Decimate(ChartSeries series, List<int> run)
        {
            if (run.Count <= _plotWidth * 2) return run;

            var kept = new List<int>();

            var column = 0;
            var first  = -1;
            var last   = -1;
            var lowest = -1;
            var top    = -1;

            for (int p = 0; p < run.Count; p++)
            {
                var i = run[p];
                var c = (int)Math.Floor(SeriesPointX(series, i));

                if (first >= 0 && c != column)
                {
                    KeepColumn(kept, first, lowest, top, last);
                    first = -1;
                }

                if (first < 0)
                {
                    column = c;
                    first  = i;
                    lowest = i;
                    top    = i;
                }

                var value = series.Values[i];

                if (value < series.Values[lowest]) lowest = i;
                if (value > series.Values[top])    top    = i;

                last = i;
            }

            if (first >= 0) KeepColumn(kept, first, lowest, top, last);

            return kept;
        }

        // The four in the order they were sampled, each once: they are indices into the run, which is ascending.
        private static void KeepColumn(List<int> kept, int first, int lowest, int top, int last)
        {
            var a = Math.Min(lowest, top);
            var b = Math.Max(lowest, top);

            kept.Add(first);
            if (a != first) kept.Add(a);
            if (b != a && b != first) kept.Add(b);
            if (last != b && last != first) kept.Add(last);
        }

        // Answered once per series per render: every reader of the cache runs within one render or the pointer
        // events after it, and a new render starts from an empty cache in case the series' arrays changed.
        private readonly Dictionary<ChartSeries, bool> _sortedByX = new Dictionary<ChartSeries, bool>();

        /// <summary>
        /// True when the X values of a series never decrease, which is what lets the chart find the visible part
        /// of it by bisection instead of a scan. A time series always qualifies.
        /// </summary>
        protected bool IsSortedByX(ChartSeries series)
        {
            if (_sortedByX.TryGetValue(series, out var sorted)) return sorted;

            sorted = true;

            var previous = double.MinValue;

            for (int i = 0; i < series.Values.Length; i++)
            {
                var x = XOf(series, i);

                if (double.IsNaN(x) || x < previous)
                {
                    sorted = false;
                    break;
                }

                previous = x;
            }

            _sortedByX[series] = sorted;
            return sorted;
        }

        // The first index whose X is at or past the value, or the length when none is.
        private int LowerBoundX(ChartSeries series, double x)
        {
            var lo = 0;
            var hi = series.Values.Length;

            while (lo < hi)
            {
                var mid = (lo + hi) / 2;

                if (XOf(series, mid) < x) lo = mid + 1;
                else hi = mid;
            }

            return lo;
        }

        // The indices from the last plotted point before the window to the first plotted point after it. Across a
        // gap that is not connected the neighbour is the gap itself, which ends the line at the edge as it should.
        private bool TryGetVisibleSlice(ChartSeries series, out int start, out int end)
        {
            start = 0;
            end   = series.Values.Length - 1;

            if (!_continuousX || end < 0 || !IsSortedByX(series)) return false;

            start = LowerBoundX(series, _viewXMin) - 1;
            end   = LowerBoundX(series, _viewXMax);

            if (end < series.Values.Length && XOf(series, end) == _viewXMax) end++;

            while (start > 0 && _connectGaps && double.IsNaN(series.Values[start])) start--;
            while (end < series.Values.Length - 1 && _connectGaps && double.IsNaN(series.Values[end])) end++;

            start = Math.Max(0, start);
            end   = Math.Min(series.Values.Length - 1, end);

            return true;
        }

        /// <inheritdoc />
        protected override void RenderChart(double width, double height)
        {
            _sortedByX.Clear();

            _pointCount  = _series.Count == 0 ? 0 : _series.Max(s => s.Values.Length);
            //A pinned range is a continuous X scale in its own right. A chart whose data came back empty for the
            //range it was given still has to draw that range's axis, and above all has to go on answering the
            //wheel and the drag: deciding the scale from the points alone leaves an empty period unnavigable,
            //which is exactly the period the user needs to get out of.
            _continuousX = _sharedX != null || _series.Any(s => s.XValues != null) || (_hasExplicitRange && _categories.Length == 0);

            ResolveXRange();
            RenderLegend(width, height);

            //Before the plot rectangle, because the value labels decide how much room the axis needs: a byte
            //count formatted to ten characters would otherwise be clipped by a fixed margin.
            ComputeValueRange();

            var seriesNames = SeriesNamesWidth(width);

            double marginTop    = 8 + _legendInsetTop;
            double marginRight  = PlotMarginRight + _legendInsetRight + seriesNames;
            double marginBottom = (_showAxes ? (_categories.Length > 0 || _continuousX || !string.IsNullOrEmpty(_xAxisTitle) ? 34 : 18) : 6) + _legendInsetBottom;
            double marginLeft   = (_showAxes ? MeasureValueAxisWidth(width) : 6) + _legendInsetLeft;

            ResolveCategoryLabelLayout(width, height, marginRight, ref marginLeft, ref marginBottom);

            _plotLeft   = marginLeft;
            _plotTop    = marginTop;
            _plotWidth  = Math.Max(1, width - marginLeft - marginRight);
            _plotHeight = Math.Max(1, height - marginTop - marginBottom);

            if (_showGrid || _showAxes) DrawGridAndAxes();

            if (_pointCount > 0)
            {
                _plotSurface = CreateClippedPlotSurface();
                RenderSeries();
                DrawSeriesNames(seriesNames);
            }

            DrawTargetLines();

            _overlay = El("g");
            _svg.appendChild(_overlay);

            if (_zoomable || _showSpikes) EnsureInteractions();
            _container.UpdateClassIf(IsZoomable, "tss-chart-zoomable");
        }

        // Zoom clips a series to the plot rectangle; without it a panned line draws over the axis labels.
        private Element CreateClippedPlotSurface()
        {
            var defs = El("defs");
            var clip = El("clipPath");
            Attr(clip, "id", _clipId);

            var rect = El("rect");
            //Nothing runs past the plot while all of the data is in view, so the marker of a point on its edge is let out whole.
            var bleed = _hasExplicitRange ? 0 : POINT_RADIUS + 1;
            Attr(rect, "x", _plotLeft - bleed);
            Attr(rect, "y", _plotTop - bleed);
            Attr(rect, "width", _plotWidth + bleed * 2);
            Attr(rect, "height", _plotHeight + bleed * 2);
            clip.appendChild(rect);
            defs.appendChild(clip);
            _svg.appendChild(defs);

            var group = El("g");
            Attr(group, "clip-path", "url(#" + _clipId + ")");
            _svg.appendChild(group);
            return group;
        }

        private void ResolveXRange()
        {
            if (!_continuousX)
            {
                _hasDataExtent = false;
                _viewXMin      = 0;
                _viewXMax      = Math.Max(1, _pointCount - 1);
                return;
            }

            ComputeDataExtent();

            if (_hasExplicitRange)
            {
                _viewXMin = _rangeMin;
                _viewXMax = _rangeMax;
                return;
            }

            if (!_hasDataExtent)
            {
                _viewXMin = 0;
                _viewXMax = 1;
                return;
            }

            _viewXMin = _dataXMin;
            _viewXMax = _dataXMax;
        }

        // Measured on every render, not only when the view is fitting the data: the zoom limits are expressed
        // relative to the data's own extent, so a wheel gesture over a pinned range needs it too.
        private void ComputeDataExtent()
        {
            var min = double.MaxValue;
            var max = double.MinValue;

            for (int s = 0; s < _series.Count; s++)
            {
                var series = _series[s];

                //Ordered by X, the extent is the first and the last plotted point
                if (IsSortedByX(series))
                {
                    var first = 0;
                    var last  = series.Values.Length - 1;

                    while (first <= last && double.IsNaN(series.Values[first])) first++;
                    while (last >= first && double.IsNaN(series.Values[last])) last--;

                    if (first > last) continue;

                    min = Math.Min(min, XOf(series, first));
                    max = Math.Max(max, XOf(series, last));
                    continue;
                }

                for (int i = 0; i < series.Values.Length; i++)
                {
                    if (double.IsNaN(series.Values[i])) continue;
                    var x = XOf(series, i);
                    if (x < min) min = x;
                    if (x > max) max = x;
                }
            }

            if (min > max)
            {
                _hasDataExtent = false;
                return;
            }

            if (min == max)
            {
                min -= 1;
                max += 1;
            }

            _hasDataExtent = true;
            _dataXMin      = min;
            _dataXMax      = max;
        }

        /// <summary>
        /// True when the chart draws a continuous line between consecutive points, so a segment crossing the
        /// visible window sizes the value axis even with neither of its ends inside it.
        /// </summary>
        protected virtual bool ConnectsPointsAcrossX => false;

        /// <summary>
        /// Collects the values the Y axis must accommodate. Only what is inside the visible X window counts on a
        /// continuous scale, so zooming rescales the value axis to what is on screen.
        /// </summary>
        protected virtual void CollectRangeValues(List<double> into)
        {
            for (int s = 0; s < _series.Count; s++)
            {
                var series = _series[s];

                if (!_continuousX)
                {
                    for (int i = 0; i < series.Values.Length; i++)
                    {
                        if (!double.IsNaN(series.Values[i])) into.Add(series.Values[i]);
                    }
                    continue;
                }

                CollectVisibleValues(series, into);
            }
        }

        // A zoom can land between two samples, with the line crossing the whole window and not one point inside
        // it. Fitting the axis to the points alone leaves it nothing to fit and blanks the chart, so a segment
        // that straddles an edge contributes the value it has at that edge.
        private void CollectVisibleValues(ChartSeries series, List<double> into)
        {
            var previous = -1;

            //Ordered by X, nothing outside the slice can reach the window: the neighbours across the edges are in it
            if (!TryGetVisibleSlice(series, out var start, out var end))
            {
                start = 0;
                end   = series.Values.Length - 1;
            }

            //The axis is fitted to the lowest and the highest value and labelled in whole steps when every value is
            //whole, so those three are all a point inside the window has to contribute: a pan of a series with tens
            //of thousands of visible samples would otherwise copy all of them into the list on every frame.
            var lowest     = double.NaN;
            var highest    = double.NaN;
            var fractional = double.NaN;

            for (int i = start; i <= end; i++)
            {
                var value = series.Values[i];

                if (double.IsNaN(value))
                {
                    if (!_connectGaps) previous = -1;
                    continue;
                }

                var x = XOf(series, i);

                if (x >= _viewXMin && x <= _viewXMax)
                {
                    if (double.IsNaN(lowest) || value < lowest) lowest = value;
                    if (double.IsNaN(highest) || value > highest) highest = value;
                    if (double.IsNaN(fractional) && value != Math.Floor(value)) fractional = value;
                }

                if (previous >= 0 && ConnectsPointsAcrossX) AddSegmentInsideWindow(XOf(series, previous), series.Values[previous], x, value, into);

                previous = i;
            }

            if (!double.IsNaN(lowest)) into.Add(lowest);
            if (!double.IsNaN(highest)) into.Add(highest);
            if (!double.IsNaN(fractional)) into.Add(fractional);
        }

        private void AddSegmentInsideWindow(double x0, double v0, double x1, double v1, List<double> into)
        {
            var lo = Math.Min(x0, x1);
            var hi = Math.Max(x0, x1);

            if (hi <= lo || hi < _viewXMin || lo > _viewXMax) return;

            //A segment inside the window adds nothing its two points did not already add
            if (lo >= _viewXMin && hi <= _viewXMax) return;

            into.Add(ValueAt(x0, v0, x1, v1, Math.Max(lo, _viewXMin)));
            into.Add(ValueAt(x0, v0, x1, v1, Math.Min(hi, _viewXMax)));
        }

        private static double ValueAt(double x0, double v0, double x1, double v1, double x) => v0 + (v1 - v0) * ((x - x0) / (x1 - x0));

        private void ComputeValueRange()
        {
            var all = new List<double>();
            CollectRangeValues(all);
            foreach (var target in _targets) all.Add(target.Value);

            _valueTicks.Clear();

            if (all.Count == 0)
            {
                _minValue = 0;
                _maxValue = 1;
                _valueTicks.Add(0);
                _valueTicks.Add(1);
                return;
            }

            //One pass, not three: on a dense series this list holds every visible sample, on every frame of a pan
            var dataMin       = double.MaxValue;
            var dataMax       = double.MinValue;
            var wholeNumbers  = true;

            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];

                if (v < dataMin) dataMin = v;
                if (v > dataMax) dataMax = v;
                if (wholeNumbers && v != Math.Floor(v)) wholeNumbers = false;
            }

            if (IncludeZeroBaseline)
            {
                dataMin = Math.Min(0, dataMin);
                dataMax = Math.Max(0, dataMax);
            }

            if (dataMin == dataMax)
            {
                // Avoid a zero range so a flat series still renders sensibly.
                dataMax = dataMin + 1;
                if (!IncludeZeroBaseline) dataMin -= 1;
            }
            else if (!IncludeZeroBaseline)
            {
                var pad = (dataMax - dataMin) * 0.08;
                dataMin -= pad;
                dataMax += pad;
            }

            var step = NiceStep((dataMax - dataMin) / ValueTicks);

            // A series of whole numbers should not be labelled in halves and quarters.
            if (step > 0 && step < 1 && wholeNumbers) step = 1;

            if (step <= 0)
            {
                // Degenerate range (infinities, or a step too small to represent) - fall back to the raw bounds.
                _minValue = dataMin;
                _maxValue = dataMax;
                _valueTicks.Add(dataMin);
                _valueTicks.Add(dataMax);
                return;
            }

            // Snap the axis outward onto the step so every gridline lands on a round number.
            _minValue = Math.Floor(dataMin / step) * step;
            _maxValue = Math.Ceiling(dataMax / step) * step;

            for (var tick = _minValue; tick <= _maxValue + step * 0.001; tick += step)
            {
                _valueTicks.Add(tick);
                if (_valueTicks.Count > 100) break; // guard against a pathological step
            }
        }

        // The value-axis equivalent of Plotly's automargin: wide enough for the widest tick label it will draw.
        private double MeasureValueAxisWidth(double width)
        {
            var widest = 0.0;
            foreach (var tick in _valueTicks) widest = Math.Max(widest, MeasureLabel(_valueFormatter(tick)));

            //The 6px gap to the axis, and as much again at the outer edge.
            var needed = widest + 12 + (string.IsNullOrEmpty(_yAxisTitle) ? 0 : 14);
            return Math.Max(28, Math.Min(needed, width * 0.4));
        }

        private const int ValueTicks = 4;

        private const double PlotMarginRight = 12;

        private int EffectiveMaxXTicks()
        {
            if (_maxXTicks > 0) return _maxXTicks;
            return Math.Max(2, (int)(_plotWidth / 70));
        }

        /// <summary>Formats a continuous X value using the configured X formatter, falling back to a plain number.</summary>
        protected string FormatXValue(double value)
        {
            if (_xIsTime)
            {
                var format = _xTimeFormat ?? AdaptiveTimeFormat(_viewXMax - _viewXMin);
                return LocalTimeText(value, format);
            }

            return _xFormatter is object ? _xFormatter(value) : value.ToString("0.##");
        }

        //From the parts of the local time the browser gives: ToLocalTime is an hour or more out for some hours either side
        //of a change of the clock, which put "00:00" under three ticks in a row.
        private static string LocalTimeText(double value, string format)
        {
            var date = Script.Write<object>("new Date({0} * 1000)", (double)ClampToUnixSeconds(value));

            return new DateTime(
                Math.Max(1, Math.Min(9999, Script.Write<int>("{0}.getFullYear()", date))),
                Script.Write<int>("{0}.getMonth() + 1", date),
                Script.Write<int>("{0}.getDate()", date),
                Script.Write<int>("{0}.getHours()", date),
                Script.Write<int>("{0}.getMinutes()", date),
                Script.Write<int>("{0}.getSeconds()", date)).ToString(format);
        }

        // Year 1 and year 9999 as Unix seconds: FromUnixTimeSeconds throws outside them, and an axis label is
        // not worth an exception. A range that ran past either end still draws, pinned to the end it ran past.
        private const double MinUnixSeconds = -62135596800.0;
        private const double MaxUnixSeconds = 253402300799.0;

        private static long ClampToUnixSeconds(double value)
        {
            if (double.IsNaN(value)) return 0;
            return (long)Math.Max(MinUnixSeconds, Math.Min(MaxUnixSeconds, value));
        }

        // A fixed "HH:mm" prints the same label ten times across a one-minute window, and no time at all across
        // a year, so the precision follows the tick step: sub-minute steps need seconds, day-scale steps need
        // the date. Keyed off the step rather than the span so neighbouring ticks can never print the same label.
        private string AdaptiveTimeFormat(double spanSeconds)
        {
            var step = _lastTimeStep > 0 ? _lastTimeStep : spanSeconds / 8;

            if (step < 60) return "HH:mm:ss";
            if (step < 86400) return "HH:mm";
            if (step < 2592000) return "MM-dd";
            return "yyyy-MM";
        }

        private void DrawGridAndAxes()
        {
            var textColor = Theme.Default.Foreground;

            foreach (var value in _valueTicks)
            {
                var y = PixelY(value);

                if (_showGrid)
                {
                    DrawGridline(_plotLeft, y, _plotLeft + _plotWidth, y);
                }

                if (_showAxes)
                {
                    var label = El("text");
                    Attr(label, "x", _plotLeft - 6);
                    Attr(label, "y", y + 3);
                    Attr(label, "text-anchor", "end");
                    Attr(label, "font-size", "10");
                    Attr(label, "fill", textColor);
                    label.textContent = _valueFormatter(value);
                    _svg.appendChild(label);
                }
            }

            if (!_showAxes) return;

            if (_continuousX) DrawContinuousXLabels(textColor);
            else DrawCategoryXLabels(textColor);

            DrawAxisTitles(textColor);

            // The axis is drawn at zero when the values run to both sides of it: that is the line they are read from,
            // and at the foot of the plot it would say nothing about which bars are negative.
            var axisY = _minValue < 0 && _maxValue > 0 ? PixelY(0) : _plotTop + _plotHeight;
            var axis  = El("line");
            Attr(axis, "x1", _plotLeft);
            Attr(axis, "y1", axisY);
            Attr(axis, "x2", _plotLeft + _plotWidth);
            Attr(axis, "y2", axisY);
            Attr(axis, "stroke", textColor);
            Attr(axis, "stroke-width", 1);
            _svg.appendChild(axis);
        }

        //Quiet enough for the data to stand on. A theme sets the colour with the variable, or draws the line its own way
        //through the class.
        private void DrawGridline(double x1, double y1, double x2, double y2)
        {
            var line = El("line");
            Attr(line, "class", "tss-chart-grid");
            Attr(line, "x1", x1);
            Attr(line, "y1", y1);
            Attr(line, "x2", x2);
            Attr(line, "y2", y2);
            Attr(line, "stroke", "var(--tss-chart-grid-color, " + Theme.Default.Border + ")");
            Attr(line, "stroke-width", 1);
            _svg.appendChild(line);
        }

        private void DrawCategoryXLabels(string textColor)
        {
            if (_categories.Length == 0 || _pointCount == 0) return;

            var count = Math.Min(_categories.Length, _pointCount);
            var step  = Math.Max(1, (int)Math.Ceiling(count / (double)EffectiveMaxXTicks()));

            // A label is centred on its slot, so it may take the slots of the labels skipped by the step.
            var room  = count > 1
                ? (CategoryCenterX(1) - CategoryCenterX(0)) * step - CATEGORY_LABEL_GAP
                : _plotWidth;

            for (int i = 0; i < count; i += step)
            {
                var label = El("text");
                Attr(label, "x", CategoryCenterX(i));
                Attr(label, "y", _plotTop + _plotHeight + 14);
                Attr(label, "text-anchor", "middle");
                Attr(label, "font-size", "10");
                Attr(label, "fill", textColor);
                label.textContent = _categories[i];
                _svg.appendChild(label);

                if (_labelAngle > 0)
                {
                    var x = CategoryCenterX(i);
                    var y = _plotTop + _plotHeight + TURNED_LABEL_OFFSET;
                    Attr(label, "y", y);
                    Attr(label, "text-anchor", "end");
                    Attr(label, "dominant-baseline", _labelAngle >= 90 ? "middle" : "hanging");
                    Attr(label, "transform", $"rotate(-{_labelAngle} {x.ToString("0.##")} {y.ToString("0.##")})");
                    FitLabel(label, _categories[i], _labelMaxLength);
                }
                else
                {
                    FitLabel(label, _categories[i], room);
                }
            }
        }

        private const double CATEGORY_LABEL_GAP      = 4;
        private const double TURNED_LABEL_OFFSET     = 10;
        private const double LABEL_FONT_SIZE         = 10;
        private const double TURNED_LABELS_MAX_SHARE = 0.4;

        // Decides the angle of the category labels and makes room for them: below the axis for their height, and
        // to the left for the first angled label, which runs left of its slot.
        private void ResolveCategoryLabelLayout(
            double     width,
            double     height,
            double     marginRight,
            ref double marginLeft,
            ref double marginBottom)
        {
            _labelAngle = 0;

            if (!_showAxes || _continuousX || _categories.Length == 0 || _pointCount == 0) return;
            if (_categoryLabels == ChartCategoryLabels.Horizontal) return;

            var count    = Math.Min(_categories.Length, _pointCount);
            var plotW    = Math.Max(1, width - marginLeft - marginRight);
            var maxTicks = _maxXTicks > 0 ? _maxXTicks : Math.Max(2, (int)(plotW / 70));
            var step     = Math.Max(1, (int)Math.Ceiling(count / (double)maxTicks));
            var slot     = plotW / count;
            var widest   = 0.0;

            for (int i = 0; i < count; i += step) widest = Math.Max(widest, MeasureLabel(_categories[i]));

            if (_categoryLabels == ChartCategoryLabels.Auto && (count == 1 || widest <= slot * step - CATEGORY_LABEL_GAP)) return;

            _labelAngle = _categoryLabels == ChartCategoryLabels.Vertical ? 90 : 45;

            var rad   = _labelAngle * Math.PI / 180;
            var sin   = Math.Sin(rad);
            var cos   = _labelAngle >= 90 ? 0 : Math.Cos(rad);
            var cap   = height * TURNED_LABELS_MAX_SHARE;

            _labelMaxLength = Math.Max(LABEL_FONT_SIZE, (cap - TURNED_LABEL_OFFSET - LABEL_FONT_SIZE * cos) / sin);

            var run = Math.Min(widest, _labelMaxLength);

            _labelExtent = TURNED_LABEL_OFFSET + run * sin + LABEL_FONT_SIZE * cos + 2;

            var titleRoom = string.IsNullOrEmpty(_xAxisTitle) ? 0 : 16;
            marginBottom  = Math.Max(marginBottom, _labelExtent + titleRoom + _legendInsetBottom);

            if (cos > 0)
            {
                var overhang = run * cos - (marginLeft + slot / 2) + 2;
                if (overhang > 0) marginLeft += overhang;
            }
        }

        private void DrawContinuousXLabels(string textColor)
        {
            var tickValues = _xIsTime
                ? TimeTicks(_viewXMin, _viewXMax, EffectiveMaxXTicks())
                : NiceTicks(_viewXMin, _viewXMax, EffectiveMaxXTicks());

            foreach (var tick in tickValues)
            {
                if (tick < _viewXMin || tick > _viewXMax) continue;

                var x = PixelXForValue(tick);

                if (_showGrid)
                {
                    DrawGridline(x, _plotTop, x, _plotTop + _plotHeight);
                }

                var label = El("text");
                Attr(label, "x", x);
                Attr(label, "y", _plotTop + _plotHeight + 14);
                Attr(label, "text-anchor", "middle");
                Attr(label, "font-size", "10");
                Attr(label, "fill", textColor);
                label.textContent = FormatXValue(tick);
                _svg.appendChild(label);

                //A tick at the end of the range keeps its whole label: past the edge of the drawing it is cut off,
                //in the exported image always.
                var overhang = x + TextLength(label) / 2 - (_plotLeft + _plotWidth + PlotMarginRight);
                if (overhang > 0) Attr(label, "x", x - overhang);
            }
        }

        private const double HOUR = 3600;
        private const double DAY  = 86400;
        private const double YEAR = 31536000;

        // Wall-clock steps, so a time axis reads 30s / 5min / 6h rather than the 20s and 50s a decimal
        // 1/2/5 x 10^n progression would land on.
        private static readonly double[] TimeSteps =
        {
            1, 2, 5, 10, 15, 30,                            // seconds
            60, 120, 300, 600, 900, 1800,                   // minutes
            HOUR, 7200, 10800, 21600, 43200,                // hours
            DAY, 172800, 604800, 1209600,                   // days and weeks
            2592000, 7776000, 15552000, YEAR                // months and a year: 1, 3, 6 and 12 of them
        };

        private List<double> TimeTicks(double min, double max, int maxCount)
        {
            var span = max - min;

            if (span <= 0 || maxCount < 1) return new List<double>();

            var target = span / maxCount;
            var step   = Math.Max(1, NiceStep(target / YEAR)) * YEAR;

            for (int i = 0; i < TimeSteps.Length; i++)
            {
                if (TimeSteps[i] >= target)
                {
                    step = TimeSteps[i];
                    break;
                }
            }

            _lastTimeStep = step;

            //The labels are local times, so that is where the ticks have to fall: a day starts at local midnight, not at
            //the multiple of 86400 that reads 02:00 in Berlin, and a month at its first rather than every 30 days.
            if (step < DAY) return ClockTicks(min, max, step);
            if (step < 2592000) return DayTicks(min, max, (int)(step / DAY));

            return MonthTicks(min, max, step < YEAR ? (int)(step / 2592000) : (int)Math.Round(step / YEAR) * 12);
        }

        private const int MaxTicks = 200; // guards against a pathological step

        // Every whole step of the local clock. Where the clock changes, a step it skips has no tick and one it repeats
        // an hour later has two, both labelled with the time it was.
        private static List<double> ClockTicks(double min, double max, double step)
        {
            var result = new List<double>();
            var offset = LocalOffset(min);
            var wall   = Math.Ceiling((min + offset) / step) * step;

            while (result.Count < MaxTicks)
            {
                var tick = wall - offset;

                if (tick > max) break;

                var actual = LocalOffset(tick);

                if (actual != offset)
                {
                    //The first tick past a change of the clock. Read with the new offset it may still be a whole step (an
                    //hourly tick always is); if not, the whole step is as far away as the clock moved, unless it was skipped.
                    if ((tick + actual) % step != 0)
                    {
                        tick = wall - actual;

                        if (LocalOffset(tick) != actual)
                        {
                            wall += step;
                            continue;
                        }
                    }

                    offset = actual;
                    wall   = tick + actual;
                }

                if (tick >= min && tick <= max) result.Add(tick);

                wall += step;
            }

            return result;
        }

        // Every n-th local midnight, counted from a fixed Monday so that panning does not renumber them and weeks start on one.
        private static List<double> DayTicks(double min, double max, int days)
        {
            var result = new List<double>();
            var day    = Math.Floor((min + LocalOffset(min)) / DAY);

            for (day -= (((day + 3) % days) + days) % days; result.Count < MaxTicks; day += days)
            {
                var tick = LocalMidnight(1970, 0, 1 + day);

                if (tick > max) break;
                if (tick >= min) result.Add(tick);
            }

            return result;
        }

        private static List<double> MonthTicks(double min, double max, int months)
        {
            var result = new List<double>();
            var month  = Script.Write<double>("new Date({0} * 1000).getFullYear() * 12 + new Date({0} * 1000).getMonth()", min);

            if (double.IsNaN(month)) return result;

            for (month = Math.Floor(month / months) * months; result.Count < MaxTicks; month += months)
            {
                var tick = LocalMidnight(Math.Floor(month / 12), ((month % 12) + 12) % 12, 1);

                if (double.IsNaN(tick) || tick > max) break;
                if (tick >= min) result.Add(tick);
            }

            return result;
        }

        // Seconds the local clock is ahead of UTC at a Unix time.
        private static double LocalOffset(double unixSeconds)
        {
            var offset = Script.Write<double>("-new Date({0} * 1000).getTimezoneOffset() * 60", unixSeconds);
            return double.IsNaN(offset) ? 0 : offset;
        }

        // Unix time of a local midnight. The day may run past the end of the month, as Date allows.
        private static double LocalMidnight(double year, double month, double day) => Script.Write<double>("new Date({0}, {1}, {2}).getTime() / 1000", year, month, day);

        /// <summary>
        /// Rounds a rough interval up to the nearest 1, 2 or 5 times a power of ten, which is what makes an axis
        /// read as 0 / 200 / 400 rather than 0 / 168.4 / 336.8. Returns 0 for an interval it cannot represent.
        /// </summary>
        private static double NiceStep(double rough)
        {
            if (rough <= 0 || double.IsNaN(rough) || double.IsInfinity(rough)) return 0;

            var magnitude  = Math.Pow(10, Math.Floor(Math.Log10(rough)));
            var normalized = rough / magnitude;

            if (normalized <= 1) return magnitude;
            if (normalized <= 2) return 2 * magnitude;
            if (normalized <= 5) return 5 * magnitude;
            return 10 * magnitude;
        }

        // Ticks land on 1/2/5 x 10^n so labels read as round numbers at any zoom level.
        private static List<double> NiceTicks(double min, double max, int maxCount)
        {
            var result = new List<double>();
            var span   = max - min;

            if (span <= 0 || maxCount < 1) return result;

            var step = NiceStep(span / maxCount);

            if (step <= 0) return result;

            var start = Math.Ceiling(min / step) * step;

            for (var tick = start; tick <= max + step * 0.001; tick += step)
            {
                result.Add(tick);
                if (result.Count > 200) break; // guard against a pathological step
            }

            return result;
        }

        private void DrawAxisTitles(string textColor)
        {
            if (!string.IsNullOrEmpty(_xAxisTitle))
            {
                var label = El("text");
                Attr(label, "x", _plotLeft + _plotWidth / 2);
                Attr(label, "y", _plotTop + _plotHeight + (_labelAngle > 0 ? _labelExtent + 12 : 30));
                Attr(label, "text-anchor", "middle");
                Attr(label, "font-size", "10");
                Attr(label, "fill", textColor);
                label.textContent = _xAxisTitle;
                _svg.appendChild(label);
            }

            if (!string.IsNullOrEmpty(_yAxisTitle))
            {
                var label = El("text");
                Attr(label, "x", 10);
                Attr(label, "y", _plotTop + _plotHeight / 2);
                Attr(label, "text-anchor", "middle");
                Attr(label, "font-size", "10");
                Attr(label, "fill", textColor);
                Attr(label, "transform", $"rotate(-90 10 {(_plotTop + _plotHeight / 2).ToString("0.###")})");
                label.textContent = _yAxisTitle;
                _svg.appendChild(label);
            }
        }

        /// <summary>Returns the pixel X coordinate of the center of category slot <paramref name="index"/>.</summary>
        protected double CategoryCenterX(int index)
        {
            if (_pointCount <= 1) return _plotLeft + _plotWidth / 2;
            // Bar-style centered slots; line/area override via PointX for edge-to-edge layout.
            var slot = _plotWidth / _pointCount;
            return _plotLeft + slot * index + slot / 2;
        }

        /// <summary>Returns the pixel X coordinate for point <paramref name="index"/> of a line/area series.</summary>
        protected double PointX(int index)
        {
            if (_pointCount <= 1) return _plotLeft + _plotWidth / 2;

            // Labelled categories: the point stands over its own label, where a bar of the same category would.
            if (_showAxes && _categories.Length > 0) return CategoryCenterX(index);

            return _plotLeft + _plotWidth * index / (_pointCount - 1);
        }

        /// <summary>Plots the series into the computed plot rectangle.</summary>
        protected abstract void RenderSeries();

        // ===================================================================
        //                     ZOOM / PAN / SPIKELINES
        // ===================================================================

        private void EnsureInteractions()
        {
            if (_interactionsAttached) return;
            _interactionsAttached = true;

            _svg.addEventListener("wheel", (Action<Event>)(e =>
            {
                if (!_zoomable || !_continuousX) return;

                var we = e.As<WheelEvent>();

                //A plain wheel is the page's, and is left to it - said out loud, because a chart that ignores
                //the wheel in silence reads as a broken chart rather than as one waiting for a key.
                if (_wheelNeedsCtrl && !we.ctrlKey && !we.metaKey)
                {
                    ShowWheelZoomHint();
                    return;
                }

                we.preventDefault();

                var factor = we.deltaY < 0 ? 0.8 : 1.25;
                ZoomAround(PlotXValueAt(we.clientX), factor);
            }));

            _svg.addEventListener("mousedown", (Action<Event>)(e =>
            {
                if (!_zoomable || !_continuousX) return;

                var me = e.As<MouseEvent>();
                me.preventDefault();
                BeginPan(me.clientX);
            }));

            _svg.addEventListener("dblclick", (Action<Event>)(e =>
            {
                if (!_zoomable || !_continuousX || !_hasExplicitRange) return;

                ResetXRange();
            }));

            AttachTouch();

            _svg.addEventListener("mousemove", (Action<Event>)(e =>
            {
                if (!_showSpikes) return;
                UpdateSpike(e.As<MouseEvent>().clientX);
            }));

            _svg.addEventListener("mouseleave", (Action<Event>)(_ => ClearOverlay()));
        }

        //Built on the first plain wheel and then kept: a chart the user scrolls past again and again would
        //otherwise churn an element per notch.
        private void ShowWheelZoomHint()
        {
            if (_wheelHint is null)
            {
                _wheelHint             = Div(Att("tss-chart-zoom-hint"));
                _wheelHint.textContent = KeyboardShortcut.IsApple() ? "Hold \u2318 and scroll to zoom" : "Hold Ctrl and scroll to zoom";

                _wheelHint.style.position      = "absolute";
                _wheelHint.style.left          = "50%";
                _wheelHint.style.top           = "50%";
                _wheelHint.style.transform     = "translate(-50%, -50%)";
                _wheelHint.style.pointerEvents = "none";
                _wheelHint.style.padding       = "4px 10px";
                _wheelHint.style.borderRadius  = "4px";
                _wheelHint.style.fontSize      = "12px";
                _wheelHint.style.background    = Theme.Default.Background;
                _wheelHint.style.color         = Theme.Default.Foreground;
                _wheelHint.style.border        = "1px solid " + Theme.Default.Border;
                _wheelHint.style.opacity       = "0";
                _wheelHint.style.transition    = "opacity 0.15s";

                _container.appendChild(_wheelHint);
            }

            _wheelHint.style.opacity = "1";

            window.clearTimeout(_wheelHintTimeout);
            _wheelHintTimeout = window.setTimeout(_ => _wheelHint.style.opacity = "0", 1200);
        }

        private double PlotXValueAt(double clientX)
        {
            var local = ToLocalX(clientX);
            var ratio = (local - _plotLeft) / Math.Max(1, _plotWidth);

            ratio = Math.Max(0, Math.Min(1, ratio));
            return _viewXMin + (_viewXMax - _viewXMin) * ratio;
        }

        private void ZoomAround(double anchor, double factor)
        {
            var span    = _viewXMax - _viewXMin;
            var newSpan = ClampXSpan(span * factor);

            if (newSpan <= 0 || newSpan == span) return; // already against a zoom limit

            var leftShare = (anchor - _viewXMin) / Math.Max(1e-9, span);

            XRange(anchor - newSpan * leftShare, anchor + newSpan * (1 - leftShare));
            RaiseRangeChanged(isAutoRange: false);
        }

        // A wheel gesture is unbounded and nothing downstream copes with where that ends up: a span of a few
        // microseconds leaves the axis without a tick to print, and one of a hundred thousand years runs the
        // time formatter off the end of the calendar. Limits are relative to the data unless the caller pinned them.
        private double ClampXSpan(double span)
        {
            if (double.IsNaN(span) || double.IsInfinity(span) || span <= 0) return 0;

            var reference = _hasDataExtent ? _dataXMax - _dataXMin : span;
            var min       = _minXSpan > 0 ? _minXSpan : reference * DefaultMinSpanFraction;
            var max       = _maxXSpan > 0 ? _maxXSpan : reference * DefaultMaxSpanFactor;

            if (max > 0 && span > max) return max;
            if (min > 0 && span < min) return min;

            return span;
        }

        private const double DefaultMinSpanFraction = 0.001;
        private const double DefaultMaxSpanFactor   = 100;

        private void BeginPan(double startClientX)
        {
            //A mouseup released outside the document never reaches us, so the previous pan can still be
            //attached; leaving it there would have two of them fight over the range on the next drag.
            if (_endPan is object) _endPan();

            var startMin = _viewXMin;
            var startMax = _viewXMax;
            var perPixel = (startMax - startMin) / Math.Max(1, _plotWidth);
            var moved    = false;

            Action<Event> onMove = null;
            Action<Event> onUp   = null;

            onMove = e =>
            {
                var delta = (e.As<MouseEvent>().clientX - startClientX) * perPixel;

                if (delta == 0) return;

                moved = true;
                XRange(startMin - delta, startMax - delta);
            };

            onUp = e =>
            {
                if (_endPan is object) _endPan();

                //A plain click is a mousedown and a mouseup with nothing in between; republishing the range
                //there would make every click on the chart look like a pan to whatever OnRangeChanged drives.
                if (moved) RaiseRangeChanged(isAutoRange: false);
            };

            _endPan = () =>
            {
                _endPan = null;
                document.body.removeEventListener("mousemove", onMove);
                document.body.removeEventListener("mouseup", onUp);
            };

            document.body.addEventListener("mousemove", onMove);
            document.body.addEventListener("mouseup", onUp);
        }

        // ---------- Touch ----------

        private const double TAP_DISTANCE    = 24;
        private const double DOUBLE_TAP_MS   = 350;
        private const double PINCH_MIN_REACH = 24; // fingers closer than this turn a wobble into a leap

        private readonly Dictionary<int, double[]> _touches = new Dictionary<int, double[]>();

        // The gesture under way: the X values that were under the fingers when it (or the finger before last) began.
        private double _touchStartX;
        private double _touchStartReach;
        private double _touchStartSpan;
        private double _touchAnchor;
        private bool   _touchMoved;
        private bool   _touchDown;
        private double _lastTapAt;
        private double _lastTapX;
        private double _lastTapY;

        //One finger moves the plot sideways, two zoom it. A finger going up or down is the page's: "touch-action: pan-y" has
        //the browser take it, which reaches this as a pointercancel.
        private void AttachTouch()
        {
            _svg.addEventListener("pointerdown",   (Action<Event>)(e => OnTouch(e, OnTouchDown)));
            _svg.addEventListener("pointermove",   (Action<Event>)(e => OnTouch(e, OnTouchMove)));
            _svg.addEventListener("pointerup",     (Action<Event>)(e => OnTouch(e, OnTouchUp)));
            _svg.addEventListener("pointercancel", (Action<Event>)(e => OnTouch(e, OnTouchCancel)));

            //"pan-y" still lets two fingers scroll the page, which would end a pinch made upright
            _svg.addEventListener("touchstart", (Action<Event>)(e =>
            {
                if (IsZoomable && e.cancelable && Script.Write<int>("{0}.touches.length", e) > 1) e.preventDefault();
            }), new AddEventListenerOptions { passive = false });
        }

        private bool IsZoomable => _zoomable && _continuousX;

        private void OnTouch(Event e, Action<int, double, double> handler)
        {
            if (Script.Write<string>("{0}.pointerType", e) != "touch") return;

            var id = Script.Write<int>("{0}.pointerId", e);
            var me = e.As<MouseEvent>();
            handler(id, me.clientX, me.clientY);
        }

        private void OnTouchDown(int id, double x, double y)
        {
            if (!IsZoomable || _touches.Count >= 2) return;

            //On the drawing itself: the mark under the finger is replaced by the first frame of the gesture
            Script.Write("try { {0}.setPointerCapture({1}); } catch (_) { }", _svg, id);

            if (_touches.Count == 0)
            {
                _touchMoved = false;
                _touchDown  = true;
            }
            else
            {
                _touchDown = false; // two fingers are not a tap
            }

            _touches[id] = new[] { x, y };
            BeginTouchStep();
        }

        private void OnTouchMove(int id, double x, double y)
        {
            if (!_touches.TryGetValue(id, out var touch)) return;

            touch[0] = x;
            touch[1] = y;

            var (middle, reach) = TouchShape();

            //A finger that has not left its spot is a tap, and a tap is for the tooltip
            if (!_touchMoved && _touches.Count == 1 && Math.Abs(middle - _touchStartX) < 4) return;

            var span = _touches.Count == 2 ? ClampXSpan(_touchStartSpan * _touchStartReach / reach) : _touchStartSpan;
            if (span <= 0) return;

            _touchMoved = true;

            var min = _touchAnchor - span * PlotShareAt(middle);
            XRange(min, min + span);
        }

        private void OnTouchUp(int id, double x, double y)
        {
            if (!_touches.Remove(id)) return;

            if (_touches.Count > 0)
            {
                BeginTouchStep(); // the finger that stayed goes on panning from where it is
                return;
            }

            if (_touchMoved)
            {
                RaiseRangeChanged(isAutoRange: false);
                return;
            }

            if (!_touchDown) return;

            var now   = Script.Write<double>("performance.now()");
            var again = now - _lastTapAt < DOUBLE_TAP_MS && Math.Abs(x - _lastTapX) < TAP_DISTANCE && Math.Abs(y - _lastTapY) < TAP_DISTANCE;

            _lastTapAt = again ? 0 : now;
            _lastTapX  = x;
            _lastTapY  = y;

            if (again && _hasExplicitRange) ResetXRange();
        }

        private void OnTouchCancel(int id, double x, double y)
        {
            if (!_touches.Remove(id) || _touches.Count > 0) return;
            if (_touchMoved) RaiseRangeChanged(isAutoRange: false);
        }

        private void BeginTouchStep()
        {
            var (middle, reach) = TouchShape();

            _touchStartX     = middle;
            _touchStartReach = reach;
            _touchStartSpan  = _viewXMax - _viewXMin;
            _touchAnchor     = _viewXMin + _touchStartSpan * PlotShareAt(middle);
        }

        // The middle of the fingers along X, and how far apart they are in any direction.
        private (double Middle, double Reach) TouchShape()
        {
            var points = _touches.Values.ToArray();
            if (points.Length < 2) return (points[0][0], PINCH_MIN_REACH);

            var dx = points[0][0] - points[1][0];
            var dy = points[0][1] - points[1][1];
            return ((points[0][0] + points[1][0]) / 2, Math.Max(PINCH_MIN_REACH, Math.Sqrt(dx * dx + dy * dy)));
        }

        // Where in the plot a pointer is, as a share of its width; outside it when the pointer is.
        private double PlotShareAt(double clientX) => (ToLocalX(clientX) - _plotLeft) / Math.Max(1, _plotWidth);

        private void RaiseRangeChanged(bool isAutoRange)
        {
            if (_onRangeChanged is null) return;
            _onRangeChanged(new ChartRange(_viewXMin, _viewXMax, isAutoRange));
        }

        private void ClearOverlay()
        {
            if (_overlay is null) return;
            while (_overlay.firstChild != null) _overlay.removeChild(_overlay.firstChild);
        }

        private void UpdateSpike(double clientX)
        {
            if (_overlay is null || _pointCount == 0) return;

            ClearOverlay();

            var pixel = ToLocalX(clientX);

            if (pixel < _plotLeft || pixel > _plotLeft + _plotWidth) return;

            var line = El("line");
            Attr(line, "x1", pixel);
            Attr(line, "y1", _plotTop);
            Attr(line, "x2", pixel);
            Attr(line, "y2", _plotTop + _plotHeight);
            Attr(line, "stroke", Theme.Default.Foreground);
            Attr(line, "stroke-width", 1);
            Attr(line, "stroke-dasharray", "3 3");
            Attr(line, "opacity", "0.6");
            _overlay.appendChild(line);

            var readout = new List<string>();
            var xValue  = _continuousX ? PlotXValueAt(clientX) : 0.0;

            if (_continuousX) readout.Add(FormatXValue(xValue));

            for (int s = 0; s < _series.Count; s++)
            {
                var series = _series[s];
                var index  = NearestIndex(series, pixel);

                if (index < 0) continue;

                var name = string.IsNullOrEmpty(series.Name) ? "" : series.Name + ": ";

                if (!_continuousX && readout.Count == 0)
                {
                    readout.Add(index < _categories.Length ? _categories[index] : "#" + (index + 1));
                }

                readout.Add(name + _valueFormatter(series.Values[index]));

                var marker = El("circle");
                Attr(marker, "cx", SeriesPointX(series, index));
                Attr(marker, "cy", PixelY(series.Values[index]));
                Attr(marker, "r", 3.5);
                Attr(marker, "fill", ColorFor(s, series));
                Attr(marker, "stroke", Theme.Default.Background);
                Attr(marker, "stroke-width", 1);
                _overlay.appendChild(marker);
            }

            if (readout.Count > 0) DrawSpikeReadout(readout, pixel);
        }

        private int NearestIndex(ChartSeries series, double pixel)
        {
            var best         = -1;
            var bestDistance = double.MaxValue;

            //Ordered by X, the nearest plotted point is the first one on either side of the pointer
            if (_continuousX && IsSortedByX(series) && series.Values.Length > 0)
            {
                var at    = LowerBoundX(series, _viewXMin + (pixel - _plotLeft) / Math.Max(1, _plotWidth) * (_viewXMax - _viewXMin));
                var left  = at - 1;
                var right = at;

                while (left >= 0 && double.IsNaN(series.Values[left])) left--;
                while (right < series.Values.Length && double.IsNaN(series.Values[right])) right++;

                if (left >= 0)
                {
                    best         = left;
                    bestDistance = Math.Abs(SeriesPointX(series, left) - pixel);
                }

                if (right < series.Values.Length && Math.Abs(SeriesPointX(series, right) - pixel) < bestDistance) best = right;

                return best;
            }

            for (int i = 0; i < series.Values.Length; i++)
            {
                if (double.IsNaN(series.Values[i])) continue;

                var distance = Math.Abs(SeriesPointX(series, i) - pixel);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best         = i;
                }
            }

            return best;
        }

        private void DrawSpikeReadout(List<string> lines, double pixel)
        {
            const double lineHeight = 13;
            const double padding    = 5;

            var boxWidth  = lines.Max(l => l.Length) * 6.2 + padding * 2;
            var boxHeight = lines.Count * lineHeight + padding * 2;

            // Flip to the other side of the spike when the box would overflow the plot.
            var boxLeft = pixel + 10;
            if (boxLeft + boxWidth > _plotLeft + _plotWidth) boxLeft = pixel - 10 - boxWidth;

            var boxTop = _plotTop + 4;

            var box = El("rect");
            Attr(box, "x", boxLeft);
            Attr(box, "y", boxTop);
            Attr(box, "width", boxWidth);
            Attr(box, "height", boxHeight);
            Attr(box, "rx", 3);
            Attr(box, "fill", Theme.Default.Background);
            Attr(box, "stroke", Theme.Default.Border);
            Attr(box, "stroke-width", 1);
            Attr(box, "opacity", "0.95");
            _overlay.appendChild(box);

            for (int i = 0; i < lines.Count; i++)
            {
                var text = El("text");
                Attr(text, "x", boxLeft + padding);
                Attr(text, "y", boxTop + padding + lineHeight * (i + 1) - 3);
                Attr(text, "font-size", "10");
                Attr(text, "fill", Theme.Default.Foreground);
                text.textContent = lines[i];
                _overlay.appendChild(text);
            }
        }
    }
}
