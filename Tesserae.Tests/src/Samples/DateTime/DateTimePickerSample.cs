using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.DateTime, Order = 30, Icon = UIcons.CalendarClock, Description = "A date and a time of day in one control")]
    public class DateTimePickerSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public DateTimePickerSample()
        {
            // Anchored to SampleDate rather than the clock: these dates are rendered as text.
            var from = SampleDate.Now.AddDays(-7);
            var to   = SampleDate.Now.AddDays(7);

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(DateTimePickerSample), UIcons.Calendar, "A control to pick a date and time")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("The DateTimePicker combines date and time selection into a single component, using the browser's native widget."),
                    TextBlock("It is ideal for scheduling events, setting deadlines, or any task where both the day and time are critical."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use the DateTimePicker when users need to specify a precise moment in time. Consider the user's timezone if the application handles users across different regions. Provide sensible defaults, such as the current time or a common starting point. Use min/max constraints to prevent invalid selections (e.g., booking an appointment in the past)."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Basic DateTimePicker"),
                    VStack().Children(
                        Label("Standard").SetContent(DateTimePicker()),
                        Label("Pre-selected").SetContent(DateTimePicker(SampleDate.Now)),
                        Label("Disabled").Disabled().SetContent(DateTimePicker().Disabled())
                    ),
                    SampleSubTitle("With the themed Calendar"),
                    Label("Date and time").SetContent(DateTimePicker(SampleDate.Now).Calendar(c => c.Today(SampleDate.Today))),
                    SampleSubTitle("Constraints"),
                    VStack().Children(
                        Label($"Range: {from:g} to {to:g}").SetContent(DateTimePicker().SetMin(from).SetMax(to)),
                        Label("10-second intervals").SetContent(DateTimePicker().SetStep(10))
                    ),
                    SampleSubTitle("Validation"),
                    VStack().Children(
                        Label("Must be in the future").SetContent(DateTimePicker().Validation(Validation.NotInThePast)),
                        Label("Within next 48 hours").SetContent(DateTimePicker().Validation(dtp => dtp.DateTime <= DateTime.Now.AddHours(48) ? null : "Must be within 48 hours"))
                    ),
                    SampleSubTitle("Event Handling"),
                    Label("Date and time").SetContent(DateTimePicker().OnChange((s, e) => Toast().Information($"Selected: {s.DateTime:g}")))
                )).SetTitle("Usage")))
               .SeeAlso(typeof(CalendarSample), typeof(DatePickerSample), typeof(TimePickerSample), typeof(DateRangePickerSample), typeof(WeekPickerSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
