using System;
using System.Collections.Generic;
using System.Linq;
using Tesserae;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Lists, Order = 72, Icon = UIcons.FolderOpen, Description = "A repository folder: files with their last commit")]
    public class FileExplorerListSample : IComponent, ISample
    {
        private static readonly string[] Messages =
        {
            "Fix the retry loop when the token expires",
            "Add a guard for empty payloads",
            "Bump the SDK to 11.0.100",
            "Move the cluster settings into one file",
            "Speed up the shard rebalance by batching moves",
            "Rename Refund to RefundRequest\n\nThe old name clashed with the generated client.",
            "Document the sandbox network tiers",
            "Drop the unused legacy importer",
            "Handle a 404 from the mirror as an empty repository",
            "Split the run console into its own view"
        };

        private readonly IComponent              _content;
        private readonly SampleRandom            _random = new SampleRandom(4207);
        private readonly Dictionary<string, FileExplorerEntry[]> _folders = new Dictionary<string, FileExplorerEntry[]>();

        public FileExplorerListSample()
        {
            _folders[""] = new[]
            {
                Folder(".github"), Folder("docs"), Folder("src"), Folder("tests"),
                FileExplorerEntry("vendor/rocksdb").Submodule("9f4c2a17d0e5b6a8c3f1").WithCommit("Pin RocksDB to 9.7", SampleDate.Now.AddDays(-41)),
                File(".editorconfig", 812), File(".gitignore", 1_204), File("CLAUDE.md", 9_876), File("LICENSE", 1_071),
                File("README.md", 4_312), File("global.json", 112),
                FileExplorerEntry("latest").Symlink("docs/changelog.md").WithCommit("Point latest at the changelog", SampleDate.Now.AddDays(-3))
            };
            _folders["src"]        = new[] { Folder("Api"), Folder("Cluster"), Folder("Git"), File("Program.cs", 2_340), File("Startup.cs", 7_120), File("appsettings.json", 640) };
            _folders["src/Api"]    = new[] { File("ReposController.cs", 14_220), File("RunsController.cs", 9_800), File("Health.cs", 310) };
            _folders["src/Cluster"] = new[] { File("Raft.cs", 31_050), File("ShardMap.cs", 8_400), File("Replica.cs", 12_901) };
            _folders["src/Git"]    = new[] { File("Pack10.cs", 600), File("Pack2.cs", 600), File("Pack1.cs", 600), File("Protocol.cs", 22_400) };
            _folders["docs"]       = new[] { File("api.md", 18_330), File("architecture.md", 25_020), File("changelog.md", 3_210) };
            _folders["tests"]      = new[] { File("GitProtocolTests.cs", 11_400), File("ShardTests.cs", 6_020) };
            _folders[".github"]    = new[] { Folder("workflows"), File("CODEOWNERS", 120) };
            _folders[".github/workflows"] = new[] { File("build.yml", 1_420) };

            // A repository page: the path as a breadcrumb in the header, folders that open in place, ".." below the root
            var path     = new State<string>("");
            var opened   = new State<string>("Open a file");
            var location = Breadcrumb().SetChevron(UIcons.AngleSmallRight);
            var repo     = new FileExplorerList().Now(SampleDate.Now).Header(HStack().WS().AlignItemsCenter().Children(Icon(UIcons.Book).PR(8), location));

            repo.Bind(() => path.Value, (r, folder) =>
            {
                r.Entries(_folders.TryGetValue(folder, out var entries) ? entries : Array.Empty<FileExplorerEntry>());

                if (folder == "") r.NoParentFolder();
                else r.ParentFolder(() => path.Value = folder.Contains("/") ? folder.Substring(0, folder.LastIndexOf('/')) : "");
            });

            location.Bind(() => path.Value, (l, folder) =>
            {
                l.Clear();
                l.Add(Crumb("stage").OnClick((_, __) => path.Value = ""));
                var parts = folder == "" ? new string[0] : folder.Split('/');

                for (var i = 0; i < parts.Length; i++)
                {
                    var target = string.Join("/", parts.Take(i + 1));
                    l.Add(i == parts.Length - 1 ? Crumb(parts[i]) : Crumb(parts[i]).OnClick((_, __) => path.Value = target));
                }
            });

            repo.OnOpen(e =>
            {
                var folder = path.Value;
                if (e.IsFolder) path.Value = folder == "" ? e.Name : folder + "/" + e.Name;
                else opened.Value = "Opened " + (folder == "" ? "" : folder + "/") + e.Name;
            });

            // Thousands of entries: rows are drawn a page at a time as they scroll into view
            var big = new FileExplorerList().Now(SampleDate.Now).ShowSize().Header(TextBlock("5,000 generated files").SemiBold());
            var many = new List<FileExplorerEntry>();
            for (var i = 0; i < 40; i++) many.Add(Folder("module-" + i));
            for (var i = 0; i < 4960; i++) many.Add(File("snapshot-" + i + ".json", _random.Next(200, 2_000_000)));
            big.Entries(many);

            // The listing first, the last commits after: placeholders, then rows that fill in place
            var lazy = new FileExplorerList().Now(SampleDate.Now).Loading(5);
            var lazyEntries = new[] { FileExplorerEntry("bin", true), FileExplorerEntry("lib", true), FileExplorerEntry("Makefile"), FileExplorerEntry("main.go"), FileExplorerEntry("go.mod") };

            var load = Button("List the folder").SetIcon(UIcons.FolderOpen).OnClick(() => lazy.Entries(lazyEntries)).MR(8);
            var fill = Button("Fill the last commits").SetIcon(UIcons.CodeCommit).OnClick(() =>
            {
                foreach (var e in lazyEntries)
                {
                    e.WithCommit(_random.Pick(Messages), SampleDate.Now.AddMinutes(-_random.Next(5, 60 * 24 * 20)));
                    lazy.Update(e);
                }
            }).MR(8);
            var reset = Button("Reset").OnClick(() =>
            {
                foreach (var e in lazyEntries) e.WithCommit(null, null);
                lazy.Loading(5);
            });

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(FileExplorerListSample), UIcons.FolderOpen, "A repository folder: files with their last commit")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("FileExplorerList draws one folder of a repository the way a code host does: a row per folder and file with its icon, its name, the message of the last commit that changed it and how long ago that was. Folders and submodules come first, names in natural order. Rows open on click or Enter, or are links when given an Href; the arrow keys, Home and End move between rows and typing a name jumps to it. A Header slot above the rows holds the path or the latest commit.").Wrap())).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Give rows an Href when they lead to a page, so they open in a new tab when asked to. Send the listing as soon as you have it and fill the last commits in afterwards with Update: the rows change in place. Draw the README below the list yourself. The list hides the commit message when it is narrower than 560px, so it fits a phone or a side pane.").Wrap())).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("A repository"),
                        TextBlock(() => opened.Value).Small().Secondary().PB(8),
                        repo,
                        SampleSubTitle("Listing first, last commits after"),
                        HStack().Wrap().AlignItemsCenter().PB(8).Children(load, fill, reset),
                        lazy,
                        SampleSubTitle("Thousands of entries, with sizes"),
                        VStack().WS().H(360.px()).ScrollY().Children(big)
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(CommitListSample), typeof(TreeSample), typeof(DetailsListSample), typeof(BreadcrumbSample));
        }

        private FileExplorerEntry Folder(string name) => FileExplorerEntry(name, true).WithCommit(_random.Pick(Messages), SampleDate.Now.AddMinutes(-_random.Next(30, 60 * 24 * 400)));

        private FileExplorerEntry File(string name, long size) => FileExplorerEntry(name).WithSize(size).WithCommit(_random.Pick(Messages), SampleDate.Now.AddMinutes(-_random.Next(30, 60 * 24 * 400)));

        public HTMLElement Render() => _content.Render();
    }
}
