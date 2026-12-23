using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Text, Order = 10, Icon = UIcons.Text, Description = "Text in every size, weight and tone")]
    public class TextBlockSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public TextBlockSample()
        {
            var clicks = new SettableObservable<int>(0);
            var pointedAt = TextBlock("The line a link pointed at");

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(TextBlockSample), UIcons.Text, "A component to display text")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("TextBlock is the fundamental component for displaying text in Tesserae. It provides a consistent way to apply typography styles, sizes, and weights across your application."),
                    TextBlock("It supports various built-in sizes, from tiny to mega, and different weights and colors."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use the predefined text sizes to maintain visual hierarchy. Use semi-bold or bold weights for headers and important information. Leverage the built-in color options (primary, success, danger, etc.) to convey meaning consistently. For long blocks of text, ensure the width is constrained for better readability. Use 'NoWrap' and text-overflow properties when dealing with limited space, such as in list items."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Text Sizes"),
                    VStack().Children(
                        TextBlock("Mega Text").Mega(),
                        TextBlock("XXLarge Text").XXLarge(),
                        TextBlock("XLarge Text").XLarge(),
                        TextBlock("Large Text").Large(),
                        TextBlock("MediumPlus Text").MediumPlus(),
                        TextBlock("Medium Text (Default)").Medium(),
                        TextBlock("SmallPlus Text").SmallPlus(),
                        TextBlock("Small Text").Small(),
                        TextBlock("XSmall Text").XSmall(),
                        TextBlock("Tiny Text").Tiny()
                    ),
                    SampleSubTitle("Weights and Colors"),
                    VStack().Children(
                        TextBlock("Bold Primary Text").Bold().Primary(),
                        TextBlock("Semi-Bold Success Text").SemiBold().Success(),
                        TextBlock("Regular Warning Text").Regular().Warning(),
                        TextBlock("Regular Danger Text").Regular().Danger()
                    ),
                    SampleSubTitle("Wrapping and Overflow"),
                    VStack().Children(
                        TextBlock("Default wrapping:").SemiBold(),
                        TextBlock("Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat.").Width(300.px()),
                        TextBlock("No wrapping (ellipsis):").SemiBold().MT(16),
                        TextBlock("This is a very long text that will be truncated with an ellipsis because it has NoWrap set and a constrained width.").NoWrap().Width(300.px()),
                        TextBlock("Cut short, whole text on hover:").SemiBold().MT(16),
                        TextBlock("Text that is cut short shows all of itself in a tooltip when the pointer rests on it, with nothing to set up.").Ellipsis().Width(300.px()),
                        TextBlock("Text that fits gets no tooltip.").Ellipsis().Width(300.px())
                    ),
                    SampleSubTitle("At most two lines"),
                    TextBlock("A text that says more than a list has room for keeps its first lines and ends in an ellipsis. Press it to read the rest, and press it again to put the rest away. It is a button only while it is cut short, so a text that fits is left alone.").MaxLines(2, canExpand: true).Width(300.px()),
                    SampleSubTitle("Draw attention"),
                    HStack().AlignItemsCenter().Gap(12.px()).Children(
                        Button("Show me").OnClick(() => pointedAt.DrawAttention()),
                        pointedAt),
                    SampleSubTitle("Glow Effects"),
                    VStack().Children(
                        TextBlock("Default Text").Large().Glow(),
                        TextBlock("Danger Text").Large().Danger().Glow(),
                        TextBlock("Foreground Color").Large().Foreground("color-mix(in oklab, var(--tss-colors-purple-600) 65%, var(--tss-default-foreground-color))").Glow(),
                        TextBlock("Custom Glow").Large().Glow(Theme.Colors.Lime300)
                    ),
                    SampleSubTitle("Live Text"),
                    TextBlock("Pass an observable and the block writes each change into the same element. Do not wrap a TextBlock in DeferSync for this: that builds a new block on every change and swaps it in, which flickers.").MB(8),
                    HStack().AlignItemsCenter().Children(
                        Button("Click me").OnClick(() => clicks.Value++),
                        TextBlock(clicks, c => c == 1 ? "Clicked once" : $"Clicked {c} times").SemiBold().ML(12)
                    ),
                    SampleSubTitle("AI Output"),
                    TextBlock("AI() paints the words with the purple-to-blue gradient - for the short pieces: a title, a heading over generated output, a one-line summary. AISurface() is for the paragraph underneath: the theme's own text colour on a faint tinted panel with an accent edge, because two hundred words of gradient is two hundred words you can't read.").MB(8),
                    VStack().Children(
                        TextBlock("What went wrong on line 3").MediumPlus().SemiBold().AI(),
                        TextBlock("Summarised from 12 documents").XSmall().AI().MT(4),
                        TextBlock("Brake sensor calibration failed on line 3 in eleven of the last fourteen runs. Every failure follows a mount torque below 12 Nm, which the procedure calls for explicitly.").AISurface().MT(12).MaxWidth(520.px())
                    )
                )).SetTitle("Usage")))
               .SeeAlso(typeof(LabelSample), typeof(MarkdownBlockSample), typeof(ListItemTextSample), typeof(EmojiSample), typeof(ThemeColorsSample), typeof(AIVariantsSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
