using System;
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
                    Card(VStack().WS().Children(
                        BuildInPlaceExample()
                    )).SetTitle("Updating in place")))
               .SeeAlso(typeof(DeferWithProgressSample), typeof(DeltaComponentSample), typeof(BindingSample), typeof(SkeletonSample), typeof(SpinnerSample));
            SetChildren(stack, 5);
        }

        //Both panels follow the same observable and take the same time to load. Scroll either list and add a
        //row: the plain one shows its loading message, drops back to the top and mounts a new list; the one in
        //place keeps its list, its scroll position and the text typed in its filter, and only gains the new row.
        private static IComponent BuildInPlaceExample()
        {
            var rows = new SettableObservable<int>(12);

            return VStack().WS().Children(
                HStack().WS().AlignItemsCenter().Children(
                    Button("Add row").Primary().Id("defer-in-place-add").OnClick(() => rows.Value++),
                    TextBlock(rows, n => $"{n} rows").Secondary().ML(12)),
                HStack().WS().MT(16).Children(
                    VStack().W(50.percent()).PR(8).Children(
                        TextBlock("Defer").SemiBold().MB(8),
                        Defer(rows, async n => await RowsAsync(n, "defer-plain-list"), loadMessage: Skeleton().H(240)).Id("defer-plain").H(280).WS()),
                    VStack().W(50.percent()).PL(8).Children(
                        TextBlock("Defer(...).InPlace()").SemiBold().MB(8),
                        Defer(rows, async n => await RowsAsync(n, "defer-in-place-list"), loadMessage: Skeleton().H(240)).InPlace(animated: true).Id("defer-in-place").H(280).WS())));
        }

        private static async Task<IComponent> RowsAsync(int count, string id)
        {
            await Task.Delay(1_200);

            var list = VStack().WS().H(240).ScrollY().Id(id);

            for (int i = 1; i <= count; i++)
            {
                list.Add(HStack().WS().AlignItemsCenter().PT(6).PB(6).Children(
                    Icon(UIcons.Document).MR(8),
                    TextBlock($"Row {i}")));
            }

            return VStack().WS().Children(TextBox().SetPlaceholder("Type here, then add a row").WS().MB(8), list);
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

        public HTMLElement Render()
        {
            return content.Render();
        }
    }
}