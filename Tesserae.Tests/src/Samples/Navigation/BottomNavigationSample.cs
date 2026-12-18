using System;
using Tesserae;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Navigation, Order = 38, Icon = UIcons.MobileButton, Description = "A phone app's bottom tab bar, with badges")]
    public class BottomNavigationSample : IComponent, ISample
    {
        private readonly IComponent _content;

        public BottomNavigationSample()
        {
            var selected = new State<string>("board");
            var inbox    = new State<int>(3);
            var reviews  = new State<int>(12);

            var title = TextBlock(() => Capitalize(selected.Value)).Large().SemiBold();
            var body  = TextBlock("Pick a tab. The bar and this page share one observable: the selection, and the badges, change in place.").Wrap().Secondary();

            var nav = BottomNavigation(
                    BottomNavigationItem("board",   UIcons.TableColumns, "Board"),
                    BottomNavigationItem("inbox",   UIcons.Inbox,        "Inbox").Badge(inbox).BadgeWarning(),
                    BottomNavigationItem("runs",    UIcons.PlayCircle,   "Runs").Dot(),
                    BottomNavigationItem("reviews", UIcons.ShieldCheck,  "Review").Badge(reviews),
                    BottomNavigationItem("more",    UIcons.MenuDots,     "More"))
               .AriaLabel("Main")
               .FixedToContainer()
               .Bind(selected);

            // A phone-sized frame: the bar is pinned to the frame's bottom, and the page leaves room for it
            var phone = VStack().WS().MaxWidth(360.px()).H(560.px()).Relative().Style(s =>
            {
                s.border       = "1px solid " + Theme.Default.Border;
                s.borderRadius = "16px";
                s.overflow     = "hidden";
            }).Children(
                VStack().WS().Grow().Padding(16.px()).PB(88.px()).Children(title.PB(8), body),
                nav);

            var controls = HStack().Wrap().AlignItemsCenter().Children(
                Button("New in Inbox").SetIcon(UIcons.Plus).OnClick(() => inbox.Value = inbox.Value + 1).MR(8),
                Button("Clear Inbox").OnClick(() => inbox.Value = 0).MR(8),
                Button("150 reviews").OnClick(() => reviews.Value = 150).MR(8),
                Button("Open Settings").Tooltip("A page with no tab of its own: the router selects More").OnClick(() => selected.Value = "more").MR(8),
                Toggle("Icons only").OnChange((t, _) => nav.HideLabels(t.IsChecked)));

            var links = BottomNavigation(
                    BottomNavigationItem("home",    UIcons.Home,   "Home",    "#/home"),
                    BottomNavigationItem("search",  UIcons.Search, "Search",  "#/search"),
                    BottomNavigationItem("profile", UIcons.User,   "Profile", "#/profile").Badge(1))
               .AriaLabel("Account")
               .Select("search");

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(BottomNavigationSample), UIcons.MobileButton, "A phone app's bottom tab bar")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("BottomNavigation is the row of three to five destinations at the foot of a phone app. Each item is an icon over a short label, a link when it has an href and a button otherwise, and can carry a count or a dot. One item is selected (aria-current); the arrow keys move between items; the bar pads itself by the safe area at the bottom of the screen.").Wrap())).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Keep it to five items or fewer, with one-word labels; put the rest behind a More item and select More for every page it leads to. Select from the router (Select or a bound observable), not only on click, so the bar follows the back button. Fixed to the viewport, the bar covers the end of the page: give the page room for it.").Wrap())).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("In a phone frame"),
                        controls.PB(16),
                        phone,
                        SampleSubTitle("Links"),
                        TextBlock("Items with an href are links: the browser navigates, and opens them in a new tab when asked to.").Small().Secondary().PB(8),
                        links.WS().MaxWidth(360.px())
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(SidenavSample), typeof(SidebarPageSample), typeof(PivotSample), typeof(SegmentedPivotSample));
        }

        private static string Capitalize(string id) => string.IsNullOrEmpty(id) ? "" : id.Substring(0, 1).ToUpper() + id.Substring(1);

        public HTMLElement Render() => _content.Render();
    }
}
