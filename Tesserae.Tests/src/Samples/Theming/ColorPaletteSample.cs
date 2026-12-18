using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Theming, Order = 40, Icon = UIcons.PaintBucket, Description = "A grid of named colour swatches")]
    public class ColorPaletteSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public ColorPaletteSample()
        {
            var selectedColor = new State<string>("#0078d4");

            var palette = ColorPalette()
                .Swatches(
                    ColorPalette.Define("Blue",    "#0078d4"),
                    ColorPalette.Define("Purple",  "#8764b8"),
                    ColorPalette.Define("Magenta", "#e3008c"),
                    ColorPalette.Define("Red",     "#d13438"),
                    ColorPalette.Define("Orange",  "#ca5010"),
                    ColorPalette.Define("Yellow",  "#ffaa44"),
                    ColorPalette.Define("Green",   "#107c10"),
                    ColorPalette.Define("Teal",    "#038387"),
                    ColorPalette.Define("Neutral", "#737373"),
                    ColorPalette.Define("Black",   "#000000")
                )
                .SetValue("#0078d4")
                .WithCustomColor()
                .OnChange(c =>
                {
                    selectedColor.Value = c;
                    Toast().Information($"Selected: {c}");
                });

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(ColorPaletteSample), UIcons.Palette, "A grid of named colour swatches")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("ColorPalette displays a set of named swatches for picking from a predefined brand or theme palette. It's distinct from the raw ColorPicker which allows any colour — use ColorPalette when the set of valid choices is known in advance."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Define swatches using your design system's named tokens. Always include an accessible label for each swatch. If custom colours are allowed, add WithCustomColor()."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Brand Palette"),
                    palette,
                    HStack().MT(12).AlignItems(ItemAlign.Center).Children(
                        TextBlock("Selected:").Small(),
                        HStack().AlignItems(ItemAlign.Center).Gap(8.px()).Children(
                            Raw(Swatch()).Bind(() => selectedColor.Value, (r, c) => r.Render().style.background = c),
                            TextBlock(() => selectedColor.Value).SemiBold().Small())
                    ),
                    SampleSubTitle("Semantic Colours"),
                    ColorPalette()
                        .Swatches(
                            ColorPalette.Define("Success", Theme.Success.Background),
                            ColorPalette.Define("Primary", Theme.Primary.Background),
                            ColorPalette.Define("Danger",  Theme.Danger.Background),
                            ColorPalette.Define("Info",    Theme.Primary.Background)
                        )
                        .OnChange(c => Toast().Information($"Semantic color: {c}"))
                )).SetTitle("Usage")))
               .SeeAlso(typeof(ColorsSample), typeof(ColorPickerSample), typeof(GradientsSample), typeof(ThemeColorsSample), typeof(ThemeBuilderSample));
        }

        private static HTMLElement Swatch()
        {
            var swatch = Span(Att());
            swatch.style.display      = "inline-block";
            swatch.style.width        = "20px";
            swatch.style.height       = "20px";
            swatch.style.borderRadius = "50%";
            swatch.style.border       = "1px solid rgba(0,0,0,0.15)";
            return swatch;
        }

        public HTMLElement Render() => _content.Render();
    }
}
