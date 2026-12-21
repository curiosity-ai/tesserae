using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Feedback, Order = 15, Icon = UIcons.BoxOpen, Description = "What a list shows when it has no items")]
    public class EmptyStateSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public EmptyStateSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(EmptyStateSample), UIcons.BoxOpen, "An icon, one line and one action")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("EmptyState fills the place of a list that has nothing in it and says what would be there. Every list takes one as its empty message."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleDo("Say what is missing: \"No files\"."),
                        SampleDo("Offer the action that fills the list, when there is one."),
                        SampleDont("Explain the feature. For a title, a text and an illustration use a Message."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("With an action"),
                        EmptyState("No files", UIcons.FolderOpen).Action("Upload", () => Toast().Information("Upload")).Height(180.px()),
                        SampleSubTitle("After a search"),
                        EmptyState("No matches", UIcons.Search).Action(Button("Clear filters").OnClick(() => Toast().Information("Filters cleared"))).Height(180.px()),
                        SampleSubTitle("In a table"),
                        DataTable().Column("Name", 2.fr()).Column("Role").Column("Last seen", 120.px(), DataTableAlign.End)
                           .WithEmptyMessage(() => EmptyState("No members", UIcons.Users).Action("Invite", () => Toast().Information("Invite"))),
                        SampleSubTitle("In a file list"),
                        FileExplorerList().WithEmptyMessage(() => EmptyState("This folder is empty", UIcons.Folder)))).SetTitle("Usage")))
               .SeeAlso(typeof(MessageSample), typeof(DetailsListSample), typeof(ItemsListSample), typeof(SkeletonSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
