using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Tesserae;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Lists, Order = 74, Icon = UIcons.CodeCommit, Description = "A repository's history, commits grouped by day")]
    public class CommitListSample : IComponent, ISample
    {
        private static readonly string[] Titles =
        {
            "Fix the retry loop when the token expires",
            "Add a guard for empty payloads",
            "Bump the SDK to 11.0.100",
            "Move the cluster settings into one file",
            "Speed up the shard rebalance by batching moves across every replica of the repository that is being moved",
            "Rename Refund to RefundRequest",
            "Document the sandbox network tiers",
            "Drop the unused legacy importer",
            "Handle a 404 from the mirror as an empty repository",
            "Split the run console into its own view",
            "Merge pull request #412 from ana/fix-flaky-push-test"
        };

        private static readonly string[] Bodies =
        {
            "The old name clashed with the generated client.\n\nCo-authored-by: Marco Ricci <marco@example.com>",
            "A token that expired between the read and the write made the loop spin until the request timed out.\nRead the expiry once and refresh before the write instead.",
            "Nothing else changed."
        };

        private static readonly string[] Authors = { "Ana Lima", "Marco Ricci", "Wei Chen", "Priya Nair", "stage-agent" };

        private readonly IComponent   _content;
        private readonly SampleRandom _random = new SampleRandom(1210);
        private          DateTime     _cursor = SampleDate.Now;
        private          bool         _first  = true;

        public CommitListSample()
        {
            var opened = new State<string>("Open a commit");

            var history = new CommitList()
               .Now(SampleDate.Now)
               .OnOpen(c => opened.Value = "Opened " + c.ShortSha + ": " + c.Title)
               .OnBrowse(c => opened.Value = "Browsing the files at " + c.ShortSha)
               .Header(HStack().AlignItemsCenter().Children(
                    Button("main").SetIcon(UIcons.CodeBranch).MR(8),
                    TextBlock("History of src/Cluster").Secondary()));

            history.Add(Page(14));

            var pages = 0;

            history.LoadMore(async () =>
            {
                await Task.Delay(400);
                pages++;
                return pages > 2 ? new CommitListEntry[0] : Page(10);
            });

            var narrow = new CommitList().Now(SampleDate.Now).Href(c => "#/commit/" + c.Sha);
            narrow.Add(Page(4));

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(CommitListSample), UIcons.CodeCommit, "A repository's history, commits grouped by day")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("CommitList draws a repository's history as a code host does: commits grouped under the day they were made, each with its title, its author, how long ago, the short id with a copy button and, when you have them, a Verified badge, the result of its checks, the branches and tags that point at it, and a button to browse the files at that commit. The rest of a message opens under its title.").Wrap())).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Add commits newest first, a page at a time: Add appends and a page that continues the last day joins its group. Hand LoadMore the call that reads the next page; pass onScroll to load as the end of the list comes into view. Set Href so a commit opens in a new tab when asked to. Under 600px the id and the actions wrap under the title.").Wrap())).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("History, paged"),
                        TextBlock(opened).Small().Secondary().PB(8),
                        history,
                        SampleSubTitle("In a narrow pane, with links"),
                        VStack().MaxWidth(360.px()).WS().Children(narrow)
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(FileExplorerListSample), typeof(TimelineSample), typeof(ConversationSample), typeof(InfiniteScrollingListSample));
        }

        private CommitListEntry[] Page(int count)
        {
            var page = new List<CommitListEntry>();

            for (var i = 0; i < count; i++)
            {
                _cursor = _cursor.AddMinutes(-_random.Next(20, 60 * 30));

                var title   = _random.Pick(Titles);
                var message = _random.Next(4) == 0 ? title + "\n\n" + _random.Pick(Bodies) : title;
                var author  = _random.Pick(Authors);
                var sha     = Sha();

                var commit = CommitListEntry(sha, message, author, _cursor).Verified(_random.Next(3) != 0);

                var checks = _random.Next(6);
                if (checks == 0) commit.WithChecks(CommitCheckState.Failure, "1 of 4 checks failed");
                else if (checks == 1 && page.Count == 0) commit.WithChecks(CommitCheckState.Pending, "2 of 4 checks are running");
                else if (checks < 5) commit.WithChecks(CommitCheckState.Success, "4 of 4 checks passed");

                if (_first) commit.WithRefs("main");
                _first = false;
                if (_random.Next(12) == 0) commit.WithRefs("v2." + _random.Next(10) + ".0");

                page.Add(commit);
            }

            return page.ToArray();
        }

        private string Sha()
        {
            const string hex = "0123456789abcdef";
            var chars = new char[40];
            for (var i = 0; i < chars.Length; i++) chars[i] = hex[_random.Next(16)];
            return new string(chars);
        }

        public HTMLElement Render() => _content.Render();
    }
}
