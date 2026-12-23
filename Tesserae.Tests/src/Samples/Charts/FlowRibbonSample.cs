using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Charts, Order = 24, Icon = UIcons.ChartWaterfall, Description = "A funnel that shows what drops out, and where")]
    public class FlowRibbonSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public FlowRibbonSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(FlowRibbonSample), UIcons.ChartWaterfall, "A funnel that shows what drops out, and where")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("The band is as high as what is still in. What drops out after a stage peels off below it, with its number."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        SampleSubTitle("From ticket to release"),
                        FlowRibbon(FlowStage("Opened", 1_240), FlowStage("Triaged", 1_010), FlowStage("Started", 620), FlowStage("Reviewed", 540), FlowStage("Released", 512)).Title("From ticket to release").H(260.px()).WS(),
                        SampleSubTitle("Sign-up"),
                        FlowRibbon(FlowStage("Visited", 9_400), FlowStage("Signed up", 1_300), FlowStage("Paid", 210)).Colors(Theme.Colors.Teal500).H(200.px()).WS())).SetTitle("Usage")))
               .SeeAlso(typeof(ChartsSample), typeof(CycleStripSample), typeof(ContributionBarSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
