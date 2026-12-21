using System;
using Tesserae;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;
using Tesserae.Tests;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Layout, Order = 50, Icon = UIcons.BorderAll, Description = "A page of titled, animated sections")]
    public class SectionStackSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public SectionStackSample()
        {
            var count = new State<int>(5);
            var shown = new LinkedState<int>(() => count.Value); // Clear writes -1, which holds until the slider moves

            _content = Stack().Children(SectionStack().Secondary().SampleTitle(typeof(SectionStackSample), UIcons.Apps, "A stack with animated sections")
                   .FlatSection(Stack().Children(
                        Card(VStack().WS().Children(
                        TextBlock("SectionStack is a high-level layout component designed for creating long-form pages or detailed views. It organizes content into distinct vertical sections, typically with a header and footer, providing a consistent structure for complex information architectures."))).SetTitle("Overview")))
                   .FlatSection(Stack().Children(
                        Card(VStack().WS().Children(
                        TextBlock("Use SectionStack for the main content area of your pages. Organize related components into distinct sections to improve readability and scanability. Utilize the 'Title' and 'Commands' features of the SectionStack to provide context and actions at the top of the page."))).SetTitle("Best Practices")))
                   .FlatSection(Stack().Children(
                        Card(VStack().WS().Children(
                        SampleSubTitle("Dynamic Section Generation"),
                        Label("Number of sections:").SetContent(Slider(5, 0, 10, 1).Bind(count)))).SetTitle("Usage")))
                   .SeeAlso(typeof(CardSample), typeof(StackSample), typeof(PanelSample), typeof(AccordionSample), typeof(HorizontalSeparatorSample)),
                Switch(() => shown.Value, n => n < 0 ? null : Sections(n, () => shown.Value = -1)));
        }

        private static SectionStack Sections(int count, Action clear)
        {
            var stack = SectionStack().Secondary();
            stack.Title(UIcons.BoxOpen, "Dynamically Generated Sections", "These sections are added based on the slider value", Button("Clear").OnClick(clear));

            for (int i = 0; i < count; i++)
            {
                stack.FlatSection(Stack().Children(
                    TextBlock($"Section {i}").MediumPlus().SemiBold(),
                    TextBlock("Wrap (Default)").SmallPlus(),
                    TextBlock("Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat. Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur. Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.").Width(50.percent()),
                    TextBlock("No Wrap").SmallPlus(),
                    TextBlock("Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat. Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur. Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.").NoWrap().Width(50.percent())
                ));
            }

            return stack;
        }

        public HTMLElement Render()
        {
            return _content.Render();
        }
    }
}