using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.AI, Order = 35, Icon = UIcons.QuoteRight, Description = "A model's answer, checked claim by claim by a judge")]
    public class AnnotatedMarkdownSample : IComponent, ISample
    {
        private const string ANSWER =
@"## The Rhine in brief

The Rhine rises in the **Swiss Alps** and flows for about 1,230 km to the North Sea. It passes through Switzerland, Liechtenstein, Austria, Germany, France and the Netherlands.

- **Basel** is where the river turns north.
- The *Rhine Gorge* between Bingen and Bonn is a UNESCO World Heritage Site.
- Cologne Cathedral stands on its west bank.

The river carries more freight than any other waterway in Europe, and it was a frontier of the Roman Empire for centuries.";

        // What a judge returns for ANSWER, in the shape AnnotationJudge.Schema asks for.
        private const string JUDGE_REPLY =
@"{ ""claims"": [
  { ""sentence"": 2, ""quote"": ""flows for about 1,230 km to the North Sea"", ""sources"": [""1""], ""verdict"": ""supported"", ""note"": """" },
  { ""sentence"": 3, ""quote"": ""Switzerland, Liechtenstein, Austria, Germany, France and the Netherlands"", ""sources"": [""1""], ""verdict"": ""supported"", ""note"": """" },
  { ""sentence"": 4, ""quote"": ""is where the river turns north"", ""sources"": [""2""], ""verdict"": ""supported"", ""note"": """" },
  { ""sentence"": 5, ""quote"": ""between Bingen and Bonn"", ""sources"": [""3""], ""verdict"": ""contradicted"", ""note"": ""The listed valley ends at Koblenz, not Bonn."" },
  { ""sentence"": 6, ""quote"": ""Cologne Cathedral stands on its west bank"", ""sources"": [], ""verdict"": ""not_supported"", ""note"": ""No source covers this."" },
  { ""sentence"": 7, ""quote"": ""carries more freight than any other waterway in Europe"", ""sources"": [""4""], ""verdict"": ""supported"", ""note"": """" },
  { ""sentence"": 7, ""quote"": ""a frontier of the Roman Empire for centuries"", ""sources"": [], ""verdict"": ""not_supported"", ""note"": ""No source covers this."" }
] }";

        private static readonly AnnotationSource Atlas    = new AnnotationSource("1", "Rivers of Europe: an atlas", "https://example.org/atlas/rhine", "The Rhine flows about 1,230 km from the Swiss Alps to the North Sea, through six countries.");
        private static readonly AnnotationSource Gazette  = new AnnotationSource("2", "Basel city gazetteer", "https://example.org/gazetteer/basel", "At Basel the Rhine bends from west to north.");
        private static readonly AnnotationSource Heritage = new AnnotationSource("3", "World Heritage list: Upper Middle Rhine Valley", "https://example.org/heritage/rhine-valley", "The listed valley runs 65 km from Bingen and Rüdesheim to Koblenz.");
        private static readonly AnnotationSource Freight  = new AnnotationSource("4", "Inland shipping report 2025", "https://example.org/reports/inland-shipping", "The Rhine carries the largest freight volume of all European inland waterways.");

        private static readonly AnnotationSource[] AllSources = { Atlas, Gazette, Heritage, Freight };

        private readonly IComponent _content;

        public AnnotatedMarkdownSample()
        {
            var random = new SampleRandom(35);

            // 1. Stream, then the judge. A real judge sends AnnotationJudge.Instructions, the sources and the numbered
            //    sentences to a model, with AnnotationJudge.Schema as its output format; this one replies from a string.
            var live = AnnotatedMarkdown(ANSWER)
               .SetSources(AllSources)
               .Judge(async numberedSentences =>
                {
                    await Task.Delay(1200);
                    return AnnotationJudge.Parse(JUDGE_REPLY, AllSources);
                })
               .OnAnnotationClick((annotations, e) => console.log("Clicked", annotations.Length, "claim(s)"));
            live.SetAnnotations(AnnotationJudge.Parse(JUDGE_REPLY, AllSources));

            var generate = Button("Generate again").SetIcon(UIcons.Refresh);
            generate.OnClick(async () =>
            {
                generate.Disabled();
                random.Reset();
                live.ClearAnnotations();
                int at = 0;
                while (at < ANSWER.Length)
                {
                    at = System.Math.Min(ANSWER.Length, at + random.Next(4, 14));
                    live.SetText(ANSWER.Substring(0, at));
                    await Task.Delay(30);
                }
                await live.CompleteAsync();
                generate.Disabled(false);
            });

            // 2. What the judge reads, and what it returns.
            var judgeInput = TextBlock(live.NumberedSentences()).Small().Secondary().Style(s => { s.whiteSpace = "pre-wrap"; s.fontFamily = "var(--tss-monospace-font-family)"; });
            var judgeReply = TextBlock(JUDGE_REPLY).Small().Secondary().Style(s => { s.whiteSpace = "pre-wrap"; s.fontFamily = "var(--tss-monospace-font-family)"; });

            // 3. Citations without a judge: a claim with sources and no verdict.
            var citations = AnnotatedMarkdown(ANSWER).SetAnnotations(new[]
            {
                new Annotation("flows for about 1,230 km to the North Sea").Cites(Atlas),
                new Annotation(4).Cites(Gazette),
                new Annotation("UNESCO World Heritage Site").Cites(Heritage, Atlas),
                new Annotation(7, "carries more freight").Cites(Freight),
            });

            // 4. Tones: from the verdict, or set.
            var datasheet = new AnnotationSource("d", "Panel datasheet", "https://example.org/panels/datasheet", "Output falls by 0.5% a year. Warranty: 25 years.");
            var survey    = new AnnotationSource("s", "Field survey of 2,000 roofs", "https://example.org/panels/survey", "Panels from every year lost output over time.");
            var tones = AnnotatedMarkdown("Solar panels lose about 0.5% of their output each year. Most come with a 25-year warranty. They work best when cleaned every week. Panels made after 2020 never need replacing.")
               .SetAnnotations(new[]
                {
                    new Annotation(1).Cites(datasheet).WithVerdict(AnnotationVerdict.Supported),
                    new Annotation(2, "25-year warranty").Cites(datasheet).WithTone(BadgeTone.AI),
                    new Annotation(3).WithVerdict(AnnotationVerdict.NotSupported, "No source mentions cleaning."),
                    new Annotation(4, "never need replacing").Cites(survey).WithVerdict(AnnotationVerdict.Contradicted, "Panels from every year lost output."),
                });

            // 5. Custom popover.
            var custom = AnnotatedMarkdown("Ada Lovelace wrote the first published program for Charles Babbage's Analytical Engine.")
               .PopoverContent(found => Card(VStack().Children(found.Select(a => (IComponent)TextBlock(a.Note).Small()).ToArray())).Padding(8.px()))
               .SetAnnotations(new[]
                {
                    new Annotation("Ada Lovelace").WithNote("Mathematician, 1815 to 1852").Cites(new AnnotationSource("l", "Lovelace biography")),
                    new Annotation("Analytical Engine").WithNote("Designed 1837, never completed").Cites(new AnnotationSource("e", "Engine history")),
                });

            // 6. Waiting for the judge.
            var waiting = AnnotatedMarkdown("The status line shows while the judge runs.").Annotating();

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(AnnotatedMarkdownSample), UIcons.QuoteRight, "A model's answer, checked by a judge")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("AnnotatedMarkdown shows Markdown a model generates. A judge, a second model call, reads it as numbered sentences and returns the claims it finds, with sources and a verdict. The component shows them; the host makes both calls.")
                    )).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Stream, then judge"),
                        HStack().Children(generate),
                        live.WS(),

                        SampleSubTitle("What the judge reads"),
                        judgeInput,

                        SampleSubTitle("What the judge returns"),
                        judgeReply,

                        SampleSubTitle("Citations, no judge"),
                        citations.WS(),

                        SampleSubTitle("Tones"),
                        tones.WS(),

                        SampleSubTitle("Custom popover"),
                        custom.WS(),

                        SampleSubTitle("Judge running"),
                        waiting.WS()
                    )).SetTitle("Examples")))
               .SeeAlso(typeof(ChatSample), typeof(ContextCardSample), typeof(AnnotatedTextEditorSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
