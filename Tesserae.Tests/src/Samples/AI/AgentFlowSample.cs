using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.AI, Order = 90, Icon = UIcons.DiagramSubtask, Description = "A live map of an agent run, a box per session")]
    public class AgentFlowSample : IComponent, ISample
    {
        private const string MONOSPACE_FONT_FAMILY = "var(--tss-monospace-font-family, monospace)";
        private const int    LATEST_CALLS          = 5;
        private const int    CALL_ROW_HEIGHT       = 22;
        private const double SESSION_WIDTH         = 300;
        private const double SESSION_HEIGHT        = 270;
        private const double DOCUMENT_WIDTH        = 240;
        private const double DOCUMENT_HEIGHT       = 150;
        private const double COLUMN_GAP            = 80;
        private const double ROW_GAP               = 24;
        private const double STAGE_GAP             = 100;
        private const double LEAD_DROP             = 100;
        private const double ORIGIN_X              = 40;
        private const double ORIGIN_Y              = 70;
        private const int    TICK_MS               = 450;
        private const string SESSION_TYPE          = "Session";
        private const string DOCUMENT_TYPE         = "Document";

        private readonly IComponent _content;
        private readonly NodeView   _flow;
        private readonly TextBlock  _status;
        private readonly Button     _pauseButton;
        private readonly List<string> _nodeIds = new List<string>();
        private          Run        _run;
        private          double     _timer;
        private          bool       _paused;

        public AgentFlowSample()
        {
            _flow = NodeView().ReadOnly().S();

            _flow.DefineNode(SESSION_TYPE, ib => ib
               .TwoColumn()
               .Width((int)SESSION_WIDTH)
               .AddInput("in",   () => NodeView.Interfaces.PortInterface("in"))
               .AddOutput("out", () => NodeView.Interfaces.PortInterface("out", allowMultipleConnections: true)));

            _flow.DefineNode(DOCUMENT_TYPE, ib => ib
               .Width((int)DOCUMENT_WIDTH)
               .AddInput("in", () => NodeView.Interfaces.PortInterface("in")));

            _status = TextBlock("Click a box to open its conversation").Small().Secondary();

            _flow.OnNodeClick((_, id) => Opened(id));

            _pauseButton = Button("Pause").SetIcon(UIcons.Pause).OnClick(() => TogglePause());

            var controls = HStack().WS().Wrap().AlignItemsCenter().Children(
                _pauseButton,
                Button("Run to end").SetIcon(UIcons.Forward).OnClick(() => RunToEnd()),
                Button("Restart").SetIcon(UIcons.Refresh).OnClick(() => Restart()),
                Button("Zoom to fit").SetIcon(UIcons.ExpandArrowsAlt).OnClick(() => _flow.ZoomToFit()),
                _status.PL(8));

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(AgentFlowSample), UIcons.DiagramSubtask, "A live map of an agent run, a box per session")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("A NodeView in read-only mode, drawn by the program as an agent run goes on: a box per session, with its latest tool calls inside it, the agents a lead starts attached to the lead, and the documents a session writes attached to the session that wrote them. Each stage (Map, Explore, Write, Check) has a lead, and each lead hands over to the next."),
                        TextBlock("Nothing is reloaded for an update. AddNode and Connect add one box and one connection, SetNodeContent puts a component inside a box once, and the program then changes that component in place: a row is added and the oldest dropped, a spinner becomes a tick. The boxes keep their elements and the view keeps its pan and zoom, so the run can be watched while it moves. FindFreePosition places a new box beside the ones on screen without overlapping them, and OnNodeClick reports a click on a box.").PaddingTop(8.px())
                    )).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Keep a box's size steady while its content changes - here the calls list holds room for the latest five - so the boxes placed under it never have to move. Let the person pan and zoom: offer Zoom To Fit rather than moving the view on every update."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        controls,
                        _flow.H(720).MT(8)
                    )).SetTitle("A simulated analysis run")))
               .SeeAlso(typeof(NodeViewSample), typeof(WorkerCardSample), typeof(ToolCallSample), typeof(PlanSample));

            _run = new Run(this);
            _run.Start();
            StartTimer();
        }

        public HTMLElement Render() => _content.Render();

        private void StartTimer()
        {
            window.clearInterval(_timer);

            _timer = window.setInterval(_ =>
            {
                // The gallery removes a sample by dropping its element; the run stops with it.
                if (!_flow.Render().isConnected && _run.Ticks > 0)
                {
                    window.clearInterval(_timer);
                    return;
                }

                if (_paused) return;

                if (!_run.Tick()) window.clearInterval(_timer);
            }, TICK_MS);
        }

        private void TogglePause()
        {
            _paused = !_paused;
            _pauseButton.SetText(_paused ? "Resume" : "Pause").SetIcon(_paused ? UIcons.Play : UIcons.Pause);
        }

        private void RunToEnd()
        {
            while (_run.Tick()) { }
            window.clearInterval(_timer);
            _flow.ZoomToFit();
        }

        private void Restart()
        {
            foreach (var id in _nodeIds) _flow.RemoveNode(id);
            _nodeIds.Clear();
            _run = new Run(this);
            _run.Start();
            _paused = false;
            _pauseButton.SetText("Pause").SetIcon(UIcons.Pause);
            StartTimer();
        }

        private void Opened(string id)
        {
            var session = _run.Sessions.FirstOrDefault(s => s.Id == id);
            var doc     = _run.Documents.FirstOrDefault(d => d.Id == id);
            _status.Text = session is object ? $"Opened the conversation of {session.Title}"
                         : doc is object     ? $"Opened {doc.Path}"
                         :                     "";
        }

        private enum StepKind { Call, Spawn, Write, Cite, Finish }

        private sealed class Step
        {
            public StepKind Kind;
            public string   Command;
            public bool     Fails;
            public double   Seconds;
            public Session  Agent;
            public Document Document;
        }

        private sealed class Session
        {
            public string        Id;
            public string        Title;
            public string        Role;
            public bool          IsLead;
            public Session       Parent;
            public Session       NextStage;
            public List<Step>    Plan     = new List<Step>();
            public List<Session> Agents   = new List<Session>();
            public int           NextStep;
            public bool          Started;
            public bool          Done;
            public int           Calls;
            public int           Failed;
            public CallRow       Running;
            public Stack         Rows;
            public List<CallRow> RowList  = new List<CallRow>();
            public Stack         HeaderSlot;
            public IComponent    HeaderIcon;
            public TextBlock     Summary;
        }

        private sealed class Document
        {
            public string    Id;
            public string    Path;
            public string    Kind;
            public int       Citations;
            public TextBlock CitationText;
        }

        private sealed class CallRow
        {
            public Stack      Row;
            public Stack      StateSlot;
            public IComponent StateIcon;
            public TextBlock  Duration;
            public Step       Step;
        }

        // The run's script is drawn up front from a seeded generator, and the timer only plays it, so every load of
        // the page shows the same run.
        private sealed class Run
        {
            private readonly AgentFlowSample _sample;
            private readonly SampleRandom    _random = new SampleRandom(8_190);
            private readonly SampleRandom    _turns  = new SampleRandom(4_242);
            private          int             _ids;

            public readonly List<Session>  Sessions  = new List<Session>();
            public readonly List<Document> Documents = new List<Document>();
            public          int            Ticks;
            private         Session        _firstLead;

            public Run(AgentFlowSample sample)
            {
                _sample = sample;

                var map     = Lead("Map");
                var explore = Lead("Explore");
                var write   = Lead("Write");
                var check   = Lead("Check");

                map.NextStage     = explore;
                explore.NextStage = write;
                write.NextStage   = check;

                Calls(map, 3);
                Writes(map, "inventory/applications.md", "Inventory", 2);
                Calls(map, 1);

                Calls(explore, 2);
                Spawns(explore, "Order checkout",  "workflows/order-checkout.md",  "Workflow");
                Calls(explore, 1);
                Spawns(explore, "Billing run",     "workflows/billing-run.md",     "Workflow");
                Spawns(explore, "Customer master", "workflows/customer-master.md", "Workflow");
                Calls(explore, 1);

                Calls(write, 2);
                Spawns(write, "Overview",   "overview.md",   "Document");
                Spawns(write, "Data model", "data-model.md", "Document");
                Calls(write, 1);

                Calls(check, 1);
                Spawns(check, "Verify citations", null, null);
                Calls(check, 1);
                Writes(check, "check-report.md", "Report", 2);

                // A lead finishes once its own calls are done and every agent it started has finished.
                foreach (var lead in new[] { map, explore, write, check }) lead.Plan.Add(new Step { Kind = StepKind.Finish });

                _firstLead = map;
            }

            public void Start() => Activate(_firstLead, null);

            /// <summary>Plays one turn; false once the run has finished.</summary>
            public bool Tick()
            {
                Ticks++;

                var ready = Sessions.Where(IsReady).ToList();

                if (ready.Count == 0) return Sessions.Any(s => s.Started && !s.Done);

                // Sessions work side by side, each at its own pace.
                foreach (var session in ready)
                {
                    if (_turns.NextDouble() < 0.7) Advance(session);
                }

                return true;
            }

            private bool IsReady(Session s)
            {
                if (!s.Started || s.Done) return false;
                if (s.Running is object) return true;
                if (s.NextStep >= s.Plan.Count) return false;
                var next = s.Plan[s.NextStep];
                return next.Kind != StepKind.Finish || s.Agents.All(a => a.Done);
            }

            private Session Lead(string stage)
            {
                var s = new Session { Id = NextId("lead"), Title = stage + " lead", Role = "Lead · " + stage, IsLead = true };
                Sessions.Add(s);
                return s;
            }

            private void Calls(Session s, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    s.Plan.Add(new Step { Kind = StepKind.Call, Command = Command(), Fails = _random.NextDouble() < 0.08, Seconds = _random.NextDouble(0.3, 9) });
                }
            }

            private void Writes(Session s, string path, string kind, int citations)
            {
                var doc = new Document { Id = NextId("doc"), Path = path, Kind = kind };
                s.Plan.Add(new Step { Kind = StepKind.Write, Document = doc });

                for (int i = 0; i < citations; i++)
                {
                    Calls(s, 1);
                    s.Plan.Add(new Step { Kind = StepKind.Cite, Document = doc });
                }
            }

            private void Spawns(Session lead, string topic, string path, string kind)
            {
                var agent = new Session { Id = NextId("agent"), Title = topic, Role = "Agent · " + lead.Title.Replace(" lead", ""), Parent = lead };
                Sessions.Add(agent);
                lead.Plan.Add(new Step { Kind = StepKind.Spawn, Agent = agent });
                lead.Agents.Add(agent);

                Calls(agent, _random.Next(3, 6));
                if (path is object) Writes(agent, path, kind, _random.Next(2, 5));
                else Calls(agent, 4);
                agent.Plan.Add(new Step { Kind = StepKind.Finish });
            }

            private static Spinner SmallSpinner() => new Spinner() { Size = Spinner.CircleSize.XSmall };

            private string NextId(string prefix) => prefix + "-" + (++_ids);

            private string Command()
            {
                switch (_random.Next(8))
                {
                    case 0:  return $"units {Hash()} {Hash()}";
                    case 1:  return $"read src/{_random.Pick(new[] { "ORDCHK", "BILLRUN", "CUSTMST", "INVPOST" })}.cbl";
                    case 2:  return $"callers {Hash()}";
                    case 3:  return $"calls {Hash()} --depth 2";
                    case 4:  return $"grep \"{_random.Pick(new[] { "PERFORM", "EXEC SQL", "CALL", "COPY" })}\" src/";
                    case 5:  return $"finding add --confidence {_random.Next(50, 100)}";
                    case 6:  return $"sql tables {_random.Pick(new[] { "ORDERS", "INVOICES", "CUSTOMERS" })}";
                    default: return $"doc cite {Hash()}";
                }
            }

            private string Hash() => _random.NextId().Substring(0, 4) + "…";

            private void Advance(Session s)
            {
                if (s.Running is object)
                {
                    FinishCall(s);
                    return;
                }

                var step = s.Plan[s.NextStep++];

                switch (step.Kind)
                {
                    case StepKind.Call:   StartCall(s, step); break;
                    case StepKind.Spawn:  Activate(step.Agent, s); break;
                    case StepKind.Write:  Write(s, step.Document); break;
                    case StepKind.Cite:   Cite(step.Document); break;
                    case StepKind.Finish: Finish(s); break;
                }
            }

            private void Activate(Session s, Session parent)
            {
                var flow = _sample._flow;
                NodeView.PositionState at;

                if (parent is object)
                {
                    var p = flow.GetNodeBounds(parent.Id);
                    at = flow.FindFreePosition(p.X + SESSION_WIDTH + COLUMN_GAP, p.Y + LEAD_DROP, SESSION_WIDTH, SESSION_HEIGHT, ROW_GAP);
                }
                else
                {
                    // A stage starts to the right of everything drawn so far, since its lead only starts once the last
                    // stage's agents are done. What a lead starts hangs a little lower, below the wire to the next lead.
                    var right = _sample._nodeIds.Select(id => flow.GetNodeBounds(id)).Where(b => b is object).Select(b => b.Right).DefaultIfEmpty(ORIGIN_X - STAGE_GAP).Max();
                    at = new NodeView.PositionState { x = right + STAGE_GAP, y = ORIGIN_Y };
                }

                if (!s.IsLead) s.Plan.Insert(0, new Step { Kind = StepKind.Call, Command = $"brief --topic \"{s.Title}\"", Seconds = 0.4 });

                s.Started = true;
                AddBox(s, at);

                var source = parent ?? Sessions.FirstOrDefault(l => l.NextStage == s);
                if (source is object) flow.Connect(source.Id, "out", s.Id, "in");
            }

            private void AddBox(Session s, NodeView.PositionState at)
            {
                s.Summary    = TextBlock(s.Role).Tiny().Secondary().Ellipsis();
                s.Rows       = VStack().WS().MinHeight((LATEST_CALLS * CALL_ROW_HEIGHT).px());
                s.HeaderIcon = SmallSpinner();
                s.HeaderSlot = HStack().AlignItemsCenter().Children(s.HeaderIcon);

                _sample._flow
                   .AddNode(SESSION_TYPE, s.Id, s.Title, at.x, at.y, SESSION_WIDTH, SESSION_HEIGHT)
                   .SetNodeHeader(s.Id, s.HeaderSlot)
                   .SetNodeContent(s.Id, VStack().WS().Children(s.Summary.PB(4), s.Rows))
                   .SetNodeAccent(s.Id, NodeView.NodeAccent.Primary);

                _sample._nodeIds.Add(s.Id);
            }

            private void StartCall(Session s, Step step)
            {
                var row = new CallRow
                {
                    Step      = step,
                    StateIcon = SmallSpinner(),
                    Duration  = TextBlock("").Tiny().Secondary().NoWrap()
                };

                row.StateSlot = HStack().W(16.px()).NoShrink().AlignItemsCenter().JustifyContent(ItemJustify.Center).Children(row.StateIcon);

                row.Row = HStack().WS().AlignItemsCenter().H(CALL_ROW_HEIGHT.px()).Children(
                    row.StateSlot,
                    TextBlock(step.Command).XSmall().Ellipsis().Tooltip(step.Command).Style(st => st.fontFamily = MONOSPACE_FONT_FAMILY).PL(6).Grow(),
                    row.Duration.PL(6).NoShrink());

                s.Rows.Add(row.Row);
                s.RowList.Add(row);
                s.Running = row;
                s.Calls++;

                if (s.RowList.Count > LATEST_CALLS)
                {
                    s.Rows.Remove(s.RowList[0].Row);
                    s.RowList.RemoveAt(0);
                }

                UpdateSummary(s);
            }

            private void FinishCall(Session s)
            {
                var row  = s.Running;
                var icon = row.Step.Fails ? (IComponent)Icon(UIcons.CrossSmall, color: Theme.Danger.Background) : Icon(UIcons.Check, color: Theme.Success.Background);

                row.StateSlot.Replace(icon, row.StateIcon);
                row.StateIcon     = icon;
                row.Duration.Text = row.Step.Seconds.ToString("0.0") + "s";
                s.Running         = null;

                if (row.Step.Fails) s.Failed++;
                UpdateSummary(s);
            }

            private void UpdateSummary(Session s)
            {
                var parts = new List<string> { s.Role, s.Calls + (s.Calls == 1 ? " call" : " calls") };
                var started = s.Agents.Count(a => a.Started);
                if (started > 0) parts.Add(started + (started == 1 ? " agent" : " agents"));
                if (s.Failed > 0) parts.Add(s.Failed + " failed");
                s.Summary.Text = string.Join(" · ", parts);
            }

            private void Write(Session s, Document doc)
            {
                var flow   = _sample._flow;
                var writer = flow.GetNodeBounds(s.Id);
                var at     = flow.FindFreePosition(writer.X + SESSION_WIDTH + COLUMN_GAP, writer.Y + (s.IsLead ? LEAD_DROP : 0), DOCUMENT_WIDTH, DOCUMENT_HEIGHT, ROW_GAP);

                doc.CitationText = TextBlock("No citations yet").Tiny().Secondary();

                flow.AddNode(DOCUMENT_TYPE, doc.Id, doc.Path.Split('/').Last(), at.x, at.y, DOCUMENT_WIDTH, DOCUMENT_HEIGHT)
                    .SetNodeHeader(doc.Id, Icon(UIcons.Document))
                    .SetNodeContent(doc.Id, VStack().WS().Children(
                        TextBlock(doc.Path).XSmall().Ellipsis().Tooltip(doc.Path).Style(st => st.fontFamily = MONOSPACE_FONT_FAMILY),
                        TextBlock(doc.Kind).Tiny().SemiBold().PT(4),
                        doc.CitationText))
                    .SetNodeAccent(doc.Id, NodeView.NodeAccent.Neutral)
                    .Connect(s.Id, "out", doc.Id, "in");

                _sample._nodeIds.Add(doc.Id);
                Documents.Add(doc);
                if (s.Parent is object) UpdateSummary(s.Parent);
            }

            private void Cite(Document doc)
            {
                doc.Citations++;
                doc.CitationText.Text = doc.Citations + (doc.Citations == 1 ? " code citation" : " code citations");
            }

            private void Finish(Session s)
            {
                if (s.Done) return;
                s.Done = true;

                var failed = s.Failed > 0 && !s.IsLead && s.Failed * 3 >= s.Calls;
                var icon   = failed ? Icon(UIcons.CrossCircle, color: Theme.Danger.Background) : Icon(UIcons.CheckCircle, color: Theme.Success.Background);

                s.HeaderSlot.Replace(icon, s.HeaderIcon);
                s.HeaderIcon = icon;
                _sample._flow.SetNodeAccent(s.Id, failed ? NodeView.NodeAccent.Danger : NodeView.NodeAccent.Success);

                if (s.IsLead && s.NextStage is object) Activate(s.NextStage, null);
            }
        }
    }
}
