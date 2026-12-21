using System;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.AI, Order = 60, Icon = UIcons.IdBadge, Description = "A rich summary card for a document or source")]
    public class ResourceCardSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public ResourceCardSample()
        {
            var searchList = new SearchableList<ModelItem>(GetModelItems(), Theme.IsMobileMode ? new UnitSize[] { 100.percent() } : new UnitSize[] { 1.fr(), 1.fr(), 1.fr() })
                .WithNoResultsMessage(() => TextBlock("No models found").MediumPlus());

            _content = SectionStack().Secondary()
                .SampleTitle(typeof(ResourceCardSample), UIcons.IdCard, "A card to display a resource")
                .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("ResourceCards are used to display a summary of a resource like an AI model, document, or service. They provide optional sections for title, subtitle, tags, description, date, icon, and a footer for commands."),
                    TextBlock("The example below uses a SearchableList in grid mode to render a set of ResourceCards."))).SetTitle("Overview")))
                .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    searchList
                )).SetTitle("Usage")))
                .SeeAlso(typeof(CardSample), typeof(ContextCardSample), typeof(ListItemTextSample), typeof(BadgeSample));
        }

        private ModelItem[] GetModelItems()
        {
            return new ModelItem[]
            {
                new ModelItem("seedream-4.0", "bytedance", "Text-to-Image", "Seedream 4.0 is ByteDance's image creation model combining text-to-image generation and advanced styling capabilities.", "Apr 8, 2026", UIcons.Picture),
                new ModelItem("nano-banana-2", "google", "Text-to-Image", "Nano Banana 2 is Google's latest image generation model, built on Gemini 3.1 Flash with enhanced efficiency.", "Apr 8, 2026", UIcons.Picture),
                new ModelItem("veo-3.1", "google", "Text-to-Video", "Veo 3.1 is Google's state-of-the-art video generation model with synchronized native audio generation.", "Apr 8, 2026", UIcons.VideoCameraAlt),
                new ModelItem("kimi-k2.5", "moonshotai", "Image-Text-to-Text", "Kimi K2.5 is a native multimodal language model from Moonshot AI that understands images and text prompts.", "Apr 8, 2026", UIcons.Text),
                new ModelItem("gpt-5.4", "openai", "Text Generation", "GPT-5.4 is OpenAI's most capable frontier model for coding, reasoning, and professional tasks.", "Apr 8, 2026", UIcons.Comment),
                new ModelItem("claude-opus-4.6", "anthropic", "Text Generation", "Claude Opus 4.6 is Anthropic's flagship language model built for complex, multi-step problem solving.", "Apr 8, 2026", UIcons.Comment)
            };
        }

        public HTMLElement Render()
        {
            return _content.Render();
        }

        private class ModelItem : ISearchableItem
        {
            public string Title { get; }
            public string Author { get; }
            public string Capability { get; }
            public string Description { get; }
            public string Date { get; }
            public UIcons Icon { get; }

            public ModelItem(string title, string author, string capability, string description, string date, UIcons icon)
            {
                Title = title;
                Author = author;
                Capability = capability;
                Description = description;
                Date = date;
                Icon = icon;
            }

            public bool IsMatch(string searchTerm)
            {
                if (string.IsNullOrWhiteSpace(searchTerm)) return true;
                searchTerm = searchTerm.ToLower();
                return Title.ToLower().Contains(searchTerm) ||
                       Author.ToLower().Contains(searchTerm) ||
                       Capability.ToLower().Contains(searchTerm) ||
                       Description.ToLower().Contains(searchTerm);
            }

            public IComponent Render()
            {
                return UI.ResourceCard()
                    .SetIcon(UI.Icon(Icon, size: TextSize.Large))
                    .SetTitle(Title)
                    .SetSubtitle(ProviderLogo(Author))
                    .SetTags(Badge(Capability))
                    .SetDescription(Description)
                    .SetDate(Date)
                    .OnClick((_, __) => Toast().Information(Title))
                    .SetFooter(Button("Terms", href: "https://example.com/terms").Class("tss-btn-link"))
                    .SetFooterCommands(Button("Copy ID").SetIcon(UIcons.Copy).NoBorder().NoBackground().OnClick(() => Clipboard.Copy(Title)));
            }

            // Renders the provider's logo (from assets/img/providers/{provider}.svg) instead of its name.
            // The SVG is used as a CSS mask so it inherits the same secondary foreground colour the
            // subtitle text used, adapting automatically to light/dark themes.
            private static IComponent ProviderLogo(string provider)
            {
                var logo = Div(Att("tss-default-component-no-margin", role: "img"));
                logo.style.display         = "inline-block";
                logo.style.width           = "20px";
                logo.style.height          = "20px";
                logo.style.backgroundColor = Theme.Secondary.Foreground;

                var url = $"url(\"./assets/img/providers/{provider}.svg\")";
                logo.style.setProperty("-webkit-mask-image", url);
                logo.style.setProperty("mask-image", url);
                logo.style.setProperty("-webkit-mask-repeat", "no-repeat");
                logo.style.setProperty("mask-repeat", "no-repeat");
                logo.style.setProperty("-webkit-mask-position", "center");
                logo.style.setProperty("mask-position", "center");
                logo.style.setProperty("-webkit-mask-size", "contain");
                logo.style.setProperty("mask-size", "contain");

                return Raw(logo).Tooltip(provider);
            }
        }
    }
}
