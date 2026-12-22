using System;
using System.Collections.Generic;
using System.Linq;
using Transpose;
using Transpose.Core;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    // The live half of NodeView: a graph that a program builds and changes while it is on screen (nodes and
    // connections added one at a time, rich content inside a node, a read-only mode, node clicks), as opposed
    // to a graph a user edits and the program saves and loads as a whole.
    public partial class NodeView
    {
        private const string READ_ONLY_CLASS    = "tss-nodeview-readonly";
        private const string CONTENT_HOST_CLASS = "tss-nodeview-node-content";
        private const string HEADER_HOST_CLASS  = "tss-nodeview-node-header";
        private const string ACCENT_PREFIX      = "tss-nodeview-accent-";
        private const double CLICK_SLOP         = 4;

        private readonly Dictionary<string, AbstractNodeConstructor> _nodeConstructors = new Dictionary<string, AbstractNodeConstructor>();
        private readonly Dictionary<string, DynamicNodeDefinition>   _nodeDefinitions  = new Dictionary<string, DynamicNodeDefinition>();
        private readonly Dictionary<string, NodeDecoration>          _decorations      = new Dictionary<string, NodeDecoration>();

        private bool               _readOnly;
        private ToolbarSettings     _editableToolbar;
        private ContextMenuSettings _editableContextMenu;
        private ZoomToFitSettings   _editableZoomToFit;
        private string             _pressedNodeId;
        private double             _pressX;
        private double             _pressY;
        private event Action<NodeView, string> _onNodeClick;

        private sealed class NodeDecoration
        {
            public HTMLElement     Content;
            public HTMLElement     Header;
            public HashSet<string> Classes = new HashSet<string>();
            public double          ExpectedHeight;
        }

        /// <summary>The bounds of a node in graph coordinates (the space node positions are given in).</summary>
        public sealed class NodeBounds
        {
            public double X      { get; set; }
            public double Y      { get; set; }
            public double Width  { get; set; }
            public double Height { get; set; }
            public double Right  => X + Width;
            public double Bottom => Y + Height;
        }

        /// <summary>A coloured edge a node can be marked with, drawn from the theme's tokens.</summary>
        public enum NodeAccent
        {
            None,
            Primary,
            Success,
            Danger,
            Warning,
            Neutral
        }

        /// <summary>
        /// Makes the view a viewer: no palette, no context menus, no node menus, no new connections from the ports,
        /// no keyboard commands (delete, undo, copy, paste), and a toolbar with only Zoom To Fit. Panning, zooming,
        /// selecting and moving nodes still work, and the program can still change the graph.
        /// </summary>
        public NodeView ReadOnly(bool readOnly = true)
        {
            _readOnly = readOnly;
            _owner.classList.toggle(READ_ONLY_CLASS, readOnly);

            if (_viewModel is object)
            {
                ApplyReadOnlySettings();
            }

            return this;
        }

        /// <summary>Whether <see cref="ReadOnly(bool)"/> is on.</summary>
        public bool IsReadOnly => _readOnly;

        /// <summary>
        /// Raised when a node is clicked (pressed and released without being dragged). The second argument is the
        /// node's id. Clicks on a node's ports or menu are not reported.
        /// </summary>
        public NodeView OnNodeClick(Action<NodeView, string> onNodeClick)
        {
            _onNodeClick += onNodeClick;
            return this;
        }

        /// <summary>
        /// Adds a node of a type defined with <see cref="DefineNode"/>, <see cref="DefineDynamicNode"/> or
        /// <see cref="Register{T}"/> to the graph on screen, without reloading the graph: every other node keeps
        /// its element, and the view keeps its pan and zoom.
        /// </summary>
        /// <param name="type">The node type name.</param>
        /// <param name="id">The node's id, unique in the graph. Every other method names the node by it.</param>
        /// <param name="title">The node's title, or null for the type's.</param>
        /// <param name="x">The left edge, in graph coordinates.</param>
        /// <param name="y">The top edge, in graph coordinates.</param>
        /// <param name="width">The width in pixels, or 0 for the type's (<see cref="InterfaceBuilder.Width"/>).</param>
        /// <param name="expectedHeight">
        /// The height <see cref="GetNodeBounds"/> and <see cref="FindFreePosition"/> count for the node until it has
        /// rendered (Baklava draws a node on its next update, so a node added a moment ago has no height yet).
        /// </param>
        public NodeView AddNode(string type, string id, string title, double x, double y, double width = 0, double expectedHeight = 0)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A node needs an id", nameof(id));

            WhenReady(() =>
            {
                if (!_nodeConstructors.TryGetValue(type, out var ctor)) throw new ArgumentException($"Node type '{type}' is not defined", nameof(type));
                if (FindNode(id) is object) throw new ArgumentException($"A node with id '{id}' is already in the graph", nameof(id));

                var node = Script.Write<Node>("new {0}()", ctor);
                // What Baklava's own load() does with a saved id: the node and each of its interfaces carry it.
                Script.Write("(function (n, id) { n.id = id; Object.keys(n.inputs).forEach(function (k) { n.inputs[k].nodeId = id; }); Object.keys(n.outputs).forEach(function (k) { n.outputs[k].nodeId = id; }); })({0}, {1})", node, id);
                // Baklava keeps a node's layout on the node, not on its type (a saved state carries it), so the type's
                // TwoColumn and Width are what a node added here starts from.
                var definition = _nodeDefinitions[type];
                node["position"]  = new PositionState { x = x, y = y };
                node["twoColumn"] = definition.twoColumn;
                node["width"]     = width > 0 ? width : definition.width;


                if (title != null) Script.Write("{0}.title = {1}", node, title);

                Script.Write("{0}.addNode({1})", _viewModel.displayedGraph, node);
                DecorationOf(id).ExpectedHeight = expectedHeight;
                DecorateWhenRendered(id);
            });

            return this;
        }

        /// <summary>Removes a node, with its connections.</summary>
        public NodeView RemoveNode(string id)
        {
            WhenReady(() =>
            {
                var node = FindNode(id);

                // Vue keeps a node's element by its id, so a node added again under the same id may be given this
                // element back: take everything this view put on it off now.
                if (_decorations.TryGetValue(id, out var decoration))
                {
                    decoration.Content?.remove();
                    decoration.Header?.remove();
                    var el = FindNodeElement(id);
                    if (el is object) foreach (var cls in decoration.Classes) el.classList.remove(cls);
                    _decorations.Remove(id);
                }

                if (node is object) Script.Write("{0}.removeNode({1})", _viewModel.displayedGraph, node);
            });
            return this;
        }

        /// <summary>Whether a node with this id is in the graph. Always false before the view is mounted.</summary>
        public bool HasNode(string id) => _viewModel is object && FindNode(id) is object;

        /// <summary>Changes a node's title.</summary>
        public NodeView SetNodeTitle(string id, string title)
        {
            WhenReady(() =>
            {
                var node = FindNode(id);
                if (node is object) Script.Write("{0}.title = {1}", node, title ?? "");
            });
            return this;
        }

        /// <summary>Moves a node, in graph coordinates.</summary>
        public NodeView MoveNode(string id, double x, double y)
        {
            WhenReady(() =>
            {
                var node = FindNode(id);
                if (node is object) node["position"] = new PositionState { x = x, y = y };
            });
            return this;
        }

        /// <summary>
        /// Shows a component inside a node, under its inputs and outputs. The component is rendered once and kept:
        /// change it in place (add a row, flip an icon) rather than calling this again, and the node is never
        /// redrawn. Pass null to remove it. Works for a node added later too: the content is attached when the
        /// node first renders.
        /// </summary>
        public NodeView SetNodeContent(string id, IComponent content)
        {
            var decoration = DecorationOf(id);
            decoration.Content?.remove();
            decoration.Content = content is object ? Div(Att(CONTENT_HOST_CLASS), content.Render()) : null;
            DecorateNow(id);
            return this;
        }

        /// <summary>
        /// Shows a component in a node's title bar, after its title (a state icon, a badge, a count). The same rules
        /// as <see cref="SetNodeContent"/> apply.
        /// </summary>
        public NodeView SetNodeHeader(string id, IComponent header)
        {
            var decoration = DecorationOf(id);
            decoration.Header?.remove();
            decoration.Header = header is object ? Div(Att(HEADER_HOST_CLASS), header.Render()) : null;
            DecorateNow(id);
            return this;
        }

        /// <summary>Adds or removes a CSS class on a node's element. It survives the node being redrawn.</summary>
        public NodeView SetNodeClass(string id, string className, bool enabled = true)
        {
            var decoration = DecorationOf(id);

            if (enabled)
            {
                decoration.Classes.Add(className);
            }
            else
            {
                decoration.Classes.Remove(className);
                var el = FindNodeElement(id);
                if (el is object) el.classList.remove(className);
            }

            DecorateNow(id);
            return this;
        }

        /// <summary>Marks a node with a coloured edge (running, done, failed, ...), or clears it with <see cref="NodeAccent.None"/>.</summary>
        public NodeView SetNodeAccent(string id, NodeAccent accent)
        {
            foreach (NodeAccent a in new[] { NodeAccent.Primary, NodeAccent.Success, NodeAccent.Danger, NodeAccent.Warning, NodeAccent.Neutral })
            {
                SetNodeClass(id, AccentClass(a), a == accent);
            }
            return this;
        }

        /// <summary>
        /// Connects an output of one node to an input of another. Connecting an input that takes one connection
        /// replaces the one it had.
        /// </summary>
        public NodeView Connect(string fromNodeId, string outputName, string toNodeId, string inputName)
        {
            WhenReady(() =>
            {
                var from = InterfaceOf(fromNodeId, outputName, isInput: false);
                var to   = InterfaceOf(toNodeId,   inputName,  isInput: true);
                Script.Write("{0}.addConnection({1}, {2})", _viewModel.displayedGraph, from, to);
            });
            return this;
        }

        /// <summary>Removes the connection between an output and an input, if there is one.</summary>
        public NodeView Disconnect(string fromNodeId, string outputName, string toNodeId, string inputName)
        {
            WhenReady(() =>
            {
                var from = InterfaceOf(fromNodeId, outputName, isInput: false);
                var to   = InterfaceOf(toNodeId,   inputName,  isInput: true);
                var conn = Script.Write<Connection>("{0}.connections.find(function (c) { return c.from === {1} && c.to === {2}; })", _viewModel.displayedGraph, from, to);
                if (conn is object) Script.Write("{0}.removeConnection({1})", _viewModel.displayedGraph, conn);
            });
            return this;
        }

        /// <summary>Pans and zooms so the whole graph is in view. Nothing else moves the view. Does nothing while the view is off the page.</summary>
        public NodeView ZoomToFit()
        {
            WhenNextDrawn(() => Script.Write("{0}.commandHandler.executeCommand('ZOOM_TO_FIT_GRAPH')", _viewModel));
            return this;
        }

        /// <summary>Pans and zooms so these nodes are in view, e.g. the ones that just changed. Ids that are not in the graph are left out. Does nothing while the view is off the page.</summary>
        public NodeView ZoomToNodes(params string[] nodeIds)
        {
            WhenNextDrawn(() =>
            {
                var nodes = nodeIds.Select(id => FindNode(id)).Where(n => n is object).ToArray();

                if (nodes.Length > 0) Script.Write("{0}.commandHandler.executeCommand('ZOOM_TO_FIT_NODES', false, {1})", _viewModel, nodes);
            });
            return this;
        }

        /// <summary>
        /// The bounds of a node in graph coordinates, or null when it is not in the graph. The height is the
        /// node's drawn height; until it has rendered, the expectedHeight it was added with (0 if none).
        /// </summary>
        public NodeBounds GetNodeBounds(string id)
        {
            if (_viewModel is null) return null;
            var node = FindNode(id);
            if (node is null) return null;

            var el = FindNodeElement(id);
            return new NodeBounds
            {
                X      = Script.Write<double>("{0}.position.x", node),
                Y      = Script.Write<double>("{0}.position.y", node),
                Width  = el is object ? el.offsetWidth : Script.Write<double>("{0}.width || 0", node),
                Height = el is object ? el.offsetHeight : (_decorations.TryGetValue(id, out var d) ? d.ExpectedHeight : 0)
            };
        }

        /// <summary>
        /// Finds where a box of this size can go without overlapping a node: the given point if it is free,
        /// otherwise the first free place straight below it. A node that has not rendered yet, and was added
        /// without an expected height, counts as this size.
        /// Use it to place a node you are about to add next to the ones on screen.
        /// </summary>
        public PositionState FindFreePosition(double x, double y, double width, double height, double gap = 24)
        {
            var taken = new List<NodeBounds>();

            if (_viewModel is object)
            {
                foreach (var nodeId in Script.Write<string[]>("{0}.nodes.map(function (n) { return n.id; })", _viewModel.displayedGraph))
                {
                    var b = GetNodeBounds(nodeId);
                    if (b is null) continue;
                    if (b.Height <= 0) b.Height = height;
                    if (b.Width <= 0)  b.Width  = width;
                    taken.Add(b);
                }
            }

            for (int attempt = 0; attempt < 1000; attempt++)
            {
                NodeBounds hit = null;

                foreach (var b in taken)
                {
                    if (x < b.Right + gap && x + width + gap > b.X && y < b.Bottom + gap && y + height + gap > b.Y)
                    {
                        if (hit is null || b.Bottom > hit.Bottom) hit = b;
                    }
                }

                if (hit is null) break;
                y = hit.Bottom + gap;
            }

            return new PositionState { x = x, y = y };
        }

        private static string AccentClass(NodeAccent accent) => ACCENT_PREFIX + accent.ToString().ToLower();

        /// <summary>Runs on the next frame, unless the view has left the page by then: Baklava measures the editor it finds in the document, and throws when there is none.</summary>
        private void WhenNextDrawn(Action action)
        {
            WhenReady(() => window.requestAnimationFrame(_ => { if (_owner.isConnected) action(); }));
        }

        private void WhenReady(Action action)
        {
            if (_viewModel is object) action();
            else _whenMounted.Add(action);
        }

        private Node FindNode(string id) => Script.Write<Node>("{0}.findNodeById({1})", _viewModel.displayedGraph, id);

        private NodeInterface InterfaceOf(string nodeId, string name, bool isInput)
        {
            var node = FindNode(nodeId);
            if (node is null) throw new ArgumentException($"No node with id '{nodeId}' in the graph", nameof(nodeId));

            var intf = isInput
                ? Script.Write<NodeInterface>("{0}.inputs[{1}]", node, name)
                : Script.Write<NodeInterface>("{0}.outputs[{1}]", node, name);

            if (intf is null) throw new ArgumentException($"Node '{nodeId}' has no {(isInput ? "input" : "output")} named '{name}'", nameof(name));
            return intf;
        }

        private HTMLElement FindNodeElement(string id)
        {
            return Script.Write<HTMLElement>("{0}.querySelector('.node-container > .baklava-node[id=\"' + CSS.escape({1}) + '\"]')", _owner, id);
        }

        private NodeDecoration DecorationOf(string id)
        {
            if (!_decorations.TryGetValue(id, out var decoration))
            {
                decoration        = new NodeDecoration();
                _decorations[id] = decoration;
            }
            return decoration;
        }

        private void DecorateNow(string id)
        {
            var el = _viewModel is object ? FindNodeElement(id) : null;

            if (el is object) Decorate(id, el);
            else DecorateWhenRendered(id);
        }

        // Vue renders a node on its next flush, a microtask after the change; a frame callback runs after it and
        // before the paint, so the decoration lands in the same frame the node first shows in.
        private void DecorateWhenRendered(string id)
        {
            window.requestAnimationFrame(_ =>
            {
                if (_viewModel is null) return;
                var el = FindNodeElement(id);
                if (el is object) Decorate(id, el);
            });
        }

        private void Decorate(string id, HTMLElement el)
        {
            if (!_decorations.TryGetValue(id, out var decoration)) return;

            foreach (var cls in decoration.Classes)
            {
                if (!el.classList.contains(cls)) el.classList.add(cls);
            }

            if (decoration.Content is object && !el.contains(decoration.Content))
            {
                var content = el.querySelector(":scope > .__content").As<HTMLElement>();
                if (content is object) content.appendChild(decoration.Content);
            }

            if (decoration.Header is object && !el.contains(decoration.Header))
            {
                var title = el.querySelector(":scope > .__title").As<HTMLElement>();

                if (title is object)
                {
                    var menu = title.querySelector(":scope > .__menu").As<HTMLElement>();
                    if (menu is object) title.insertBefore(decoration.Header, menu);
                    else title.appendChild(decoration.Header);
                }
            }
        }

        // Baklava runs its renderNode hook after it renders or re-renders a node. A re-render patches the node's
        // class attribute when its own classes change (selected, dragging), so the classes are restated here;
        // the content and header elements are only re-attached if the node element was replaced.
        private void HookNodeRendering()
        {
            Action<string, HTMLElement> onRender = (id, el) => Decorate(id, el);
            Script.Write("{0}.hooks.renderNode.subscribe({1}, function (d) { if (d && d.node && d.el) { {2}(d.node.id, d.el); } return d; })", _viewModel, _owner, onRender);

            // A field in a node is named by a title alone, which is a tooltip rather than a name to a screen reader
            Action<string, HTMLElement> onInterface = (name, el) =>
            {
                foreach (HTMLElement field in el.querySelectorAll("input[title], textarea[title], select[title]")) field.setAttribute("aria-label", field.title);
            };
            Script.Write("{0}.hooks.renderInterface.subscribe({1}, function (d) { if (d && d.intf && d.el) { {2}(d.intf.name, d.el); } return d; })", _viewModel, _owner, onInterface);

            _owner.addEventListener("pointerdown", (Action<Event>)(e =>
            {
                var me = e.As<MouseEvent>();
                _pressedNodeId = null;
                if (me.button != 0) return;

                var target = e.target.As<HTMLElement>();
                if (target is null || target.closest(".__port, .__menu, .baklava-context-menu") is object) return;

                var nodeEl = target.closest(".node-container > .baklava-node").As<HTMLElement>();
                if (nodeEl is null) return;

                _pressedNodeId = nodeEl.id;
                _pressX        = me.clientX;
                _pressY        = me.clientY;
            }), true);

            _owner.addEventListener("pointerup", (Action<Event>)(e =>
            {
                var id = _pressedNodeId;
                _pressedNodeId = null;
                if (id is null) return;

                var me = e.As<MouseEvent>();
                if (Math.Abs(me.clientX - _pressX) > CLICK_SLOP || Math.Abs(me.clientY - _pressY) > CLICK_SLOP) return;

                _onNodeClick?.Invoke(this, id);
            }), true);

            // Baklava's shortcuts listen on its editor element, inside this one; stopping them on the way down keeps a
            // read-only view from deleting, undoing or pasting. Keys typed into a field inside a node still arrive.
            Action<Event> stopKeysWhenReadOnly = e =>
            {
                if (!_readOnly) return;
                var target = e.target.As<HTMLElement>();
                if (target is object && (target.isContentEditable || target.tagName == "INPUT" || target.tagName == "TEXTAREA" || target.tagName == "SELECT")) return;
                e.stopPropagation();
            };

            _owner.addEventListener("keydown", stopKeysWhenReadOnly, true);
            _owner.addEventListener("keyup",   stopKeysWhenReadOnly, true);
        }

        private void ApplyReadOnlySettings()
        {
            var settings = _viewModel.settings;

            if (_readOnly)
            {
                settings.palette     = new PalleteSettings() { enabled = false };
                settings.contextMenu = new ContextMenuSettings() { enabled = false, additionalItems = new ReadOnlyArray<ContextMenuItem>(new ContextMenuItem[0]) };
                settings.zoomToFit   = new ZoomToFitSettings() { paddingLeft = 50, paddingRight = 50, paddingTop = 70, paddingBottom = 50 };
                settings.toolbar     = new ToolbarSettings()
                {
                    enabled          = true,
                    commands         = new ReadOnlyArray<ToolbarCommand>(new[] { new ToolbarCommand() { command = ToolbarCommands.ZOOM_TO_FIT_GRAPH_COMMAND, title = "Zoom To Fit" } }),
                    subgraphCommands = new ReadOnlyArray<ToolbarCommand>(new ToolbarCommand[0])
                };
            }
            else
            {
                settings.palette     = new PalleteSettings() { enabled = true };
                settings.contextMenu = _editableContextMenu;
                settings.zoomToFit   = _editableZoomToFit;
                settings.toolbar     = _editableToolbar;
                ApplyZoomPadding();
            }

            window.setTimeout(_ => ReplaceToolbarIcons(), 15);
        }
    }
}
