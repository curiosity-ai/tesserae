using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// One stage of a <see cref="Pipeline"/>: a name, where its work stands and one line of detail. Keep it to change it later;
    /// the change is drawn in place.
    /// </summary>
    [Transpose.Name("tss.PipelineStage")]
    public sealed class PipelineStage
    {
        private readonly WorkStatusMark _mark;
        private readonly HTMLElement    _detail;

        internal readonly HTMLElement Element;
        internal readonly HTMLElement Link;
        internal          Pipeline    Owner;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public PipelineStage(string label, WorkStatus status = WorkStatus.Idle, string detail = null)
        {
            OverflowTooltip.EnsureListening();

            Label   = label ?? "";
            _mark   = new WorkStatusMark(status);
            _detail = Div(Att("tss-pipeline-detail " + OverflowTooltip.OptInClass));
            Link    = Div(Att("tss-pipeline-link"));
            Link.setAttribute("aria-hidden", "true");

            Element = Div(Att("tss-pipeline-stage", role: "listitem"),
                          Div(Att("tss-pipeline-row"), Div(Att("tss-pipeline-station"), _mark.Render()), Link),
                          Div(Att("tss-pipeline-label " + OverflowTooltip.OptInClass, text: Label)),
                          _detail);

            Element.classList.add(status.ToCssClass());
            Detail(detail);
        }

        /// <summary>The stage's name.</summary>
        public string Label { get; }

        /// <summary>Where the stage's work stands.</summary>
        public WorkStatus Status => _mark.Status;

        /// <summary>Changes where the stage's work stands, and the detail with it when one is given.</summary>
        public PipelineStage SetStatus(WorkStatus status, string detail = null)
        {
            Element.classList.remove(Status.ToCssClass());
            Element.classList.add(status.ToCssClass());
            _mark.SetStatus(status);

            if (detail is object) Detail(detail);

            Owner?.LinkStages();
            return this;
        }

        /// <summary>Sets the line under the name: how long it took, how many, who is on it.</summary>
        public PipelineStage Detail(string detail)
        {
            _detail.textContent = detail ?? "";
            return this;
        }
    }

    /// <summary>
    /// The stages a piece of work passes through, left to right, each with its status, name and detail. The line behind a
    /// stage that is done is solid, the one into a running stage moves, the rest are dashed. It only shows: a flow the
    /// user steps through is a <see cref="Stepper"/>, and a list of tasks with their own steps a <see cref="Plan"/>.
    /// </summary>
    [Transpose.Name("tss.Pipeline")]
    public sealed class Pipeline : ComponentBase<Pipeline, HTMLElement>
    {
        private readonly List<PipelineStage> _stages = new List<PipelineStage>();

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Pipeline(params PipelineStage[] stages)
        {
            InnerElement = Div(Att("tss-pipeline", role: "list"));

            foreach (var stage in stages) Add(stage);
        }

        /// <summary>The stages, in order.</summary>
        public IReadOnlyList<PipelineStage> Stages => _stages;

        /// <summary>Adds a stage at the end.</summary>
        public Pipeline Add(PipelineStage stage)
        {
            stage.Owner = this;
            _stages.Add(stage);
            InnerElement.appendChild(stage.Element);
            LinkStages();
            return this;
        }

        /// <summary>Removes every stage.</summary>
        public Pipeline Clear()
        {
            foreach (var stage in _stages) stage.Owner = null;

            _stages.Clear();
            ClearChildren(InnerElement);
            return this;
        }

        /// <summary>Leaves the detail out, for a row in a table or a card's header.</summary>
        public Pipeline Compact(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-pipeline-compact");
            return this;
        }

        internal void LinkStages()
        {
            for (int i = 0; i < _stages.Count; i++)
            {
                var stage = _stages[i];
                var next  = i + 1 < _stages.Count ? _stages[i + 1].Status : (WorkStatus?)null;

                stage.Link.UpdateClassIf(next == WorkStatus.Running, "tss-pipeline-link-flowing");
                stage.Link.UpdateClassIf(stage.Status == WorkStatus.Done && next.HasValue && next != WorkStatus.Running && next != WorkStatus.Idle && next != WorkStatus.Queued, "tss-pipeline-link-passed");

                if (stage.Status == WorkStatus.Running) stage.Element.setAttribute("aria-current", "step");
                else stage.Element.removeAttribute("aria-current");
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
