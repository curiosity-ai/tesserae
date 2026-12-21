using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Forms, Order = 34, Icon = UIcons.Settings, Description = "One setting: its value, its source and its editor")]
    public class SettingRowSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public SettingRowSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(SettingRowSample), UIcons.Settings, "One setting: its value, its source and its editor")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("A SettingRow says what a setting is called, what it is set to and where that came from. The controls that change it open under the row, so a page of settings can be read before it is edited.").WS().BreakSpaces())).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Say the value in words, not in the control that sets it. Name the source with From(...) only when the value is inherited, and offer Reset(...) only when an inherited one was replaced. Close() the row once the new value is in it.").WS().BreakSpaces())).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(Budget(), Model(), Approvals(), Region())).SetTitle("Usage")))
               .SeeAlso(typeof(SaveBarSample), typeof(PropertyGridSample), typeof(SaveButtonSample));
        }

        private static IComponent Budget()
        {
            var row    = SettingRow("Monthly budget", "Work stops when it is reached").Value("$500");
            var amount = 500;

            return row.Editor(() =>
            {
                var number = NumberPicker(amount).SetMin(0).SetMax(10000).W(160);

                return HStack().Gap(8.px()).AlignItemsCenter().Children(
                    number,
                    Button("Save").Primary().OnClick(() =>
                    {
                        amount = number.Value;
                        row.Value($"${amount}").Close();
                    }));
            });
        }

        private static IComponent Model()
        {
            var row = SettingRow("Model").Value("Large").From("Acme");

            void Inherit() => row.Value("Large").From("Acme").Reset(null, null);

            return row.Editor(() => ChoiceGroup().Horizontal().Choices(Choice("Large"), Choice("Small")).OnChange((group, _) =>
            {
                row.Value(group.SelectedOption.Text).From(null).Reset("Use Acme's", Inherit).Close();
            }), "Override");
        }

        private static IComponent Approvals() => SettingRow("Approvals", "Who can merge").Value(Badge("Maintainers").Quiet()).Action(Button("Members").Compact().Link());

        private static IComponent Region() => SettingRow("Region").Value("Frankfurt").From("the plan");

        public HTMLElement Render() => _content.Render();
    }
}
