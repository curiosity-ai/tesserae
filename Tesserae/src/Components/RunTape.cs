using System;
using System.Collections.Generic;
using System.Linq;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>One run on a <see cref="RunTape"/>.</summary>
    [Transpose.Name("tss.TapeRun")]
    public sealed class TapeRun
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        /// <param name="status">How the run ended, or that it still runs.</param>
        /// <param name="duration">How long it took, in seconds unless the tape has a format of its own.</param>
        /// <param name="label">What it is called in the tooltip: a number, a branch.</param>
        public TapeRun(WorkStatus status, double duration, string label = null)
        {
            Status   = status;
            Duration = double.IsNaN(duration) || duration < 0 ? 0 : duration;
            Label    = label;
        }

        /// <summary>How the run ended, or that it still runs.</summary>
        public WorkStatus Status   { get; }
        /// <summary>How long it took.</summary>
        public double     Duration { get; }
        /// <summary>What it is called in the tooltip.</summary>
        public string     Label    { get; }
    }

    /// <summary>
    /// The latest runs of a job as a row of bars: the height is how long a run took, the fill how it ended. Runs that went well
    /// are quiet, so the ones that failed or got stuck are what is seen. It shows as many of the newest as fit its width.
    /// Where only the status counts, use <see cref="UptimeBars"/>.
    /// </summary>
    [Transpose.Name("tss.RunTape")]
    public sealed class RunTape : ComponentBase<RunTape, HTMLElement>
    {
        private const int BAR = 7;
        private const int GAP = 2;

        private readonly UptimeCells          _cells;
        private          TapeRun[]            _runs   = new TapeRun[0];
        private          Func<double, string> _format = WorkDuration.Format;
        private          Action<TapeRun>      _onClick;
        private          int                  _shown  = -1;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        /// <param name="runs">The runs, oldest first.</param>
        public RunTape(IEnumerable<TapeRun> runs = null)
        {
            InnerElement = Div(Att("tss-runtape"));
            _cells       = new UptimeCells(InnerElement, perRow: 0);

            var resizeObserver = new ResizeObserver((entries, obs) => Fit());
            DomObserver.WhenMounted(InnerElement, () =>
            {
                resizeObserver.observe(InnerElement);
                Fit();
                DomObserver.WhenRemoved(InnerElement, () => resizeObserver.unobserve(InnerElement));
            });

            if (runs is object) Runs(runs);
        }

        /// <summary>Replaces the runs, oldest first.</summary>
        public RunTape Runs(IEnumerable<TapeRun> runs)
        {
            _runs  = runs.ToArray();
            _shown = -1;
            Fit();
            return this;
        }

        /// <summary>Sets how a duration is written in the tooltip. Without it durations are seconds: "4 min 5 s".</summary>
        public RunTape FormatDuration(Func<double, string> format)
        {
            _format = format ?? WorkDuration.Format;
            _shown  = -1;
            Fit();
            return this;
        }

        /// <summary>Calls <paramref name="onClick"/> with the run whose bar was clicked, or chosen with Enter.</summary>
        public RunTape OnRunClick(Action<TapeRun> onClick)
        {
            _onClick = onClick;
            _shown   = -1;
            Fit();
            return this;
        }

        private void Fit()
        {
            var width = InnerElement.clientWidth;
            if (width <= 0) return;

            var fits = Math.Min(_runs.Length, Math.Max(1, (width + GAP) / (BAR + GAP)));
            if (fits == _shown) return;

            _shown = fits;
            Draw(_runs.Skip(_runs.Length - fits).ToArray());
        }

        private void Draw(TapeRun[] runs)
        {
            ClearChildren(InnerElement);
            _cells.Clear();

            var longest = runs.Length == 0 ? 0 : runs.Max(r => r.Duration);

            foreach (var run in runs)
            {
                // The whole column is the target, not only the drawn part: a short run is a few pixels tall
                var bar  = Div(Att("tss-runtape-bar"));
                var cell = Div(Att("tss-runtape-run " + run.Status.ToCssClass()), bar);
                bar.style.height = (longest > 0 ? run.Duration / longest * 100 : 0) + "%";

                var said = run.Status.ToText() + ", " + _format(run.Duration);
                if (!string.IsNullOrEmpty(run.Label)) said = run.Label + ": " + said;

                _cells.Add(cell, said, TextBlock(said));

                if (_onClick is object)
                {
                    cell.classList.add("tss-runtape-clickable");
                    cell.setAttribute("role", "button");
                    cell.addEventListener("click", _ => _onClick(run));
                    cell.addEventListener("keydown", e =>
                    {
                        var key = e.As<KeyboardEvent>().key;
                        if (key != "Enter" && key != " ") return;
                        StopEvent(e);
                        _onClick(run);
                    });
                }

                InnerElement.appendChild(cell);
            }

            _cells.Describe(string.Join(", ", new[] { string.Format("{0} runs".t(), runs.Length) }.Concat(
                runs.GroupBy(r => r.Status).OrderByDescending(g => g.Count()).Select(g => g.Count() + " " + g.Key.ToText().ToLower()))));
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
