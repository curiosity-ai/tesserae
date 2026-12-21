using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.DateTime, Order = 5, Icon = UIcons.CalendarCheck, Description = "A month grid for picking a date or a range")]
    public class CalendarSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public CalendarSample()
        {
            // Anchored to SampleDate rather than the clock, as is the day marked as today.
            var today = SampleDate.Today;

            var picked = TextBlock("").Small().Secondary();
            var range  = TextBlock("").Small().Secondary();

            void ShowPicked(Calendar c) => picked.Text = $"{c.SelectedDate:d}";
            void ShowRange(Calendar c)  => range.Text = c.To.HasValue ? $"{c.From:d} – {c.To:d}" : $"{c.From:d} –";

            var one     = Calendar(today.AddDays(2)).Today(today).OnChange(ShowPicked);
            var several = Calendar().Today(today).VisibleMonths(2).SetRange(today.AddDays(-4), today.AddDays(9)).OnChange(ShowRange);

            ShowPicked(one);
            ShowRange(several);

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(CalendarSample), UIcons.CalendarCheck, "A month grid for picking a date or a range")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("The Calendar shows a month and picks a date in it, or a range of dates across one or more months. The names and the first day of the week follow the browser's language."),
                    TextBlock("The arrow keys move by day and week, Home and End within the week, PageUp and PageDown by month and, with Shift, by year. Enter picks."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Keep a calendar on the page when dates are what the page is about: a booking, a report's period. In a form, use a DatePicker or a DateRangePicker with .Calendar(), which opens this calendar from a field that can also be typed in."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    HStack().Wrap().Gap(48.px()).Children(
                        VStack().Children(SampleSubTitle("One date"), one, picked.MT(8)),
                        VStack().Children(SampleSubTitle("A range over two months"), several, range.MT(8))),
                    HStack().Wrap().Gap(48.px()).Children(
                        VStack().Children(SampleSubTitle("Next 30 days, no weekends"), Calendar().Today(today).SetMin(today).SetMax(today.AddDays(30)).DisabledDays(d => d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday)),
                        VStack().Children(SampleSubTitle("In German"), Calendar(today).Today(today).Locale("de-DE")),
                        VStack().Children(SampleSubTitle("Disabled"), Calendar(today).Today(today).Disabled())),
                    SampleSubTitle("In a field"),
                    HStack().Wrap().Gap(24.px()).Children(
                        Label("Date").SetContent(DatePicker(today).Calendar(c => c.Today(today))),
                        Label("Period").SetContent(DateRangePicker(today, today.AddDays(7)).Calendar(c => c.Today(today))))
                )).SetTitle("Usage")))
               .SeeAlso(typeof(DatePickerSample), typeof(DateRangePickerSample), typeof(DateTimePickerSample), typeof(SchedulerSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
