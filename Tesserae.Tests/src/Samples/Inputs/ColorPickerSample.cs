using static Transpose.Core.dom;
using static Tesserae.Tests.Samples.SamplesHelper;
using static Tesserae.UI;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Inputs, Order = 150, Icon = UIcons.Palette, Description = "Pick a color from a wheel or a field")]
    public class ColorPickerSample : IComponent, ISample
    {
        private readonly IComponent _content;
        public ColorPickerSample()
        {
            _content = SectionStack().Secondary()
               .SampleTitle(typeof(ColorPickerSample), UIcons.Palette, "A control to pick a color")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("The ColorPicker allows users to select a color using the browser's native color selection widget. It returns the selected color as both a hex string and a Color object."),
                    TextBlock("This component is useful for personalization settings, drawing applications, or any interface where color customization is required."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use the ColorPicker when users need to select a precise color that isn't covered by a predefined set of options. If you only need a few specific colors, consider using a ChoiceGroup with custom styling or a Dropdown instead. Always provide a default color that makes sense for the context. Ensure the picked color is validated if certain constraints apply (e.g., must be a dark color for text readability)."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Basic ColorPicker"),
                    VStack().Children(
                        Label("Pick a color").SetContent(
                            HStack().Children(
                                ColorPicker().Var(out var cp1).Width(50.px()),
                                Button("Apply Color").Var(out var btn1)
                            )
                        ),
                        Label("With default color (Blue)").SetContent(ColorPicker(Color.FromString("#0078d4")).Width(50.px())),
                        Label("Disabled state").Disabled().SetContent(ColorPicker().Disabled().Width(50.px()))
                    ),
                    SampleSubTitle("Hex Code and Swatches"),
                    Label("Brand color").SetContent(ColorPicker(Color.FromString("#0029E7")).WithHex().Swatches("#0029E7", "#FF4F1F", "#0E8A5F", "#F2B705", "#7A3FF2", "#1B1D22").Width(260.px())),
                    SampleSubTitle("Validation"),
                    VStack().Children(
                        Label("Light color required").SetContent(ColorPicker().Validation(Validation.LightColor).Width(50.px())),
                        Label("Dark color required").SetContent(ColorPicker().Validation(Validation.DarkColor).Width(50.px()))
                    ),
                    SampleSubTitle("Interactive Example"),
                    Label("Badge color").SetContent(ColorPicker(Color.FromString("#ffd166")).Var(out var cp2).Width(50.px())),
                    Badge("Preview").Foreground("#1b1d22").Var(out var preview).MT(8)
                )).SetTitle("Usage")))
               .SeeAlso(typeof(ColorsSample), typeof(ColorPaletteSample), typeof(GradientsSample), typeof(ThemeBuilderSample));

            preview.Background(cp2.Text);
            cp2.OnChange((_, __) => preview.Background(cp2.Text));
            cp1.OnChange((_, __) => btn1.Background = cp1.Text);
            btn1.OnClick((_, __) => Toast().Information($"Selected Color: {cp1.Text} (Hex: {cp1.Color.ToHex()})"));
        }

        public HTMLElement Render() => _content.Render();
    }
}
