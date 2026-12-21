using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// When something happened, the way people say it: "3 minutes ago", "yesterday", "in 2 hours". It keeps itself current while
    /// it is on the page, its tooltip has the full date, and it renders a <c>&lt;time&gt;</c> element.
    /// </summary>
    [Transpose.Name("tss.RelativeTime")]
    public sealed class RelativeTime : ComponentBase<RelativeTime, HTMLElement>, ITextFormating
    {
        private const int TICK_MS = 30000;

        // One clock for every instance: a list of a thousand rows is one timer, and it stops when none is on the page.
        private static readonly List<RelativeTime> _ticking = new List<RelativeTime>();
        private static          double             _timer;

        private DateTimeOffset               _time;
        private Func<DateTimeOffset>         _now;
        private Func<DateTimeOffset, string> _formatter;
        private bool                         _short;

        /// <summary>Initializes the component for the given moment.</summary>
        public RelativeTime(DateTimeOffset time)
        {
            InnerElement = document.createElement("time").As<HTMLElement>();
            InnerElement.className = "tss-relativetime tss-fontsize-small tss-fontweight-regular";

            SetTime(time);
            DomObserver.WhenMounted(InnerElement, StartTicking);
        }

        /// <summary>
        /// For a component that draws the time in its own type: only <paramref name="className"/> is on the element, none of the
        /// text classes. A clock that is given stands still.
        /// </summary>
        internal static RelativeTime Plain(DateTime time, string className, Func<DateTimeOffset, string> formatter, DateTime? now)
        {
            var relative = new RelativeTime(new DateTimeOffset(time));
            relative.InnerElement.className = className;

            if (now.HasValue)        relative.Now(new DateTimeOffset(now.Value));
            if (formatter is object) relative.Formatter(formatter);

            return relative;
        }

        /// <summary>The moment shown.</summary>
        public DateTimeOffset Time
        {
            get => _time;
            set => SetTime(value);
        }

        /// <summary>Changes the moment shown.</summary>
        public RelativeTime SetTime(DateTimeOffset time)
        {
            _time = time;

            var local = time.LocalDateTime;
            InnerElement.setAttribute("datetime", Iso(local));
            this.RemoveTooltip();
            this.Tooltip(Absolute(local));
            // The tooltip names an element that has no text yet, and an aria-label would then hide the text from a reader.
            InnerElement.removeAttribute("aria-label");

            Update();
            return this;
        }

        /// <summary>The compact form for dense rows: "now", "5m", "9h", "2d", "3w", then the date.</summary>
        public RelativeTime Short(bool value = true)
        {
            _short = value;
            Update();
            return this;
        }

        /// <summary>Replaces the wording with the application's own. Called again on every tick.</summary>
        public RelativeTime Formatter(Func<DateTimeOffset, string> formatter)
        {
            _formatter = formatter;
            Update();
            return this;
        }

        /// <summary>Measures against a fixed moment instead of the current time (a test, a printed report).</summary>
        public RelativeTime Now(DateTimeOffset now)
        {
            _now = () => now;
            Update();
            return this;
        }

        /// <summary>Draws the text in the secondary colour.</summary>
        public RelativeTime Secondary()
        {
            InnerElement.classList.add("tss-relativetime-secondary");
            return this;
        }

        /// <summary>Gets or sets the text size.</summary>
        public TextSize Size
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextSize.Small);
            set
            {
                InnerElement.classList.remove(Size.ToString());
                InnerElement.classList.add(value.ToString());
            }
        }

        /// <summary>Gets or sets the text weight.</summary>
        public TextWeight Weight
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextWeight.Regular);
            set
            {
                InnerElement.classList.remove(Weight.ToString());
                InnerElement.classList.add(value.ToString());
            }
        }

        /// <summary>Gets or sets the text alignment.</summary>
        public TextAlign TextAlign
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextAlign.Left);
            set
            {
                InnerElement.classList.remove(TextAlign.ToString());
                InnerElement.classList.add(value.ToString());
            }
        }

        /// <summary>Renders the component's root HTML element.</summary>
        public override HTMLElement Render() => InnerElement;

        private void Update()
        {
            var now  = _now is object ? _now() : DateTimeOffset.Now;
            var text = _formatter is object ? _formatter(_time)
                     : _short               ? FormatShort(_time.LocalDateTime, now.LocalDateTime)
                                            : Format(_time.LocalDateTime, now.LocalDateTime);

            if (InnerElement.textContent != text) InnerElement.textContent = text;
        }

        private void StartTicking()
        {
            Update();

            if (!_ticking.Contains(this)) _ticking.Add(this);
            if (_timer == 0) _timer = window.setInterval(_ => Tick(), TICK_MS);
        }

        private static void Tick()
        {
            for (var i = _ticking.Count - 1; i >= 0; i--)
            {
                var item = _ticking[i];

                if (item.InnerElement.IsMounted())
                {
                    item.Update();
                }
                else
                {
                    _ticking.RemoveAt(i);
                    DomObserver.WhenMounted(item.InnerElement, item.StartTicking); // it may come back
                }
            }

            if (_ticking.Count == 0)
            {
                window.clearInterval(_timer);
                _timer = 0;
            }
        }

        // The wording, shared with FileExplorerList and CommitList. The clock is passed in, so every row of one draw agrees on it.

        internal static string Format(DateTime time, DateTime now)
        {
            var diff = now - time;

            if (diff.TotalSeconds <= -45) return FormatFuture(time, time - now);
            if (diff.TotalSeconds < 45) return "just now".t();

            if (diff.TotalMinutes < 90)
            {
                var minutes = Math.Max(1, (int)Math.Round(diff.TotalMinutes));
                return minutes == 1 ? "1 minute ago".t() : t($"{minutes} minutes ago");
            }

            if (diff.TotalHours < 22)
            {
                var hours = Math.Max(1, (int)Math.Round(diff.TotalHours));
                return hours == 1 ? "1 hour ago".t() : t($"{hours} hours ago");
            }

            if (diff.TotalDays < 1.5) return "yesterday".t();

            if (diff.TotalDays < 7)
            {
                var days = (int)Math.Round(diff.TotalDays);
                return t($"{days} days ago");
            }

            if (diff.TotalDays < 30)
            {
                var weeks = (int)Math.Round(diff.TotalDays / 7);
                return weeks <= 1 ? "last week".t() : t($"{weeks} weeks ago");
            }

            if (diff.TotalDays < 365)
            {
                var months = (int)Math.Round(diff.TotalDays / 30.44);
                return months <= 1 ? "last month".t() : t($"{months} months ago");
            }

            var years = (int)Math.Round(diff.TotalDays / 365.25);
            return years <= 1 ? "last year".t() : t($"{years} years ago");
        }

        private static string FormatFuture(DateTime time, TimeSpan ahead)
        {
            if (ahead.TotalMinutes < 90)
            {
                var minutes = Math.Max(1, (int)Math.Round(ahead.TotalMinutes));
                return minutes == 1 ? "in 1 minute".t() : t($"in {minutes} minutes");
            }

            if (ahead.TotalHours < 22)
            {
                var hours = Math.Max(1, (int)Math.Round(ahead.TotalHours));
                return hours == 1 ? "in 1 hour".t() : t($"in {hours} hours");
            }

            if (ahead.TotalDays < 1.5) return "tomorrow".t();

            if (ahead.TotalDays < 7)
            {
                var days = (int)Math.Round(ahead.TotalDays);
                return t($"in {days} days");
            }

            return time.ToString("MMM d, yyyy");
        }

        internal static string FormatShort(DateTime time, DateTime now)
        {
            var diff = now - time;

            if (diff.TotalMinutes <= -1 && diff.TotalDays > -1)
            {
                var ahead = diff.TotalHours > -1 ? (int)-diff.TotalMinutes + "m" : (int)-diff.TotalHours + "h";
                return t($"in {ahead}");
            }

            if (diff.TotalDays <= -1)     return time.ToString(time.Year == now.Year ? "MMM d" : "MMM yyyy");
            if (diff.TotalMinutes < 1)    return "now".t();
            if (diff.TotalHours   < 1)    return (int)diff.TotalMinutes + "m";
            if (diff.TotalDays    < 1)    return (int)diff.TotalHours   + "h";
            if (diff.TotalDays    < 7)    return (int)diff.TotalDays    + "d";
            if (diff.TotalDays    < 35)   return (int)(diff.TotalDays / 7) + "w";

            return time.ToString(time.Year == now.Year ? "MMM d" : "MMM yyyy");
        }

        /// <summary>The full date and time, for the tooltip of a relative one.</summary>
        internal static string Absolute(DateTime time) => time.ToString("MMM d, yyyy, HH:mm");

        /// <summary>The value of a <c>&lt;time datetime&gt;</c> attribute.</summary>
        internal static string Iso(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss");
    }
}
