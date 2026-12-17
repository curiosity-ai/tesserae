using System.Collections.Generic;
using System.Linq;
using Tesserae;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Lists, Order = 10, Icon = UIcons.List, Description = "A simple list or grid of any components")]
    public class ItemsListSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public ItemsListSample()
        {
            var obsList = new StateList<IComponent>();
            var vs = VisibilitySensor((v) =>
            {
                obsList.Remove(v);
                obsList.AddRange(GetSomeItems(10, " (Dynamic)"));
                v.Reset();
                obsList.Add(v);
            });
            obsList.AddRange(GetSomeItems(10, " (Initial)"));
            obsList.Add(vs);

            _content = SectionStack().Secondary().WidthStretch()
               .SampleTitle(typeof(ItemsListSample), UIcons.List, "A list that displays items")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("ItemsList is a versatile component for displaying collections of items. It supports static lists, StateList lists that change, and grid layouts."),
                    TextBlock("It is ideal for smaller to medium-sized collections. For very large datasets, consider using VirtualizedList for better performance."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use ItemsList when you want full control over the rendering of each item. Pass a StateList to automatically update the UI when the underlying data changes. Use columns to create grid layouts that adapt to the container width. Always provide a meaningful empty message if there are no items to display. If you expect a very high number of items, ensure you test the performance or switch to a virtualized approach."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Simple List"),
                    ItemsList(GetSomeItems(5)).Height(250.px()).MB(32),
                    SampleSubTitle("Multi-column Grid"),
                    ItemsList(GetSomeItems(12), 33.percent(), 33.percent(), 34.percent()).Height(300.px()).MB(32),
                    SampleSubTitle("Dynamic Observable List"),
                    TextBlock("This list uses a VisibilitySensor to append more items as you scroll."),
                    ItemsList(obsList, 50.percent(), 50.percent()).Height(300.px()).MB(32),
                    SampleSubTitle("Empty State"),
                    ItemsList(new IComponent[0])
                       .WithEmptyMessage(() => BackgroundArea(Card(TextBlock("No items to show").Padding(16.px()))).WS().HS().MinHeight(100.px()))
                       .Height(150.px())
                )).SetTitle("Usage")))
               .SeeAlso(typeof(SearchableListSample), typeof(SearchableGroupedListSample), typeof(VirtualizedListSample), typeof(DetailsListSample), typeof(ListItemTextSample));
        }

        public HTMLElement Render() => _content.Render();

        private IComponent[] GetSomeItems(int count, string suffix = "")
        {
            return Enumerable.Range(1, count).Select(n => Card(TextBlock($"Item {n}{suffix}")).MinWidth(150.px())).ToArray();
        }
    }
}
