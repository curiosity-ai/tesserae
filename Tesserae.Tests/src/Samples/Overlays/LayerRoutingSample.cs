using System.Linq;
using System.Threading.Tasks;
using Tesserae;
using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Overlays, Order = 75, Icon = UIcons.LayerPlus, Description = "Panels and modals the URL can name")]
    public class LayerRoutingSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public LayerRoutingSample()
        {
            // Built once, and names itself: ?filters
            var filters = Panel("Filters")
               .LightDismiss()
               .RouteAs("filters")
               .Content(VStack().WS().Children(CheckBox("Open"), CheckBox("Shipped"), CheckBox("Returned")));

            // Built for whatever the URL says: ?order=1042
            Router.RegisterLayer("order", id => int.TryParse(id, out var number) ? OrderPanel(number) : null);

            // The same, for something that has to load first
            Router.RegisterLayerAsync("invoice", async id =>
            {
                await Task.Delay(400);
                return Modal("Invoice " + id).LightDismiss().ShowCloseButton().DrawerOnMobile().Width(400.px()).Content(TextBlock("Loaded before it was shown"));
            });

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(LayerRoutingSample), UIcons.LayerPlus, "Layers that are part of the URL")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("A routed layer is open exactly while the URL names it. Back closes it and leaves the page under it alone, a refresh or a shared link opens it again, and going to another page closes it."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Route a layer someone would want to link to or come back to: a record, a preview, a set of filters. A question that only makes sense in the moment is not a place; let it close on navigation instead."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(HStack().WS().Wrap().Gap(8.px()).Children(
                        Enumerable.Range(1041, 3).Select(n => Button("Order " + n).OnClick(() => Router.OpenLayer("order", n.ToString()))).ToArray())).SetTitle("One layer per record"),
                    Card(HStack().WS().Children(
                        Button("Filters").SetIcon(UIcons.Filter).OnClick(() => filters.Show()))).SetTitle("A layer that names itself"),
                    Card(HStack().WS().Children(
                        Button("Invoice 7").OnClick(() => Router.OpenLayer("invoice", "7")))).SetTitle("Loaded first"),
                    Card(HStack().WS().Children(
                        Button("New space").OnClick(() => NewSpace().Show()))).SetTitle("Close on navigation")))
               .SeeAlso(typeof(PanelSample), typeof(ModalSample), typeof(DialogSample), typeof(LayerSample));
        }

        private static Panel OrderPanel(int number)
        {
            return Panel("Order " + number)
               .LightDismiss()
               .Content(TextBlock("The address bar says order=" + number))
               .SetFooter(HStack().WS().Children(
                    Button("Next").OnClick(() => Router.OpenLayer("order", (number + 1).ToString())),
                    Button("Invoice").OnClick(() => Router.OpenLayer("invoice", number.ToString()))));
        }

        private static Modal NewSpace()
        {
            return Modal("New space")
               .ShowCloseButton()
               .CloseOnNavigation()
               .Width(400.px())
               .Content(VStack().WS().Children(
                    TextBox().SetPlaceholder("Name"),
                    Button("Go to the Drawer sample").OnClick(() => Router.Navigate("#/view/Drawer"))));
        }

        public HTMLElement Render()
        {
            return _content.Render();
        }
    }
}
