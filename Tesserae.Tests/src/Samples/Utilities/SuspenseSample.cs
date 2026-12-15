using System;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Utilities, Order = 15, Icon = UIcons.HourglassStart, Description = "Load content, keep it on screen while it reloads")]
    public class SuspenseSample : IComponent, ISample
    {
        private static readonly string[] Cities =
        {
            "Amsterdam", "Athens", "Barcelona", "Berlin", "Bern", "Bratislava", "Brussels", "Bucharest", "Budapest",
            "Copenhagen", "Dublin", "Edinburgh", "Florence", "Geneva", "Hamburg", "Helsinki", "Krakow", "Lisbon",
            "Ljubljana", "London", "Luxembourg", "Lyon", "Madrid", "Milan", "Munich", "Naples", "Oslo", "Paris",
            "Porto", "Prague", "Reykjavik", "Riga", "Rome", "Seville", "Sofia", "Stockholm", "Tallinn", "Valencia",
            "Vienna", "Vilnius", "Warsaw", "Zagreb", "Zurich"
        };

        private readonly IComponent content;

        public SuspenseSample()
        {
            content = SectionStack().Secondary()
               .SampleTitle(typeof(SuspenseSample), UIcons.HourglassStart, "Load content, keep it on screen while it reloads")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Suspense shows a fallback until its content is loaded. When a source changes, the content stays on screen and usable while the next one loads, then the new content replaces it in one step, with the scroll position and the focused field carried over. The sources are passed explicitly: nothing is tracked for you."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(Filtered()).SetTitle("Reload when a source changes")))
               .FlatSection(Stack().Children(
                    Card(Nested()).SetTitle("Nested loads arrive together")))
               .FlatSection(Stack().Children(
                    Card(Failing()).SetTitle("Errors and retry")))
               .SeeAlso(typeof(DeferSample), typeof(SkeletonSample), typeof(SpinnerSample));
        }

        private static IComponent Filtered()
        {
            var filter = new SettableObservable<string>("");
            var note   = new SettableObservable<string>("");

            var suspense = Suspense(filter, async (text, cancellationToken) =>
            {
                await Task.Delay(1200);

                var matches = Cities.Where(c => c.IndexOf(text ?? "", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();

                return VStack().WS().Children(
                    TextBox().Bind(note).SetPlaceholder("Note").Class("tss-suspense-sample-note"),
                    VStack().WS().H(160).MT(8).ScrollY().Class("tss-suspense-sample-list").Children(
                        matches.Length == 0
                            ? new IComponent[] { TextBlock("No match").Secondary() }
                            : matches.Select(c => (IComponent)TextBlock(c).PT(4).PB(4)).ToArray()));
            }).Fallback(Skeleton().H(200).WS());

            var pending = TextBlock(suspense.IsPending, p => p ? "Updating" : "").Secondary().Small().Class("tss-suspense-sample-pending");

            return VStack().WS().Children(
                HStack().WS().AlignItemsCenter().Children(
                    TextBox().Bind(filter).SetPlaceholder("Filter").Class("tss-suspense-sample-filter").Grow(),
                    Button("Reload").Class("tss-suspense-sample-reload").OnClick(() => suspense.Refresh()).ML(8),
                    pending.ML(8)),
                suspense.WS().MT(8));
        }

        private static IComponent Nested()
        {
            var round = new SettableObservable<int>(1);

            var suspense = Suspense(round, async (n, cancellationToken) =>
            {
                await Task.Delay(300);

                return VStack().WS().Class("tss-suspense-sample-nested").Children(
                    TextBlock($"Round {n}").SemiBold(),
                    Suspense(async ct =>
                    {
                        await Task.Delay(900);
                        return TextBlock($"Inner content of round {n}");
                    }).Fallback(Skeleton().H(20).W(200)));
            }).Fallback(Skeleton().H(48).WS());

            return VStack().WS().Children(
                Button("Next round").Class("tss-suspense-sample-next").OnClick(() => round.Value++),
                suspense.WS().MT(8));
        }

        private static IComponent Failing()
        {
            var attempts = 0;

            return Suspense(async ct =>
            {
                await Task.Delay(300);

                attempts++;

                if (attempts == 1) throw new InvalidOperationException("The first attempt fails");

                return TextBlock($"Loaded on attempt {attempts}");
            }).ErrorFallback((error, reset) => HStack().AlignItemsCenter().Class("tss-suspense-sample-error").Children(
                    TextBlock(error.Message).Danger(),
                    Button("Try again").ML(8).OnClick(reset)));
        }

        public HTMLElement Render() => content.Render();
    }
}
