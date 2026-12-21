using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Transpose.Core.dom;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Commands, Order = 25, Icon = UIcons.CopyAlt, Description = "Copy an id, a link or a key to the clipboard")]
    public class CopyButtonSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public CopyButtonSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(CopyButtonSample), UIcons.CopyAlt, "Copy a value and see that it worked")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("CopyButton is the button on its own. CopyField shows the value too, for something people come to the page to take away. Both answer in place: a check when the text was copied, a cross when the browser refused."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("CopyButton"),
                        HStack().AlignItemsCenter().Gap(16.px()).Children(
                            HStack().AlignItemsCenter().Gap(4.px()).Children(TextBlock("f3K9xQ2mVb7L"), CopyButton("f3K9xQ2mVb7L").SetLabel("document id")),
                            CopyButton(() => window.location.href).SetText("Copy link").Bordered(),
                            CopyButton("").SetLabel("nothing").Disabled()).Id("copybutton-row"),
                        SampleSubTitle("CopyField"),
                        VStack().WS().MaxWidth(480.px()).Gap(16.px()).Children(
                            Label("Endpoint").SetContent(CopyField("https://search.example.com/api/v1/query").SetLabel("Endpoint")),
                            Label("API key").SetContent(CopyField("sk_example_51Hb29xLq0PzT8").SetLabel("API key").Secret())).Id("copyfield-stack")
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(ButtonSample), typeof(TextBoxSample), typeof(InlineLabelSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
