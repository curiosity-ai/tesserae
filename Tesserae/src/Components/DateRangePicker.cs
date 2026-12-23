using System;
using TNT;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A composite picker for selecting a contiguous range of dates ("from" → "to"). Internally composed
    /// of two <see cref="DatePicker"/> instances joined by a visual separator. The two pickers stay in
    /// sync: setting the "from" date raises the "to" picker's minimum, and vice-versa.
    /// </summary>
    /// <example>
    /// <code>
    /// var range = UI.DateRangePicker(DateTime.Today, DateTime.Today.AddDays(7));
    /// range.OnChange((s, _) =>
    /// {
    ///     Console.WriteLine($"{s.From:d} to {s.To:d}");
    /// });
    /// </code>
    /// </example>
    [Transpose.Name("tss.DateRangePicker")]
    public sealed class DateRangePicker : IComponent, IHasMarginPadding, IBindableComponent<(DateTime? from, DateTime? to)>, ICanValidate<DateRangePicker>
    {
        private readonly DatePicker                                         _from;
        private readonly DatePicker                                         _to;
        private readonly HTMLDivElement                                     _container;
        private readonly SettableObservable<(DateTime? from, DateTime? to)> _observable;
        private          Action<DateRangePicker>                            _onChange;
        private          bool                                               _syncing;
        private          bool                                               _skipNextChange;
        private          CalendarPopup                                      _calendar;

        /// <summary>Creates a new date-range picker, optionally initialised with a range.</summary>
        /// <param name="from">Initial "from" date, or <c>null</c> for an empty start.</param>
        /// <param name="to">Initial "to" date, or <c>null</c> for an empty end.</param>
        public DateRangePicker(DateTime? from = null, DateTime? to = null)
        {
            _from = new DatePicker(from);
            _to   = new DatePicker(to);

            AccessibleName.SetDefault(_from.InnerElement, "From");
            AccessibleName.SetDefault(_to.InnerElement,   "To");

            var separator = Span(Att("tss-daterange-separator", text: "—"));

            _container = Div(Att("tss-daterange-picker"), _from.Render(), separator, _to.Render());

            _observable = new SettableObservable<(DateTime? from, DateTime? to)>((from, to));

            _from.OnChange((_, __) => OnFromChanged());
            _to.OnChange((_,   __) => OnToChanged());

            if (from.HasValue) _to.Min = from.Value;
            if (to.HasValue) _from.Max = to.Value;
        }

        /// <summary>Gets the currently selected "from" date, or <c>null</c> if no date has been picked.</summary>
        public DateTime? From => HasValue(_from) ? _from.Date : (DateTime?)null;

        /// <summary>Gets the currently selected "to" date, or <c>null</c> if no date has been picked.</summary>
        public DateTime? To => HasValue(_to) ? _to.Date : (DateTime?)null;

        /// <summary>Gets the inner picker used for the "from" date. Useful for advanced configuration (min/max bounds, validation).</summary>
        public DatePicker FromPicker => _from;

        /// <summary>Gets the inner picker used for the "to" date. Useful for advanced configuration (min/max bounds, validation).</summary>
        public DatePicker ToPicker => _to;

        /// <summary>Gets or sets the outer container's CSS margin.</summary>
        public string Margin { get => _container.style.margin; set => _container.style.margin = value; }

        /// <summary>Gets or sets the outer container's CSS padding.</summary>
        public string Padding { get => _container.style.padding; set => _container.style.padding = value; }

        /// <summary>Sets the "from" date programmatically.</summary>
        public DateRangePicker SetFrom(DateTime date)
        {
            _from.Text = date.ToString("yyyy-MM-dd");
            SyncRange();
            _field?.RaiseChanged();
            return this;
        }

        /// <summary>Sets the "to" date programmatically.</summary>
        public DateRangePicker SetTo(DateTime date)
        {
            _to.Text = date.ToString("yyyy-MM-dd");
            SyncRange();
            _field?.RaiseChanged();
            return this;
        }

        /// <summary>
        /// Opens one popup for the whole range, the toolkit's own <see cref="Tesserae.Calendar"/>, drawn by the theme, instead of the browser's popup. Typing
        /// a date works as before. On a phone or tablet the browser's pickers are kept.
        /// </summary>
        /// <remarks>
        /// Opened from the first field, the first pick is the start and the second the end; opened from the second field, the
        /// next pick is the end. The fields change once, when both are picked: closing the popup before that leaves them as they were.
        /// </remarks>
        /// <param name="configure">Sets up the calendar: the day a week starts on, days that cannot be picked, how many months are shown (two, or one in a narrow window).</param>
        public DateRangePicker Calendar(Action<Calendar> configure = null)
        {
            if (_calendar is object || CalendarPopup.PrefersNative) return this;

            var calendar = new Calendar().Range().VisibleMonths(window.innerWidth < 640 ? 1 : 2);
            configure?.Invoke(calendar);

            var limits = new CalendarPopup.Limits(calendar);

            _calendar = new CalendarPopup(calendar, "Calendar".t(), input =>
            {
                // The other two limits are each side's hold on the other, which picking both sides at once does without
                limits.Apply(LimitOf(_from.InnerElement.min, _from.Min), LimitOf(_to.InnerElement.max, _to.Max));
                calendar.SetRange(From, To);

                if (input == _to.InnerElement) calendar.PickEnd();
                else calendar.GoTo(From ?? To ?? calendar.CurrentToday);
            });

            calendar.OnChange(c =>
            {
                if (!c.To.HasValue) return;

                _calendar.Close();
                SetFromCalendar(c.From.Value, c.To.Value);
            });

            _calendar.Attach(_from.Render(), _from.InnerElement, "Open calendar, from".t());
            _calendar.Attach(_to.Render(),   _to.InnerElement,   "Open calendar, to".t());
            return this;
        }

        private static DateTime? LimitOf(string limit, DateTime value) => string.IsNullOrEmpty(limit) ? (DateTime?)null : value;

        // Both fields hold their new date before either says so, and the first of the two says it to its own listeners only
        private void SetFromCalendar(DateTime from, DateTime to)
        {
            _skipNextChange = true;

            _to.InnerElement.value = to.ToString("yyyy-MM-dd");
            CalendarPopup.Write(_from.InnerElement, from.ToString("yyyy-MM-dd"));
            CalendarPopup.Write(_to.InnerElement,   to.ToString("yyyy-MM-dd"));
        }

        /// <summary>
        /// Registers a callback fired whenever either the "from" or "to" date changes.
        /// </summary>
        public DateRangePicker OnChange(Action<DateRangePicker> handler)
        {
            _onChange += handler;
            return this;
        }

        /// <summary>
        /// Registers a callback fired whenever either the "from" or "to" date changes. The two-argument
        /// overload mirrors the convention used elsewhere in the toolkit (sender + event args).
        /// </summary>
        public DateRangePicker OnChange(Action<DateRangePicker, Event> handler)
        {
            return OnChange(self => handler(self, null));
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => _from.IsEnabled || _to.IsEnabled;
            set
            {
                _from.IsEnabled = value;
                _to.IsEnabled   = value;
                _container.UpdateClassIf(!value, "tss-disabled");
            }
        }

        /// <summary>
        /// Disables both dates.
        /// </summary>
        public DateRangePicker Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(_container, new HTMLElement[] { _from.InnerElement, _to.InnerElement }));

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
            set
            {
                Field.IsInvalid = value;

                // The dates are what is drawn, so they carry the edge
                _from.InnerElement.parentElement.UpdateClassIf(value, "tss-invalid");
                _to.InnerElement.parentElement.UpdateClassIf(value, "tss-invalid");
            }
        }

        /// <summary>
        /// Attaches a handler to the component's value-changed event. This is what validation listens to.
        /// </summary>
        public void Attach(ComponentEventHandler<DateRangePicker> handler) => Field.Attach(() => handler(this));

        /// <summary>Renders the picker's container element.</summary>
        public HTMLElement Render() => _container;

        private void SyncRange()
        {
            SyncLimits();
            _observable.Value = (From, To);
        }

        // Each side limits the other, and a side that was cleared limits nothing any more.
        private void SyncLimits()
        {
            if (HasValue(_from)) _to.Min = _from.Date;
            else _to.InnerElement.removeAttribute("min");

            if (HasValue(_to)) _from.Max = _to.Date;
            else _from.InnerElement.removeAttribute("max");
        }

        private void OnFromChanged()
        {
            if (_skipNextChange) { _skipNextChange = false; return; }
            if (_syncing) return;
            _syncing = true;

            try
            {
                if (HasValue(_from) && HasValue(_to) && _to.Date < _from.Date)
                {
                    _to.Text = _from.Text;
                }

                SyncRange();
                _onChange?.Invoke(this);
                _field?.RaiseChanged();
            }
            finally { _syncing = false; }
        }

        private void OnToChanged()
        {
            if (_syncing) return;
            _syncing = true;

            try
            {
                if (HasValue(_to) && HasValue(_from) && _from.Date > _to.Date)
                {
                    _from.Text = _to.Text;
                }

                SyncRange();
                _onChange?.Invoke(this);
                _field?.RaiseChanged();
            }
            finally { _syncing = false; }
        }

        private static bool HasValue(DatePicker p) => !string.IsNullOrWhiteSpace(p.Text);

        /// <summary>
        /// Returns an observable that tracks the selected (from, to) range.
        /// </summary>
        public IObservable<(DateTime? from, DateTime? to)> AsObservable() => _observable;

        /// <summary>
        /// Programmatically updates the range as part of a two-way binding.
        /// A null component clears the corresponding picker.
        /// </summary>
        public void SetBoundValue((DateTime? from, DateTime? to) value)
        {
            _syncing = true;

            try
            {
                _from.Text = value.from.HasValue ? value.from.Value.ToString("yyyy-MM-dd") : string.Empty;
                _to.Text   = value.to.HasValue ? value.to.Value.ToString("yyyy-MM-dd") : string.Empty;
                SyncLimits();
            }
            finally { _syncing = false; }
            _observable.Value = value;
            _field?.RaiseBound();
        }
    }
}