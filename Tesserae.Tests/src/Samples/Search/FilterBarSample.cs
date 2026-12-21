using System;
using System.Collections.Generic;
using System.Linq;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Search, Order = 15, Icon = UIcons.Filters, Description = "The filters in force, as removable chips")]
    public class FilterBarSample : IComponent, ISample
    {
        private static readonly string[] Types = { "PDF", "Slides", "Spreadsheet", "Email" };

        private readonly IComponent _content;

        public FilterBarSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(FilterBarSample), UIcons.Filters, "The filters in force above a list of results")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("One chip per filter. A chip is removed with its cross, or with Delete while it has focus, and changed by clicking its text. \"Clear all\" appears from the second filter on."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Filtering a list"),
                        SearchExample(),
                        SampleSubTitle("Restored from a saved search"),
                        FilterBar(
                            FilterBarItem("q",     null,     "turbine blade", UIcons.Search),
                            FilterBarItem("owner", "Owner",  "Ana Sousa",     UIcons.User),
                            FilterBarItem("path",  "Folder", "Engineering / Reports / 2024 / Maintenance and inspection schedules")).Id("filterbar-saved"),
                        SampleSubTitle("Empty"),
                        FilterBar().AddFilterControl(Button("Add filter").SetIcon(UIcons.Plus).Compact()).Id("filterbar-empty"),
                        TextBlock("The bar keeps its line while it is empty, so this text stays where it is.").Secondary()
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(SearchBoxSample), typeof(OmniBoxSample), typeof(BadgeSample), typeof(TagsInputSample));
        }

        private static IComponent SearchExample()
        {
            var documents = new[]
            {
                (name: "Inspection report",  type: "PDF",         year: "2024"),
                (name: "Quarterly review",   type: "Slides",      year: "2024"),
                (name: "Parts list",         type: "Spreadsheet", year: "2023"),
                (name: "Supplier agreement", type: "PDF",         year: "2023"),
                (name: "Re: delivery dates", type: "Email",       year: "2024")
            };

            var results = VStack().WS().MinHeight(190.px());
            var bar     = FilterBar();

            void Draw(IReadOnlyList<FilterBarItem> filters)
            {
                results.Clear();

                foreach (var document in documents.Where(d => filters.All(f => f.Value == (f.Id == "type" ? d.type : d.year))))
                {
                    results.Add(ListItemText(document.name, document.type + ", " + document.year).PT(4).PB(4));
                }
            }

            FilterBarItem TypeFilter(string type) => FilterBarItem("type", "Type", type, UIcons.File).OnClick(item => PickType(item));

            void PickType(IComponent anchor) => ContextMenu().Items(Types.Select(t => ContextMenuItem(t).OnClick((_, __) => bar.Add(TypeFilter(t)))).ToArray()).ShowFor(anchor);

            var add = Button("Add filter").SetIcon(UIcons.Plus).Compact();

            add.OnClick((_, __) => ContextMenu().Items(
                ContextMenuItem("Type: PDF").OnClick((a, b) => bar.Add(TypeFilter("PDF"))),
                ContextMenuItem("Year: 2024").OnClick((a, b) => bar.Add(FilterBarItem("year", "Year", "2024", UIcons.Calendar)))).ShowFor(add));

            bar.AddFilterControl(add)
               .OnChange(Draw)
               .Add(TypeFilter("PDF"), FilterBarItem("year", "Year", "2024", UIcons.Calendar));

            return VStack().WS().Gap(12.px()).Children(bar, results).Id("filterbar-search");
        }

        public HTMLElement Render() => _content.Render();
    }
}
