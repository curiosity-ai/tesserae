using System;
using System.Globalization;

namespace Tesserae
{
    /// <summary>
    /// A form input for picking a single date together with a time-of-day.
    /// </summary>
    [Transpose.Name("tss.DateTimePicker")]
    public class DateTimePicker : MomentPickerBase<DateTimePicker, DateTime>
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public DateTimePicker(DateTime? dateTime = null)
            : base("datetime-local", dateTime.HasValue ? FormatDateTime(dateTime.Value) : string.Empty)
        {
            Render().classList.add("tss-datetimepicker");
        }

        /// <summary>
        /// Gets or sets the date time.
        /// </summary>
        public DateTime DateTime => Moment;

        /// <summary>
        /// Adds the pattern attribute to the underlying input element for graceful degradation when retrieving the user selected value on older browsers.
        /// </summary>
        /// <returns>
        /// The current instance of the type.
        /// </returns>
        public DateTimePicker WithBrowserFallback()
        {
            InnerElement.pattern = @"[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}";
            return this;
        }

        /// <summary>
        /// Opens the toolkit's own <see cref="Tesserae.Calendar"/>, drawn by the theme, instead of the browser's popup. A picked day
        /// keeps the time in the field (midnight when it has none); the time is typed. On a phone or tablet the browser's picker is kept.
        /// </summary>
        /// <param name="configure">Sets up the calendar: the day a week starts on, days that cannot be picked. The field's limits are applied to it. A typed date is not held to its disabled days: check those in <c>Validation</c> too.</param>
        public DateTimePicker Calendar(Action<Calendar> configure = null)
        {
            CalendarPopup.ForDate(Render(), InnerElement, configure, text => string.IsNullOrEmpty(text) ? (DateTime?)null : FormatMoment(text), (day, current) => FormatMoment(day.Date + (current?.TimeOfDay ?? TimeSpan.Zero)), stepIsDays: false);
            return this;
        }

        private static string FormatDateTime(DateTime dateTime) => dateTime.ToString("yyyy-MM-ddTHH:mm");

        protected override string FormatMoment(DateTime dateTime) => FormatDateTime(dateTime);

        protected override DateTime FormatMoment(string dateTime)
        {
            if (System.DateTime.TryParseExact(dateTime, "yyyy-MM-ddTHH:mm", DateTimeFormatInfo.InvariantInfo, out var result))
            {
                return result;
            }

            return default;
        }
    }
}