using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Feedback, Order = 72, Icon = UIcons.TimelineArrow, Description = "Stages of a run, with the status of each")]
    public class PipelineSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public PipelineSample()
        {
            Advance();
            Advance();

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(PipelineSample), UIcons.TimelineArrow, "Stages of a run, with the status of each")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("The stages a piece of work passes through. Solid behind what is done, moving into what runs, dashed ahead of what has not begun."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        SampleSubTitle("A run"),
                        _run,
                        HStack().Gap(8.px()).Children(
                            Button("Next step").Primary().OnClick(Advance),
                            Button("Start over").OnClick(StartOver)),
                        SampleSubTitle("Waiting on a person"),
                        Pipeline(PipelineStage("Build", WorkStatus.Done, "2 min 10 s"), PipelineStage("Test", WorkStatus.Done, "418 passed"), PipelineStage("Approve", WorkStatus.Blocked, "Ana"), PipelineStage("Deploy", WorkStatus.Queued)),
                        SampleSubTitle("Failed, compact"),
                        Pipeline(PipelineStage("Build", WorkStatus.Done), PipelineStage("Test", WorkStatus.Failed), PipelineStage("Approve", WorkStatus.Canceled), PipelineStage("Deploy", WorkStatus.Canceled)).Compact().W(360.px()))).SetTitle("Usage")))
               .SeeAlso(typeof(WorkStatusSample), typeof(StepperSample), typeof(PlanSample), typeof(GanttChartSample), typeof(RunTapeSample));
        }

        private readonly Pipeline _run = Pipeline(PipelineStage("Build"), PipelineStage("Test"), PipelineStage("Package"), PipelineStage("Deploy"));

        private void Advance()
        {
            var stages = _run.Stages;

            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].Status == WorkStatus.Done) continue;

                if (stages[i].Status == WorkStatus.Running) stages[i].SetStatus(WorkStatus.Done, 20 + i * 14 + " s");
                else
                {
                    stages[i].SetStatus(WorkStatus.Running, "Running");
                    return;
                }
            }
        }

        private void StartOver()
        {
            foreach (var stage in _run.Stages) stage.SetStatus(WorkStatus.Idle, "");
        }

        public HTMLElement Render() => _content.Render();
    }
}
