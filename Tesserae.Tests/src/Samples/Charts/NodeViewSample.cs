using System;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Charts, Order = 70, Icon = UIcons.Network, Description = "An interactive node-graph editor")]
    public class NodeViewSample : IComponent, ISample
    {
        private readonly IComponent content;

        public class HelloWorldNode : INodeView
        {
            public string Name => "Hello World";
            public INodeInput[] Inputs => new INodeInput[] { new NodeInput<string>("inp", "Input", "Hi Input") };
            public INodeOutput[] Outputs => new INodeOutput[] { new NodeOutput<string>("out", "Output", "Hi Output") };
        }

        public class ComplexNode : INodeView
        {
            public string Name => "Complex";
            public INodeInput[] Inputs => new INodeInput[]
            {
                new NodeInput<string>("text", "Input", "Hi Input"),
                new NodeInput<int>("int", "Input", 123),
                new NodeInput<double>("num", "Input", 3.14),
                new NodeInput<Action>("btn", "Input", () => Toast().Information("Hi!")),
                new NodeInput<bool>("chk", "Input", false),
                new NodeSelectInput("sel", "Input", "A", new ReadOnlyArray<string>(new[] { "A", "B", "C" })),
                new NodeSliderInput("sld", "Input", 0.5, 0, 1)
            };
            public INodeOutput[] Outputs => new INodeOutput[] { new NodeOutput<string>("out", "Output", "Hi Output") };
        }

        public class DynamicNode : IDynamicNodeView
        {
            public string Name => "Dynamic";

            public INodeInput[] Inputs => new INodeInput[] { new NodeInput<int>("inp", "Output Count", 1) };
            public INodeOutput[] Outputs => null;

            public void UpdateNode(NodeView.InputsState inputs, NodeView.OutputsState outputs, Action<INodeInput> addInput, Action<INodeOutput> addOutput)
            {
                var inputCount = inputs["inp"].As<int>();
                for(int i  = 0; i < inputCount; i++)
                {
                    addOutput(new NodeOutput<string>($"out-{i}", $"out-{i}", i.ToString()));
                }
            }
        }

        public NodeViewSample()
        {
            var nodeView    = NodeView().WS();

            nodeView.Register<HelloWorldNode>();
            nodeView.Register<ComplexNode>();
            nodeView.Register<DynamicNode>();

            var stateBuilder = NodeView.State();

            // Seeded ids rather than Guid.NewGuid(): the node view prints its whole state as JSON in
            // the text area below, ids included, so fresh guids would make this page differ from
            // itself on every load.
            var ids = new SampleRandom(6_180);

            var node1_id  = ids.NextId();
            var node1_inp = ids.NextId();
            var node1_out = ids.NextId();


            stateBuilder.AddNode(node1_id, "Hello World", "My First Node", 100, 100, 200, nb => nb
                .AddInput("inp",  node1_inp, "Hello")
                .AddOutput("out", node1_out)
            );

            var node2_id      = ids.NextId();
            var node2_text_id = ids.NextId(); 
            var node2_int_id  = ids.NextId();
            var node2_num_id  = ids.NextId();
            var node2_btn_id  = ids.NextId();
            var node2_chk_id  = ids.NextId();
            var node2_sel_id  = ids.NextId();
            var node2_sld_id  = ids.NextId();
            var node2_out_id = ids.NextId();

            stateBuilder.AddNode(node2_id, "Complex", "A Complex Node", 400, 100, 320, nb => nb
                .AddInput("text", node2_text_id , "World")
                .AddInput("int",  node2_int_id  , 42)
                .AddInput("num",  node2_num_id  , 9.99)
                .AddInput("btn",  node2_btn_id  , null)
                .AddInput("chk",  node2_chk_id  , true)
                .AddInput("sel",  node2_sel_id  , "B")
                .AddInput("sld",  node2_sld_id  , 0.75)
                .AddOutput("out", node2_out_id )
            );

            stateBuilder.AddConnection(node1_out, node2_text_id);

            nodeView.SetState(stateBuilder.Build());


            var textArea = TextArea().WS().H(10).Grow();
            textArea.Render().querySelector("textarea").As<HTMLElement>().setAttribute("aria-label", "JSON State");

            nodeView.OnChange(v => textArea.Text = v.GetJsonState(true));

            textArea.OnBlur((ta, ev) => nodeView.SetState(ta.Text));

            content = SectionStack().Secondary()
               .SampleTitle(typeof(NodeViewSample), UIcons.Sitemap, "A utility to display nodes")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("NodeView is a powerful utility for creating node-based visual editors and data flows. It allows you to define custom node types with various input and output interfaces, enabling users to build complex logic or data pipelines graphically."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("Use NodeView for scenarios where users need to define relationships or workflows. Keep node definitions logical and consistent. Provide descriptive names for inputs and outputs. Utilize dynamic nodes when the node structure needs to adapt based on its internal state or external data."))).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    Grid(new UnitSize("repeat(auto-fit, minmax(min(360px, 100%), 1fr))")).WS().Gap(16.px()).Children(
                        nodeView.H(600),
                        VStack().WS().H(600).Children(Label("JSON State"), textArea)))).SetTitle("Usage")))
               .SeeAlso(typeof(DiagramSample), typeof(TreeSample), typeof(PlanSample), typeof(ChartsSample));
        }

        public HTMLElement Render()
        {
            return content.Render();
        }
    }
}