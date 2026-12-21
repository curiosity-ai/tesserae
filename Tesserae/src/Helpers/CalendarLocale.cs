using System;

namespace Tesserae
{
    /// <summary>
    /// The names and the week of a calendar in one language, from the browser's Intl. Dates are formatted in UTC from their
    /// parts, so a day that a time zone's clock change shortens is still that day.
    /// </summary>
    internal sealed class CalendarLocale
    {
        // Where a week starts in a browser without Intl.Locale's week info (CLDR; everywhere else it is Monday)
        private const string SUNDAY_REGIONS   = " AG AS BD BR BS BT BW BZ CA CO DM DO ET GT GU HK HN ID IL IN JM JP KE KH KR LA MH MM MO MT MX MZ NI NP PA PE PH PK PR PT PY SA SG SV TH TT TW UM US VE VI WS YE ZA ZW ";
        private const string SATURDAY_REGIONS = " AE AF BH DJ DZ EG IQ IR JO KW LY OM QA SD SY ";

        private readonly object _monthTitle;
        private readonly object _shortDay;
        private readonly object _longDay;
        private readonly object _longDate;

        public DayOfWeek FirstDayOfWeek { get; }

        public CalendarLocale(string locale)
        {
            // A null locale is the browser's own: Intl takes undefined for that, and refuses null
            var tag = Transpose.Script.Write<object>("({0} || undefined)", locale);

            _monthTitle = Transpose.Script.Write<object>("new Intl.DateTimeFormat({0}, { calendar: 'gregory', timeZone: 'UTC', month: 'long', year: 'numeric' })", tag);
            _shortDay   = Transpose.Script.Write<object>("new Intl.DateTimeFormat({0}, { calendar: 'gregory', timeZone: 'UTC', weekday: 'short' })", tag);
            _longDay    = Transpose.Script.Write<object>("new Intl.DateTimeFormat({0}, { calendar: 'gregory', timeZone: 'UTC', weekday: 'long' })", tag);
            _longDate   = Transpose.Script.Write<object>("new Intl.DateTimeFormat({0}, { calendar: 'gregory', timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })", tag);

            FirstDayOfWeek = FirstDayOf(Transpose.Script.Write<string>("{0}.resolvedOptions().locale", _monthTitle));
        }

        /// <summary>"May 2026"</summary>
        public string MonthTitle(DateTime month) => Format(_monthTitle, month);

        /// <summary>"Mon"</summary>
        public string ShortDay(DateTime day) => Format(_shortDay, day);

        /// <summary>"Monday"</summary>
        public string LongDay(DateTime day) => Format(_longDay, day);

        /// <summary>"Monday, May 25, 2026"</summary>
        public string LongDate(DateTime day) => Format(_longDate, day);

        private static string Format(object format, DateTime day)
        {
            // Not Date.UTC(year, ...), which reads the years 0 to 99 as 1900 to 1999
            return Transpose.Script.Write<string>("{0}.format(new Date(0).setUTCFullYear({1}, {2}, {3}))", format, day.Year, day.Month - 1, day.Day);
        }

        private static DayOfWeek FirstDayOf(string locale)
        {
            // 1 is Monday and 7 Sunday; 0 when the browser does not say
            var first = Transpose.Script.Write<int>("(function (l) { var w = l.getWeekInfo ? l.getWeekInfo() : l.weekInfo; return (w && w.firstDay) || 0; })(new Intl.Locale({0}))", locale);
            if (first > 0) return (DayOfWeek)(first % 7);

            var region = " " + Transpose.Script.Write<string>("(new Intl.Locale({0}).maximize().region || '')", locale) + " ";

            return SUNDAY_REGIONS.Contains(region)   ? DayOfWeek.Sunday
                 : SATURDAY_REGIONS.Contains(region) ? DayOfWeek.Saturday
                 : DayOfWeek.Monday;
        }
    }
}
