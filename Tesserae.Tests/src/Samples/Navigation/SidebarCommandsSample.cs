using Tesserae;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    /// <summary>
    /// The workspace rail an app builds on top of the sidebar: a logo, the workspace's name, and the
    /// rail's own controls as commands beside it. It is here because that row is where the two rules
    /// about commands meet - a row that draws them at all times lays its label out beside them, and a
    /// row that draws them on hover fades the label out under them instead - and a long workspace name
    /// is what proves both.
    /// </summary>
    [SampleDetails(Group = SampleGroup.Navigation, Order = 35, Icon = UIcons.SidebarFlip)]
    public class SidebarCommandsSample : IComponent, ISample
    {
        private const string LOGO       = "/assets/img/curiosity-logo.svg";
        private const string SHORT_NAME = "Curiosity";
        private const string NAME       = "Technical Support";
        private const string LONG_NAME  = "Technical Support Workspace EMEA";

        /// <summary>What a product's own stylesheet does to move the commands in from the edge of the row.</summary>
        private const string INSET_SKIN = "tss-sample-commands-inset";

        /// <summary>And what it does to give the label a longer fade under them.</summary>
        private const string LONG_FADE_SKIN = "tss-sample-commands-long-fade";

        private readonly IComponent _content;

        public SidebarCommandsSample()
        {
            var name         = new State<string>(NAME);
            var commandCount = new State<int>(2);

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(SidebarCommandsSample), UIcons.SidebarFlip, "Commands on a sidebar row, and the label beside them")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("A SidebarCommand is drawn over its row rather than in it, and only while the pointer is on that row - so a row costs its label nothing at rest. .CommandsAlwaysVisible() makes the commands part of the rail's chrome instead: they are drawn at all times."),
                        TextBlock("Which of the two it is decides what happens to a name too long to fit beside them. A permanent strip is laid out around: the row gives up exactly the room its own commands take - it writes how wide its strip is and the stylesheet reads it back, so the room is right for one command and for three - and the label truncates before them. A strip that comes and goes under the pointer is not, because taking that room away as it appears would re-flow and cut short the name of every row the pointer crosses. The label keeps the full width of the rail and fades out into the row where the commands begin instead, in the row's own colour, so the name reads as far as it is worth reading and the icons sit on clean background."),
                        TextBlock("A skin sets --tss-sidebar-commands-inset on the row to move the strip in from the edge, and both the reservation and the fade follow it; --tss-sidebar-label-fade is how long the fade itself is."))).SetTitle("Overview"),

                    Card(VStack().WS().Children(
                        TextBlock("The same long name in four rails: commands on hover and commands always drawn, each with the default inset and with a skin that moves the strip 12px in from the edge. The bottom two show the room a permanent strip is given - the name stops before it, and by however far the strip is inset. Hover the top two: nothing moves, and the name fades out where the commands appear.").Secondary(),
                        HStack().WS().PT(8).Children(
                            Rail("On hover",                  Brand("hover", LONG_NAME, 2)),
                            Rail("On hover, inset 12px",      Brand("hover-inset", LONG_NAME, 2).Class(INSET_SKIN))),
                        HStack().WS().PT(12).Children(
                            Rail("Always visible",             Brand("always", LONG_NAME, 2).CommandsAlwaysVisible()),
                            Rail("Always visible, inset 12px", Brand("always-inset", LONG_NAME, 2).CommandsAlwaysVisible().Class(INSET_SKIN))))).SetTitle("A label beside its commands"),

                    Card(VStack().WS().Children(
                        TextBlock("How long the fade is, is the row's to choose: hover both rails. The default spends 28px on it, about the width of one command; the one beside it spends 64px, which reads as softer and costs a word.").Secondary(),
                        HStack().WS().PT(8).Children(
                            Rail("The default fade, 28px", Brand("fade", LONG_NAME, 2)),
                            Rail("A longer fade, 64px",    Brand("fade-long", LONG_NAME, 2).Class(LONG_FADE_SKIN))))).SetTitle("Where the label gives way"),

                    Card(VStack().WS().Children(
                        TextBlock("The rail a workspace app puts together: the brand carries the chat search and the way out, and the history sits under it. Change the name and the number of commands to watch the room the row keeps for them.").Secondary(),
                        HStack().WS().PT(8).Children(
                            ChoiceGroup("Workspace name").Choices(
                                Choice(SHORT_NAME).OnSelected(_ => name.Value = SHORT_NAME),
                                Choice(NAME).Selected().OnSelected(_ => name.Value = NAME),
                                Choice(LONG_NAME).OnSelected(_ => name.Value = LONG_NAME)),
                            ChoiceGroup("Commands").PL(32).Choices(
                                Choice("One").OnSelected(_ => commandCount.Value              = 1),
                                Choice("Two").Selected().OnSelected(_ => commandCount.Value   = 2),
                                Choice("Three").OnSelected(_ => commandCount.Value            = 3))),
                        Switch(() => commandCount.Value, count => WorkspaceRail(name, count)).PT(8))).SetTitle("The workspace rail")))
               .SeeAlso(typeof(SidebarSample), typeof(SidebarShiftSample), typeof(SidebarSeparatorSample), typeof(NavbarSample));
        }

        /// <summary>One rail with nothing in it but the brand row, so the row is the only thing to read.</summary>
        private static IComponent Rail(string title, SidebarButton brand) => VStack().PR(16).Children(
            TextBlock(title).XSmall().Secondary().PB(4),
            Sidebar().AddHeader(brand).H(96.px()));

        private static SidebarButton Brand(string id, string workspaceName, int commandCount) =>
            new SidebarButton($"brand-{id}", new ImageIcon(LOGO), workspaceName, CommandsFor(commandCount));

        /// <summary>
        /// A fresh set every time: a command renders in one place, so two rails cannot share one.
        /// </summary>
        private static SidebarCommand[] CommandsFor(int count)
        {
            var search = new SidebarCommand(UIcons.Search).Tooltip("Search your chats").OnClick(() => Toast().Information("Search your chats"));
            var leave  = new SidebarCommand(UIcons.AngleLeft).Tooltip("Leave the assistant").OnClick(() => Toast().Information("Leave the assistant"));
            var more   = new SidebarCommand(UIcons.MenuDots).Tooltip("More").OnClick(() => Toast().Information("More"));

            if (count <= 1) return new[] { search };
            if (count == 2) return new[] { search, leave };
            return new[] { search, leave, more };
        }

        /// <summary>
        /// Built again only when the number of commands changes (a button's commands are fixed when it is made);
        /// the name is bound, so a new name rewrites the label in place.
        /// </summary>
        private static IComponent WorkspaceRail(IReadable<string> workspaceName, int commandCount)
        {
            var rail  = Sidebar();
            var brand = Brand("workspace", workspaceName.Peek(), commandCount).CommandsAlwaysVisible();

            rail.AddHeader(brand);

            rail.AddHeader(new SidebarButton("new-chat", UIcons.Edit, "New chat")
               .Primary()
               .Rounded()
               .OnClick(() => Toast().Success("New chat")));

            rail.AddContent(new SidebarSeparator("today", "Today"));
            rail.AddContent(new SidebarButton("chat-1", UIcons.Comment, "Phone will not power on"));
            rail.AddContent(new SidebarButton("chat-2", UIcons.Comment, "Battery drains overnight"));

            rail.AddContent(new SidebarSeparator("yesterday", "Yesterday"));
            rail.AddContent(new SidebarButton("chat-3", UIcons.Comment, "Screen flickers after update"));

            return rail.H(320.px()).Bind(workspaceName, (_, n) => brand.SetText(n));
        }

        public HTMLElement Render() => _content.Render();
    }
}
