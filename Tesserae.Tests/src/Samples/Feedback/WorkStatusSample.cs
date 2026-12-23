using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Feedback, Order = 62, Icon = UIcons.TrafficLight, Description = "Where a piece of work stands: one set of states")]
    public class WorkStatusSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public WorkStatusSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(WorkStatusSample), UIcons.TrafficLight, "Where a piece of work stands: one set of states")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("WorkStatus is the one set of states that GanttChart, Diagram, Pipeline, RunTape and AttentionCard share. Each has its own shape as well as its own color."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        SampleSubTitle("With a word"),
                        HStack().Wrap().Gap(20.px()).Children(
                            WorkStatusMark(WorkStatus.Idle).ShowLabel(),
                            WorkStatusMark(WorkStatus.Queued).ShowLabel(),
                            WorkStatusMark(WorkStatus.Running).ShowLabel(),
                            WorkStatusMark(WorkStatus.Blocked).ShowLabel(),
                            WorkStatusMark(WorkStatus.Failed).ShowLabel(),
                            WorkStatusMark(WorkStatus.Done).ShowLabel(),
                            WorkStatusMark(WorkStatus.Canceled).ShowLabel()),
                        SampleSubTitle("Icon only"),
                        HStack().Wrap().Gap(20.px()).Children(
                            WorkStatusMark(WorkStatus.Idle),
                            WorkStatusMark(WorkStatus.Queued),
                            WorkStatusMark(WorkStatus.Running),
                            WorkStatusMark(WorkStatus.Blocked),
                            WorkStatusMark(WorkStatus.Failed),
                            WorkStatusMark(WorkStatus.Done),
                            WorkStatusMark(WorkStatus.Canceled)))).SetTitle("Usage")))
               .SeeAlso(typeof(PipelineSample), typeof(PlanSample), typeof(GanttChartSample), typeof(DiagramSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
