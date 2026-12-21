using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Lists, Order = 25, Icon = UIcons.TableList, Description = "A small table whose cells are components")]
    public class DataTableSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public DataTableSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(DataTableSample), UIcons.TableList, "A header band over rows of components")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("A DataTable lays any components out in named columns: a label, a Sparkline, a TrendBadge. It suits a scorecard of a dozen rows. For sorting or paging use a DetailsList."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Scorecard"),
                        Scorecard(),
                        SampleSubTitle("Compact, with a state on the leading edge").PT(16),
                        Services(),
                        SampleSubTitle("Selecting rows").PT(16),
                        Members()
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(DetailsListSample), typeof(DetailsGridSample), typeof(StatefulItemRowSample));
        }

        private static IComponent Scorecard()
        {
            var random = new SampleRandom(4711);

            var table = DataTable()
               .Column("Metric", 3.fr())
               .Column("Last 12 weeks", 2.fr())
               .Column("This week", 1.fr(), DataTableAlign.End)
               .Column("Change", 1.fr(), DataTableAlign.End);

            AddMetric(table, random, "Net revenue per customer", "£2,918", -3.1, higherIsBetter: true);
            AddMetric(table, random, "Active workspaces",        "1,204",  4.2,  higherIsBetter: true);
            AddMetric(table, random, "Median response time",     "184 ms", -12,  higherIsBetter: false);
            AddMetric(table, random, "Open incidents",           "3",      50,   higherIsBetter: false);

            return table;
        }

        private static void AddMetric(DataTable table, SampleRandom random, string name, string value, double change, bool higherIsBetter)
        {
            var series = new double[12];

            for (var i = 0; i < series.Length; i++) series[i] = 40 + random.Next(20) + i * (change > 0 ? 2 : -2);

            table.Row(
                TextBlock(name).Small(),
                Sparkline(series, 160, 28).WS(),
                TextBlock(value).Small().SemiBold(),
                TrendBadge.For(change, (change > 0 ? "+" : "") + change + "%", higherIsBetter: higherIsBetter));
        }

        private static IComponent Services()
        {
            return DataTable().Compact()
               .Column("Service", 2.fr())
               .Column("Region", 1.fr())
               .Column("Status", 120.px(), DataTableAlign.End)
               .Row("var(--tss-success-background-color)", TextBlock("Search index").Small(), TextBlock("eu-central").Small().Secondary(), Badge("Healthy").Pill().Outline().Success())
               .Row("var(--tss-warning-background-color)", TextBlock("Document import").Small(), TextBlock("eu-central").Small().Secondary(), Badge("Delayed").Pill().Outline().Warning())
               .Row("var(--tss-danger-background-color)",  TextBlock("Mail connector").Small(), TextBlock("us-east").Small().Secondary(), Badge("Down").Pill().Outline().Danger());
        }

        private static IComponent Members()
        {
            var table = DataTable()
               .Column("Name", 2.fr())
               .Column("Role", 1.fr())
               .Column("Last seen", 120.px(), DataTableAlign.End)
               .WithEmptyMessage(() => EmptyState("No members", UIcons.Users));

            table.SelectionBar(keys => new IComponent[]
            {
                Button("Make admin").OnClick(() =>
                {
                    foreach (var key in keys) AddMember(table, key, "Admin");
                }),
                Button("Remove").Danger().OnClick(() =>
                {
                    foreach (var key in keys) table.RemoveRow(key);
                })
            });

            foreach (var name in new[] { "Ada Lovelace", "Grace Hopper", "Alan Turing", "Katherine Johnson" }) AddMember(table, name, "Member");

            return table;
        }

        private static void AddMember(DataTable table, string name, string role)
        {
            // The same key again replaces the row in place, and it stays selected.
            table.KeyedRow(name, TextBlock(name).Small(), TextBlock(role).Small().Secondary(), TextBlock("Today").Small().Secondary());
        }

        public HTMLElement Render() => _content.Render();
    }
}
