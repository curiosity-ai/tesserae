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
                        SampleSubTitle("With room"),
                        Members(),
                        SampleSubTitle("In 340px"),
                        Members().W(340),
                        SampleSubTitle("In 340px, scrolled sideways"),
                        Members().StackWhenNarrow(false).W(340))).SetTitle("Usage")))
               .SeeAlso(typeof(DashboardSample), typeof(DetailsListSample));
        }

        private static DataTable Members() => DataTable()
           .Column("Name", 2.fr())
           .Column("Role", 1.fr())
           .Column("Spend", 1.fr(), DataTableAlign.End)
           .Column("", 120.px(), DataTableAlign.End)
           .Row(TextBlock("Ada Park").SemiBold(),  TextBlock("Owner"),  TextBlock("$120"), Button("Edit").Compact())
           .Row(TextBlock("Sam Reyes").SemiBold(), TextBlock("Member"), TextBlock("$48"),  Button("Edit").Compact())
           .Row(TextBlock("Kim Osei").SemiBold(),  TextBlock("Guest"),  null,              Button("Edit").Compact());

        public HTMLElement Render() => _content.Render();
    }
}
