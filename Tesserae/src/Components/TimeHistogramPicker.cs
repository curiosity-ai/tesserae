using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Transpose.Signals;

namespace Tesserae
{
    /// <summary>
    /// A single bucket (time slice) inside the <see cref="TimeHistogramPicker"/>.
    /// </summary>
    [Transpose.Name("tss.TimeHistogramBucket")]
    public sealed class TimeHistogramBucket
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public TimeHistogramBucket()
        {
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public TimeHistogramBucket(DateTime start, DateTime end, int count)
        {
            Start = start;
            End   = end;
            Count = count;
        }

        /// <summary>
        /// Starts the component's operation.
        /// </summary>
        public DateTime Start { get; set; }
        /// <summary>
        /// Gets or sets the end.
        /// </summary>
        public DateTime End { get; set; }
        /// <summary>
        /// Gets the number of items in the component.
        /// </summary>
        public int Count { get; set; }
    }

    [Transpose.Name("tss.TimeHistogramPicker")]
    public sealed class TimeHistogramPicker : IComponent, IBindableComponent<(DateTime from, DateTime to)>, ICanValidate<TimeHistogramPicker>
    {
        private const double Millisecond = 1;
        private const double Second      = 1000 * Millisecond;
        private const double Minute      = 60 * Second;
        private const double Hour        = 60 * Minute;
        private const double Day         = 24 * Hour;
        private const double Month       = 30 * Day;
        private const double Year        = 365 * Day;

        // Mirrors the bars layout in tss.timehistogrampicker.css: each bar is at least
        // MinBarWidth wide with BarGap between bars, and the bars container is inset by
        // HorizontalInset on each side. Used to work out how many bars actually fit.
        private const double MinBarWidth     = 2;
        private const double BarGap          = 2;
        private const double HorizontalInset = 8;

        private readonly HTMLDivElement            _container;
        private readonly HTMLDivElement            _histogram;
        private readonly HTMLDivElement            _track;
        private readonly HTMLDivElement            _selection;
        private readonly HTMLDivElement            _leftThumb;
        private readonly HTMLDivElement            _rightThumb;
        private readonly HTMLDivElement            _emptyMessage;
        private readonly HTMLDivElement            _axis;
        private readonly HTMLSpanElement           _axisStart;
        private readonly HTMLSpanElement           _axisEnd;
        private readonly HTMLDivElement            _dragBand;
        private readonly HTMLDivElement            _dragLabel;
        private readonly HTMLSpanElement           _dragLabelRange;
        private readonly HTMLSpanElement           _dragLabelCount;
        private readonly List<TimeHistogramBucket> _sourceBuckets = new List<TimeHistogramBucket>();
        private readonly List<TimeHistogramBucket> _buckets       = new List<TimeHistogramBucket>();
        private readonly List<HTMLElement>         _bars          = new List<HTMLElement>();
        private readonly ResizeObserver            _resizeObserver;

        private DateTime[]                      _values = new DateTime[0];
        private int                             _appliedFit = -1;
        private int                             _maxBuckets;
        // The selection and the displayed buckets are signals: a change writes them, and one render effect
        // (Render) writes to the DOM only what differs from what it wrote last. Several writes in one event
        // are one render, in a microtask.
        private readonly State<int>  _start          = new State<int>(-1);
        private readonly State<int>  _end            = new State<int>(-1);
        private readonly State<int>  _bucketsVersion = new State<int>(0);
        private readonly State<int>  _labelsVersion  = new State<int>(0);
        private readonly State<bool> _dragging       = new State<bool>(false);
        private readonly State<(DateTime from, DateTime to)> _rangeSignal = new State<(DateTime from, DateTime to)>((default(DateTime), default(DateTime)));
        private Watch                            _render;
        private int                              _renderedBucketsVersion = -1;
        private (DateTime from, DateTime to, int count) _lastRaised;
        private HTMLElement                      _hoveredBar;
        private double                           _dragTrackLeft, _dragTrackWidth, _dragBarsTop, _dragBarsHeight, _dragContainerWidth;
        private string                           _dragLabelText;
        private double                           _dragLabelWidth;

