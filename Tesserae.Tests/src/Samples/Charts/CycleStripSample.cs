using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Charts, Order = 22, Icon = UIcons.Stopwatch, Description = "How long each item took, a dot apiece")]
    public class CycleStripSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public CycleStripSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(CycleStripSample), UIcons.Stopwatch, "How long each item took, a dot apiece")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("Every value is a dot, so the usual case, the tail and each straggler can be told apart, which an average hides."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        SampleSubTitle("Review time, with a limit"),
                        CycleStrip(Durations(80)).Title("Review time").Limit(20 * 60).H(180.px()).WS(),
                        SampleSubTitle("Another unit"),
                        CycleStrip(Durations(400)).Title("Response time").Colors(Theme.Colors.Teal500).FormatValues(v => (v / 10).ToString("0") + " ms").H(180.px()).WS())).SetTitle("Usage")))
               .SeeAlso(typeof(ChartsSample), typeof(RunTapeSample), typeof(FlowRibbonSample), typeof(SparklineSample));
        }

        private static double[] Durations(int count)
        {
            var random = new SampleRandom(5_118);
            var values = new double[count];

            // Most are quick and a few take several times as long, as work does
            for (int i = 0; i < count; i++) values[i] = 240 + (random.NextDouble() + random.NextDouble()) * 420 + (random.NextDouble() < 0.12 ? random.NextDouble() * 2_100 : 0);

            return values;
        }

        public HTMLElement Render() => _content.Render();
    }
}
