using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Charts, Order = 60, Icon = UIcons.Workflow, Description = "Nodes, cards with ports and nested diagrams")]
    public class DiagramSample : IComponent, ISample
    {
        private readonly IComponent _content;

        private static Diagram BuildRun()
        {
            var fetch  = DiagramNode("Fetch").Status(WorkStatus.Done);
            var parse  = DiagramNode("Parse").Status(WorkStatus.Done);
            var embed  = DiagramNode("Embed").Status(WorkStatus.Running);
            var graph  = DiagramNode("Graph").Status(WorkStatus.Failed);
            var review = DiagramNode("Review").Status(WorkStatus.Blocked);
            var ship   = DiagramNode("Publish").Status(WorkStatus.Queued);

            return Diagram().Nodes(fetch, parse, embed, graph, review, ship).Title("Import run").Connect(fetch, parse).Connect(parse, embed).Connect(parse, graph).Connect(embed, review).Connect(graph, review).Connect(review, ship);
        }

        public DiagramSample()
        {
            // Basic example - mirrors a "connected bindings" style view
            var basicSource  = DiagramNode("llm-prices").SetIcon(UIcons.Database);
            var basicBinding = DiagramNode("Binding").SetIcon(UIcons.Plus).Primary();

            var basicDiagram = Diagram().Connect(basicSource, basicBinding).WS().H(300.px());

            // Pipeline example - auto-layout from connectivity, mixed styles, icon-only circle nodes
            var source    = DiagramNode("Source").SetIcon(UIcons.CloudDownloadAlt);
            var parse     = DiagramNode("Parse").SetIcon(UIcons.FileCode).Secondary();
            var enrich    = DiagramNode("Enrich").SetIcon(UIcons.Sparkles).Primary();
            var index     = DiagramNode("Search Index").SetIcon(UIcons.Search).Success();
            var graph     = DiagramNode("Graph").SetIcon(UIcons.ChartNetwork).Danger();
            var review    = DiagramNode("Review").SetIcon(UIcons.TriangleWarning).Warning();
            var iconOnly  = DiagramNode().SetIcon(UIcons.Bolt, color: "white").Color("linear-gradient(135deg, #6a11cb, #2575fc)", "white", "transparent");
            var custom    = DiagramNode("Custom Colors").SetIcon(UIcons.Palette, color: "#7c4700").Color("#ffd9a1", "#7c4700", "#e0a96d");

            var pipeline = Diagram()
               .Connect(source, parse)
               .Connect(parse, enrich)
               .Connect(enrich, index)
               .Connect(enrich, graph)
               .Connect(index, review)
               .Connect(iconOnly, parse)
               .Connect(graph, custom)
               .WS().H(420.px());

            // Events example
            var clickable = DiagramNode("Click Me").SetIcon(UIcons.CursorFinger).Primary()
               .OnClick(() => Toast().Success("Node clicked!"))
               .OnContextMenu(() => Toast().Information("Node context menu!"));

            var pinned = DiagramNode("Pinned at (260, 40)").SetIcon(UIcons.Thumbtack).At(260, 40);

            var eventsDiagram = Diagram().Connect(clickable, pinned).WS().H(280.px());

            var architecture = BuildArchitecture().WS().H(560.px());
            var scale        = BuildScale(2000).WS().H(560.px());

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(DiagramSample), UIcons.Workflow, "A flow-chart surface with draggable nodes and auto-computed arrows")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Diagram renders a flow chart on top of a pannable, dotted-grid background. Nodes are pill-shaped components with an optional icon (or image) and text, supporting the usual button tones (default, primary, secondary, success, danger) as well as arbitrary foreground and background colors. Arrows between connected nodes are computed automatically and drawn on a background canvas that follows panning, node dragging and container resizing (via a resize observer)."),
                        TextBlock("Node positions are computed automatically from the node sizes and connectivity (nodes are arranged in layers following the arrows). Dragging a node, or positioning it explicitly with At(x, y), pins it so the automatic layout no longer moves it. Call AutoArrange() to reset all nodes back to the computed layout."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleDo("Use Connect(from, to) to declare the flow - nodes are added automatically and arrows follow the connection direction."),
                        SampleDo("Use icon-only nodes (no text) for compact junction points - they render as circles."),
                        SampleDont("Don't use a Diagram for static two-axis layouts - use Grid instead."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("Basic"),
                        TextBlock("Two connected nodes. Drag the background to pan, drag the nodes to reposition them."),
                        basicDiagram,
                        SampleSubTitle("Auto-layout, styles and colors"),
                        TextBlock("Nodes are positioned automatically based on their sizes and connectivity. Icon-only nodes render as circles."),
                        pipeline,
                        SampleSubTitle("Events and pinned positions"),
                        TextBlock("Click the left node, or right-click it for the context menu event. The right node was pinned with At(x, y). Clicks are not raised after dragging a node."),
                        eventsDiagram,
                        SampleSubTitle("Cards, ports, groups and nested diagrams"),
                        TextBlock("Cards have a header and rows; an edge can start or end at a row's port. A card is as wide as its text, up to a limit; hover cut-short text to read it whole. Groups frame what belongs together. Click Billing to open the diagram inside it, and Invoice inside that. Escape or the breadcrumb goes back. Ctrl+wheel or the corner buttons zoom."),
                        architecture,
                        SampleSubTitle("Thousands of cards"),
                        TextBlock("2,000 cards in 40 groups of services. Only the cards in view are in the page; zoomed out, or with more than 400 in view, they are drawn on the canvas. The wheel zooms here."),
                        scale
                    )).SetTitle("Usage")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("With a Status(...) on the shapes, the arrows show how far the work has come. Tab into the diagram and use the arrow keys to walk it."),
                        BuildRun().H(260.px()).WS())).SetTitle("Work in progress")))
               .SeeAlso(typeof(NodeViewSample), typeof(ChartsSample), typeof(PlanSample), typeof(TreeSample));
        }

        public HTMLElement Render() => _content.Render();

        private static Diagram BuildArchitecture()
        {
            var portal   = DiagramCard("Customer portal", DiagramCardKind.Application).Subtitle("Java · Spring").Badge("Web");
            var billing  = DiagramCard("Billing", DiagramCardKind.Application).Subtitle("COBOL · batch").Badge("Mainframe")
                              .AddRow("Invoice run", "nightly", key: "run").AddRow("Dunning", "daily", key: "dunning").AddRow("Print export", "AFP", key: "print");
            var ledger   = DiagramCard("General ledger", DiagramCardKind.Application).Subtitle("COBOL").AddRow("Postings", key: "postings").AddRow("Period close", key: "close");
            var payments = DiagramCard("Payments gateway", DiagramCardKind.Service).Subtitle("Python").AddRow("SEPA", key: "sepa").AddRow("Cards", key: "cards");
            var events   = DiagramCard("invoice-events", DiagramCardKind.Queue).Subtitle("Kafka topic");
            var db2      = DiagramCard("DB2 BILLDB", DiagramCardKind.Database).AddRow("INVOICE").AddRow("CUSTOMER").AddRow("TAX_RATE");
            var bank     = DiagramCard("Bank", DiagramCardKind.External).Subtitle("EBICS · SEPA credit transfers, direct debits, returns and the nightly settlement files for every region");
            var clerk    = DiagramCard("Billing clerk", DiagramCardKind.Actor);

            billing.Opens("Billing", () => System.Threading.Tasks.Task.FromResult(BuildBillingInside()));

            return Diagram().Title("Estate").Controls()
               .Group("Finance", billing, ledger, db2)
               .Group("Channels", portal, clerk)
               .Connect(clerk, portal, "reviews")
               .Connect(portal, billing.Port("run"), "requests a re-run")
               .Connect(billing.Port("run"), db2.Port("INVOICE"), "writes")
               .Connect(billing.Port("print"), events, "publishes", DiagramLine.Dashed)
               .Connect(billing.Port("run"), ledger.Port("postings"), "posts invoices")
               .Connect(ledger.Port("close"), payments.Port("sepa"), "payout file", DiagramLine.Dashed)
               .Connect(payments.Port("sepa"), bank, "pain.001", DiagramLine.Solid, DiagramArrow.Both);
        }

        private static Diagram BuildBillingInside()
        {
            var runner  = DiagramCard("InvoiceRun", DiagramCardKind.Class).Subtitle("«batch» BILRUN01")
                             .AddRow("run(date)", "void", "+").AddRow("loadContracts()", "List", "-").AddRow("price(contract)", "Invoice", "-");
            var pricing = DiagramCard("TaxRules", DiagramCardKind.Class).Subtitle("BILVAT10")
                             .AddRow("rateFor(region)", "Rate", "+").AddRow("exempt(customer)", "bool", "+");
            var writer  = DiagramCard("InvoiceWriter", DiagramCardKind.Class).AddRow("write(invoice)", "void", "+").AddRow("toAfp(invoice)", "byte[]", "-");
            var iface   = DiagramCard("IPrintSink", DiagramCardKind.Interface).AddRow("send(doc)", "void", "+");
            var invoice = DiagramCard("INVOICE", DiagramCardKind.Table).Subtitle("BILLDB")
                             .AddRow("ID", "DECIMAL(12)", "PK").AddRow("CUSTOMER_ID", "DECIMAL(12)", "FK").AddRow("AMOUNT", "DECIMAL(15,2)").AddRow("ISSUED", "DATE");

            invoice.Opens("INVOICE", () => System.Threading.Tasks.Task.FromResult(BuildInvoiceSchema()));

            return Diagram().Controls()
               .Connect(runner.Port("price(contract)"), pricing.Port("rateFor(region)"), "calls")
               .Connect(runner.Port("run(date)"), writer.Port("write(invoice)"), "calls")
               .Connect(writer.Port("toAfp(invoice)"), iface.Port("send(doc)"), "implements", DiagramLine.Dashed)
               .Connect(writer.Port("write(invoice)"), invoice.Port("ID"), "INSERT");
        }

        private static Diagram BuildInvoiceSchema()
        {
            var invoice  = DiagramCard("INVOICE", DiagramCardKind.Table).AddRow("ID", "DECIMAL(12)", "PK").AddRow("CUSTOMER_ID", "DECIMAL(12)", "FK").AddRow("AMOUNT", "DECIMAL(15,2)");
            var customer = DiagramCard("CUSTOMER", DiagramCardKind.Table).AddRow("ID", "DECIMAL(12)", "PK").AddRow("NAME", "VARCHAR(80)").AddRow("REGION", "CHAR(2)", "FK");
            var region   = DiagramCard("TAX_RATE", DiagramCardKind.Table).AddRow("REGION", "CHAR(2)", "PK").AddRow("RATE", "DECIMAL(5,2)");
            var line     = DiagramCard("INVOICE_LINE", DiagramCardKind.Table).AddRow("INVOICE_ID", "DECIMAL(12)", "FK").AddRow("NO", "SMALLINT", "PK").AddRow("NET", "DECIMAL(15,2)");

            return Diagram()
               .Connect(line.Port("INVOICE_ID"), invoice.Port("ID"))
               .Connect(invoice.Port("CUSTOMER_ID"), customer.Port("ID"))
               .Connect(customer.Port("REGION"), region.Port("REGION"));
        }

        private static Diagram BuildScale(int count)
        {
            var random  = new SampleRandom(611);
            var diagram = Diagram().WheelZoom().Controls();
            var kinds   = new[] { DiagramCardKind.Service, DiagramCardKind.Database, DiagramCardKind.Queue, DiagramCardKind.Component };
            var groups  = 40;
            var perGroup = count / groups;
            Diagram.Card previousHub = null;

            for (int g = 0; g < groups; g++)
            {
                var members = new Diagram.Card[perGroup];
                for (int i = 0; i < perGroup; i++)
                {
                    var card = DiagramCard($"svc-{g:00}-{i:00}", random.Pick(kinds)).Subtitle($"team {g % 7}");
                    for (int r = 0; r < random.Next(0, 4); r++) card.AddRow($"endpoint {r}", "GET");
                    members[i] = card;
                }

                diagram.Group($"Domain {g}", members);

                for (int i = 1; i < perGroup; i++) diagram.Connect(members[random.Next(0, i)], members[i]);
                if (previousHub is object) diagram.Connect(previousHub, members[0], null, DiagramLine.Dashed);
                previousHub = members[perGroup - 1];
            }

            return diagram;
        }
    }
}
