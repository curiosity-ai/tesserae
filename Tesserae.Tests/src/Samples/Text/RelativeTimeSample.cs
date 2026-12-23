using System;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Text, Order = 35, Icon = UIcons.ClockThree, Description = "\"3 minutes ago\", kept current")]
    public class RelativeTimeSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public RelativeTimeSample()
        {
            var now = new DateTimeOffset(SampleDate.Now);

            var times = new[]
            {
                now.AddSeconds(-10), now.AddMinutes(-5), now.AddHours(-3), now.AddDays(-1), now.AddDays(-4), now.AddDays(-16), now.AddDays(-400), now.AddMinutes(20), now.AddDays(3)
            };

            var table = Grid(1.fr(), 1.fr(), 1.fr()).WS().MaxWidth(560.px()).Gap(12.px());

            table.Add(TextBlock("Default").SemiBold());
            table.Add(TextBlock("Short").SemiBold());
            table.Add(TextBlock("Formatter").SemiBold());

            foreach (var time in times)
            {
                // Now(...) pins the clock, so the page reads the same on every run. An application leaves it out.
                table.Add(RelativeTime(time).Now(now));
                table.Add(RelativeTime(time).Now(now).Short().Secondary());
                table.Add(RelativeTime(time).Formatter(t => t.LocalDateTime.ToString("d MMM, HH:mm")).Secondary());
            }

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(RelativeTimeSample), UIcons.ClockThree, "When something happened, the way people say it")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("The text keeps itself current while it is on the page. Hover it for the full date."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Wording"),
                        table.Id("relativetime-table"),
                        SampleSubTitle("In a sentence"),
                        HStack().AlignItemsCenter().Gap(4.px()).Children(TextBlock("Indexed"), RelativeTime(now.AddMinutes(-12)).Now(now).SemiBold())
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(TextBlockSample), typeof(CommitListSample), typeof(TimelineSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
