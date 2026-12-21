using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Charts, Order = 37, Icon = UIcons.TableList, Description = "A plain table that becomes a list on a phone")]
    public class DataTableSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public DataTableSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(DataTableSample), UIcons.TableList, "A plain table that becomes a list on a phone")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("A DataTable lines components up under headings. Where its columns do not fit a narrow container it is drawn as a list: the first column is the title, the others follow their heading, and the actions come last.").WS().BreakSpaces())).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Scorecard"),
                        Scorecard(),
                        SampleSubTitle("Compact, with a state on the leading edge").PT(16),
                        Services(),
                        SampleSubTitle("With room").PT(16),
                        Members(),
                        SampleSubTitle("In 340px"),
                        Members().W(340),
                        SampleSubTitle("In 340px, scrolled sideways"),
                        Members().StackWhenNarrow(false).W(340),
                        SampleSubTitle("Selecting rows").PT(16),
                        SelectableMembers(),
                        SampleSubTitle("Selecting rows, in 340px").PT(16),
                        SelectableMembers().W(340))).SetTitle("Usage")))
               .SeeAlso(typeof(DashboardSample), typeof(DetailsListSample), typeof(StatefulItemRowSample));
        }

        private static DataTable Members() => DataTable()
           .Column("Name", 2.fr())
           .Column("Role", 1.fr())
           .Column("Spend", 1.fr(), DataTableAlign.End)
           .Column("", 120.px(), DataTableAlign.End)
           .Row(TextBlock("Ada Park").SemiBold(),  TextBlock("Owner"),  TextBlock("$120"), Button("Edit").Compact())
           .Row(TextBlock("Sam Reyes").SemiBold(), TextBlock("Member"), TextBlock("$48"),  Button("Edit").Compact())
           .Row(TextBlock("Kim Osei").SemiBold(),  TextBlock("Guest"),  null,              Button("Edit").Compact());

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

        private static DataTable SelectableMembers()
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
            table.KeyedRow(name, TextBlock(name).Small().SemiBold(), TextBlock(role).Small().Secondary(), TextBlock("Today").Small().Secondary());
        }

        public HTMLElement Render() => _content.Render();
    }
}
