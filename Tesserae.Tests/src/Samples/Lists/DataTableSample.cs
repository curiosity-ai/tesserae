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
                        TextBlock("A DataTable lays any components out in named columns: a label, a Sparkline, a TrendBadge. It suits a scorecard of a dozen rows. For sorting, paging or grouping use a DetailsList."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Scorecard"),
                        Scorecard(),
                        SampleSubTitle("Compact, with a state on the leading edge").PT(16),
                        Services()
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

        public HTMLElement Render() => _content.Render();
    }
}
