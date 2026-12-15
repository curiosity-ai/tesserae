using System;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Utilities, Order = 20, Icon = UIcons.Hourglass, Description = "Render a component once its data arrives")]
    public class DeferSample : IComponent, ISample
    {
        private readonly IComponent content;

        public DeferSample()
        {
            var stack       = SectionStack().Secondary();
            var countSlider = Slider(5, 0, 10, 1);

            content = SectionStack().Secondary()
               .SampleTitle(typeof(DeferSample), UIcons.Clock, "A utility to defer execution")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Defer is a powerful utility for handling asynchronous UI rendering. It allows you to wrap a component that depends on an async task (like a network request). While the task is in progress, a loading message or a skeleton loader can be shown. Once the task completes, the actual component is seamlessly rendered in its place."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use Defer for any component that requires remote data or slow computations. Provide a 'loadMessage'—ideally a skeleton loader—that mimics the final layout to reduce visual flickering. Leverage the lazy-loading nature of Defer, as the async task is only triggered when the component is first rendered. Combine Defer with observables to create highly reactive and responsive interfaces."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    Stack().Children(
                        HStack().Children(
                            Stack().Children(
                                Label("Number of items:").SetContent(countSlider.OnInput((s, e) => SetChildren(stack, s.Value)))
                            ))),
                    stack.HeightAuto()
                )).SetTitle("Usage")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Without a loadMessage, Defer shows the toolkit's spinner labelled \"Loading...\" once a second has passed, so a quick load shows nothing at all.").MB(8),
                        Defer(async () =>
                        {
                            await Task.Delay(4_000);
                            return TextBlock("Loaded after four seconds");
                        }).H(48).WS()
                    )).SetTitle("Default loading message")))
               .FlatSection(Stack().Children(
                    Card(KeepsItsPlace()).SetTitle("A refresh keeps the scroll position")))
               .FlatSection(Stack().Children(
                    Card(FailingDefer()).SetTitle("When loading fails")))
               .SeeAlso(typeof(DeferWithProgressSample), typeof(BindingSample), typeof(SkeletonSample), typeof(SpinnerSample));
            SetChildren(stack, 5);
        }

        private void SetChildren(SectionStack stack, int count)
        {
            stack.Clear();

            for (int i = 0; i < count; i++)
            {
                var delay = (i + 1) * 1_000;

                stack.FlatSection(Stack().Children(
                    TextBlock($"Section {i} - delayed {i + 1} seconds").MediumPlus().SemiBold(),
                    Defer(async () =>
                        {
                            await Task.Delay(delay);

                            return HStack().WS().HS().Children(Image("./assets/img/curiosity-logo.svg").W(40).H(40), VStack().W(50).Grow().PL(8).Children(
                                TextBlock("Wrap (Default)").SmallPlus(),
                                TextBlock("Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat. Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur. Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.").Width(50.percent()).PT(4),
                                TextBlock("No Wrap").SmallPlus().PT(4),
                                Button("Click Me").Primary(),
                                Label("Icon:").Inline().SetContent(Icon(UIcons.HelicopterSide, weight: UIconsWeight.Bold, size: TextSize.Large)),
                                TextBlock("Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat. Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur. Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.").NoWrap().Width(50.percent()).PT(4)
                            ));
                        }, loadMessage:
                        HStack().WS().HS().Children(Image("").W(40).H(40), VStack().W(50).Grow().PL(8).Children(
                            TextBlock("Wrap (Default)").SmallPlus(),
                            TextBlock("Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat. Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur. Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.").Width(50.percent()).PT(4),
                            TextBlock("No Wrap").SmallPlus().PT(4),
                            Button("Click Me").Primary(),
                            Label("Icon:").Inline().SetContent(Icon(UIcons.HelicopterSide, weight: UIconsWeight.Bold, size: TextSize.Large)),
                            TextBlock("Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat. Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur. Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.").NoWrap().Width(50.percent()).PT(4)
                        )).Skeleton()
                    )));
            }
        }

        // Two lists on one source. Each refresh builds new rows; the first list stays where it was scrolled to.
        private static IComponent KeepsItsPlace()
        {
            var run  = new SettableObservable<int>(1);
            var wait = 50;

            Func<IDefer> list = () => Defer(run, async r =>
            {
                await Task.Delay(wait);

                return (IComponent)VStack().WS().H(140).ScrollY().Children(
                    Enumerable.Range(1, 40).Select(i => (IComponent)TextBlock($"Run {r}, row {i}")).ToArray());
            });

            //Most rows come from a Defer inside the content, which loads after the content is in.
            Func<IDefer> nested = () => Defer(run, async r =>
            {
                await Task.Delay(wait);

                return (IComponent)VStack().WS().H(140).ScrollY().Children(
                    TextBlock($"Run {r}, row 1"),
                    Defer(async () =>
                    {
                        await Task.Delay(400);

                        return (IComponent)VStack().Children(
                            Enumerable.Range(2, 39).Select(i => (IComponent)TextBlock($"Run {r}, row {i}")).ToArray());
                    }));
            });

            return VStack().WS().Children(
                HStack().Children(
                    Button("Refresh").Id("tss-defer-sample-refresh-fast").OnClick(() => { wait = 50; run.Value++; }),
                    Button("Refresh slowly").Id("tss-defer-sample-refresh-slow").Tooltip("Long enough for the loading message to show").OnClick(() => { wait = 1500; run.Value++; })),
                HStack().WS().Children(
                    VStack().W(10).Grow().Children(
                        Label("Default"),
                        list().Id("tss-defer-sample-kept")),
                    VStack().W(10).Grow().Children(
                        Label("With a Defer inside"),
                        nested().Id("tss-defer-sample-nested")),
                    VStack().W(10).Grow().Children(
                        Label(".ResetStateOnRefresh()"),
                        list().ResetStateOnRefresh().Id("tss-defer-sample-reset"))));
        }

        // The generator fails on demand, so the page loads clean and the failure is one click away.
        private static IComponent FailingDefer()
        {
            var fail = new SettableObservable<bool>(false);

            var defer = Defer(fail, async shouldFail =>
            {
                await Task.Delay(300);

                if (shouldFail) throw new InvalidOperationException("The server did not answer.");

                return (IComponent)TextBlock("Loaded.");
            });

            return FailureDemo("tss-defer-sample", defer, fail);
        }

        /// <summary>
        /// The controls around a Defer that can be told to fail: Fail and Load set what its next run does, and
        /// Refresh waits for <see cref="IDefer.RefreshAsync"/> and says when it came back.
        /// </summary>
        internal static IComponent FailureDemo(string id, IDefer defer, SettableObservable<bool> fail)
        {
            var status = TextBlock().Secondary().Id(id + "-status");

            return VStack().WS().Children(
                HStack().Children(
                    Button("Fail").Id(id + "-fail").OnClick(() => fail.Value = true),
                    Button("Load").Id(id + "-load").OnClick(() => fail.Value = false),
                    Button("Refresh").Id(id + "-refresh").OnClick(() =>
                    {
                        status.Text = "Refreshing";

                        defer.RefreshAsync().ContinueWith(_ => status.Text = "Refreshed").FireAndForget();
                    })),
                defer.Id(id + "-failing"),
                status);
        }

        public HTMLElement Render()
        {
            return content.Render();
        }
    }
}