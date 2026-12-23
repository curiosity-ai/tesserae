using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Feedback, Order = 74, Icon = UIcons.SignalAlt, Description = "Recent runs: how long each took, how it ended")]
    public class RunTapeSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public RunTapeSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(RunTapeSample), UIcons.SignalAlt, "Recent runs: how long each took, how it ended")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("A bar per run, newest on the right: its height is how long the run took, its fill how it ended."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        SampleSubTitle("Nightly build"),
                        RunTape(Runs(90)).OnRunClick(run => Toast().Information(run.Label, run.Status.ToText())),
                        SampleSubTitle("In a row"),
                        HStack().AlignItemsCenter().Gap(16.px()).Children(TextBlock("Search index"), RunTape(Runs(24)).W(160.px()).H(28.px())))).SetTitle("Usage")))
               .SeeAlso(typeof(UptimeSample), typeof(WorkStatusSample), typeof(SparklineSample), typeof(PipelineSample), typeof(CycleStripSample));
        }

        private static TapeRun[] Runs(int count)
        {
            var random = new SampleRandom(7_204);
            var runs   = new TapeRun[count];

            for (int i = 0; i < count; i++)
            {
                var roll   = random.NextDouble();
                var status = i == count - 1 ? WorkStatus.Running : roll < 0.08 ? WorkStatus.Failed : roll < 0.12 ? WorkStatus.Blocked : roll < 0.15 ? WorkStatus.Canceled : WorkStatus.Done;
                runs[i] = TapeRun(status, 60 + random.NextDouble() * 240 * (status == WorkStatus.Failed ? 0.5 : 1), "Run " + (1_000 + i));
            }

            return runs;
        }

        public HTMLElement Render() => _content.Render();
    }
}
