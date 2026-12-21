using System;
using System.Collections.Generic;
using System.Linq;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Charts, Order = 48, Icon = UIcons.DiagramNested, Description = "A codebase as boxes you open in place, with arrows")]
    public class BoxMapSample : IComponent, ISample
    {
        private readonly IComponent _content;

        // Tidewater, a made-up ferry booking app: the files of each group, and which files each one imports.
        private static readonly (string Group, string[] Files)[] Groups =
        {
            ("web-booking",  new[] { "app/page.tsx", "app/sailings/page.tsx", "app/sailings/[id]/page.tsx", "app/book/page.tsx", "app/book/actions.ts" }),
            ("web-account",  new[] { "app/account/page.tsx", "app/account/trips.tsx", "app/login/page.tsx" }),
            ("crew-board",   new[] { "crew/board.tsx", "crew/manifest.tsx", "crew/checkin.ts" }),
            ("crew-weather", new[] { "crew/weather.tsx" }),
            ("api-routes",   new[] { "server/api/sailings.ts", "server/api/bookings.ts", "server/api/checkin.ts", "server/api/webhook.ts" }),
            ("api-rules",    new[] { "server/rules/capacity.ts", "server/rules/fares.ts", "server/rules/refunds.ts", "server/rules/waitlist.ts" }),
            ("api-pay",      new[] { "server/pay/charge.ts", "server/pay/refund.ts" }),
            ("api-jobs",     new[] { "server/jobs/reminders.ts", "server/jobs/weather-watch.ts", "server/jobs/cleanup.ts" }),
            ("shared",       new[] { "lib/dates.ts", "lib/money.ts", "lib/validate.ts" }),
            ("db-code",      new[] { "db/schema.ts", "db/client.ts" }),
        };

        private static readonly (string From, string To, int Weight)[] Imports =
        {
            ("app/page.tsx", "server/api/sailings.ts", 3), ("app/sailings/page.tsx", "server/api/sailings.ts", 4),
            ("app/sailings/[id]/page.tsx", "server/api/sailings.ts", 3), ("app/book/page.tsx", "app/book/actions.ts", 2),
            ("app/book/actions.ts", "server/api/bookings.ts", 6), ("app/account/trips.tsx", "server/api/bookings.ts", 4),
            ("app/account/page.tsx", "app/account/trips.tsx", 1), ("app/login/page.tsx", "lib/validate.ts", 1),
            ("crew/board.tsx", "crew/manifest.tsx", 2), ("crew/manifest.tsx", "server/api/sailings.ts", 3),
            ("crew/checkin.ts", "server/api/checkin.ts", 5), ("crew/board.tsx", "crew/weather.tsx", 1),
            ("server/api/sailings.ts", "server/rules/capacity.ts", 4), ("server/api/bookings.ts", "server/rules/fares.ts", 5),
            ("server/api/bookings.ts", "server/rules/capacity.ts", 3), ("server/api/bookings.ts", "server/pay/charge.ts", 4),
            ("server/api/bookings.ts", "server/rules/refunds.ts", 2), ("server/rules/refunds.ts", "server/pay/refund.ts", 3),
            ("server/api/checkin.ts", "server/rules/capacity.ts", 1), ("server/rules/capacity.ts", "server/rules/waitlist.ts", 2),
            ("server/api/webhook.ts", "server/pay/charge.ts", 2), ("server/jobs/reminders.ts", "server/api/bookings.ts", 1),
            ("server/jobs/weather-watch.ts", "server/rules/refunds.ts", 2), ("server/rules/fares.ts", "lib/money.ts", 3),
            ("server/pay/charge.ts", "lib/money.ts", 2), ("server/rules/capacity.ts", "lib/dates.ts", 2),
            ("server/jobs/reminders.ts", "lib/dates.ts", 1), ("app/book/actions.ts", "lib/validate.ts", 2),
        };

        // Tables, and the files that read or write them.
        private static readonly (string Table, string[] Columns, string[] UsedBy)[] Tables =
        {
            ("passengers", new[] { "PK id:integer", "email:text", "name:text", "phone:text" },                          new[] { "server/api/bookings.ts", "server/api/checkin.ts" }),
            ("sailings",   new[] { "PK id:integer", "FK vessel_id:integer", "departs:timestamp", "route:text", "status:text" }, new[] { "server/api/sailings.ts", "server/jobs/weather-watch.ts", "server/rules/capacity.ts" }),
            ("bookings",   new[] { "PK id:integer", "FK sailing_id:integer", "FK passenger_id:integer", "seats:integer", "paid:boolean", "checked_in:boolean" }, new[] { "server/api/bookings.ts", "server/api/checkin.ts", "server/rules/capacity.ts", "server/jobs/reminders.ts", "server/jobs/cleanup.ts" }),
            ("vessels",    new[] { "PK id:integer", "name:text", "capacity:integer" },                                   new[] { "server/rules/capacity.ts" }),
            ("payments",   new[] { "PK id:text", "FK booking_id:integer", "amount:integer", "refunded:boolean" },        new[] { "server/pay/charge.ts", "server/pay/refund.ts", "server/api/webhook.ts" }),
        };

        public BoxMapSample()
        {
            var (root, links) = Build();

            var readout = TextBlock("Click a box to see what it connects to; double-click to open it.").Small().Secondary();

            var map = BoxMap(root, links)
               .RememberPositions("tesserae-sample-boxmap")
               .H(620.px())
               .OnSelect(n => readout.Text(n is null ? "Nothing selected" : "Selected " + n.Name + (string.IsNullOrEmpty(n.Summary) ? "" : ": " + n.Summary)))
               .OnOpenLeaf(n => Toast().Information("Open " + n.Name, n.Detail ?? n.Name));

            var menu = new ContextMenu();

            map.OnContextMenu((n, e) =>
            {
                menu.Items(
                    ContextMenuItem(n.Name).Header(),
                    ContextMenuItem("Open everything inside").OnClick((s, ev) => map.Open(Leaves(n).Select(l => l.Parent.Id).Distinct().ToArray())),
                    ContextMenuItem("Select").OnClick((s, ev) => map.Select(n.Id)));
                menu.ShowAt((int)e.clientX, (int)e.clientY, 200);
            });

            var showingChanges = new State<bool>(false, name: "showingChanges");
            var changes        = Button("Last week's changes").SetIcon(UIcons.CodeCommit).Bind(() => showingChanges.Value, (b, on) => b.IsPrimary = on);
            var openChanges    = Button("Open changes").SetIcon(UIcons.FolderOpen).Bind(() => showingChanges.Value, (b, on) => b.Disabled(!on));
            var now            = Button("Now").Bind(() => showingChanges.Value, (b, on) => b.Disabled(!on));

            changes.OnClick(() =>
            {
                map.Changes(LastWeek(), new[]
                {
                    BoxMapLink("f:server/jobs/weather-watch.ts", "f:server/pay/refund.ts"),
                    BoxMapLink("f:crew/weather.tsx", "f:server/jobs/weather-watch.ts"),
                }, new[] { BoxMapLink("f:server/jobs/reminders.ts", "f:lib/dates.ts") });
                showingChanges.Value = true;
            });

            openChanges.OnClick(() => map.OpenChanges());

            now.OnClick(() =>
            {
                map.ClearChanges();
                showingChanges.Value = false;
            });

            map.Footer(HStack().Gap(8.px()).Children(changes, openChanges, now));

            var (bigRoot, bigLinks) = BuildLarge();

            var drawn = new State<string>("", name: "drawn");
            var big   = BoxMap(bigRoot, bigLinks).H(620.px());

            big.Footer(HStack().Gap(8.px()).AlignItemsCenter().Children(
                Button("Open everything").SetIcon(UIcons.FolderOpen).OnClick(() => big.Open(Leaves(bigRoot).Select(l => l.Parent.Id).Distinct().ToArray())),
                Button("Close all").OnClick(() => big.CloseAll()),
                TextBlock(drawn).Small().Secondary()));

            double counter = 0;
            counter = window.setInterval(_ =>
            {
                if (!big.Render().isConnected) { window.clearInterval(counter); return; }
                drawn.Value = big.DrawnBoxes + " of " + bigRoot.Children.Sum(c => Leaves(c).Count() + 1) + "+ boxes have an element";
            }, 500);

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(BoxMapSample), UIcons.DiagramNested, "A codebase as boxes you open in place, with arrows")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("BoxMap draws a system as boxes inside boxes: the app, then the parts a person would name (website, server, database), then meaningful groups, then files. A double-click opens a box in place and lays out what is inside it, and the rest of the map moves aside."),
                        TextBlock("Links are given between leaves (a file importing another) and drawn between the deepest open boxes on each side, added up into one line whose width says how strong it is. Lines leaving an open box meet at a gateway dot on its border, labelled with how the two sides talk. A click selects a box and dims what it does not connect to; drag a box to move it, drag the background to pan, scroll or pinch to zoom.")
                    )).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Group by meaning, not by folder, and keep names to one to three words and summaries to one short line: the map is read, not studied. Mark a utility that everything uses as quiet so it does not tangle the map. Give links a label (HTTPS, SQL) only where it tells something the boxes do not. Give the map a height; it fills it.")
                    )).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Tidewater, a made-up ferry booking app: open the server, then the database; right-click a box for a menu"),
                        map,
                        readout.PT(8)
                    )).SetTitle("Usage")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("A large codebase: 3,600 files in 120 modules, about 20,000 imports. Open everything and zoom: only what is near the viewport gets an element, text goes when it is too small to read, and boxes too small to see are left out"),
                        big
                    )).SetTitle("At scale")))
               .SeeAlso(typeof(TreeMapSample), typeof(DiagramSample), typeof(TreeSample));
        }

        public HTMLElement Render() => _content.Render();

        // A made-up codebase big enough to need lazy rendering: packages of modules of files, importing mostly nearby.
        private static (BoxMapNode Root, List<BoxMapLink> Links) BuildLarge()
        {
            const int PACKAGES = 24, MODULES = 5, FILES = 30;

            var random = new SampleRandom(4242);
            var root   = BoxMapNode("big", "Monorepo");
            var files  = new List<string>();

            for (var p = 0; p < PACKAGES; p++)
            {
                var package = BoxMapNode("p" + p, "package-" + p, FILES * MODULES + " files", BoxMapKind.Container);

                for (var m = 0; m < MODULES; m++)
                {
                    var module = BoxMapNode("p" + p + "m" + m, "module-" + m);

                    for (var f = 0; f < FILES; f++)
                    {
                        var id = "p" + p + "m" + m + "f" + f;
                        module.Add(BoxMapNode(id, "file_" + f + ".cs", null, BoxMapKind.File).WithMeta(random.Next(20, 900) + " lines"));
                        files.Add(id);
                    }

                    package.Add(module);
                }

                root.Add(package);
            }

            var links = new List<BoxMapLink>();

            for (var i = 0; i < files.Count; i++)
            {
                for (var n = 0; n < 6; n++)
                {
                    var roll = random.NextDouble();
                    var j    = roll < 0.6 ? i - i % FILES + random.Next(FILES)                                    // same module
                             : roll < 0.9 ? i - i % (FILES * MODULES) + random.Next(FILES * MODULES)               // same package
                             : (i / (FILES * MODULES) + 1 + random.Next(3)) % PACKAGES * FILES * MODULES + random.Next(FILES * MODULES); // a package nearby

                    if (j != i) links.Add(BoxMapLink(files[i], files[j], random.Next(1, 6)));
                }
            }

            return (root, links);
        }

        private static IEnumerable<BoxMapNode> Leaves(BoxMapNode n) => n.IsLeaf ? new[] { n } : n.Children.SelectMany(Leaves);

        private static Dictionary<string, BoxMapChange> LastWeek() => new Dictionary<string, BoxMapChange>
        {
            ["f:server/jobs/weather-watch.ts"] = new BoxMapChange(84, 12) { Note = "Refund sailings cancelled for weather" },
            ["f:server/rules/refunds.ts"]      = new BoxMapChange(31, 9),
            ["f:server/pay/refund.ts"]         = new BoxMapChange(18, 4),
            ["f:crew/weather.tsx"]             = new BoxMapChange(46, 0, isNew: true),
            ["f:crew/board.tsx"]               = new BoxMapChange(6, 2),
            ["t:sailings"]                     = new BoxMapChange(3, 0),
            ["f:lib/dates.ts"]                 = new BoxMapChange(2, 7),
            ["f:server/rules/waitlist.ts"]     = new BoxMapChange(3, 1) { MovedFrom = "server/waitlist.ts" },
            ["f:server/jobs/cleanup.ts"]       = new BoxMapChange(0, 58, isDeleted: true),
        };

        private static (BoxMapNode Root, List<BoxMapLink> Links) Build()
        {
            var groups = new Dictionary<string, BoxMapNode>
            {
                ["web-booking"]  = BoxMapNode("web-booking", "Booking", "Find a sailing, pick seats, pay"),
                ["web-account"]  = BoxMapNode("web-account", "Account", "Sign in, upcoming and past trips"),
                ["crew-board"]   = BoxMapNode("crew-board", "Boarding", "Manifest and check-in at the ramp"),
                ["crew-weather"] = BoxMapNode("crew-weather", "Weather", "Wind and swell for the next sailings"),
                ["api-routes"]   = BoxMapNode("api-routes", "API", "Routes the apps call"),
                ["api-rules"]    = BoxMapNode("api-rules", "Booking rules", "Capacity, fares, refunds, waitlist"),
                ["api-pay"]      = BoxMapNode("api-pay", "Payments", "Charges and refunds"),
                ["api-jobs"]     = BoxMapNode("api-jobs", "Jobs", "Reminders, weather watch, cleanup"),
                ["shared"]       = BoxMapNode("shared", "Shared helpers", "Dates, money, validation").AsQuiet(),
                ["db-code"]      = BoxMapNode("db-code", "Schema code", "Table definitions and the client"),
            };

            foreach (var (group, files) in Groups)
            {
                foreach (var f in files)
                {
                    var name = f.Substring(f.LastIndexOf('/') + 1);
                    groups[group].Add(BoxMapNode("f:" + f, name, kind: BoxMapKind.File).WithDetail(f).WithMeta((40 + f.Length * 7) + " lines"));
                }
            }

            var database = BoxMapNode("db", "Database", "Postgres: sailings, bookings, payments", BoxMapKind.Datastore).Add(groups["db-code"]);

            foreach (var (table, columns, _) in Tables)
            {
                database.Add(BoxMapNode("t:" + table, table, kind: BoxMapKind.Table).WithDetail("db/schema.ts").WithColumns(columns.Select(c =>
                {
                    var key  = c.StartsWith("PK ") ? BoxMapColumnKey.Primary : c.StartsWith("FK ") ? BoxMapColumnKey.Foreign : BoxMapColumnKey.None;
                    var bare = key == BoxMapColumnKey.None ? c : c.Substring(3);
                    var at   = bare.IndexOf(':');
                    return new BoxMapColumn(bare.Substring(0, at), bare.Substring(at + 1), key);
                }).ToArray()));
            }

            var tidewater = BoxMapNode("tidewater", "Tidewater", "Ferry tickets for island routes", BoxMapKind.System).Add(
                groups["shared"],
                BoxMapNode("web", "Website", "What passengers see and use", BoxMapKind.Container).Add(groups["web-booking"], groups["web-account"]),
                BoxMapNode("crew", "Crew app", "Tablets at the ramp", BoxMapKind.Container).Add(groups["crew-board"], groups["crew-weather"]),
                BoxMapNode("server", "Server", "API, rules and scheduled jobs", BoxMapKind.Container).Add(groups["api-routes"], groups["api-rules"], groups["api-pay"], groups["api-jobs"]),
                database);

            var outside = BoxMapNode("outside", "Outside services", "Payments, email, weather", BoxMapKind.Outside).Add(
                BoxMapNode("ext-pay", "Card payments", "Charges and refunds", BoxMapKind.External),
                BoxMapNode("ext-mail", "Email", "Tickets and reminders", BoxMapKind.External),
                BoxMapNode("ext-weather", "Marine forecast", "Wind and swell", BoxMapKind.External));

            var root = BoxMapNode("world", "Tidewater").Add(
                BoxMapNode("passengers", "Passengers", kind: BoxMapKind.Actor),
                BoxMapNode("staff", "Crew", kind: BoxMapKind.Actor),
                tidewater,
                outside);

            var links = new List<BoxMapLink>
            {
                BoxMapLink("passengers", "web", 1, "HTTPS"),
                BoxMapLink("staff", "crew", 1, "HTTPS"),
                BoxMapLink("f:server/pay/charge.ts", "ext-pay", 3, "API"),
                BoxMapLink("f:server/pay/refund.ts", "ext-pay", 2, "API"),
                BoxMapLink("ext-pay", "f:server/api/webhook.ts", 2, "webhook"),
                BoxMapLink("f:server/jobs/reminders.ts", "ext-mail", 2, "SMTP"),
                BoxMapLink("f:server/jobs/weather-watch.ts", "ext-weather", 2, "HTTPS"),
                BoxMapLink("f:crew/weather.tsx", "ext-weather", 1, "HTTPS"),
                BoxMapLink("t:sailings", "t:vessels", 1),
                BoxMapLink("t:bookings", "t:sailings", 1),
                BoxMapLink("t:bookings", "t:passengers", 1),
                BoxMapLink("t:payments", "t:bookings", 1),
            };

            foreach (var (from, to, weight) in Imports)
            {
                var label = from.StartsWith("app/") || from.StartsWith("crew/") ? (to.StartsWith("server/") ? "calls" : null) : null;
                links.Add(BoxMapLink("f:" + from, "f:" + to, weight, label));
            }

            foreach (var (table, _, usedBy) in Tables)
            {
                foreach (var f in usedBy) links.Add(BoxMapLink("f:" + f, "t:" + table, 2, "SQL"));
            }

            links.Add(BoxMapLink("f:db/client.ts", "f:db/schema.ts", 2));
            foreach (var f in new[] { "server/api/bookings.ts", "server/api/sailings.ts", "server/api/checkin.ts", "server/pay/charge.ts" }) links.Add(BoxMapLink("f:" + f, "f:db/client.ts", 1, "SQL"));

            return (root, links);
        }
    }
}
