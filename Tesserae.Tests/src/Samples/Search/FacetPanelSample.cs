using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Search, Order = 17, Icon = UIcons.FilterList, Description = "What results can be narrowed by, with counts")]
    public class FacetPanelSample : IComponent, ISample
    {
        private static readonly string[] Types   = { "PDF", "Slides", "Spreadsheet", "Email", "Image", "Web page", "Note", "Video" };
        private static readonly string[] Owners  = { "Ana Sousa", "Ben Okafor", "Chen Wei", "Dana Novak", "Elif Kaya", "Farid Haddad", "Grete Lindqvist", "Hugo Marin", "Ines Rocha", "Jonas Weber" };
        private static readonly string[] Years   = { "2024", "2023", "2022" };
        private static readonly string[] Subject = { "Inspection report", "Quarterly review", "Parts list", "Supplier agreement", "Delivery dates", "Site photos", "Test protocol" };

        private readonly IComponent _content;

        public FacetPanelSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(FacetPanelSample), UIcons.FilterList, "The fields a list of results can be narrowed by")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("One group per field, its values with their counts. Bound to a FilterBar, a ticked value adds its chip and removing the chip unticks it."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("With a filter bar"),
                        SearchExample(),
                        SampleSubTitle("Values from a server"),
                        ServerExample()
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(FilterBarSample), typeof(SearchBoxSample), typeof(OmniBoxSample), typeof(CheckBoxSample));
        }

        private static IComponent SearchExample()
        {
            var random    = new SampleRandom(17);
            var documents = Enumerable.Range(0, 1400).Select(i => (
                name:  Subject[random.Next(Subject.Length)] + " " + (i + 1),
                type:  Types[Math.Min(random.Next(Types.Length), random.Next(Types.Length))],
                owner: Owners[random.Next(Owners.Length)],
                year:  Years[random.Next(Years.Length)])).ToArray();

            var type    = Facet("type",  "Type");
            var owner   = Facet("owner", "Owner").Searchable().ShowFirst(4);
            var year    = Facet("year",  "Year").Single();
            var panel   = FacetPanel(type, owner, year).Id("facetpanel-search");
            var bar     = FilterBar().Id("facetpanel-bar");
            var total   = TextBlock("").Secondary().Small();
            var results = VStack().WS();

            bool IsIn(string facet, string value)
            {
                var selected = panel.SelectedValues(facet);
                return selected.Count == 0 || selected.Contains(value);
            }

            void Search()
            {
                // The counts of a field ignore its own ticks: they say what ticking another value would add.
                var types  = documents.Where(d => IsIn("owner", d.owner) && IsIn("year",  d.year)).ToArray();
                var owners = documents.Where(d => IsIn("type",  d.type)  && IsIn("year",  d.year)).ToArray();
                var years  = documents.Where(d => IsIn("type",  d.type)  && IsIn("owner", d.owner)).ToArray();

                type.Values(Types.Select(v => (v, types.Count(d => d.type == v))).ToArray());
                owner.Values(Owners.Select(v => (v, owners.Count(d => d.owner == v))).ToArray());
                year.Values(Years.Select(v => (v, years.Count(d => d.year == v))).ToArray());

                var found = types.Where(d => IsIn("type", d.type)).ToArray();

                total.Text = $"{found.Length:n0} results";
                results.Clear();
                foreach (var document in found.Take(8)) results.Add(ListItemText(document.name, $"{document.type}, {document.owner}, {document.year}").PT(4).PB(4));
            }

            panel.BindTo(bar).OnChange(_ => Search());
            Search();
            panel.Select("type", "PDF");

            return HStack().WS().Gap(24.px()).Wrap().AlignItems(ItemAlign.Start).Children(
                panel.W(240).NoShrink(),
                VStack().Gap(8.px()).MinWidth(240.px()).Grow().W(1).Children(bar, total, results));
        }

        private static IComponent ServerExample()
        {
            var fails = 1;

            async Task<FacetValue[]> Load(string text)
            {
                await Task.Delay(600);

                if (text == "fail" && fails-- > 0) throw new Exception("The server did not answer");

                return Enumerable.Range(1, 60).Select(i => new FacetValue("tag-" + i, 400 / i, "Tag " + i))
                   .Where(v => text == "fail" || v.Label.ToLower().Contains(text.ToLower())).Take(20).ToArray();
            }

            return VStack().W(240).Children(
                FacetPanel(
                    Facet("tag", "Tag").Searchable().ValuesAsync(Load),
                    Facet("status", "Status").Values(("Open", 12), ("Closed", 31)).Collapsed()).Id("facetpanel-server"),
                TextBlock("Search for \"fail\" to see an error.").Secondary().Small());
        }

        public HTMLElement Render() => _content.Render();
    }
}
