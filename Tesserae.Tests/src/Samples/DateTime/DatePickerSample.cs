using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.DateTime, Order = 10, Icon = UIcons.Calendar, Description = "A calendar dropdown for picking one date")]
    public class DatePickerSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public DatePickerSample()
        {
            // Anchored to SampleDate rather than the clock: these dates are rendered as text.
            var from = SampleDate.Now.AddDays(-7);
            var to   = SampleDate.Now.AddDays(7);

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(DatePickerSample), UIcons.Calendar, "A component to select a date")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("DatePickers allow users to select a specific date using a browser-native date selection widget. They ensure that the input is always a valid date format."),
                    TextBlock("This component is suitable for forms requiring birthdays, appointment dates, or any date-driven data entry."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use the DatePicker when users need to enter a specific date. If you need to include time as well, use the DateTimePicker instead. Always provide min and max constraints if the acceptable date range is limited. Use clear validation messages to guide users if they select an invalid date (e.g., a date in the past when only future dates are allowed)."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Basic DatePicker"),
                    VStack().Children(
                        Label("Standard").SetContent(DatePicker()),
                        Label("Pre-selected Date (A Week On)").SetContent(DatePicker(SampleDate.Now.AddDays(7))),
                        Label("Disabled").Disabled().SetContent(DatePicker().Disabled())
                    ),
                    SampleSubTitle("With the themed Calendar"),
                    VStack().Children(
                        Label("Date").SetContent(DatePicker(SampleDate.Today).Calendar(c => c.Today(SampleDate.Today))),
                        Label("Weekdays only").SetContent(DatePicker().Calendar(c => c.Today(SampleDate.Today).DisabledDays(IsWeekend))
                           .Validation(dp => dp.Text != "" && IsWeekend(dp.Date) ? "Choose a weekday" : null))
                    ),
                    SampleSubTitle("Range and Constraints"),
                    VStack().Children(
                        Label($"Limited Range (Between {from:d} and {to:d})").SetContent(DatePicker().SetMin(from).SetMax(to)),
                        Label("Step increment of 5 days").SetContent(DatePicker().SetStep(5))
                    ),
                    SampleSubTitle("Validation"),
                    VStack().Children(
                        Label("Not in the future").SetContent(DatePicker().Validation(Validation.NotInTheFuture)),
                        Label("Not in the past").SetContent(DatePicker().Validation(Validation.NotInThePast)),
                        Label("Custom validation (within 2 months)").SetContent(DatePicker().Validation(dp => dp.Date <= DateTime.Now.AddMonths(2) ? null : "Please choose a date less than 2 months in the future"))
                    ),
                    SampleSubTitle("Event Handling"),
                    Label("Date").SetContent(DatePicker().OnChange((s, e) => Toast().Information($"Selected date: {s.Date:d}")))
                )).SetTitle("Usage")))
               .SeeAlso(typeof(CalendarSample), typeof(DateTimePickerSample), typeof(DateRangePickerSample), typeof(MonthPickerSample), typeof(WeekPickerSample), typeof(TimePickerSample));
        }

        private static bool IsWeekend(DateTime day) => day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday;

        public HTMLElement Render() => _content.Render();
    }
}
