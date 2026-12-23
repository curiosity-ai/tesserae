using System;
using System.Collections.Generic;
using System.Linq;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// How long each piece of work took, a dot apiece on one axis, piled up where they are alike: the usual case (p50), the
    /// tail (p95) and every straggler by itself, which an average hides. Values past a <see cref="Limit"/> are drawn hollow.
    /// </summary>
    [Transpose.Name("tss.CycleStrip")]
    public sealed class CycleStrip : ChartBase<CycleStrip>
    {
        private const double SIDE         = 8;
        private const double TOP          = 20;
        private const double BOTTOM       = 22;
        private const double LABEL_GAP    = 8;
        private const double LARGEST_DOT  = 4;
        private const double SMALLEST_DOT = 1.5;

        private double _limit = double.NaN;
        private string _limitLabel;
        private bool   _showPercentiles = true;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public CycleStrip() : base(200, 110)
        {
            _container.classList.add("tss-cyclestrip");
            _showLegend     = false;
            _valueFormatter = WorkDuration.Format;
        }

        /// <summary>Marks the longest it should take. What took longer is hollow and in the danger colour.</summary>
        public CycleStrip Limit(double limit, string label = null)
        {
            _limit      = limit;
            _limitLabel = label;
            QueueRender();
            return this;
        }

        /// <summary>Shows or hides the p50 and p95 lines. Shown by default.</summary>
        public CycleStrip Percentiles(bool show = true) { _showPercentiles = show; QueueRender(); return this; }

        private double[] Sorted() => _series.Count == 0 ? new double[0] : _series[0].Values.Where(v => !double.IsNaN(v)).OrderBy(v => v).ToArray();

        // Between the two nearest values, as every other tool computes it
        private static double Quantile(double[] sorted, double q)
        {
            var at    = (sorted.Length - 1) * q;
            var below = (int)Math.Floor(at);
            var above = Math.Min(sorted.Length - 1, below + 1);
            return sorted[below] + (sorted[above] - sorted[below]) * (at - below);
        }

        protected override void RenderChart(double width, double height)
        {
            var sorted = Sorted();
            if (sorted.Length == 0) return;

            var axisY     = height - BOTTOM;
            var plotWidth = Math.Max(10, width - SIDE * 2);
            var peak      = Math.Max(sorted[sorted.Length - 1], double.IsNaN(_limit) ? 0 : _limit * 1.08);
            var step      = TickStep(peak > 0 ? peak : 1, Math.Max(2, (int)(plotWidth / 90)));
            var top       = Math.Ceiling((peak > 0 ? peak : 1) / step) * step;

            Func<double, double> x = v => SIDE + Math.Max(0, v) / top * plotWidth;

            DrawAxis(x, axisY, step, top, width);
            if (!double.IsNaN(_limit)) DrawLimit(x(_limit), axisY, width);
            if (_showPercentiles) DrawPercentiles(x, sorted, axisY, width);
            DrawDots(x, sorted, axisY);
        }

        // Clock steps once the values are minutes, so an axis of the default format reads 5, 10, 15 min rather than 3 min 20 s
        private double TickStep(double peak, int count)
        {
            var rough = peak / count;

            if (_valueFormatter == (Func<double, string>)WorkDuration.Format && peak > 90)
            {
                foreach (var step in new double[] { 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400, 21600, 43200, 86400 })
                {
                    if (step >= rough) return step;
                }
            }

            var magnitude  = Math.Pow(10, Math.Floor(Math.Log10(rough)));
            var normalized = rough / magnitude;
            return (normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10) * magnitude;
        }

        private void DrawAxis(Func<double, double> x, double y, double step, double top, double width)
        {
            Line(SIDE, y, width - SIDE, y, "tss-cyclestrip-axis");

            for (int i = 0; i * step <= top + step * 1e-6; i++)
            {
                var at = x(i * step);
                Line(at, y, at, y + 4, "tss-cyclestrip-axis");
                Text(_valueFormatter(i * step), at, y + 16, width, "tss-cyclestrip-tick");
            }
        }

        private void DrawLimit(double at, double axisY, double width)
        {
            var zone = El("rect");
            Attr(zone, "class", "tss-cyclestrip-over");
            Attr(zone, "x", at);
            Attr(zone, "y", TOP - 4);
            Attr(zone, "width", Math.Max(0, width - SIDE - at));
            Attr(zone, "height", axisY - TOP + 4);
            _svg.appendChild(zone);

            Line(at, TOP - 4, at, axisY, "tss-cyclestrip-limit");
        }

        // Every line's name is on the row above the plot. They are placed in order of their lines, each at least a gap past
        // the one before, so two that fall together never write over each other.
        private void DrawPercentiles(Func<double, double> x, double[] sorted, double axisY, double width)
        {
            var p50 = Quantile(sorted, 0.5);
            var p95 = Quantile(sorted, 0.95);

            Line(x(p50), TOP - 4, x(p50), axisY, "tss-cyclestrip-p50");
            Line(x(p95), TOP - 4, x(p95), axisY, "tss-cyclestrip-p95");

            var names = new List<(string Text, double At, string Class)>
            {
                ("p50 " + _valueFormatter(p50), x(p50), "tss-cyclestrip-label"),
                ("p95 " + _valueFormatter(p95), x(p95), "tss-cyclestrip-label")
            };

            if (!double.IsNaN(_limit)) names.Add((LimitText, x(_limit), "tss-cyclestrip-label tss-cyclestrip-label-limit"));

            var placed = names.OrderBy(n => n.At).ToArray();
            var widths = placed.Select(n => MeasureLabel(n.Text, 11)).ToArray();
            var lefts  = new double[placed.Length];
            var free   = 2.0;

            for (int i = 0; i < placed.Length; i++)
            {
                lefts[i] = Math.Max(free, placed[i].At - widths[i] / 2);
                free     = lefts[i] + widths[i] + LABEL_GAP;
            }

            var end = width - 2;

            for (int i = placed.Length - 1; i >= 0; i--)
            {
                lefts[i] = Math.Max(2, Math.Min(lefts[i], end - widths[i]));
                end      = lefts[i] - LABEL_GAP;
            }

            for (int i = 0; i < placed.Length; i++) Text(placed[i].Text, lefts[i] + widths[i] / 2, 11, width, placed[i].Class);
        }

        private string LimitText => string.IsNullOrEmpty(_limitLabel) ? "Limit".t() + " " + _valueFormatter(_limit) : _limitLabel;

        private void DrawDots(Func<double, double> x, double[] sorted, double axisY)
        {
            var room   = axisY - TOP - 4;
            var radius = LARGEST_DOT;
            int[] slots;
            int   highest;

            // The largest dot at which the highest pile still fits. Below the smallest the dots of a pile overlap instead.
            while (true)
            {
                var pitch = radius * 2 + 1;
                slots   = sorted.Select(v => (int)Math.Round((x(v) - SIDE) / pitch)).ToArray();
                highest = slots.GroupBy(s => s).Max(g => g.Count());

                if (highest * pitch <= room || radius <= SMALLEST_DOT) break;
                radius -= 0.5;
            }

            var across = radius * 2 + 1;
            var rise   = Math.Min(across, (room - radius * 2) / Math.Max(1, highest - 1));
            var piles  = new Dictionary<int, int>();

            for (int i = 0; i < sorted.Length; i++)
            {
                piles.TryGetValue(slots[i], out var below);
                piles[slots[i]] = below + 1;

                var over = !double.IsNaN(_limit) && sorted[i] > _limit;
                var dot  = El("circle");
                Attr(dot, "class", over ? "tss-cyclestrip-dot tss-cyclestrip-dot-over" : "tss-cyclestrip-dot");
                Attr(dot, "cx", SIDE + slots[i] * across);
                Attr(dot, "cy", axisY - 2 - radius - below * rise);
                Attr(dot, "r", radius);
                if (!over) Attr(dot, "fill", ColorFor(0, _series[0]));
                AttachPointTooltip(dot, _valueFormatter(sorted[i]) + (over ? ", " + "over the limit".t() : ""), 0, i);
                _svg.appendChild(dot);
            }
        }

        private void Line(double x1, double y1, double x2, double y2, string className)
        {
            var line = El("line");
            Attr(line, "class", className);
            Attr(line, "x1", x1);
            Attr(line, "y1", y1);
            Attr(line, "x2", x2);
            Attr(line, "y2", y2);
            _svg.appendChild(line);
        }

        // Centred on its place, but never past the edges of the chart
        private void Text(string text, double centre, double y, double width, string className)
        {
            var half  = MeasureLabel(text, 11) / 2;
            var label = El("text");
            Attr(label, "class", className);
            Attr(label, "x", Math.Max(half + 1, Math.Min(width - half - 1, centre)));
            Attr(label, "y", y);
            Attr(label, "font-size", "11");
            Attr(label, "text-anchor", "middle");
            label.textContent = text;
            _svg.appendChild(label);
        }

        /// <inheritdoc />
        protected override int MarkRows => _series.Count > 0 ? 1 : 0;

        /// <inheritdoc />
        protected override string BuildAriaLabel()
        {
            var sorted = Sorted();
            var name   = string.IsNullOrEmpty(_title) ? "" : _title + ". ";
            if (sorted.Length == 0) return name + "No data".t();

            var said = name + string.Format("{0} values, half within {1}, 95% within {2}, longest {3}".t(), sorted.Length, _valueFormatter(Quantile(sorted, 0.5)), _valueFormatter(Quantile(sorted, 0.95)), _valueFormatter(sorted[sorted.Length - 1]));

            return double.IsNaN(_limit) ? said : said + ". " + string.Format("{0} over the limit of {1}".t(), sorted.Count(v => v > _limit), _valueFormatter(_limit));
        }
    }
}