        private int _selectedStartIndex { get => _start.Peek(); set => _start.Value = value; }
        private int _selectedEndIndex   { get => _end.Peek();   set => _end.Value   = value; }
        private bool                            _isEnabled = true;
        private bool                            _usesPrecomputedBuckets;
        private bool                            _showBucketTooltipOnHover = true;
        private Func<DateTime, string>          _renderTime               = DateTimeRangeRenderer.RenderTime;
        private bool                            _usesCustomTimeRender;
        private Action<DateTime, DateTime, int> _rangeChanged;
        private Action                          _hideBarTooltip;

        private readonly SettableObservable<(DateTime from, DateTime to)> _observable
            = new SettableObservable<(DateTime from, DateTime to)>((default(DateTime), default(DateTime)));

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public TimeHistogramPicker(DateTime[] values, int maxBuckets = 80)
        {
            _maxBuckets = Math.Max(1, maxBuckets);

            _histogram    = Div(Att("tss-time-histogram-picker-bars"));

            // The picture of the data. What it is for, the two ends of the range, is on the thumbs, which are named sliders.
            _histogram.setAttribute("aria-hidden", "true");
            _emptyMessage = Div(Att("tss-time-histogram-picker-empty"), Span(Att(text: "No values")));

            _selection  = Div(Att("tss-time-histogram-picker-selection"));
            _leftThumb  = Div(Att("tss-time-histogram-picker-thumb tss-time-histogram-picker-thumb-left"));
            _rightThumb = Div(Att("tss-time-histogram-picker-thumb tss-time-histogram-picker-thumb-right"));
            _track      = Div(Att("tss-time-histogram-picker-track"), _selection, _leftThumb, _rightThumb);

            _axisStart = Span(Att("tss-time-histogram-picker-axis-label"));
            _axisEnd   = Span(Att("tss-time-histogram-picker-axis-label"));
            _axis      = Div(Att("tss-time-histogram-picker-axis"), _axisStart, _axisEnd);

            // Shown over the bars only while a thumb is dragged, so the range being picked can be read
            // without looking down at the axis.
            _dragBand       = Div(Att("tss-time-histogram-picker-drag-band"));
            _dragLabelRange = Span(Att("tss-time-histogram-picker-drag-label-range"));
            _dragLabelCount = Span(Att("tss-time-histogram-picker-drag-label-count"));
            _dragLabel      = Div(Att("tss-time-histogram-picker-drag-label"), _dragLabelRange, _dragLabelCount);
            _dragLabel.setAttribute("aria-hidden", "true");

            _container = Div(Att("tss-time-histogram-picker"), _histogram, _emptyMessage, _track, _axis, _dragBand, _dragLabel);
            HookDragEvents(_leftThumb,  true);
            HookDragEvents(_rightThumb, false);
            HookKeyboardEvents(_leftThumb,  true);
            HookKeyboardEvents(_rightThumb, false);

            // One pair of handlers for every bar, rather than two per bar rebuilt on each render.
            DelegatedEvents.On(_histogram, "mouseover", e => HoverBar(BarOf(e.target)));
            DelegatedEvents.On(_histogram, "mouseout",  e =>
            {
                var related = e.As<MouseEvent>().relatedTarget;
                if (BarOf(related) != _hoveredBar) HoverBar(null);
            });

            SetValues(values);

            // Re-bucket once the real width is known and whenever it changes, so the number of
            // rendered bars is always small enough to fit the chart instead of overflowing it.
            _resizeObserver = new ResizeObserver((entries, obs) => RefitToWidth());
            _resizeObserver.observe(_histogram);
            DomObserver.WhenRemoved(_container, () => _resizeObserver.unobserve(_histogram));
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public TimeHistogramPicker(TimeHistogramBucket[] buckets)
            : this((DateTime[])null)
        {
            SetBuckets(buckets);
        }

        /// <summary>
        /// Gets or sets the selected from.
        /// </summary>
        public DateTime SelectedFrom => HasSelection ? _buckets[_selectedStartIndex].Start : default;
        /// <summary>
        /// Gets or sets the selected to.
        /// </summary>
        public DateTime SelectedTo => HasSelection ? _buckets[_selectedEndIndex].End : default;
        /// <summary>
        /// Gets or sets the selected count.
        /// </summary>
        public int SelectedCount => HasSelection ? CountSelectedValues() : 0;

        /// <summary>
        /// The selected range as a signal: a binding that reads it reruns when the selection changes, whatever
        /// changed it (a drag, a key, <see cref="SetRange"/>, new values).
        /// </summary>
        public IReadable<(DateTime from, DateTime to)> RangeSignal => _rangeSignal;

        private bool HasSelection => _buckets.Count > 0 && _selectedStartIndex >= 0 && _selectedEndIndex >= _selectedStartIndex;

        /// <summary>
        /// Sets the values of the component.
        /// </summary>
        public TimeHistogramPicker SetValues(DateTime[] values)
        {
            _usesPrecomputedBuckets = false;
            _values                 = values?.ToArray() ?? new DateTime[0];
            Array.Sort(_values);
            BuildBuckets();
            ResetSelection();
            return this;
        }

        /// <summary>
        /// Sets the buckets of the component.
        /// </summary>
        public TimeHistogramPicker SetBuckets(TimeHistogramBucket[] buckets)
        {
            _usesPrecomputedBuckets = true;
            _values                 = new DateTime[0];
            _sourceBuckets.Clear();

            foreach (var bucket in (buckets ?? new TimeHistogramBucket[0]).Where(b => b != null).OrderBy(b => b.Start).ThenBy(b => b.End))
            {
                _sourceBuckets.Add(new TimeHistogramBucket(bucket.Start, bucket.End, Math.Max(0, bucket.Count)));
            }

            ResetSelection();
            return this;
        }

        /// <summary>
        /// Sets the range of the component.
        /// </summary>
        public TimeHistogramPicker SetRange(DateTime from, DateTime to)
        {
            if (_buckets.Count == 0)
            {
                return this;
            }

            if (to < from)
            {
                var tmp = from;
                from = to;
                to   = tmp;
            }

            _selectedStartIndex = FindBucketIndex(from, true);
            _selectedEndIndex   = FindBucketIndex(to,   false);

            if (_selectedEndIndex < _selectedStartIndex)
            {
                _selectedEndIndex = _selectedStartIndex;
            }

            SelectionChanged(true);
            return this;
        }

        /// <summary>
        /// Sets the most bars the histogram draws, 80 by default and at least 1. A narrow picker draws fewer.
        /// </summary>
        public TimeHistogramPicker MaxBuckets(int maxBuckets)
        {
            _maxBuckets = Math.Max(1, maxBuckets);

            if (!_usesPrecomputedBuckets)
            {
                BuildBuckets();
            }

            RebuildDisplayBuckets();
            _selectedStartIndex = _buckets.Count == 0 ? -1 : Math.Min(_selectedStartIndex,                              _buckets.Count - 1);
            _selectedEndIndex   = _buckets.Count == 0 ? -1 : Math.Min(Math.Max(_selectedEndIndex, _selectedStartIndex), _buckets.Count - 1);
            SelectionChanged(true);
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the range changed event fires.
        /// </summary>
        public TimeHistogramPicker OnRangeChanged(Action<DateTime, DateTime, int> handler)
        {
            _rangeChanged += handler;
            return this;
        }

        /// <summary>
        /// Runs <paramref name="onChange"/> with the start and end of the chosen range and the number of items in it. The same as
        /// <see cref="OnRangeChanged"/>.
        /// </summary>
        public TimeHistogramPicker OnChange(Action<DateTime, DateTime, int> onChange) => OnRangeChanged(onChange);

        /// <summary>
        /// Returns the component configured with the given custom time render.
        /// </summary>
        public TimeHistogramPicker WithCustomTimeRender(Func<DateTime, string> renderTime)
        {
            _renderTime           = renderTime ?? DateTimeRangeRenderer.RenderTime;
            _usesCustomTimeRender = renderTime != null;
            _labelsVersion.Value++;
            return this;
        }

        /// <summary>
        /// Shows the count on hover.
        /// </summary>
        public TimeHistogramPicker ShowCountOnHover(bool value = true)
        {
            return ShowBucketTooltipOnHover(value);
        }

        /// <summary>
        /// Shows the bucket tooltip on hover.
        /// </summary>
        public TimeHistogramPicker ShowBucketTooltipOnHover(bool value = true)
        {
            _showBucketTooltipOnHover = value;
            if (!value) HoverBar(null);
            return this;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => _isEnabled;
            set => Disabled(!value);
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(_container, new HTMLElement[] { _leftThumb, _rightThumb }));

        /// <summary>
        /// Gets or sets the validation error message displayed beneath the component.
        /// </summary>
        public string Error
        {
            get => Field.Error;
            set => Field.Error = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is currently in an invalid state.
        /// </summary>
        public bool IsInvalid
        {
            get => Field.IsInvalid;
            set => Field.IsInvalid = value;
        }

        /// <summary>
        /// Attaches a handler to the component's value-changed event. This is what validation listens to.
        /// </summary>
        public void Attach(ComponentEventHandler<TimeHistogramPicker> handler) => Field.Attach(() => handler(this));

        /// <summary>
        /// Disables the component.
        /// </summary>
        public TimeHistogramPicker Disabled(bool value = true)
        {
            _isEnabled = !value;
            _container.UpdateClassIf(value, "tss-disabled");
            _labelsVersion.Value++;
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            // The effect starts at the first Render, so the settings chained after the constructor cost no
            // DOM work of their own. It belongs to a root scope: it touches only this picker's own elements,
            // so it must not stop when the picker is moved or mounted again.
            if (_render is null)
            {
                Scope.Root("TimeHistogramPicker").Run(() => _render = new Watch(RenderChanges, name: "TimeHistogramPicker"));
            }

            return _container;
        }

        private void ResetSelection()
        {
            RebuildDisplayBuckets();
            _selectedStartIndex = _buckets.Count == 0 ? -1 : 0;
            _selectedEndIndex   = _buckets.Count - 1;
            SelectionChanged(false);
        }

        // Aggregates the full set of source buckets down to a number of display buckets that
        // actually fits the chart, widening each bucket's time span by merging adjacent ones.
        private void RebuildDisplayBuckets()
        {
            _buckets.Clear();

            var fit = ComputeFitBucketCount();
            _appliedFit = fit;
            _bucketsVersion.Value++;

            if (_sourceBuckets.Count == 0)
            {
                return;
            }

            if (_sourceBuckets.Count <= fit)
            {
                foreach (var bucket in _sourceBuckets)
                {
                    _buckets.Add(new TimeHistogramBucket(bucket.Start, bucket.End, bucket.Count));
                }
                return;
            }

            var groupSize = (int)Math.Ceiling(_sourceBuckets.Count / (double)fit);

            for (var i = 0; i < _sourceBuckets.Count; i += groupSize)
            {
                var end   = Math.Min(i + groupSize, _sourceBuckets.Count);
                var count = 0;

                for (var j = i; j < end; j++)
                {
                    count += _sourceBuckets[j].Count;
                }

                _buckets.Add(new TimeHistogramBucket(_sourceBuckets[i].Start, _sourceBuckets[end - 1].End, count));
            }
        }

        // How many bars fit the bars container at its current width; falls back to the configured
        // maximum while the element has no layout yet (e.g. before it is mounted).
        private int ComputeFitBucketCount()
        {
            var available = _histogram.clientWidth - (2 * HorizontalInset);

            if (available <= 0)
            {
                return _maxBuckets;
            }

            var fit = (int)Math.Floor((available + BarGap) / (MinBarWidth + BarGap));
            return Clamp(fit, 1, _maxBuckets);
        }

        // Re-aggregates the buckets to the available width while keeping the current selection
        // (mapped back by date), invoked by the ResizeObserver as the chart is sized / resized.
        private void RefitToWidth()
        {
            if (_sourceBuckets.Count == 0)
            {
                return;
            }

            if (ComputeFitBucketCount() == _appliedFit)
            {
                return;
            }

            var hadSelection = HasSelection;
            var wasFullRange = hadSelection && _selectedStartIndex == 0 && _selectedEndIndex == _buckets.Count - 1;
            var from         = hadSelection ? SelectedFrom : default;
            var to           = hadSelection ? SelectedTo   : default;

            RebuildDisplayBuckets();

            if (_buckets.Count == 0)
            {
                _selectedStartIndex = -1;
                _selectedEndIndex   = -1;
            }
            else if (hadSelection && !wasFullRange)
            {
                _selectedStartIndex = FindBucketIndex(from, true);
                _selectedEndIndex   = FindBucketIndex(to,   false);

                if (_selectedEndIndex < _selectedStartIndex)
                {
                    _selectedEndIndex = _selectedStartIndex;
                }
            }
            else
            {
                _selectedStartIndex = 0;
                _selectedEndIndex   = _buckets.Count - 1;
            }

            SelectionChanged(false);
        }

        private void BuildBuckets()
        {
            _sourceBuckets.Clear();

            if (_values.Length == 0)
            {
                return;
            }

            var min = _values[0];
            var max = _values[_values.Length - 1];

            if (_values.Length == 1 || min == max)
            {
                _sourceBuckets.Add(new TimeHistogramBucket(min, max, _values.Length));
                return;
            }

            var totalMilliseconds = Math.Max(1, (max - min).TotalMilliseconds);
            var bucketWidth       = ChooseBucketWidth(totalMilliseconds);
            var bucketCount       = Math.Max(1, (int)Math.Ceiling(totalMilliseconds / bucketWidth));

            if (bucketCount > _maxBuckets)
            {
                bucketCount = _maxBuckets;
                bucketWidth = totalMilliseconds / bucketCount;
            }

            for (var i = 0; i < bucketCount; i++)
            {
                var start = min.AddMilliseconds(i * bucketWidth);
                var end   = i == bucketCount - 1 ? max : min.AddMilliseconds((i + 1) * bucketWidth);
                _sourceBuckets.Add(new TimeHistogramBucket(start, end, 0));
            }

            var bucketIndex = 0;

            for (var i = 0; i < _values.Length; i++)
            {
                while (bucketIndex < _sourceBuckets.Count - 1 && _values[i] >= _sourceBuckets[bucketIndex].End)
                {
                    bucketIndex++;
                }

                _sourceBuckets[bucketIndex].Count++;
            }
        }

        private double ChooseBucketWidth(double totalMilliseconds)
        {
            var niceWidths = new[]
            {
                1 * Second, 5 * Second, 10 * Second, 30 * Second,
                1 * Minute, 5 * Minute, 15 * Minute, 30 * Minute,
                1 * Hour, 3 * Hour, 6 * Hour, 12 * Hour,
                1 * Day, 2 * Day, 7 * Day, 14 * Day,
                1 * Month, 3 * Month, 6 * Month,
                1 * Year, 2 * Year, 5 * Year, 10 * Year
            };

            foreach (var width in niceWidths)
            {
                if (Math.Ceiling(totalMilliseconds / width) <= _maxBuckets)
                {
                    return width;
                }
            }

            return totalMilliseconds / _maxBuckets;
        }

        // The one place the picker writes to the DOM. It reads the signals above, so it reruns after any change,
        // and each write is skipped when the element already shows the value.
        private void RenderChanges()
        {
            var bucketsVersion = _bucketsVersion.Value;
            _ = _labelsVersion.Value;
            var start    = _start.Value;
            var end      = _end.Value;
            var dragging = _dragging.Value;

            var bucketsChanged = bucketsVersion != _renderedBucketsVersion;
            _renderedBucketsVersion = bucketsVersion;

            SyncBars();

            var hasSelection = HasSelection;

            for (var i = 0; i < _bars.Count; i++)
            {
                _bars[i].UpdateClassIf(hasSelection && i >= start && i <= end, "tss-selected");
            }

            var leftPercent  = hasSelection ? StartIndexToPercent(start) : 0;
            var rightPercent = hasSelection ? EndIndexToPercent(end)     : 0;

            SetStyle(_selection,  "left",  Percent(leftPercent));
            SetStyle(_selection,  "width", Percent(Math.Max(0, rightPercent - leftPercent)));
            SetStyle(_leftThumb,  "left",  Percent(leftPercent));
            SetStyle(_rightThumb, "left",  Percent(rightPercent));

            if (hasSelection)
            {
                var max = (_buckets.Count - 1).ToString();
                UpdateThumb(_leftThumb,  max, start, RenderTime(SelectedFrom));
                UpdateThumb(_rightThumb, max, end,   RenderTime(SelectedTo));
            }

            _container.UpdateClassIf(dragging, "tss-time-histogram-picker-dragging");

            if (dragging && hasSelection)
            {
                UpdateDragOverlay(leftPercent, rightPercent);
            }

            if (bucketsChanged) HoverBar(null);
        }

        private static string Percent(double value) => $"{value:0.##}%";

        private static void UpdateThumb(HTMLElement thumb, string max, int index, string text)
        {
            SetAttr(thumb, "aria-valuemin",  "0");
            SetAttr(thumb, "aria-valuemax",  max);
            SetAttr(thumb, "aria-valuenow",  index.ToString());
            SetAttr(thumb, "aria-valuetext", text);
            if (thumb.title != text) thumb.title = text;
        }

        private static void SetAttr(HTMLElement element, string name, string value)
        {
            if (element.getAttribute(name) != value) element.setAttribute(name, value);
        }

        // Keeps one bar element per displayed bucket, reusing the ones already there by position: a refit to a
        // new width, new values or a new time format changes their height and label, and adds or removes only
        // the bars at the end.
        private void SyncBars()
        {
            var count = _buckets.Count;

            _container.UpdateClassIf(count == 0, "tss-time-histogram-picker-empty-state");

            var tabIndex = _isEnabled && count > 0 ? 0 : -1;
            if (_leftThumb.tabIndex  != tabIndex) _leftThumb.tabIndex  = tabIndex;
            if (_rightThumb.tabIndex != tabIndex) _rightThumb.tabIndex = tabIndex;

            while (_bars.Count > count)
            {
                _bars[_bars.Count - 1].remove();
                _bars.RemoveAt(_bars.Count - 1);
            }

            if (count == 0)
            {
                if (_axisStart.textContent != "") _axisStart.textContent = "";
                if (_axisEnd.textContent   != "") _axisEnd.textContent   = "";
                return;
            }

            var maxCount = Math.Max(1, _buckets.Max(b => b.Count));

            for (var i = 0; i < count; i++)
            {
                HTMLElement bar;

                if (i < _bars.Count)
                {
                    bar = _bars[i];
                }
                else
                {
                    bar = Div(Att("tss-time-histogram-picker-bar"));
                    _histogram.appendChild(bar);
                    _bars.Add(bar);
                }

                var bucket = _buckets[i];
                var height = bucket.Count == 0 ? 0 : Math.Max(2, (bucket.Count / (double)maxCount) * 100);
                SetStyle(bar, "height", $"{height:0.##}%");
            }

            var axisStart = RenderTime(_buckets[0].Start);
            var axisEnd   = RenderTime(_buckets[count - 1].End);
            if (_axisStart.textContent != axisStart) _axisStart.textContent = axisStart;
            if (_axisEnd.textContent   != axisEnd)   _axisEnd.textContent   = axisEnd;
        }

        private HTMLElement BarOf(object target)
        {
            if (target is null || !Transpose.Script.Write<bool>("{0} instanceof Element", target)) return null;

            var bar = target.As<HTMLElement>().closest(".tss-time-histogram-picker-bar");
            return bar is object && _histogram.contains(bar) ? bar.As<HTMLElement>() : null;
        }

        // Shows the tooltip of the bar under the pointer. The text is made here, when it is needed, not for every
        // bar on every render.
        private void HoverBar(HTMLElement bar)
        {
            if (bar == _hoveredBar) return;

            HideBarTooltip();
            _hoveredBar = bar;

            if (bar is null || !_showBucketTooltipOnHover || _dragging.Peek()) return;

            var index = _bars.IndexOf(bar);
            if (index < 0 || index >= _buckets.Count) return;

            var bucket  = _buckets[index];
            var tooltip = Div(Att("tss-time-histogram-picker-tooltip"),
                Span(Att("tss-time-histogram-picker-tooltip-range", text: RenderRange(bucket.Start, bucket.End))),
                Span(Att("tss-time-histogram-picker-tooltip-count", text: bucket.Count.ToString("n0"))));
            Tippy.ShowFor(bar, tooltip, out _hideBarTooltip, placement: TooltipPlacement.Top, delayShow: 0, delayHide: 0, maxWidth: 260, arrow: true);
        }

        private void HideBarTooltip()
        {
            _hideBarTooltip?.Invoke();
            _hideBarTooltip = null;
        }

        // Called after every change of the selection. The signal always follows it; the observable and the
        // OnRangeChanged handlers hear only of a change a user or SetRange made, and only when the range is
        // not the one they were told last.
        private void SelectionChanged(bool raise)
        {
            var current = (SelectedFrom, SelectedTo, SelectedCount);

            _rangeSignal.Value = (current.Item1, current.Item2);

            if (!raise)
            {
                _lastRaised = current;
                return;
            }

            if (current.Item1 == _lastRaised.from && current.Item2 == _lastRaised.to && current.Item3 == _lastRaised.count) return;

            _lastRaised       = current;
            _observable.Value = (current.Item1, current.Item2);
            _rangeChanged?.Invoke(current.Item1, current.Item2, current.Item3);
            if (!_binding) _field?.RaiseChanged();
        }

        /// <summary>
        /// Returns an observable that tracks the currently-selected (from, to) range.
        /// </summary>
        public IObservable<(DateTime from, DateTime to)> AsObservable() => _observable;

        /// <summary>
        /// Programmatically sets the selected range as part of a two-way binding.
        /// </summary>
        public void SetBoundValue((DateTime from, DateTime to) value)
        {
            _binding = true;
            SetRange(value.from, value.to);
            _binding = false;
            _field?.RaiseBound();
        }

        private bool _binding;


        private double StartIndexToPercent(int index)
        {
            if (_buckets.Count == 0)
            {
                return 0;
            }

            return (index / (double)_buckets.Count) * 100;
        }

        private double EndIndexToPercent(int index)
        {
            if (_buckets.Count == 0)
            {
                return 0;
            }

            return ((index + 1) / (double)_buckets.Count) * 100;
        }

        private void HookDragEvents(HTMLDivElement thumb, bool isLeft)
        {
            DOMRect rect = null;

            thumb.onmousedown += me =>
            {
                if (!_isEnabled || _buckets.Count == 0)
                {
                    return;
                }

                rect               =  _track.getBoundingClientRect().As<DOMRect>();
                MeasureForDrag();
                window.onmousemove += Move;
                window.onmouseup   += Stop;
                BeginDragOverlay();
                StopEvent(me);
            };

            void Move(MouseEvent me)
            {
                if (rect == null)
                {
                    return;
                }

                SetThumbFromClientX(me.clientX, rect, isLeft);
                StopEvent(me);
            }

            void Stop(MouseEvent me)
            {
                window.onmousemove -= Move;
                window.onmouseup   -= Stop;
                rect               =  null;
                EndDragOverlay();
                StopEvent(me);
            }
        }

        private void BeginDragOverlay()
        {
            HoverBar(null);
            _dragLabelText = null;
            _dragging.Value = true;
        }

        private void EndDragOverlay()
        {
            _dragging.Value = false;
        }

        // The layout the overlay is placed against does not move while a thumb is dragged, so it is read once,
        // when the drag starts, not on every move.
        private void MeasureForDrag()
        {
            _dragTrackLeft      = _track.offsetLeft;
            _dragTrackWidth     = _track.offsetWidth;
            _dragBarsTop        = _histogram.offsetTop;
            _dragBarsHeight     = _histogram.offsetHeight;
            _dragContainerWidth = _container.clientWidth;
        }

        // Lays the band over the bars between the two thumbs and centres the label above it, kept
        // inside the chart so a range at either end is not cut off.
        private void UpdateDragOverlay(double leftPercent, double rightPercent)
        {
            var text = RenderRange(SelectedFrom, SelectedTo);
            var count = SelectedCount.ToString("n0");

            if (_dragLabelRange.textContent != text)  _dragLabelRange.textContent = text;
            if (_dragLabelCount.textContent != count) _dragLabelCount.textContent = count;

            var bandLeft  = _dragTrackLeft + (leftPercent  / 100) * _dragTrackWidth;
            var bandRight = _dragTrackLeft + (rightPercent / 100) * _dragTrackWidth;

            SetStyle(_dragBand, "top",    $"{_dragBarsTop}px");
            SetStyle(_dragBand, "height", $"{_dragBarsHeight}px");
            SetStyle(_dragBand, "left",   $"{bandLeft:0.##}px");
            SetStyle(_dragBand, "width",  $"{Math.Max(0, bandRight - bandLeft):0.##}px");

            // The label's width changes only with its text, so it is measured only then.
            var labelKey = text + "|" + count;
            if (labelKey != _dragLabelText)
            {
                _dragLabelText  = labelKey;
                _dragLabelWidth = _dragLabel.offsetWidth;
            }

            var labelLeft = Math.Max(0, Math.Min(_dragContainerWidth - _dragLabelWidth, (bandLeft + bandRight - _dragLabelWidth) / 2));
            SetStyle(_dragLabel, "top",  $"{_dragBarsTop}px");
            SetStyle(_dragLabel, "left", $"{labelLeft:0.##}px");
        }

        private void HookKeyboardEvents(HTMLDivElement thumb, bool isLeft)
        {
            thumb.tabIndex = 0;
            thumb.setAttribute("role",       "slider");
            thumb.setAttribute("aria-label", isLeft ? "Start time" : "End time");

            thumb.addEventListener("keydown", ev =>
            {
                if (!_isEnabled || _buckets.Count == 0)
                {
                    return;
                }

                var keyEvent = ev.As<KeyboardEvent>();
                var delta    = keyEvent.key == "ArrowLeft" || keyEvent.key == "ArrowDown" ? -1 : keyEvent.key == "ArrowRight" || keyEvent.key == "ArrowUp" ? 1 : 0;

                if (delta == 0)
                {
                    return;
                }

                if (isLeft)
                {
                    _selectedStartIndex = Clamp(_selectedStartIndex + delta, 0, _selectedEndIndex);
                }
                else
                {
                    _selectedEndIndex = Clamp(_selectedEndIndex + delta, _selectedStartIndex, _buckets.Count - 1);
                }

                SelectionChanged(true);
                StopEvent(ev);
            });
        }

        private void SetThumbFromClientX(double clientX, DOMRect rect, bool isLeft)
        {
            var width   = Math.Max(1, rect.width);
            var percent = Math.Max(0, Math.Min(1, (clientX - rect.left) / width));
            var index   = isLeft ? (int)Math.Round(percent * _buckets.Count) : (int)Math.Round(percent * _buckets.Count) - 1;

            if (isLeft)
            {
                index = Clamp(index, 0, _selectedEndIndex);
                if (index == _selectedStartIndex) return;
                _selectedStartIndex = index;
            }
            else
            {
                index = Clamp(index, _selectedStartIndex, _buckets.Count - 1);
                if (index == _selectedEndIndex) return;
                _selectedEndIndex = index;
            }

            SelectionChanged(true);
        }

        private int FindBucketIndex(DateTime value, bool preferStart)
        {
            if (value <= _buckets[0].Start)
            {
                return 0;
            }

            for (var i = 0; i < _buckets.Count; i++)
            {
                if (value >= _buckets[i].Start && value <= _buckets[i].End)
                {
                    return i;
                }

                if (preferStart && value < _buckets[i].Start)
                {
                    return i;
                }
            }

            return _buckets.Count - 1;
        }

        private int CountSelectedValues()
        {
            var count = 0;

            for (var i = _selectedStartIndex; i <= _selectedEndIndex; i++)
            {
                count += _buckets[i].Count;
            }

            return count;
        }

        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private string RenderTime(DateTime date)
        {
            return _renderTime(date) ?? "";
        }

        private string RenderRange(DateTime from, DateTime to)
        {
            return DateTimeRangeRenderer.RenderRange(from, to, _usesCustomTimeRender ? _renderTime : null);
        }
    }
}