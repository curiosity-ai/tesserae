using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.AI, Order = 35, Icon = UIcons.QuoteRight, Description = "A model's answer with citations added in a second pass")]
    public class AnnotatedMarkdownSample : IComponent, ISample
    {
        private const string ANSWER =
@"## The Rhine in brief

The Rhine rises in the **Swiss Alps** and flows for about 1,230 km to the North Sea. It passes through Switzerland, Liechtenstein, Austria, Germany, France and the Netherlands.

- **Basel** is where the river turns north.
- The *Rhine Gorge* between Bingen and Bonn is a UNESCO World Heritage Site.
- Cologne Cathedral stands on its west bank.

The river carries more freight than any other waterway in Europe, and it was a frontier of the Roman Empire for centuries.";

        // The same text, as a rewrite pass returns it: <cite> around what a source backs, [n] after it.
        private const string REWRITE_SAME =
@"## The Rhine in brief

The Rhine rises in the **Swiss Alps** and <cite source=""1"">flows for about 1,230 km to the North Sea</cite>. It passes through Switzerland, Liechtenstein, Austria, Germany, France and the Netherlands [1].

- **Basel** is where the river turns north [2].
- The *Rhine Gorge* between Bingen and Bonn is a UNESCO World Heritage Site [2, 3].
- Cologne Cathedral stands on its west bank.

<cite source=""4"" verdict=""supported"">The river carries more freight than any other waterway in Europe</cite>, and it was a frontier of the Roman Empire for centuries [1].";

        // A rewrite that changed words ("about" → "roughly", the last clause dropped): the text shown stays, the tags move.
        private const string REWRITE_CHANGED =
@"## The Rhine in brief

The Rhine rises in the **Swiss Alps** and <cite source=""1"">flows for roughly 1,230 km to the North Sea</cite>. It passes through Switzerland, Liechtenstein, Austria, Germany, France and the Netherlands [1].

- **Basel** is where the river turns north [2].
- The *Rhine Gorge* between Bingen and Bonn is a UNESCO World Heritage Site [3].
- Cologne Cathedral stands on its west bank.

<cite source=""4"">The river carries more freight than any other waterway in Europe</cite>. <cite source=""1"">The Romans held it as their border.</cite>";

        private static readonly AnnotationSource Atlas    = new AnnotationSource("1", "Rivers of Europe: an atlas", "https://example.org/atlas/rhine", "The Rhine flows about 1,230 km from the Swiss Alps to the North Sea, through six countries.");
        private static readonly AnnotationSource Gazette  = new AnnotationSource("2", "Basel city gazetteer", "https://example.org/gazetteer/basel", "At Basel the Rhine bends from west to north.");
        private static readonly AnnotationSource Heritage = new AnnotationSource("3", "World Heritage list: Upper Middle Rhine Valley", "https://example.org/heritage/rhine-valley", "The listed valley runs 65 km from Bingen and Rüdesheim to Koblenz.");
        private static readonly AnnotationSource Freight  = new AnnotationSource("4", "Inland shipping report 2025", "https://example.org/reports/inland-shipping", "The Rhine carries the largest freight volume of all European inland waterways.");

        private static readonly AnnotationSource[] AllSources = { Atlas, Gazette, Heritage, Freight };

        private readonly IComponent _content;

        public AnnotatedMarkdownSample()
        {
            var random = new SampleRandom(35);

            // 1. Stream, then a second pass.
            var live = AnnotatedMarkdown(ANSWER)
               .Annotator(async text =>
                {
                    await Task.Delay(1200);
                    return Findings();
                })
               .OnAnnotationClick((annotations, e) => console.log("Clicked", annotations.Length, "annotation(s)"));
            live.SetAnnotations(Findings());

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

            // 2. A rewrite pass that kept the text.
            var rewriteSame = AnnotatedMarkdown(ANSWER).SetAnnotatedRewrite(REWRITE_SAME, AllSources);

            // 3. A rewrite pass that changed words.
            var unmatchedInfo = TextBlock().Secondary().Small();
            var rewriteChanged = AnnotatedMarkdown(ANSWER)
               .OnUnmatched(unplaced => unmatchedInfo.Text = unplaced.Length + " tag(s) not placed: their words are not in the text shown.");
            rewriteChanged.SetAnnotatedRewrite(REWRITE_CHANGED, AllSources);

            // 4. Anchored by sentence number.
            var bySentence = AnnotatedMarkdown(ANSWER);
            bySentence.SetAnnotations(new[]
            {
                Annotation.Citation(AnnotationAnchor.Sentence(2), Atlas),
                Annotation.VerdictOn(AnnotationAnchor.Sentence(5), AnnotationVerdict.Contradicted, "The listed valley ends at Koblenz, not Bonn.", Heritage),
                Annotation.Citation(AnnotationAnchor.Sentence(7), Freight),
            });
            var numbered = TextBlock(bySentence.NumberedSentences()).Small().Secondary().Style(s => s.whiteSpace = "pre-wrap");

            // 4b. Styled bubbles: tone from a verdict, an explicit tone, a claim no source grounds.
            var datasheet = new AnnotationSource("d", "Panel datasheet", "https://example.org/panels/datasheet", "Output falls by 0.5% a year. Warranty: 25 years.");
            var survey    = new AnnotationSource("s", "Field survey of 2,000 roofs", "https://example.org/panels/survey", "Panels from every year lost output over time.");
            var styled = AnnotatedMarkdown("Solar panels lose about 0.5% of their output each year. Most come with a 25-year warranty. They work best when cleaned every week. Panels made after 2020 never need replacing.")
               .SetAnnotations(new[]
                {
                    Annotation.Citation(AnnotationAnchor.Quote("lose about 0.5% of their output each year"), datasheet).WithVerdict(AnnotationVerdict.Supported),
                    Annotation.Citation(AnnotationAnchor.Quote("Most come with a 25-year warranty"), datasheet).WithTone(BadgeTone.AI),
                    Annotation.Ungrounded(AnnotationAnchor.Quote("They work best when cleaned every week"), "No source mentions cleaning."),
                    Annotation.Citation(AnnotationAnchor.Quote("Panels made after 2020 never need replacing"), survey).WithVerdict(AnnotationVerdict.Contradicted),
                });

            var styledRewrite = AnnotatedMarkdown("Wind turbines turn at about 15 rpm. Their blades are recycled into new blades.")
               .SetAnnotatedRewrite("Wind turbines turn at <cite source=\"1\" tone=\"success\">about 15 rpm</cite>. <cite grounded=\"false\" note=\"Most blades go to landfill.\">Their blades are recycled into new blades.</cite>",
                    new[] { new AnnotationSource("1", "Turbine handbook") });

            // 5. Custom popover.
            var custom = AnnotatedMarkdown("Ada Lovelace wrote the first published program for Charles Babbage's Analytical Engine.")
               .PopoverContent(found => Card(VStack().Children(found.Select(a => (IComponent)TextBlock(a.Label + ": " + a.Note).Small()).ToArray())).Padding(8.px()))
               .SetAnnotations(new[]
                {
                    Annotation.EntityOn(AnnotationAnchor.Quote("Ada Lovelace"), "Person", "Mathematician, 1815 to 1852"),
                    Annotation.EntityOn(AnnotationAnchor.Quote("Charles Babbage"), "Person", "Engineer, 1791 to 1871"),
                    Annotation.EntityOn(AnnotationAnchor.Quote("Analytical Engine"), "Machine", "Designed 1837, never completed"),
                });

            // 6. Waiting for a second pass.
            var waiting = AnnotatedMarkdown("The status line shows while the second pass runs.").Annotating();

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(AnnotatedMarkdownSample), UIcons.QuoteRight, "Generated text, annotated in a second pass")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("AnnotatedMarkdown shows Markdown a model generates. A second pass adds citations, notes, verdicts and entities. The host runs both passes; the component only shows them."),
                        TextBlock("Anchor an annotation by quote, offsets, sentence number or not at all, or give the whole text back with <cite> tags and [n] markers.")
                    )).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Stream, then annotate"),
                        HStack().Children(generate),
                        live.WS(),

                        SampleSubTitle("Rewrite pass, text kept"),
                        rewriteSame.WS(),

                        SampleSubTitle("Rewrite pass, words changed"),
                        rewriteChanged.WS(),
                        unmatchedInfo,

                        SampleSubTitle("By sentence number"),
                        numbered,
                        bySentence.WS(),

                        SampleSubTitle("Styled bubbles"),
                        styled.WS(),
                        styledRewrite.WS(),

                        SampleSubTitle("Custom popover"),
                        custom.WS(),

                        SampleSubTitle("Second pass running"),
                        waiting.WS()
                    )).SetTitle("Examples")))
               .SeeAlso(typeof(ChatSample), typeof(ContextCardSample), typeof(AnnotatedTextEditorSample));
        }

        private static IEnumerable<Annotation> Findings() => new[]
        {
            Annotation.NoteOn(AnnotationAnchor.Quote("Swiss Alps"), "Lake Toma is the source most often named."),
            Annotation.Citation(AnnotationAnchor.Quote("flows for about 1,230 km to the North Sea"), Atlas),
            Annotation.Citation(AnnotationAnchor.Quote("Switzerland, Liechtenstein, Austria, Germany, France and the Netherlands"), Atlas),
            Annotation.EntityOn(AnnotationAnchor.Quote("Basel"), "City"),
            Annotation.Citation(AnnotationAnchor.Quote("is where the river turns north"), Gazette),
            Annotation.VerdictOn(AnnotationAnchor.Quote("Rhine Gorge between Bingen and Bonn is a UNESCO World Heritage Site"), AnnotationVerdict.Contradicted, "The listed valley ends at Koblenz, not Bonn.", Heritage),
            Annotation.EntityOn(AnnotationAnchor.Quote("Cologne Cathedral"), "Building"),
            Annotation.VerdictOn(AnnotationAnchor.Quote("carries more freight than any other waterway in Europe"), AnnotationVerdict.Supported, null, Freight),
            Annotation.Citation(AnnotationAnchor.Quote("carries more freight than any other waterway in Europe"), Freight),
            Annotation.VerdictOn(AnnotationAnchor.Quote("a frontier of the Roman Empire for centuries"), AnnotationVerdict.NotSupported, "No source covers this."),
        };

        public HTMLElement Render() => _content.Render();
    }
}
