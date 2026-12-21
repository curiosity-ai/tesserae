using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Commands, Order = 90, Icon = UIcons.PuzzlePieces, Description = "Tools to click or drag into a work area")]
    public class ToolboxSample : IComponent, ISample
    {
        private const string DRAG_FORMAT = "text/x-tss-toolbox-sample";

        private readonly IComponent _content;

        public ToolboxSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(ToolboxSample), UIcons.PuzzlePieces, "A column of tools to click or drag into a work area")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("A Toolbox lists what can be added to a work area - the components of a page builder, the blocks of a document editor, the nodes of a diagram - in titled groups that fold."),
                        TextBlock("Open, each tool is a row with its icon, label and description. Closed, it is a rail of icons with the labels in tooltips. The toggle in its header switches between the two."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleDo("Give every tool an icon that reads on its own: closed, the icon is all there is"),
                        SampleDo("Keep descriptions to one line about what the tool makes"),
                        SampleDo("Turn on Searchable() once there are more than a couple of dozen tools"),
                        SampleDont("Use it for commands that act on a selection - those belong in a CommandBar or a ContextMenu"))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Searchable, with a work area"),
                        TextBlock("Click a tool, or drag it onto the area. Close it with the toggle in its header.").Secondary(),
                        WorkAreaExample(),

                        SampleSubTitle("Closed"),
                        TextBlock("Closed(), a rail of icons: hover one for its label.").Secondary(),
                        Toolbox(Groups()).Title("Toolbox").Closed().Height(420.px()),

                        SampleSubTitle("Compact"),
                        TextBlock("Compact() drops the descriptions, one line per tool.").Secondary(),
                        Toolbox(Groups()).Title("Toolbox").Compact().Height(420.px()))).SetTitle("Usage")));
        }

        public HTMLElement Render() => _content.Render();

        private static IComponent WorkAreaExample()
        {
            var log  = VStack().WS();
            var area = VStack().WS().Height(420.px()).P(16).Class("tss-toolbox-sample-area").Children(TextBlock("Drop tools here").Secondary());

            area.Render().style.border       = "1px dashed var(--tss-default-border-color)";
            area.Render().style.borderRadius = "var(--tss-border-radius-md)";
            area.Render().style.overflowY    = "auto";

            void Added(string label) => area.Add(TextBlock("Added " + label).Small());

            area.Render().addEventListener("dragover", e => e.preventDefault());

            area.Render().addEventListener("drop", e =>
            {
                e.preventDefault();

                var label = e.As<DragEvent>().dataTransfer?.getData(DRAG_FORMAT);

                if (!string.IsNullOrEmpty(label)) Added(label);
            });

            var toolbox = Toolbox(Groups())
               .Title("Components")
               .Searchable("Find a component…")
               .Footer(TextBlock("Drag into the area, or click to add").Tiny().Secondary())
               .OnItemClick(item => Added(item.Label))
               .Height(420.px());

            foreach (var item in toolbox.Items) item.DragData(item.Label, DRAG_FORMAT);

            return HStack().WS().Children(toolbox.NoShrink(), area.Grow().ML(16));
        }

        private static ToolboxGroup[] Groups() => new[]
        {
            ToolboxGroup("Basic",
                ToolboxItem(UIcons.Paragraph, "Paragraph", "A block of prose"),
                ToolboxItem(UIcons.Heading,   "Heading",   "A section title"),
                ToolboxItem(UIcons.Picture,   "Image",     "A picture with a caption"),
                ToolboxItem(UIcons.Link,      "Link",      "A link to a page or a file")),
            ToolboxGroup("Data",
                ToolboxItem(UIcons.Table,    "Data grid", "Rows and columns, sortable").SetKeywords("table"),
                ToolboxItem(UIcons.List,     "List",      "A list of records"),
                ToolboxItem(UIcons.Bell,     "Alarms",    "Thresholds and what crossed them"),
                ToolboxItem(UIcons.Database, "Query",     "Results of a stored query").Disabled()),
            ToolboxGroup("Layout",
                ToolboxItem(UIcons.Square,   "Card",      "A framed group of content"),
                ToolboxItem(UIcons.Calendar, "Scheduler", "Events on a calendar"),
                ToolboxItem(UIcons.Map,      "Map",       "Markers on a map")).Collapsed(),
        };
    }
}
