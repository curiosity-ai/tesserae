using System;
using System.Globalization;

namespace Tesserae
{
    /// <summary>
    /// A form input for picking a single calendar date, backed by the browser's native date input.
    /// </summary>
    [Transpose.Name("tss.DatePicker")]
    public class DatePicker : MomentPickerBase<DatePicker, DateTime>
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public DatePicker(DateTime? date = null)
            : base("date", date.HasValue ? FormatDateTime(date.Value) : string.Empty)
        {
            Render().classList.add("tss-datepicker");
        }

        /// <summary>
        /// Gets or sets the date value of the component.
        /// </summary>
        public DateTime Date => Moment;

        /// <summary>
        /// Adds the pattern attribute to the underlying input element for graceful degradation when retrieving the user selected value on older browsers.
        /// </summary>
        /// <returns>
        /// The current instance of the type.
        /// </returns>
        public DatePicker WithBrowserFallback()
        {
            InnerElement.pattern = @"\d{4}-\d{2}-\d{2}";
            return this;
        }

        /// <summary>
        /// Opens the toolkit's own <see cref="Tesserae.Calendar"/>, drawn by the theme, instead of the browser's popup. Typing a
        /// date works as before. On a phone or tablet the browser's picker is kept.
        /// </summary>
        /// <param name="configure">Sets up the calendar: the day a week starts on, days that cannot be picked. The field's limits and step are applied to it. A typed date is not held to its disabled days: check those in <c>Validation</c> too.</param>
        public DatePicker Calendar(Action<Calendar> configure = null)
        {
            CalendarPopup.ForDate(Render(), InnerElement, configure, text => string.IsNullOrEmpty(text) ? (DateTime?)null : FormatMoment(text), (day, _) => FormatMoment(day), stepIsDays: true);
            return this;
        }

        private static string FormatDateTime(DateTime date) => date.ToString("yyyy-MM-dd");

        protected override string FormatMoment(DateTime date) => FormatDateTime(date);

        protected override DateTime FormatMoment(string date)
        {
            if (DateTime.TryParseExact(date, "yyyy-MM-dd", DateTimeFormatInfo.InvariantInfo, out var result))
            {
                return result;
            }

            return default;
        }
    }
}