using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Layout, Order = 58, Icon = UIcons.ZoomIn, Description = "Pan, zoom and fit anything too large")]
    public class PanZoomSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public PanZoomSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(PanZoomSample), UIcons.ZoomIn, "Pan, zoom and fit anything too large")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        TextBlock("Drag to pan, pinch or Ctrl + wheel to zoom, double-click to fit. It stays fitted until it is moved."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Gap(12.px()).Children(
                        PanZoom(Board()).H(420.px()).WS())).SetTitle("Usage")))
               .SeeAlso(typeof(DiagramSample), typeof(BoxMapSample), typeof(NodeViewSample), typeof(DockPanelSample));
        }

        private static IComponent Board()
        {
            var columns = HStack().Gap(24.px());

            foreach (var name in new[] { "Ingest", "Index", "Search", "Answer", "Report" })
            {
                var column = VStack().W(260.px()).Gap(12.px());
                column.Add(TextBlock(name).MediumPlus().SemiBold());

                for (int i = 1; i <= 5; i++)
                {
                    var step = name + " " + i;
                    column.Add(Card(HStack().WS().AlignItemsCenter().JustifyContent(ItemJustify.Between).Children(TextBlock(step), Button("Open").OnClick(() => Toast().Information(step)))));
                }

                columns.Add(column);
            }

            return columns;
        }

        public HTMLElement Render() => _content.Render();
    }
}
