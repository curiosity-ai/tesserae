using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Feedback, Order = 52, Icon = UIcons.Flag, Description = "What waits on a person, settled in place")]
    public class AttentionCardSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public AttentionCardSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(AttentionCardSample), UIcons.Flag, "What waits on a person, settled in place")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("An AttentionCard says what waits and carries the buttons that settle it. An AttentionQueue gives the one primary button to the first card that is blocked."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        _queue,
                        Button("Add a request").OnClick(() => _queue.Add(Request("Rotate the signing key", "Asked for by the nightly job"))))).SetTitle("Queue")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        AttentionCard("Run \u202Efdp.exe\u202C?").Detail("Characters that reorder text are written out, so the name shown is the name that runs.").Primary().Action("Allow", () => Toast().Success("Allowed")).Action("Deny", () => Toast().Information("Denied")))).SetTitle("On its own")))
               .SeeAlso(typeof(WorkStatusSample), typeof(QuestionnaireSample), typeof(NotificationCenterSample), typeof(ToolCallSample));
        }

        private readonly AttentionQueue _queue = AttentionQueue(
            Request("Delete 3 branches on origin", "They are merged into main")
               .Badges(Badge("git"), Badge("cannot be undone").Warning())
               .Content(() => MarkdownBlock("```\ngit push origin --delete old/login old/search old/theme\n```")),
            Request("Publish version 4.2.0", "All checks passed"),
            AttentionCard("Import stopped at row 1,204", WorkStatus.Failed)
               .Detail("The date is not in the expected format")
               .Action("Retry", card => card.SetStatus(WorkStatus.Running))
               .Action("Skip row", Settle));

        private static AttentionCard Request(string title, string detail) => AttentionCard(title).Detail(detail).Action("Approve", Settle).Action("Reject", Settle);

        // A settled card leaves the queue it is in
        private static void Settle(AttentionCard card)
        {
            card.Remove();
            Toast().Success("Settled");
        }

        public HTMLElement Render() => _content.Render();
    }
}
