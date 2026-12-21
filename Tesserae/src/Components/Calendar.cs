using System;
using System.Collections.Generic;
using TNT;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A month grid for picking a date or a range of dates. The month and weekday names and the day a week starts on come
    /// from the browser's locale. It follows the ARIA date grid pattern: one day is a tab stop, the arrows move by day
    /// and week, Home and End to the ends of the week, PageUp and PageDown by month (with Shift, by year), and Enter or
    /// Space picks. <see cref="DatePicker.Calendar"/> and <see cref="DateRangePicker.Calendar"/> open one in a popup.
    /// </summary>
    /// <example>
    /// <code>
    /// Calendar(DateTime.Today).SetMin(DateTime.Today).OnChange(c => Toast().Information($"{c.SelectedDate:d}"));
    /// Calendar().Range().VisibleMonths(2).OnChange(c => Load(c.From, c.To));
    /// </code>
    /// </example>
    [Transpose.Name("tss.Calendar")]
    public sealed class Calendar : IComponent, IHasMarginPadding, IBindableComponent<DateTime?>, IBindableComponent<(DateTime? from, DateTime? to)>
    {
        // Six weeks hold any month whatever day it starts on, so the grid keeps its height from one month to the next.
        private const int DAYS = 42;

        private const string DAY_PROPERTY = "_tssCalendarDay";

        private sealed class Month
        {
            public HTMLElement   Root;
            public HTMLElement   Title;
            public HTMLElement   Grid;
            public HTMLElement[] Headers;
            public HTMLElement[] Cells;
            public DateTime      First;
        }

        private readonly HTMLElement _root;
        private readonly List<Month> _months = new List<Month>();
        private readonly Button      _previousYear;
        private readonly Button      _previousMonth;
        private readonly Button      _nextMonth;
        private readonly Button      _nextYear;

        private readonly SettableObservable<DateTime?>                           _dateObservable  = new SettableObservable<DateTime?>();
        private readonly SettableObservable<(DateTime? from, DateTime? to)>      _rangeObservable = new SettableObservable<(DateTime? from, DateTime? to)>((null, null));

        private CalendarLocale       _locale = new CalendarLocale(null);
        private DayOfWeek?           _firstDayOfWeek;
        private DateTime?            _today;
        private DateTime?            _min;
        private DateTime?            _max;
        private Func<DateTime, bool> _isDisabled;
        private Action<Calendar>     _onChange;
        private bool                 _isEnabled = true;
        private bool                 _isRange;

        private bool      _pickingEnd; // The next pick replaces the end of a range that has one
        private DateTime? _from;
        private DateTime? _to;
        private DateTime? _hovered;    // While the end of a range is being picked: the day it would end on
        private DateTime  _current;    // The day that is the grid's tab stop
        private DateTime  _firstMonth;

        /// <summary>Creates a calendar, optionally with a date already picked.</summary>
        public Calendar(DateTime? date = null)
        {
            _from = date?.Date;
            _dateObservable.Value = _from;

            _previousYear  = Step(UIcons.AngleDoubleSmallLeft,  "Previous year".t(),  -12);
            _previousMonth = Step(UIcons.AngleSmallLeft,        "Previous month".t(), -1);
            _nextMonth     = Step(UIcons.AngleSmallRight,       "Next month".t(),     1);
            _nextYear      = Step(UIcons.AngleDoubleSmallRight, "Next year".t(),      12);

            _root = Div(Att("tss-calendar"));
            _root.addEventListener("keydown",   e => OnKeyDown((KeyboardEvent)e));
            _root.addEventListener("click",     OnClick);
            _root.addEventListener("mouseover", e => Preview(DayAt(e)));
            _root.addEventListener("mouseleave", _ => Preview(null));

            _current = _from ?? Now;
            VisibleMonths(1);
        }

        /// <summary>The picked date, or the start of the range; null when nothing is picked.</summary>
        public DateTime? SelectedDate => _from;

        /// <summary>The first day of the picked range, or null.</summary>
        public DateTime? From => _from;

        /// <summary>The last day of the picked range; null until it is picked, and always null when the calendar picks single dates.</summary>
        public DateTime? To => _to;

        /// <summary>Whether the calendar picks a range of dates.</summary>
        public bool IsRange => _isRange;

        /// <summary>Gets or sets whether dates can be picked and the month changed.</summary>
        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                _isEnabled = value;
                _root.UpdateClassIf(!value, "tss-disabled");
                Refresh();
            }
        }

        /// <summary>Gets or sets the CSS margin.</summary>
        public string Margin { get => _root.style.margin; set => _root.style.margin = value; }

        /// <summary>Gets or sets the CSS padding.</summary>
        public string Padding { get => _root.style.padding; set => _root.style.padding = value; }

        /// <summary>Picks a range instead of one date: the first pick is its start and the second its end, in either order.</summary>
        public Calendar Range(bool isRange = true)
        {
            _isRange = isRange;
            if (!isRange) _to = null;
            return Refresh();
        }

        /// <summary>Sets how many months are shown side by side, 1 to 12. Defaults to 1.</summary>
        public Calendar VisibleMonths(int count)
        {
            count = Math.Max(1, Math.Min(12, count));

            while (_months.Count > count)
            {
                _root.removeChild(_months[_months.Count - 1].Root);
                _months.RemoveAt(_months.Count - 1);
            }

            while (_months.Count < count)
            {
                var month = CreateMonth();
                _months.Add(month);
                _root.appendChild(month.Root);
            }

            // The months read as one strip, so the arrows are at its two ends
            var first = _months[0].Title;
            var last  = _months[count - 1].Title;
            first.parentElement.insertBefore(_previousYear.Render(),  first);
            first.parentElement.insertBefore(_previousMonth.Render(), first);
            last.parentElement.appendChild(_nextMonth.Render());
            last.parentElement.appendChild(_nextYear.Render());

            _root.UpdateClassIf(count > 1, "tss-calendar-multiple");

            _firstMonth = MonthOf(_current);
            return Refresh();
        }

        /// <summary>Picks a date from code, or clears it with null, and shows its month. Does not raise <see cref="OnChange"/>.</summary>
        public Calendar SetDate(DateTime? date) => SetPicked(date, null);

        /// <summary>Picks a range from code, or clears it with nulls, and shows its first month. Does not raise <see cref="OnChange"/>.</summary>
        public Calendar SetRange(DateTime? from, DateTime? to)
        {
            _isRange = true;
            return from.HasValue && to.HasValue && to.Value < from.Value ? SetPicked(to, from) : SetPicked(from, to);
        }

        /// <summary>Shows the month of a date and makes that date the grid's tab stop, without picking it.</summary>
        public Calendar GoTo(DateTime date)
        {
            _current    = Clamp(date.Date);
            _firstMonth = MonthOf(_current);
            return Refresh();
        }

        /// <summary>Sets the first date that can be picked; null for no limit.</summary>
        public Calendar SetMin(DateTime? min)
        {
            _min = min?.Date;
            return ApplyLimits();
        }

        /// <summary>Sets the last date that can be picked; null for no limit.</summary>
        public Calendar SetMax(DateTime? max)
        {
            _max = max?.Date;
            return ApplyLimits();
        }

        /// <summary>
        /// Sets which days cannot be picked, weekends or holidays for instance: asked for every day drawn. The keyboard still
        /// moves over them. A range may span them, but not start or end on one.
        /// </summary>
        public Calendar DisabledDays(Func<DateTime, bool> isDisabled)
        {
            _isDisabled = isDisabled;
            return Refresh();
        }

        /// <summary>Sets the day a week starts on, instead of the locale's.</summary>
        public Calendar FirstDayOfWeek(DayOfWeek day)
        {
            _firstDayOfWeek = day;
            return Refresh();
        }

        /// <summary>Sets the language of the month and weekday names and where a week starts, as a BCP 47 tag (<c>"de-DE"</c>), instead of the browser's.</summary>
        public Calendar Locale(string locale)
        {
            _locale = new CalendarLocale(locale);
            return Refresh();
        }

        /// <summary>Overrides the day marked as today, for an application whose day is not the browser's. Defaults to the clock.</summary>
        public Calendar Today(DateTime today)
        {
            _today = today.Date;
            if (_from is null) GoTo(today);
            return Refresh();
        }

        /// <summary>Disables the calendar.</summary>
        public Calendar Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        /// <summary>
        /// Registers a callback fired when the user picks. A range calls it for each of its two picks:
        /// <see cref="To"/> is null after the first.
        /// </summary>
        public Calendar OnChange(Action<Calendar> handler)
        {
            _onChange += handler;
            return this;
        }

        /// <summary>Moves keyboard focus to the current day.</summary>
        public Calendar Focus()
        {
            DomObserver.WhenMounted(_root, () => FocusCurrent());
            return this;
        }

        /// <summary>Returns an observable of the picked date (the start of a range).</summary>
        public IObservable<DateTime?> AsObservable() => _dateObservable;

        /// <summary>Returns an observable of the picked range.</summary>
        public IObservable<(DateTime? from, DateTime? to)> AsRangeObservable() => _rangeObservable;

        IObservable<(DateTime? from, DateTime? to)> IObservableComponent<(DateTime? from, DateTime? to)>.AsObservable() => _rangeObservable;

        /// <summary>Picks a date as part of a two-way binding.</summary>
        public void SetBoundValue(DateTime? value) => SetDate(value);

        void IBindableComponent<(DateTime? from, DateTime? to)>.SetBoundValue((DateTime? from, DateTime? to) value) => SetRange(value.from, value.to);

        /// <summary>Renders the component's root HTML element.</summary>
        public HTMLElement Render() => _root;

        internal DateTime CurrentToday => Now;

        /// <summary>The days a date field's step skips, on top of the application's <see cref="DisabledDays"/>.</summary>
        internal Func<DateTime, bool> IsOffStep { get; set; }

        /// <summary>Makes the next pick the end of the range, though it has one, and shows the month of that end.</summary>
        internal void PickEnd()
        {
            _pickingEnd = _isRange && _from.HasValue;
            GoTo(_to ?? _from ?? Now);
        }

        internal bool FocusCurrent()
        {
            var cell = CellOf(CurrentIsShown() ? _current : _firstMonth);
            if (cell is null || cell.tabIndex < 0) return false;

            // A popup is not positioned yet when it takes the focus, and scrolling to where it was drawn first moves the page
            Transpose.Script.Write("{0}.focus({ preventScroll: {1} })", cell, cell.closest("[data-tippy-root]") != null);
            return true;
        }

        private DateTime Now => _today ?? DateTime.Today;

        private DayOfWeek WeekStart => _firstDayOfWeek ?? _locale.FirstDayOfWeek;

        private Button Step(UIcons icon, string name, int months)
        {
            return UI.Button().SetIcon(icon).NoBorder().NoBackground().Class("tss-calendar-step").AriaLabel(name).Tooltip(name)
               .OnClick((_, e) =>
                {
                    e.stopPropagation();
                    ShowMonth(AddMonths(_firstMonth, months));
                });
        }

        private Month CreateMonth()
        {
            var month = new Month
            {
                Title   = Div(Att("tss-calendar-title")),
                Grid    = Div(Att("tss-calendar-grid", role: "grid")),
                Headers = new HTMLElement[7],
                Cells   = new HTMLElement[DAYS]
            };

            month.Title.setAttribute("aria-live", "polite");
            month.Grid.setAttribute("aria-labelledby", AccessibleName.IdOf(month.Title));

            var head = Div(Att("tss-calendar-week", role: "row"));
            month.Grid.appendChild(head);

            for (var i = 0; i < 7; i++)
            {
                month.Headers[i] = Div(Att("tss-calendar-weekday", role: "columnheader"));
                head.appendChild(month.Headers[i]);
            }

            for (var w = 0; w < DAYS / 7; w++)
            {
                var week = Div(Att("tss-calendar-week", role: "row"));
                month.Grid.appendChild(week);

                for (var i = 0; i < 7; i++)
                {
                    var cell = Div(Att("tss-calendar-day", role: "gridcell"), Span(Att("tss-calendar-number")));
                    month.Cells[w * 7 + i] = cell;
                    week.appendChild(cell);
                }
            }

            month.Root = Div(Att("tss-calendar-month"), Div(Att("tss-calendar-header"), month.Title), month.Grid);
            return month;
        }

        private Calendar SetPicked(DateTime? from, DateTime? to)
        {
            from = from?.Date;
            to   = to?.Date;

            // A binding hands every pick straight back: the month being looked at must not move for it
            if (from == _from && to == _to) { _pickingEnd = false; return Refresh(); }

            _from    = from;
            _to      = to;
            _hovered = null;
            _pickingEnd = false;
            Publish();
            return GoTo(_from ?? _to ?? Now);
        }

        private Calendar ApplyLimits()
        {
            var current = Clamp(_current);
            return current == _current ? Refresh() : GoTo(current);
        }

        private void Publish()
        {
            _dateObservable.Value  = _from;
            _rangeObservable.Value = (_from, _to);
        }

        // Only the attributes, classes and text of the cells already there change, so the focus and the pointer stay where they are.
        private Calendar Refresh()
        {
            if (_months.Count == 0) return this;

            var today    = Now;
            var weekday  = (int)WeekStart;
            var from     = _from;
            var to       = _to;
            var preview  = IsRangePending && _hovered.HasValue;

            if (preview)
            {
                to = _hovered;
                if (to.Value < from.Value) { to = from; from = _hovered; }
            }

            var stop = CurrentIsShown() ? _current : _firstMonth;

            for (var m = 0; m < _months.Count; m++)
            {
                var month = _months[m];
                month.First = AddMonths(_firstMonth, m);
                SetText(month.Title, _locale.MonthTitle(month.First));

                var lead  = ((int)month.First.DayOfWeek - weekday + 7) % 7;
                var start = month.First.AddDays(-lead);

                for (var i = 0; i < 7; i++)
                {
                    var day = start.AddDays(i);
                    SetText(month.Headers[i], _locale.ShortDay(day));
                    month.Headers[i].setAttribute("aria-label", _locale.LongDay(day));
                }

                for (var i = 0; i < DAYS; i++)
                {
                    var day     = start.AddDays(i);
                    var cell    = month.Cells[i];
                    var outside = day.Month != month.First.Month;

                    // With several months a day outside one is drawn in its neighbour, and two cells of one date would both be it
                    if (outside && _months.Count > 1)
                    {
                        cell[DAY_PROPERTY] = null;
                        SetText((HTMLElement)cell.firstElementChild, "");
                        cell.className = "tss-calendar-day tss-calendar-blank";
                        foreach (var name in new[] { "aria-label", "aria-selected", "aria-disabled", "aria-current", "tabindex" }) cell.removeAttribute(name);
                        continue;
                    }

                    var disabled = !CanPick(day);
                    var isStart  = from.HasValue && day == from.Value;
                    var isEnd    = to.HasValue ? day == to.Value : isStart;
                    var isPicked = from.HasValue && (to.HasValue ? day >= from.Value && day <= to.Value : isStart) || isEnd;
                    var isEdge   = isStart || isEnd;

                    cell[DAY_PROPERTY] = day.As<object>();
                    SetText((HTMLElement)cell.firstElementChild, day.Day.ToString());

                    cell.className = "tss-calendar-day"
                                   + (outside ? " tss-calendar-outside" : "")
                                   + (disabled ? " tss-calendar-unavailable" : "")
                                   + (day == today ? " tss-calendar-today" : "")
                                   + (isEdge && !(preview && day == _hovered.Value) ? " tss-calendar-selected" : "")
                                   + (preview ? " tss-calendar-preview" : "")
                                   + (isPicked && from.HasValue && to.HasValue && from.Value != to.Value
                                        ? " tss-calendar-in-range" + (isStart ? " tss-calendar-range-start" : "") + (isEnd ? " tss-calendar-range-end" : "")
                                        : "");

                    cell.setAttribute("aria-label", _locale.LongDate(day));
                    cell.setAttribute("aria-selected", isPicked && !preview || preview && day == _from.Value ? "true" : "false");
                    SetOrRemove(cell, "aria-disabled", disabled ? "true" : null);
                    SetOrRemove(cell, "aria-current",  day == today ? "date" : null);

                    if (_isEnabled) cell.tabIndex = day == stop ? 0 : -1;
                    else cell.removeAttribute("tabindex");
                }

                SetOrRemove(month.Grid, "aria-disabled",        _isEnabled ? null : "true");
                SetOrRemove(month.Grid, "aria-multiselectable", _isRange ? "true" : null);
            }

            var lastDay = AddMonths(_firstMonth, _months.Count);
            var canGoBack    = _isEnabled && (!_min.HasValue || _min.Value < _firstMonth);
            var canGoForward = _isEnabled && (!_max.HasValue || _max.Value >= lastDay);

            _previousYear.IsEnabled  = canGoBack;
            _previousMonth.IsEnabled = canGoBack;
            _nextMonth.IsEnabled     = canGoForward;
            _nextYear.IsEnabled      = canGoForward;

            return this;
        }

        private static void SetText(HTMLElement element, string text)
        {
            if (element.textContent != text) element.textContent = text;
        }

        private static void SetOrRemove(HTMLElement element, string attribute, string value)
        {
            if (value is null) element.removeAttribute(attribute);
            else element.setAttribute(attribute, value);
        }

        private bool CurrentIsShown() => _current >= _firstMonth && _current < AddMonths(_firstMonth, _months.Count);

        private void ShowMonth(DateTime month)
        {
            // Stop at the last month that has something to pick, rather than refuse a year that ends short of it
            if (_max.HasValue && AddMonths(month, _months.Count - 1) > MonthOf(_max.Value)) month = AddMonths(MonthOf(_max.Value), 1 - _months.Count);
            if (_min.HasValue && month < MonthOf(_min.Value)) month = MonthOf(_min.Value);

            _firstMonth = month;

            // The tab stop is always a day that can be seen, on the same day of the month
            if (!CurrentIsShown()) _current = Clamp(SameDayIn(month, _current.Day));

            Refresh();
        }

        private void MoveTo(DateTime day)
        {
            _current = Clamp(day);

            if (_current < _firstMonth) _firstMonth = MonthOf(_current);
            else if (!CurrentIsShown()) _firstMonth = AddMonths(MonthOf(_current), 1 - _months.Count);

            if (IsRangePending) _hovered = _current;

            Refresh();
            FocusCurrent();
        }

        private bool IsRangePending => _isRange && _from.HasValue && (!_to.HasValue || _pickingEnd);

        private void Preview(DateTime? day)
        {
            if (!_isEnabled || !IsRangePending || day == _hovered) return;
            if (day.HasValue && !CanPick(day.Value)) return;

            _hovered = day;
            Refresh();
        }

        private void Pick(DateTime day)
        {
            if (!_isEnabled || !CanPick(day)) return;

            _hovered = null;

            if (IsRangePending)
            {
                if (day < _from.Value) { _to = _from; _from = day; }
                else _to = day;

                _pickingEnd = false;
            }
            else
            {
                _from = day;
                _to   = null;
            }

            _current = day;

            // A day of the next month drawn at the end of this one: go to it
            if (!CurrentIsShown()) _firstMonth = MonthOf(day);

            Refresh();
            FocusCurrent();
            Publish();
            _onChange?.Invoke(this);
        }

        private void OnClick(Event e)
        {
            var day = DayAt(e);
            if (day.HasValue) Pick(day.Value);
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            var focused = DayAt(e);
            if (!focused.HasValue || !_isEnabled || e.altKey || e.ctrlKey || e.metaKey) return;

            var day      = focused.Value;
            var intoWeek = ((int)day.DayOfWeek - (int)WeekStart + 7) % 7;

            switch (e.key)
            {
                case "ArrowLeft":  MoveTo(day.AddDays(-1)); break;
                case "ArrowRight": MoveTo(day.AddDays(1)); break;
                case "ArrowUp":    MoveTo(day.AddDays(-7)); break;
                case "ArrowDown":  MoveTo(day.AddDays(7)); break;
                case "Home":       MoveTo(day.AddDays(-intoWeek)); break;
                case "End":        MoveTo(day.AddDays(6 - intoWeek)); break;
                case "PageUp":     MoveTo(SameDayIn(AddMonths(MonthOf(day), e.shiftKey ? -12 : -1), day.Day)); break;
                case "PageDown":   MoveTo(SameDayIn(AddMonths(MonthOf(day), e.shiftKey ? 12 : 1), day.Day)); break;
                case "Enter":
                case " ":          Pick(day); break;
                default:           return;
            }

            StopEvent(e);
        }

        private DateTime? DayAt(Event e)
        {
            var cell = ((HTMLElement)e.target).closest(".tss-calendar-day");
            if (cell == null) return null;

            var day = cell[DAY_PROPERTY];
            return day == null ? (DateTime?)null : day.As<DateTime>();
        }

        private HTMLElement CellOf(DateTime day)
        {
            foreach (var month in _months)
            {
                if (month.First.Year != day.Year || month.First.Month != day.Month) continue;

                var lead = ((int)month.First.DayOfWeek - (int)WeekStart + 7) % 7;
                return month.Cells[lead + day.Day - 1];
            }

            return null;
        }

        private bool CanPick(DateTime day)
        {
            if (_min.HasValue && day < _min.Value || _max.HasValue && day > _max.Value) return false;
            if (IsOffStep is object && IsOffStep(day)) return false;
            return _isDisabled is null || !_isDisabled(day);
        }

        private DateTime Clamp(DateTime day)
        {
            if (_max.HasValue && day > _max.Value) day = _max.Value;
            if (_min.HasValue && day < _min.Value) day = _min.Value;
            return day;
        }

        private static DateTime MonthOf(DateTime day) => AddMonths(new DateTime(day.Year, day.Month, 1), 0);

        private static DateTime SameDayIn(DateTime month, int day) => month.AddDays(Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)) - 1);

        // Kept a year inside what a DateTime holds: the grid draws days of the months around it. A date being typed passes through the year 2.
        private static DateTime AddMonths(DateTime month, int count)
        {
            var index = month.Year * 12 + month.Month - 1 + count;
            index = Math.Max(2 * 12, Math.Min(9998 * 12, index));
            return new DateTime(index / 12, index % 12 + 1, 1);
        }
    }
}
