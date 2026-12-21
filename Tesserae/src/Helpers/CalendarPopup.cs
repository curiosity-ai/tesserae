using System;
using TNT;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// Puts a <see cref="Calendar"/> in the place of the popup a native date field opens. The field stays the browser's
    /// own, so typing a date, its format and its limits work as before; only the button at its end and the keys that
    /// open the picker lead here.
    /// </summary>
    internal sealed class CalendarPopup
    {
        private const string HAS_CALENDAR = "tss-textbox-has-calendar";

        private readonly Calendar                 _calendar;
        private readonly Popover                  _popover;
        private readonly Action<HTMLInputElement> _prepare;
        private          Button                   _openedBy;

        /// <param name="calendar">The calendar to show.</param>
        /// <param name="name">The popup's accessible name.</param>
        /// <param name="prepare">Called before it shows, with the field it opens from, to hand it the date and the limits.</param>
        public CalendarPopup(Calendar calendar, string name, Action<HTMLInputElement> prepare)
        {
            _calendar = calendar;
            _prepare  = prepare;

            var dialog = Div(Att("tss-calendar-popup", role: "dialog"), calendar.Render());
            dialog.setAttribute("aria-label", name);

            // Tab off either end puts the focus back in the field: nothing is left to do in the popup then
            dialog.addEventListener("focusout", e =>
            {
                var to = ((FocusEvent)e).relatedTarget as HTMLElement;
                if (to != null && !dialog.contains(to)) window.setTimeout(_ => Close(), 0);
            });

            _popover = Popover(new Card(Raw(dialog), noAnimation: true))
               .Placement(TooltipPlacement.BottomStart)
               .Offset(0, 4)
               .MaxWidth(1000)
               .OnHidden(() =>
                {
                    _openedBy?.Render().setAttribute("aria-expanded", "false");
                    _openedBy = null;
                });
        }

        /// <summary>
        /// Whether fields should leave their picking to the browser: on a phone or tablet its own picker is a full-size
        /// sheet made for a finger.
        /// </summary>
        public static bool PrefersNative => Theme.IsMobile || !window.matchMedia("(any-pointer: fine)").matches; // A tablet does not say it is mobile

        /// <summary>Makes a date field open this popup.</summary>
        public void Attach(HTMLElement container, HTMLInputElement input, string buttonName)
        {
            // Drawn like the text box's microphone, the other button that sits in a field: a theme places both with one rule
            var button = UI.Button().SetIcon(UIcons.Calendar).NoBorder().NoBackground().Class("tss-textbox-dictate-btn").Class("tss-textbox-calendar-btn").AriaLabel(buttonName);
            var opener = button.Render();

            opener.setAttribute("aria-haspopup", "dialog");
            opener.setAttribute("aria-expanded", "false");

            // The press closes an open popup, as any press outside it does, so by the click there is no telling it was open
            var wasOpen = false;
            opener.addEventListener("mousedown", _ => wasOpen = _popover.IsVisible, true);

            button.OnClick((_, e) =>
            {
                e.stopPropagation();
                if (!wasOpen) Open(input, button);
                wasOpen = false;
            });

            container.classList.add(HAS_CALENDAR);
            container.insertBefore(opener, input.nextSibling);

            // What opens the browser's popup: these keys and, in some browsers, a click anywhere in the field
            input.addEventListener("click", e => e.preventDefault());

            input.addEventListener("keydown", e =>
            {
                var key = (KeyboardEvent)e;
                if (key.key != " " && key.key != "F4" && !(key.altKey && (key.key == "ArrowDown" || key.key == "ArrowUp"))) return;

                StopEvent(e);
                Open(input, button);
            });

            // The field is disabled in several ways, a Label's among them, and all of them end in its attribute
            void FollowField() => button.IsEnabled = !input.disabled && !input.readOnly;

            new MutationObserver((_, __) => FollowField()).observe(input, new MutationObserverInit { attributes = true, attributeFilter = new[] { "disabled", "readonly" } });
            FollowField();
        }

        /// <summary>The popup of a field that holds one date, whatever else its value holds.</summary>
        /// <param name="parse">The field's value (or limit) as a date; null when it has none.</param>
        /// <param name="format">The field's value for a picked day, given the date it has now.</param>
        /// <param name="stepIsDays">Whether the field's step counts days, which the calendar then offers only.</param>
        public static void ForDate(HTMLElement container, HTMLInputElement input, Action<Calendar> configure, Func<string, DateTime?> parse, Func<DateTime, DateTime?, string> format, bool stepIsDays)
        {
            if (PrefersNative || container.classList.contains(HAS_CALENDAR)) return;

            var calendar = new Calendar();
            configure?.Invoke(calendar);

            var limits = new Limits(calendar);

            if (stepIsDays) calendar.IsOffStep = day => IsOffStep(input, parse, day);

            var popup = new CalendarPopup(calendar, "Calendar".t(), _ =>
            {
                limits.Apply(parse(input.min), parse(input.max));
                calendar.SetDate(parse(input.value));
                calendar.GoTo(calendar.SelectedDate ?? calendar.CurrentToday);
            });

            calendar.OnChange(c =>
            {
                popup.Close();
                Write(input, format(c.SelectedDate.Value, parse(input.value)));
            });

            popup.Attach(container, input, "Open calendar".t());
        }

        // What the browser counts steps from: the lowest value, else the one the field was made with, else the epoch
        private static bool IsOffStep(HTMLInputElement input, Func<string, DateTime?> parse, DateTime day)
        {
            if (!int.TryParse(input.step, out var step) || step <= 1) return false;

            var start = parse(input.min) ?? parse(input.defaultValue) ?? new DateTime(1970, 1, 1);
            return (int)Math.Round((day - start.Date).TotalDays) % step != 0;
        }

        /// <summary>Hands a field's limits to a calendar that may have its own, and lifts them when the field's are lifted.</summary>
        internal sealed class Limits
        {
            private readonly Calendar _calendar;
            private          bool     _min;
            private          bool     _max;

            public Limits(Calendar calendar)
            {
                _calendar = calendar;
            }

            public void Apply(DateTime? min, DateTime? max)
            {
                if (min.HasValue || _min) _calendar.SetMin(min);
                if (max.HasValue || _max) _calendar.SetMax(max);

                _min = min.HasValue;
                _max = max.HasValue;
            }
        }

        public void Close() => _popover.Hide();

        private void Open(HTMLInputElement input, Button button)
        {
            if (input.disabled || input.readOnly || _popover.IsVisible) return;

            _prepare(input);
            _popover.ShowFor(input);

            if (!_popover.IsVisible) return;

            _openedBy = button;
            button.Render().setAttribute("aria-expanded", "true");
            _calendar.FocusCurrent();
        }

        /// <summary>Writes a value the way the browser's own picker does: the field's input and change events follow.</summary>
        public static void Write(HTMLInputElement input, string value)
        {
            input.value = value;
            input.dispatchEvent(new Event("input",  new EventInit { bubbles = true }));
            input.dispatchEvent(new Event("change", new EventInit { bubbles = true }));
        }
    }
}
