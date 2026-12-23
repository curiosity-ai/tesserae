using System;
using System.Collections.Generic;
using System.Linq;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>One stage of a <see cref="FlowRibbon"/>: its name and how many got there.</summary>
    [Transpose.Name("tss.FlowStage")]
    public sealed class FlowStage
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public FlowStage(string label, double count)
        {
            Label = label ?? "";
            Count = double.IsNaN(count) || count < 0 ? 0 : count;
        }

        /// <summary>The stage's name.</summary>
        public string Label { get; }
        /// <summary>How many reached the stage.</summary>
        public double Count { get; }
    }

    /// <summary>
    /// A funnel read from left to right: the band is as high as what is still in, and what drops out after a stage peels off
    /// below it with its number. Above each band is the share that went on.
    /// </summary>
    [Transpose.Name("tss.FlowRibbon")]
    public sealed class FlowRibbon : ChartBase<FlowRibbon>
    {
        private const double COLUMN = 10;
        private const double SIDE   = 4;
        private const double TOP    = 24;
        private const double BOTTOM = 38;

        private FlowStage[] _stages = new FlowStage[0];

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public FlowRibbon() : base(240, 160)
        {
            _container.classList.add("tss-flowribbon");
            _showLegend = false;
        }

        /// <summary>
        /// Sets the stages in order. A stage usually holds no more than the one before it; the band widens where one does.
        /// </summary>
        public FlowRibbon Stages(params FlowStage[] stages)
        {
            _stages = stages ?? new FlowStage[0];
            return Series(new ChartSeries("Count".t(), _stages.Select(s => s.Count).ToArray()));
        }

        protected override void RenderChart(double width, double height)
        {
            var n = _stages.Length;
            if (n == 0) return;

            var room  = Math.Max(20, height - TOP - BOTTOM);
            var floor = TOP + room;
            var most  = Math.Max(1, _stages.Max(s => s.Count));
            var step  = n == 1 ? 0 : (width - SIDE * 2 - COLUMN) / (n - 1);
            var color = ColorFor(0, _series[0]);

            Func<int, double>    x    = i => SIDE + i * step;
            Func<double, double> tall = v => v / most * room;

            for (int i = 0; i + 1 < n; i++) DrawBand(i, x(i) + COLUMN, x(i + 1), tall, floor, color);

            for (int i = 0; i < n; i++)
            {
                var stage  = _stages[i];
                var column = El("rect");
                Attr(column, "class", "tss-flowribbon-stage");
                Attr(column, "x", x(i));
                Attr(column, "y", TOP);
                Attr(column, "width", COLUMN);
                Attr(column, "height", Math.Max(2, tall(stage.Count)));
                Attr(column, "fill", color);
                AttachPointTooltip(column, TooltipOf(i), 0, i);
                _svg.appendChild(column);

                // The first and the last name start and end with their column, so that neither is cut by the chart's edge
                var anchor = i == 0 ? "start" : i == n - 1 ? "end" : "middle";
                var at     = i == 0 ? x(i) : i == n - 1 ? x(i) + COLUMN : x(i) + COLUMN / 2;
                var space  = n == 1 ? width - SIDE * 2 : i == 0 || i == n - 1 ? step - Math.Min(step - 8, MeasureLabel(_stages[i == 0 ? 1 : n - 2].Label, 11)) / 2 - 8 : step - 8;

                Text(stage.Label, at, height - 20, anchor, "tss-flowribbon-label", space);
                Text(_valueFormatter(stage.Count), at, height - 5, anchor, "tss-flowribbon-count", space);
            }
        }

        private void DrawBand(int i, double left, double right, Func<double, double> tall, double floor, string color)
        {
            var from   = _stages[i].Count;
            var to     = _stages[i + 1].Count;
            var stays  = tall(Math.Min(from, to));
            var before = tall(from);
            var after  = tall(to);

            var band = El("path");
            Attr(band, "class", "tss-flowribbon-band");
            Attr(band, "d", to <= from
                ? $"M{Coordinate(left)} {Coordinate(TOP)}H{Coordinate(right)}V{Coordinate(TOP + after)}H{Coordinate(left)}Z"
                : $"M{Coordinate(left)} {Coordinate(TOP)}H{Coordinate(right)}V{Coordinate(TOP + after)}L{Coordinate(left)} {Coordinate(TOP + before)}Z");
            Attr(band, "fill", color);
            AttachPointTooltip(band, TooltipOf(i + 1));
            _svg.appendChild(band);

            var gap = right - left;

            if (from > 0)
            {
                var share = Math.Round(to / from * 100);
                Text((share == 100 && to < from ? 99 : share) + "%", left + gap / 2, TOP - 8, "middle", "tss-flowribbon-share", gap);
            }

            if (to >= from) return;

            // Off the bottom of the column, bending down to the floor, as wide there as it was high (as far as there is room)
            var lost  = Math.Max(1.5, before - stays);
            var outer = left + Math.Min(Math.Max(18, lost + 10), gap * 0.6);
            var inner = Math.Max(left, outer - lost);
            var y     = TOP + stays;

            var drop = El("path");
            Attr(drop, "class", "tss-flowribbon-drop");
            Attr(drop, "d", $"M{Coordinate(left)} {Coordinate(y)}Q{Coordinate(outer)} {Coordinate(y)} {Coordinate(outer)} {Coordinate(floor)}H{Coordinate(inner)}Q{Coordinate(inner)} {Coordinate(y + lost)} {Coordinate(left)} {Coordinate(y + lost)}Z");
            AttachPointTooltip(drop, DropOf(i));
            _svg.appendChild(drop);

            // Whole or not at all: the tooltip has it too
            var number = "−" + _valueFormatter(from - to);
            if (MeasureLabel(number, 11) <= right - outer - 6) Text(number, outer + 5, floor, "start", "tss-flowribbon-lost", right - outer - 5);
        }

        private string DropOf(int i) => string.Format("{0} dropped out after {1}".t(), _valueFormatter(_stages[i].Count - _stages[i + 1].Count), _stages[i].Label);

        private string TooltipOf(int i)
        {
            var said = _stages[i].Label + ": " + _valueFormatter(_stages[i].Count);
            if (i > 0 && _stages[0].Count > 0) said += $" ({(_stages[i].Count / _stages[0].Count * 100).ToString("0.#")}% {"of all".t()})";
            if (i > 0 && _stages[i].Count < _stages[i - 1].Count) said += ". " + DropOf(i - 1);
            return said;
        }

        private void Text(string text, double x, double y, string anchor, string className, double room)
        {
            if (room < 12) return;

            var label = El("text");
            Attr(label, "class", className);
            Attr(label, "x", x);
            Attr(label, "y", y);
            Attr(label, "font-size", "11");
            Attr(label, "text-anchor", anchor);
            label.textContent = text;
            _svg.appendChild(label);
            FitLabel(label, text, room);
        }

        /// <inheritdoc />
        internal override ChartDataRows ReadData()
        {
            var stages = _stages;
            return SeriesRows("Stage".t(), stages.Length, r => stages[r].Label);
        }

        /// <inheritdoc />
        protected override string BuildAriaLabel()
        {
            var name = string.IsNullOrEmpty(_title) ? "" : _title + ". ";
            return name + (_stages.Length == 0 ? "No data".t() : string.Join(", ", _stages.Select(s => s.Label + " " + _valueFormatter(s.Count))));
        }
    }
}
