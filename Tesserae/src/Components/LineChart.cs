using System.Collections.Generic;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// A lightweight, dependency-free SVG line chart. Plots one or more series as connected lines with
    /// hoverable points, value gridlines, category labels and a theme-aware palette. Fluent and responsive.
    /// </summary>
    [Transpose.Name("tss.LineChart")]
    public sealed class LineChart : CartesianChartBase<LineChart>
    {
        private bool _showPoints = true;

        /// <summary>
        /// Initializes a new instance of the <see cref="LineChart"/> class.
        /// </summary>
        public LineChart() : base() { _container.classList.add("tss-linechart"); }

        /// <summary>Shows or hides the per-point markers.</summary>
        public LineChart Points(bool show = true) { _showPoints = show; QueueRender(); return this; }

        /// <summary>
        /// Writes each series' name where its line ends, in its colour, which reads faster than a legend. Usually with
        /// <c>.Legend(false)</c>.
        /// </summary>
        public LineChart SeriesNames(bool show = true) { _showSeriesNames = show; QueueRender(); return this; }

        // Line charts fit the data range rather than forcing a zero baseline.
        protected override bool DefaultIncludeZeroBaseline => false;

        // The line runs between the points, so a segment crossing the window sizes the value axis on its own.
        protected override bool ConnectsPointsAcrossX => true;

        protected override void RenderSeries()
        {
            for (int s = 0; s < _series.Count; s++)
            {
                var series = _series[s];
                var color  = ColorFor(s, series);

                if (series.Values.Length == 0) continue;

                foreach (var run in DrawnSeriesRuns(series))
                {
                    if (run.Count == 0) continue;

                    var path = El("path");
                    Attr(path, "fill", "none");
                    Attr(path, "stroke", color);
                    Attr(path, "stroke-width", series.LineWidth);
                    Attr(path, "stroke-linejoin", "round");
                    Attr(path, "stroke-linecap", "round");
                    Attr(path, "d", BuildPath(series, run));
                    _plotSurface.appendChild(path);
                }
            }

            if (_showPoints) DrawPoints();
        }

        private string BuildPath(ChartSeries series, List<int> run)
        {
            var d = "";

            for (int p = 0; p < run.Count; p++)
            {
                var i = run[p];
                var x = Coordinate(SeriesPointX(series, i));
                var y = Coordinate(PixelY(series.Values[i]));
                d += (p == 0 ? "M " : " L ") + x + " " + y;
            }

            return d;
        }

        /// <inheritdoc />
        protected override Mark MarkAt(int row, int column) => PointMarkAt(row, column);
    }
}
