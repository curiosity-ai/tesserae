using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TNT;
using Transpose;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// An architecture map: a system drawn as boxes inside boxes that open in place, like a set of drawers. The map starts at
    /// the top level; a double-click opens a box where it stands and lays out what is inside, the rest of the map moving aside.
    /// <para>
    /// Links are given between any two boxes, usually leaves (a file importing another), and drawn between the deepest open
    /// boxes on either side: links that land on the same pair are added up into one line whose width says how strong it is.
    /// Lines leaving an open box meet at a gateway dot on its border, lined up with the box they go to, and carry their label
    /// (HTTPS, SQL) where they cross between two areas of the map. Only the strong links inside a box shape its layout and are
    /// drawn, so a one-off import does not flatten it into a row; selecting a box brings back all of its own.
    /// </para>
    /// <para>
    /// A click selects a box and dims everything it does not connect to; a drag moves a box (and what is inside it), and an open
    /// box grows to hold whatever was dragged past its edge. Dragging the background pans, the wheel or a pinch zooms.
    /// <see cref="Changes"/> lights up what changed (lines added and removed, brighter for bigger changes, with new and gone
    /// links) and <see cref="OpenChanges"/> opens just the boxes needed to show it.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.BoxMap")]
    public sealed class BoxMap : IComponent, ISpecialCaseStyling
    {
        private const int    TABLE_ROWS    = 4;
        private const double ROOT_TOP      = 20;
        private const double OPEN_TOP      = 50;
        private const double SIDE_PAD      = 18;
        private const double OVERLAP_GAP   = 24;
        private const int    ANIMATION_MS  = 440;

        // Lazy rendering: only what is near the viewport, and big enough on screen to read, gets an element.
        private const double CULL_MARGIN   = 0.5;  // the drawn window reaches this many viewports past each edge
        private const double REDRAW_ZOOM   = 1.6;  // a zoom by more than this since the last draw redraws
        private const double MIN_BOX_W_PX  = 12;   // a box narrower than this on screen is not drawn
        private const double MIN_BOX_H_PX  = 4;    // ... nor one lower than this
        private const double MIN_TEXT_K    = 0.28; // below this zoom no text is readable, so none is drawn
        private const int    MAX_DRAWN     = 900;  // more boxes than this in the window and the smallest are folded instead
        private const double MIN_BRANCH_PX = 90;   // the lines inside an open box narrower than this on screen are not drawn

        private static int _instances;

        private readonly HTMLElement _container;
        private readonly HTMLElement _stage;
        private readonly HTMLElement _world;
        private readonly Element     _svg;
        private readonly HTMLElement _tip;
        private readonly HTMLElement _toolbar;
        private readonly HTMLElement _footer;
        private readonly HTMLElement _bottom;
        private readonly string      _markerPrefix;

        private BoxMapNode                       _root;
        private List<BoxMapLink>                 _links    = new List<BoxMapLink>();
        private Dictionary<string, BoxMapNode>   _byId     = new Dictionary<string, BoxMapNode>();
        private Dictionary<string, string[]>     _chains   = new Dictionary<string, string[]>();
        private Dictionary<string, int>          _leaves   = new Dictionary<string, int>();
        private HashSet<string>                  _quiet    = new HashSet<string>();  // quiet boxes and everything inside them
        private Dictionary<string, Layout>       _raw;
        private Dictionary<string, Rect>         _pos      = new Dictionary<string, Rect>();
        private readonly Dictionary<string, HTMLElement> _els = new Dictionary<string, HTMLElement>();
        private readonly HashSet<string>         _open     = new HashSet<string>();
        private readonly HashSet<string>         _startOpen = new HashSet<string>();
        private readonly HashSet<string>         _wide     = new HashSet<string>();
        private Dictionary<string, Point>        _placed   = new Dictionary<string, Point>();
        private string                           _storageKey;

        private Dictionary<string, ChangeSum>    _changes;
        private double                           _changeMax = 1;
        private List<BoxMapLink>                 _newLinks  = new List<BoxMapLink>();
        private List<BoxMapLink>                 _goneLinks = new List<BoxMapLink>();
        private List<string>                     _tour      = new List<string>(); // the changed leaves in the order a reader walks them
        private int                              _tourAt    = -1;
        private HTMLElement                      _tourBar;
        private HTMLElement                      _tourLabel;

        private double _cx, _cy, _k = 1;

        private bool                             _lazy = true;
        private Rect                             _window;      // the area elements exist for; null draws everything
        private double                           _windowK = 1; // the zoom it was drawn at
        private double                           _minW;        // the narrowest box drawn at that zoom, in world units
        private Rect                             _shown;       // what the viewport showed after the last camera change
        private uint                             _cullFrame;
        private bool                             _animateFresh;
        private readonly Dictionary<string, string> _html = new Dictionary<string, string>();
        private HashSet<string>                  _hot = new HashSet<string>();
        private List<Pair>                       _pairs;
        private Dictionary<string, Rect>         _pairsFor;
        private List<BoxMapLink>                 _pairsLinks;
        private string _sel;
        private bool   _busy;
        private bool   _mounted;
        private bool   _fitted;

        private Action<BoxMapNode>             _onSelect;
        private Action<BoxMapNode>             _onOpenLeaf;
        private Action<BoxMapNode, MouseEvent> _onContextMenu;
        private Action<BoxMapNode, bool>       _onToggle;

        private ResizeObserver _resizeObserver;

        /// <summary>Gets the element sizing helpers apply to.</summary>
        public HTMLElement StylingContainer => _container;

        /// <summary>The map sizes its own container.</summary>
        public bool PropagateStylesToWrapper => false;

        /// <summary>Creates an empty map; give it boxes with <see cref="Data"/>.</summary>
        public BoxMap()
        {
            _markerPrefix = "tss-boxmap-" + (++_instances);
            _svg          = document.createElementNS("http://www.w3.org/2000/svg", "svg");
            _svg.setAttribute("class", "tss-boxmap-edges");
            _world        = Div(Att("tss-boxmap-world"));
            _world.appendChild(_svg);
            _stage        = Div(Att("tss-boxmap-stage"), _world);
            _tip          = Div(Att("tss-boxmap-tip"));
            _footer       = Div(Att("tss-boxmap-footer"));
            _toolbar      = Div(Att("tss-boxmap-toolbar"));
            _bottom       = Div(Att("tss-boxmap-bottom"), _footer, _toolbar); // one row, so a wide footer shrinks instead of running under the buttons
            _container    = Div(Att("tss-boxmap"), _stage, _tip, _bottom);
            _container.tabIndex = 0;
            _container.setAttribute("role", "application");
            _container.setAttribute("aria-label", "Box map".t());

            BuildToolbar();
            HookInteractions();

            DomObserver.WhenMounted(_container, () =>
            {
                _mounted        = true;
                _resizeObserver = new ResizeObserver((entries, obs) => { if (!_fitted && _pos.Count > 0) FitAll(false); else ScheduleRedraw(false); });
                _resizeObserver.observe(_container);
                if (_root is object) Refresh(null, null, () => FitAll(false));
            });

            DomObserver.WhenRemoved(_container, () =>
            {
                _mounted = false;
                _resizeObserver?.unobserve(_container);
                _resizeObserver = null;
            });
        }

        /// <summary>Renders the map.</summary>
        public HTMLElement Render() => _container;

        // ------------------------------------------------------------------------------------------------ public API

        /// <summary>The root given to <see cref="Data"/>.</summary>
        public BoxMapNode Root => _root;

        /// <summary>The selected box, or null.</summary>
        public BoxMapNode Selected => _sel is object && _byId.TryGetValue(_sel, out var n) ? n : null;

        /// <summary>
        /// Draws <paramref name="root"/>'s tree with <paramref name="links"/> between its boxes. The root is the canvas: its
        /// children are what the map starts with. Links naming a box that is not in the tree are ignored. Boxes keep being
        /// open, and dragged boxes keep their place, when the new tree has them again.
        /// </summary>
        public BoxMap Data(BoxMapNode root, IEnumerable<BoxMapLink> links = null)
        {
            _root  = root ?? throw new ArgumentNullException(nameof(root));
            _byId  = new Dictionary<string, BoxMapNode>();
            _chains = new Dictionary<string, string[]>();
            _leaves = new Dictionary<string, int>();
            _quiet  = new HashSet<string>();

            Index(root, new List<string>());

            _links = (links ?? Enumerable.Empty<BoxMapLink>()).Where(l => _byId.ContainsKey(l.From) && _byId.ContainsKey(l.To) && l.From != l.To).ToList();

            _open.RemoveWhere(id => !_byId.ContainsKey(id));
            _open.Add(root.Id);
            foreach (var id in _startOpen)
            {
                if (_chains.TryGetValue(id, out var chain)) foreach (var a in chain) _open.Add(a);
            }
            if (_sel is object && !_byId.ContainsKey(_sel)) _sel = null;

            _changes = null;
            _newLinks.Clear();
            _goneLinks.Clear();
            _container.classList.remove("tss-boxmap-history");
            ResetTour();

            foreach (var el in _els.Values) el.remove();
            _els.Clear();
            _html.Clear();
            _pairs = null;

            if (_mounted) Refresh(null, null, () => FitAll(false));
            return this;
        }

        /// <summary>Opens boxes (and every box above them) once the map is drawn. Before <see cref="Data"/>, they open when it is.</summary>
        public BoxMap Open(params string[] ids)
        {
            foreach (var id in ids ?? Array.Empty<string>())
            {
                _startOpen.Add(id);
                if (!_chains.TryGetValue(id, out var chain)) continue;
                foreach (var a in chain) _open.Add(a);
            }

            if (_mounted && _root is object) Refresh(null, null);
            return this;
        }

        /// <summary>Closes a box and everything inside it.</summary>
        public BoxMap Close(string id)
        {
            if (!_byId.ContainsKey(id) || id == _root?.Id) return this;
            CloseTree(id);
            if (_mounted) Refresh(id, null);
            return this;
        }

        /// <summary>Closes every box back to the top level, and fits the map.</summary>
        public BoxMap CloseAll()
        {
            if (_root is null) return this;
            _open.Clear();
            _open.Add(_root.Id);
            _sel = null;
            if (_mounted) Refresh(null, null, () => FitAll(true));
            return this;
        }

        /// <summary>Whether a box is open.</summary>
        public bool IsOpen(string id) => _open.Contains(id) && CanOpen(id);

        /// <summary>Selects a box (null clears the selection): it and what it connects to stay bright, the rest dims.</summary>
        public BoxMap Select(string id)
        {
            _sel = id is object && _byId.ContainsKey(id) ? id : null;
            if (_sel is object && !Visible(_sel)) { foreach (var a in _chains[_sel].Take(_chains[_sel].Length - 1)) _open.Add(a); if (_mounted) Refresh(null, null); }
            else PaintSelection();
            return this;
        }

        /// <summary>Zooms and pans so the whole map is in view.</summary>
        public BoxMap Fit()
        {
            FitAll(true);
            return this;
        }

        /// <summary>
        /// Draws only what is near the viewport and large enough on screen to see (on by default): boxes far off screen, or
        /// smaller than a few pixels, get no element, text is left out while zoomed too far out to read it, and the lines
        /// inside an open box are left out while the box is small on screen. What is drawn follows the camera as it pans
        /// and zooms. Turn it off to keep an element for every visible box, for instance to print the map.
        /// </summary>
        public BoxMap LazyRendering(bool lazy = true)
        {
            _lazy = lazy;
            if (_mounted && _raw is object) Redraw(null);
            return this;
        }

        /// <summary>How many boxes have an element right now; with <see cref="LazyRendering"/> only those near the viewport.</summary>
        public int DrawnBoxes => _els.Count;

        /// <summary>Puts every dragged box back where the layout wants it.</summary>
        public BoxMap Tidy()
        {
            _placed.Clear();
            SavePlaced();
            if (_raw is object) { _pos = Place(); RenderNodes(); RenderEdges(); }
            return this;
        }

        /// <summary>
        /// Keeps where boxes were dragged to in the browser's local storage under <paramref name="key"/>, so a reload (or
        /// another map with the same key) puts them back. Positions are relative to the box they sit in.
        /// </summary>
        public BoxMap RememberPositions(string key)
        {
            _storageKey = key;
            _placed     = LoadPlaced();
            return this;
        }

        /// <summary>
        /// Lights up what changed. <paramref name="leaves"/> maps box ids (usually leaves) to what changed in them; every box
        /// above adds them up and shows <c>+added −removed</c>, glowing brighter the bigger its share. Boxes with no change dim.
        /// <paramref name="added"/> and <paramref name="removed"/> are links that appeared or went away: drawn in the accent
        /// colour, and dashed.
        /// </summary>
        public BoxMap Changes(IReadOnlyDictionary<string, BoxMapChange> leaves, IEnumerable<BoxMapLink> added = null, IEnumerable<BoxMapLink> removed = null)
        {
            if (leaves is null)
            {
                return ClearChanges();
            }

            _changes = new Dictionary<string, ChangeSum>();

            foreach (var kv in leaves)
            {
                if (!_chains.TryGetValue(kv.Key, out var chain)) continue;

                foreach (var id in chain)
                {
                    if (id == _root.Id) continue;
                    if (!_changes.TryGetValue(id, out var sum)) _changes[id] = sum = new ChangeSum();
                    sum.Added   += kv.Value.Added;
                    sum.Removed += kv.Value.Removed;
                    sum.Leaves.Add((kv.Key, kv.Value));
                }

            }

            // A box is new, gone or moved when every leaf under it is; anything else is a change to it.
            foreach (var sum in _changes.Values)
            {
                sum.IsNew     = sum.Leaves.All(l => l.Change.IsNew);
                sum.IsDeleted = sum.Leaves.All(l => l.Change.IsDeleted);
                sum.IsMoved   = sum.Leaves.All(l => l.Change.IsMoved);
            }

            _changeMax = Math.Max(1, _changes.Values.Select(c => (double)(c.Added + c.Removed)).DefaultIfEmpty(0).Max());
            _newLinks  = (added ?? Enumerable.Empty<BoxMapLink>()).Where(l => _byId.ContainsKey(l.From) && _byId.ContainsKey(l.To)).ToList();
            _goneLinks = (removed ?? Enumerable.Empty<BoxMapLink>()).Where(l => _byId.ContainsKey(l.From) && _byId.ContainsKey(l.To)).ToList();
            _container.classList.add("tss-boxmap-history");
            BuildTour();

            if (_mounted && _raw is object) { RenderNodes(); PaintSelection(); }
            return this;
        }

        /// <summary>Back to the map without changes.</summary>
        public BoxMap ClearChanges()
        {
            _changes = null;
            _newLinks.Clear();
            _goneLinks.Clear();
            _container.classList.remove("tss-boxmap-history");
            ResetTour();
            if (_mounted && _raw is object) { RenderNodes(); PaintSelection(); }
            return this;
        }

        /// <summary>
        /// Opens just enough boxes to show every change given to <see cref="Changes"/>: down to the changed leaves when there are
        /// at most <paramref name="maxLeaves"/> of them, to the boxes holding them otherwise. Then fits the map.
        /// </summary>
        public BoxMap OpenChanges(int maxLeaves = 30)
        {
            if (_changes is null) return this;

            var leaves  = _changes.Keys.Where(id => _byId[id].IsLeaf).ToList();
            var targets = leaves.Count <= maxLeaves ? leaves : leaves.Select(id => _byId[id].Parent.Id).Distinct().ToList();

            foreach (var t in targets) foreach (var a in _chains[t].Take(_chains[t].Length - 1)) _open.Add(a);

            if (_mounted) Refresh(null, null, () => FitAll(true));
            return this;
        }

        /// <summary>
        /// Selects a box and brings it into view with what is around it, opening the boxes above it. Unlike
        /// <see cref="Select"/>, the camera moves to it.
        /// </summary>
        public BoxMap Focus(string id)
        {
            if (id is null || _root is null || id == _root.Id || !_byId.ContainsKey(id)) return this;

            _sel = id;

            var opened = false;
            foreach (var a in _chains[id].Take(_chains[id].Length - 1)) opened |= _open.Add(a);

            if (!_mounted || _raw is null) return this;

            if (opened) Refresh(null, null, () => FocusCamera(id));
            else
            {
                PaintSelection();
                FocusCamera(id);
            }

            return this;
        }

        /// <summary>
        /// How many changed leaves <see cref="NextChange"/> walks through. They are ordered the way a change is read: what went
        /// away first, then what changed or moved, then what is new; within each, the leaves most depended on first.
        /// </summary>
        public int ChangeCount => _tour.Count;

        /// <summary>Where the walk through the changes is (0-based), or -1 before it started.</summary>
        public int ChangeIndex => _tourAt;

        /// <summary>Focuses the next changed leaf (n). After the last it starts again.</summary>
        public BoxMap NextChange() => FocusChange(_tour.Count == 0 ? -1 : (_tourAt + 1) % _tour.Count);

        /// <summary>Focuses the previous changed leaf (p). Before the first it goes to the last.</summary>
        public BoxMap PreviousChange() => FocusChange(_tour.Count == 0 ? -1 : (_tourAt <= 0 ? _tour.Count : _tourAt) - 1);

        /// <summary>Focuses the changed leaf at <paramref name="index"/> in the walk (see <see cref="ChangeCount"/>).</summary>
        public BoxMap FocusChange(int index)
        {
            if (index < 0 || index >= _tour.Count) return this;

            _tourAt = index;
            PaintTour();
            Focus(_tour[index]);
            _onSelect?.Invoke(Selected);
            return this;
        }

        /// <summary>Called with the selected box when the selection changes, or null when it is cleared.</summary>
        public BoxMap OnSelect(Action<BoxMapNode> handler)
        {
            _onSelect = handler;
            return this;
        }

        /// <summary>Called when a box with nothing inside (a file) is double-clicked: open it in an editor, show its diff.</summary>
        public BoxMap OnOpenLeaf(Action<BoxMapNode> handler)
        {
            _onOpenLeaf = handler;
            _container.classList.toggle("tss-boxmap-leaf-opens", handler is object);
            return this;
        }

        /// <summary>Called when a box is opened (true) or closed (false).</summary>
        public BoxMap OnToggle(Action<BoxMapNode, bool> handler)
        {
            _onToggle = handler;
            return this;
        }

        /// <summary>
        /// Called on a right-click with the box under the pointer (the root on the background) and the event, whose position a
        /// <see cref="ContextMenu"/> can be shown at. Without a handler the browser's own menu shows.
        /// </summary>
        public BoxMap OnContextMenu(Action<BoxMapNode, MouseEvent> handler)
        {
            _onContextMenu = handler;
            return this;
        }

        /// <summary>Puts <paramref name="component"/> in the bottom-left corner over the map: a caption, a timeline, a picker.</summary>
        public BoxMap Footer(IComponent component)
        {
            ClearChildren(_footer);
            if (component is object) _footer.appendChild(component.Render());
            return this;
        }

        /// <summary>Hides the zoom, Fit, Tidy and Close all buttons in the bottom-right corner.</summary>
        public BoxMap HideToolbar(bool hide = true)
        {
            _toolbar.classList.toggle("tss-boxmap-hidden", hide);
            return this;
        }

        // ------------------------------------------------------------------------------------------------ change tour

        // Gone first, then changed and moved, then new, as a change is read; within each, the leaves most depended on first.
        private void BuildTour()
        {
            var dependents = new Dictionary<string, double>();

            foreach (var l in _links.Concat(_newLinks).Concat(_goneLinks))
            {
                dependents[l.To] = (dependents.TryGetValue(l.To, out var w) ? w : 0) + l.Weight;
            }

            _tour = _changes.Where(kv => _byId[kv.Key].IsLeaf)
                            .Select(kv => kv)
                            .OrderBy(kv => kv.Value.IsDeleted ? 0 : kv.Value.IsNew ? 2 : 1)
                            .ThenByDescending(kv => dependents.TryGetValue(kv.Key, out var w) ? w : 0)
                            .ThenByDescending(kv => kv.Value.Added + kv.Value.Removed)
                            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => kv.Key)
                            .ToList();
            _tourAt = -1;
            PaintTour();
        }

        private void ResetTour()
        {
            _tour.Clear();
            _tourAt = -1;
            PaintTour();
        }

        private void PaintTour()
        {
            if (_tourBar is null) return;

            _tourBar.classList.toggle("tss-boxmap-hidden", _tour.Count == 0);
            _tourLabel.textContent = _tourAt < 0
                ? (_tour.Count == 1 ? "1 change".t() : string.Format("{0} changes".t(), _tour.Count))
                : string.Format("{0} of {1}".t(), _tourAt + 1, _tour.Count);
        }

        // ------------------------------------------------------------------------------------------------ tree

        private void Index(BoxMapNode node, List<string> above)
        {
            var chain = new List<string>(above) { node.Id };

            if (_byId.ContainsKey(node.Id)) throw new ArgumentException("Two boxes share the id " + node.Id);

            _byId[node.Id]   = node;
            _chains[node.Id] = chain.ToArray();

            if (node.Quiet || (node.Parent is object && _quiet.Contains(node.Parent.Id))) _quiet.Add(node.Id);

            var leaves = 0;

            foreach (var c in node.Children)
            {
                Index(c, chain);
                leaves += c.IsLeaf ? 1 : _leaves[c.Id];
            }

            _leaves[node.Id] = leaves;
        }

        private bool CanOpen(string id) => _byId.TryGetValue(id, out var n) && !n.IsLeaf;

        private bool Visible(string id)
        {
            var c = _chains[id];
            for (var i = 0; i < c.Length - 1; i++) if (!IsOpen(c[i])) return false;
            return true;
        }

        // The box a link end is drawn at: the first closed box on the way down to it.
        private string Rep(string id)
        {
            foreach (var a in _chains[id]) if (!IsOpen(a)) return a;
            return id;
        }

        private bool Contains(string outer, string inner) => Array.IndexOf(_chains[inner], outer) >= 0;

        // The box an area of the map is named after: two levels below the root. A label shows on an arrow between two areas.
        private string Zone(string id)
        {
            var c = _chains[id];
            return c[Math.Min(2, c.Length - 1)];
        }

        private bool IsQuiet(string id) => _quiet.Contains(id);

        private void CloseTree(string id)
        {
            _open.Remove(id);
            foreach (var c in _byId[id].Children) CloseTree(c.Id);
        }

        // ------------------------------------------------------------------------------------------------ layout

        private sealed class Layout
        {
            public string       Id;
            public double       X, Y, W, H;
            public List<Layout> Children;
        }

        private sealed class Rect
        {
            public double X, Y, W, H;
            public Rect(double x, double y, double w, double h) { X = x; Y = y; W = w; H = h; }
        }

        private sealed class Point
        {
            public double X, Y;
            public Point(double x, double y) { X = x; Y = y; }
        }

        private sealed class ChangeSum
        {
            public int  Added, Removed;
            public bool IsNew, IsDeleted, IsMoved;
            public readonly List<(string Id, BoxMapChange Change)> Leaves = new List<(string, BoxMapChange)>();
        }

        private (double W, double H) SizeOf(BoxMapNode n)
        {
            switch (n.Kind)
            {
                case BoxMapKind.Table:
                {
                    var c    = n.Columns.Count;
                    var rows = _wide.Contains(n.Id) ? c : Math.Min(c, TABLE_ROWS) + (c > TABLE_ROWS ? 1 : 0);
                    return (230, 34 + rows * 20 + 8);
                }
                case BoxMapKind.File:     return (Math.Min(260, Math.Max(120, n.Name.Length * 7.3 + 26)), 36);
                case BoxMapKind.Actor:    return (Math.Max(120, n.Name.Length * 10 + 48), 40);
                case BoxMapKind.External: return (184, 66);
                default:                  return (214, 76);
            }
        }

        // Every link becomes a layout link between two children of their lowest open common box. Only the strong ones shape
        // the layout: one-off imports would otherwise flatten it into a row.
        private Dictionary<string, List<BoxMapLayout.Link>> LayoutLinks(Dictionary<string, int> indexInParent)
        {
            var pairs = new Dictionary<string, (string Box, string S, string T, double W)>();

            foreach (var e in _links)
            {
                var a = _chains[e.From];
                var b = _chains[e.To];
                var i = 0;
                while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
                if (i == 0 || i >= a.Length || i >= b.Length) continue;

                var box = a[i - 1];
                if (!IsOpen(box) || !Visible(box)) continue;

                var key = a[i] + ">" + b[i];
                pairs[key] = pairs.TryGetValue(key, out var v) ? (v.Box, v.S, v.T, v.W + e.Weight) : (box, a[i], b[i], e.Weight);
            }

            var maxW = new Dictionary<string, double>();
            foreach (var p in pairs.Values) maxW[p.Box] = Math.Max(maxW.TryGetValue(p.Box, out var m) ? m : 0, p.W);

            // A weak link still places a box that has no other: a box connected only weakly is better beside what it uses
            // than packed away with the boxes that connect to nothing.
            var strong = new HashSet<string>();
            foreach (var p in pairs.Values)
            {
                var top = maxW[p.Box];
                if (top < 3 || p.W >= Math.Max(3, top * 0.06)) { strong.Add(p.S); strong.Add(p.T); }
            }

            var byBox = new Dictionary<string, List<BoxMapLayout.Link>>();

            foreach (var kv in pairs)
            {
                var e = kv.Value;
                var top = maxW[e.Box];
                if (top >= 3 && e.W < Math.Max(3, top * 0.06) && strong.Contains(e.S) && strong.Contains(e.T)) continue;
                if (pairs.TryGetValue(e.T + ">" + e.S, out var back) && back.W > e.W) continue;
                if (_byId[e.S].Quiet || _byId[e.T].Quiet) continue;

                if (!byBox.TryGetValue(e.Box, out var list)) byBox[e.Box] = list = new List<BoxMapLayout.Link>();
                list.Add(new BoxMapLayout.Link { S = indexInParent[e.S], T = indexInParent[e.T], W = e.W });
            }

            return byBox;
        }

        private void ComputeLayout()
        {
            var index = new Dictionary<string, int>();
            foreach (var n in _byId.Values) for (var i = 0; i < n.Children.Count; i++) index[n.Children[i].Id] = i;

            var links = LayoutLinks(index);
            _raw = new Dictionary<string, Layout>();

            Func<BoxMapNode, Layout> build = null;
            build = n =>
            {
                var l = new Layout { Id = n.Id };
                _raw[n.Id] = l;

                if (!IsOpen(n.Id))
                {
                    var (w, h) = SizeOf(n);
                    l.W = w;
                    l.H = h;
                    return l;
                }

                l.Children = n.Children.Select(build).ToList();

                var items = l.Children.Select(c => new BoxMapLayout.Item { W = c.W, H = c.H }).ToArray();
                var size  = BoxMapLayout.Arrange(items, links.TryGetValue(n.Id, out var ll) ? ll : new List<BoxMapLayout.Link>());
                var top   = n == _root ? ROOT_TOP : OPEN_TOP;

                for (var i = 0; i < items.Length; i++)
                {
                    l.Children[i].X = SIDE_PAD + items[i].X;
                    l.Children[i].Y = top + items[i].Y;
                }

                var (minW, _) = SizeOf(n);
                l.W = Math.Max(minW, size.W + SIDE_PAD * 2);
                l.H = size.H + top + SIDE_PAD;
                return l;
            };

            build(_root);
        }

        // The layout's positions, overridden by hand placements; boxes never overlap (the smaller one is pushed out the shortest
        // way), and an open box grows to hold whatever was dragged past its edge.
        private Dictionary<string, Rect> Place()
        {
            var rel = new Dictionary<string, Rect>();

            Action<Layout> fit = null;
            fit = n =>
            {
                var w   = n.W;
                var h   = n.H;
                var top = n.Id == _root.Id ? ROOT_TOP : OPEN_TOP;
                var rs  = new List<Rect>();

                foreach (var c in n.Children ?? new List<Layout>())
                {
                    fit(c);
                    var r = rel[c.Id];

                    if (_placed.TryGetValue(c.Id, out var m))
                    {
                        r.X = Math.Max(12, m.X);
                        r.Y = Math.Max(top, m.Y);
                    }
                    else
                    {
                        r.X = c.X;
                        r.Y = c.Y;
                    }

                    rs.Add(r);
                }

                if (_placed.Count > 0)
                {
                    for (var pass = 0; pass < 30; pass++)
                    {
                        var moved = false;

                        for (var i = 0; i < rs.Count; i++)
                        {
                            for (var j = i + 1; j < rs.Count; j++)
                            {
                                var A  = rs[i];
                                var B  = rs[j];
                                var ox = Math.Min(A.X + A.W, B.X + B.W) + OVERLAP_GAP - Math.Max(A.X, B.X);
                                var oy = Math.Min(A.Y + A.H, B.Y + B.H) + OVERLAP_GAP - Math.Max(A.Y, B.Y);
                                if (ox <= 0 || oy <= 0) continue;

                                var big   = A.W * A.H >= B.W * B.H ? A : B;
                                var small = big == A ? B : A;

                                if (ox < oy) small.X += small.X + small.W / 2 >= big.X + big.W / 2 ? ox : -ox;
                                else small.Y += small.Y + small.H / 2 >= big.Y + big.H / 2 ? oy : -oy;

                                small.X = Math.Max(12, small.X);
                                small.Y = Math.Max(top, small.Y);
                                moved   = true;
                            }
                        }

                        if (!moved) break;
                    }
                }

                foreach (var r in rs)
                {
                    w = Math.Max(w, r.X + r.W + SIDE_PAD);
                    h = Math.Max(h, r.Y + r.H + SIDE_PAD);
                }

                rel[n.Id] = new Rect(n.X, n.Y, w, h);
            };

            fit(_raw[_root.Id]);

            var p = new Dictionary<string, Rect>();

            Action<Layout, double, double> walk = null;
            walk = (n, ox, oy) =>
            {
                var r = rel[n.Id];
                var x = ox + r.X;
                var y = oy + r.Y;
                p[n.Id] = new Rect(x, y, r.W, r.H);
                foreach (var c in n.Children ?? new List<Layout>()) walk(c, x, y);
            };

            walk(_raw[_root.Id], 0, 0);
            return p;
        }

        // ------------------------------------------------------------------------------------------------ drawing

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
        }

        private static string Kilo(double n) => n >= 1000 ? (Math.Round(n / 100) / 10).ToString() + "k" : Math.Round(n).ToString();

        private static string F(double v) => (Math.Round(v * 10) / 10).ToString();

        private string ChangeHtml(string id)
        {
            if (_changes is null || !_changes.TryGetValue(id, out var c)) return "";
            return "<i class=\"tss-boxmap-delta\">" + Esc(ChangeText(c)) + "</i>";
        }

        // A change is named in words, not only by its colour: new, gone and moved say so, the rest counts lines.
        private static string ChangeText(ChangeSum c)
        {
            if (c.IsNew)     return "new".t() + " +" + Kilo(c.Added);
            if (c.IsDeleted) return "gone".t() + " −" + Kilo(c.Removed);
            if (c.IsMoved)   return c.Added + c.Removed == 0 ? "moved".t() : "moved".t() + " +" + Kilo(c.Added) + " −" + Kilo(c.Removed);
            return "+" + Kilo(c.Added) + " −" + Kilo(c.Removed);
        }

        private string TableHtml(BoxMapNode n)
        {
            var all  = _wide.Contains(n.Id);
            var cols = all ? n.Columns : n.Columns.Take(TABLE_ROWS).ToList();
            var sb   = new StringBuilder();

            sb.Append("<div class=\"tss-boxmap-th\">").Append(Esc(n.Name)).Append("</div>");

            foreach (var c in cols)
            {
                var key = c.Key == BoxMapColumnKey.Primary ? "<i class=\"tss-boxmap-key\">PK</i>" : c.Key == BoxMapColumnKey.Foreign ? "<i class=\"tss-boxmap-key\">FK</i>" : "";
                sb.Append("<div class=\"tss-boxmap-tr\"><span>").Append(key).Append(Esc(c.Name)).Append("</span><em>").Append(Esc(c.Type)).Append("</em></div>");
            }

            if (!all && n.Columns.Count > TABLE_ROWS) sb.Append("<div class=\"tss-boxmap-tr tss-boxmap-more\">").Append(Esc(string.Format("{0} more".t(), n.Columns.Count - TABLE_ROWS))).Append("</div>");

            return sb.ToString();
        }

        private string NodeHtml(BoxMapNode n)
        {
            if (n.Kind == BoxMapKind.Table) return TableHtml(n) + ChangeHtml(n.Id);

            var summary = n.Kind == BoxMapKind.File || n.Kind == BoxMapKind.Actor || string.IsNullOrEmpty(n.Summary) ? "" : "<span class=\"tss-boxmap-summary\">" + Esc(n.Summary) + "</span>";
            var head    = "<b class=\"tss-boxmap-name\">" + Esc(n.Name) + "</b>" + summary;

            if (_changes is object && _changes.ContainsKey(n.Id)) return head + ChangeHtml(n.Id);

            var badge = CanOpen(n.Id) && !IsOpen(n.Id) ? n.Badge ?? Kilo(_leaves[n.Id]) : n.IsLeaf ? n.Badge : null;
            return head + (string.IsNullOrEmpty(badge) ? "" : "<i class=\"tss-boxmap-count\">" + Esc(badge) + "</i>");
        }

        private static string KindClass(BoxMapKind kind)
        {
            switch (kind)
            {
                case BoxMapKind.System:    return "tss-boxmap-system";
                case BoxMapKind.Container: return "tss-boxmap-container";
                case BoxMapKind.Datastore: return "tss-boxmap-datastore";
                case BoxMapKind.Actor:     return "tss-boxmap-actor";
                case BoxMapKind.Outside:   return "tss-boxmap-outside";
                case BoxMapKind.External:  return "tss-boxmap-external";
                case BoxMapKind.File:      return "tss-boxmap-file";
                case BoxMapKind.Table:     return "tss-boxmap-table";
                default:                   return "tss-boxmap-group";
            }
        }

        private void RenderNodes()
        {
            var live  = new HashSet<string>();
            var bare  = Bare;
            var added = document.createDocumentFragment();

            foreach (var kv in _pos)
            {
                var id = kv.Key;
                if (id == _root.Id) continue;

                var r = kv.Value;
                if (!Drawn(r)) continue;
                live.Add(id);

                var n     = _byId[id];
                var fresh = false;

                if (!_els.TryGetValue(id, out var el))
                {
                    el = Div(Att("tss-boxmap-node"));
                    el.setAttribute("data-id", id);
                    _els[id] = el;

                    // Only a box that appears because its parent opened grows out of it; one scrolled into view is just there.
                    if (_animateFresh && n.Parent != _root && _pos.TryGetValue(n.Parent.Id, out var par))
                    {
                        _world.insertBefore(el, _svg); // laid out at its start position before it moves, so not batched
                        fresh = true;
                        el.className = "tss-boxmap-node tss-boxmap-new";
                        SetBox(el, new Rect(par.X + 20, par.Y + OPEN_TOP, r.W, r.H));
                    }
                }

                ChangeSum cg = null;
                var changed = _changes is object && _changes.TryGetValue(id, out cg);
                var heat    = changed ? Math.Min(1, Math.Log10(1 + cg.Added + cg.Removed) / Math.Log10(1 + _changeMax)) : 0;
                var open    = IsOpen(id);
                var folded  = false;

                if (open && _lazy)
                {
                    foreach (var c in n.Children)
                    {
                        if (_pos.TryGetValue(c.Id, out var cr) && !BigEnough(cr)) { folded = true; break; }
                    }
                }

                el.style.setProperty("--tss-boxmap-heat", (Math.Round(heat * 100) / 100).ToString());

                el.className = "tss-boxmap-node " + KindClass(n.Kind)
                             + (changed ? " tss-boxmap-changed" : "")
                             + (changed && cg.IsNew ? " tss-boxmap-added" : "")
                             + (changed && cg.IsDeleted ? " tss-boxmap-removed" : "")
                             + (changed && cg.IsMoved ? " tss-boxmap-moved" : "")
                             + (open ? " tss-boxmap-open" : "")
                             + (CanOpen(id) && !open ? " tss-boxmap-can-open" : "")
                             + (folded ? " tss-boxmap-folded" : "")
                             + (bare ? " tss-boxmap-bare" : "")
                             + (fresh ? " tss-boxmap-new" : "")
                             + (_hot.Contains(id) ? " tss-boxmap-hot" : "")
                             + (_sel == id ? " tss-boxmap-selected" : "");
                el.style.zIndex = _chains[id].Length.ToString();

                var html = bare ? "" : NodeHtml(n);

                if (!_html.TryGetValue(id, out var drawn) || drawn != html)
                {
                    el.innerHTML = html;
                    _html[id]    = html;
                }

                if (el.parentElement is null) added.appendChild(el);

                if (fresh)
                {
                    var _ = el.offsetWidth; // the start position is laid out first, so moving to the end position animates
                    el.classList.remove("tss-boxmap-new");
                }

                SetBox(el, r);
            }

            _world.insertBefore(added, _svg);

            foreach (var id in _els.Keys.ToList())
            {
                if (live.Contains(id)) continue;
                _els[id].remove();
                _els.Remove(id);
                _html.Remove(id);
            }
        }

        private static void SetBox(HTMLElement el, Rect r)
        {
            el.style.left   = F(r.X) + "px";
            el.style.top    = F(r.Y) + "px";
            el.style.width  = F(r.W) + "px";
            el.style.height = F(r.H) + "px";
        }

        private sealed class Pair
        {
            public string          A, B;
            public int             AB, BA;
            public double          W;
            public HashSet<string> Labels = new HashSet<string>();
        }

        // Cached until the boxes on screen change: every link resolves to the boxes it is drawn between once, not on every draw.
        private List<Pair> VisibleLinks()
        {
            if (_pairs is object && ReferenceEquals(_pairsFor, _pos) && ReferenceEquals(_pairsLinks, _links)) return _pairs;

            var reps = new Dictionary<string, string>();

            Action<BoxMapNode, string> walk = null;
            walk = (n, closed) =>
            {
                reps[n.Id] = closed ?? n.Id;
                var below = closed ?? (IsOpen(n.Id) ? null : n.Id);
                foreach (var c in n.Children) walk(c, below);
            };
            walk(_root, null);

            var m = new Dictionary<string, Pair>();

            foreach (var e in _links)
            {
                var s = reps[e.From];
                var t = reps[e.To];
                if (s == t || !_pos.ContainsKey(s) || !_pos.ContainsKey(t)) continue;
                if ((IsOpen(s) && Contains(s, t)) || (IsOpen(t) && Contains(t, s))) continue;

                var fwd = string.Compare(s, t, StringComparison.Ordinal) < 0;
                var k   = fwd ? s + "|" + t : t + "|" + s;

                if (!m.TryGetValue(k, out var v)) m[k] = v = new Pair { A = fwd ? s : t, B = fwd ? t : s };
                if (fwd) v.AB++; else v.BA++;
                v.W += e.Weight;
                if (!string.IsNullOrEmpty(e.Label)) v.Labels.Add(e.Label);
            }

            _pairs      = m.Values.ToList();
            _pairsFor   = _pos;
            _pairsLinks = _links;
            return _pairs;
        }

        // ------------------------------------------------------------------------------------------------ lazy rendering

        // The part of the map the viewport shows, in map coordinates, widened by margin viewports on every side.
        private Rect ViewRect(double margin)
        {
            var vw = _container.clientWidth;
            var vh = _container.clientHeight;
            if (vw == 0 || vh == 0) return null;

            var w = vw / _k;
            var h = vh / _k;
            return new Rect(-_cx / _k - w * margin, -_cy / _k - h * margin, w * (1 + 2 * margin), h * (1 + 2 * margin));
        }

        private static bool Same(Rect a, Rect b) => Math.Abs(a.X - b.X) < 0.01 && Math.Abs(a.Y - b.Y) < 0.01 && Math.Abs(a.W - b.W) < 0.01 && Math.Abs(a.H - b.H) < 0.01;

        private static bool Intersects(Rect a, Rect b) => a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

        private static bool Covers(Rect outer, Rect inner) => inner.X >= outer.X && inner.Y >= outer.Y && inner.X + inner.W <= outer.X + outer.W && inner.Y + inner.H <= outer.Y + outer.H;

        private static Rect Union(Rect a, Rect b)
        {
            var x = Math.Min(a.X, b.X);
            var y = Math.Min(a.Y, b.Y);
            return new Rect(x, y, Math.Max(a.X + a.W, b.X + b.W) - x, Math.Max(a.Y + a.H, b.Y + b.H) - y);
        }

        private bool BigEnough(Rect r) => !_lazy || (r.W * _k >= MIN_BOX_W_PX && r.H * _k >= MIN_BOX_H_PX && r.W >= _minW);

        // Sets the drawn window, and how narrow a box in it may be so that no more than MAX_DRAWN of them are drawn.
        private void SetWindow(Rect window)
        {
            _window  = window;
            _windowK = _k;
            _minW    = 0;

            if (window is null) return;

            var widths = new List<double>();

            foreach (var kv in _pos)
            {
                var r = kv.Value;
                if (kv.Key != _root.Id && Intersects(r, window) && BigEnough(r)) widths.Add(r.W);
            }

            if (widths.Count <= MAX_DRAWN) return;

            widths.Sort((a, b) => b.CompareTo(a));
            _minW = widths[MAX_DRAWN] + 0.5; // ties fold together, so a row of equal boxes is never half drawn
        }

        private bool Drawn(Rect r) => !_lazy || _window is null || (Intersects(r, _window) && BigEnough(r));

        private bool Bare => _lazy && _k < MIN_TEXT_K;

        // The box a link's curve can reach: its two ends, plus how far a curve bends out of them.
        private static Rect CurveBounds(double[] a, double[] b) => new Rect(Math.Min(a[0], b[0]) - 160, Math.Min(a[1], b[1]) - 160, Math.Abs(a[0] - b[0]) + 320, Math.Abs(a[1] - b[1]) + 320);

        private bool OnScreen(double[] a, double[] b) => !_lazy || _window is null || Intersects(CurveBounds(a, b), _window);

        // Called after every camera change: draws again only once the viewport leaves the drawn window, or the zoom moved
        // far enough that a different set of boxes is big enough to draw. At most once per frame.
        private void ScheduleRedraw(bool ease)
        {
            var previous = _shown;
            _shown = ViewRect(0);

            if (!_lazy || !_mounted || _raw is null || _shown is null || _cullFrame != 0) return;

            var zoom = _k / _windowK;
            if (_window is object && Covers(_window, _shown) && zoom < REDRAW_ZOOM && zoom > 1 / REDRAW_ZOOM && (_k < MIN_TEXT_K) == (_windowK < MIN_TEXT_K)) return;

            // An eased move keeps what the viewport shows now until the move has ended, so nothing vanishes mid-way.
            var also = ease ? previous : null;

            _cullFrame = window.requestAnimationFrame(_ =>
            {
                _cullFrame = 0;
                Redraw(also);
                if (also is object) window.setTimeout(__ => Redraw(null), ANIMATION_MS + 20);
            });
        }

        private void Redraw(Rect also)
        {
            if (_raw is null) return;

            var w = _lazy ? ViewRect(CULL_MARGIN) : null;
            SetWindow(w is object && also is object ? Union(w, also) : w);
            RenderNodes();
            RenderEdges();
        }

        private string CommonBox(string a, string b)
        {
            var A = _chains[a];
            var B = _chains[b];
            var i = 0;
            while (i < A.Length && i < B.Length && A[i] == B[i]) i++;
            return A[i - 1];
        }

        private static double[] Side(Rect r, Rect other)
        {
            var cx = r.X + r.W / 2;
            var cy = r.Y + r.H / 2;
            var oy = other.Y + other.H / 2;

            if (other.X >= r.X + r.W) return new[] { r.X + r.W, cy, 1, 0 };
            if (other.X + other.W <= r.X) return new[] { r.X, cy, -1, 0 };
            return oy > cy ? new[] { cx, r.Y + r.H, 0, 1 } : new[] { cx, r.Y, 0, -1 };
        }

        private static (string D, double MX, double MY) Curve(double x1, double y1, double dx1, double dy1, double x2, double y2, double dx2, double dy2)
        {
            var d = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            var c = Math.Max(24, Math.Min(160, d / 2.4));
            var p = new[] { x1, y1, x1 + dx1 * c, y1 + dy1 * c, x2 + dx2 * c, y2 + dy2 * c, x2, y2 };

            return ("M" + F(p[0]) + "," + F(p[1]) + " C" + F(p[2]) + "," + F(p[3]) + " " + F(p[4]) + "," + F(p[5]) + " " + F(p[6]) + "," + F(p[7]),
                    0.125 * p[0] + 0.375 * p[2] + 0.375 * p[4] + 0.125 * p[6],
                    0.125 * p[1] + 0.375 * p[3] + 0.375 * p[5] + 0.125 * p[7]);
        }

        // A gateway: the point on an open box's border where its lines to one neighbour leave, lined up with that neighbour.
        private double[] Port(string box, string other)
        {
            var r = _pos[box];
            var o = _pos[other];
            var s = Side(r, o);

            if (s[2] != 0) return new[] { s[0], Math.Max(r.Y + OPEN_TOP, Math.Min(r.Y + r.H - 16, o.Y + o.H / 2)), s[2], 0 };
            return new[] { Math.Max(r.X + 20, Math.Min(r.X + r.W - 20, o.X + o.W / 2)), s[1], 0, s[3] };
        }

        private sealed class Trunk
        {
            public string          Key, Box, A, B;
            public int             AB, BA;
            public double          W;
            public bool            Quiet;  // shows only with a selection at one of its ends
            public RouteSet        Routes; // see RoutesOf
            public HashSet<string> Labels = new HashSet<string>();
            public HashSet<string> Ends   = new HashSet<string>();
        }

        private sealed class Branch
        {
            public string   Key, N, Box, Other;
            public Trunk    Trunk;
            public double   W;
            public RouteSet Routes;
        }

        // The lines inside one open box.
        private sealed class Inside
        {
            public string       Box;
            public double       Distance;
            public List<Trunk>  Trunks   = new List<Trunk>();
            public List<Branch> Branches = new List<Branch>();
        }

        // Every visible link becomes one trunk between the two children of its lowest common box, plus thin branches inside
        // the open boxes on either side, from the box it really starts at to the gateway.
        private List<Inside> _bundles;
        private List<Pair>   _bundlesFor;

        // Cached with the links they are made of.
        private List<Inside> Bundles()
        {
            var pairs = VisibleLinks();
            if (_bundles is object && ReferenceEquals(_bundlesFor, pairs)) return _bundles;

            _bundles    = MakeBundles(pairs);
            _bundlesFor = pairs;
            return _bundles;
        }

        private List<Inside> MakeBundles(List<Pair> pairs)
        {
            var trunks   = new Dictionary<string, Trunk>();
            var branches = new Dictionary<string, Branch>();

            foreach (var e in pairs)
            {
                var A = _chains[e.A];
                var B = _chains[e.B];
                var i = 0;
                while (A[i] == B[i]) i++;

                var ca  = A[i];
                var cb  = B[i];
                var fwd = string.Compare(ca, cb, StringComparison.Ordinal) < 0;
                var k   = fwd ? ca + "|" + cb : cb + "|" + ca;

                if (!trunks.TryGetValue(k, out var t)) trunks[k] = t = new Trunk { Key = k, Box = A[i - 1], A = fwd ? ca : cb, B = fwd ? cb : ca };

                if (fwd) { t.AB += e.AB; t.BA += e.BA; }
                else     { t.AB += e.BA; t.BA += e.AB; }

                t.W += e.W;
                foreach (var l in e.Labels) t.Labels.Add(l);
                t.Ends.Add(e.A);
                t.Ends.Add(e.B);

                foreach (var (n, box, other) in new[] { (e.A, ca, cb), (e.B, cb, ca) })
                {
                    if (n == box) continue;
                    var bk = n + "|" + box + "|" + other;
                    if (!branches.TryGetValue(bk, out var br)) branches[bk] = br = new Branch { Key = bk, N = n, Box = box, Other = other, Trunk = t };
                    br.W += e.W;
                }
            }

            var inside = new Dictionary<string, Inside>();

            Func<string, Inside> of = box =>
            {
                if (!inside.TryGetValue(box, out var found)) inside[box] = found = new Inside { Box = box };
                return found;
            };

            foreach (var t in trunks.Values) of(t.Box).Trunks.Add(t);
            foreach (var br in branches.Values) of(br.Box).Branches.Add(br);

            // Inside a box only its strong connections show, and utility hubs stay silent, until something is selected.
            foreach (var b in inside.Values)
            {
                double most = 0;
                foreach (var t in b.Trunks) most = Math.Max(most, t.W);
                foreach (var t in b.Trunks) t.Quiet = IsQuiet(t.A) || IsQuiet(t.B) || (b.Box != _root.Id && t.W < most * 0.15);
            }

            return inside.Values.ToList();
        }

        private HashSet<string> HotSet()
        {
            var s = new HashSet<string> { _sel };
            foreach (var e in VisibleLinks())
            {
                if (e.A == _sel) s.Add(e.B);
                if (e.B == _sel) s.Add(e.A);
            }
            foreach (var id in _chains[_sel]) s.Add(id);
            return s;
        }

        private double[] End(string box, string other) => IsOpen(box) ? Port(box, other) : Side(_pos[box], _pos[other]);

        // ------------------------------------------------------------------------------------------------ routes

        // The lines inside one open box and what finds them a way.
        private sealed class RouteSet
        {
            public string                       Key;
            public string                       Box;
            public object                       Of;     // the routes of the layout it belongs to
            public double                       X, Y;   // the box's corner
            public string                       Shape;  // what its lines were found for; null once one of them was dropped
            public List<double[]>               Boxes, Around;
            public Dictionary<string, int>      Index  = new Dictionary<string, int>();
            public Dictionary<string, double[]> Points = new Dictionary<string, double[]>();
            public Dictionary<string, string[]> Ends   = new Dictionary<string, string[]>();

            private BoxMapRouter _router;
            public  BoxMapRouter Router
            {
                get
                {
                    if (_router is null) _router = new BoxMapRouter(Boxes, Around);
                    return _router;
                }
            }
        }

        private const double ROUTE_NOW_MS  = 25; // of routing within one drawing
        private const double ROUTE_TURN_MS = 25; // and in each turn after it
        private const int    ROUTE_TURNS   = 10; // at most before what was found is drawn

        private Dictionary<string, RouteSet> _routes; // by the box, and by where in it the boxes an end sits in are open
        private List<Pair>                   _routesFor;
        private HashSet<string>              _routed;     // the boxes whose lines have been found
        private HashSet<string>              _waiting = new HashSet<string>(); // the ones that are still to come
        private List<Inside>                 _due     = new List<Inside>();    // and their lines, the nearest first
        private double                       _routeTimer;
        private Dictionary<string, RouteSet> _lastRoutes; // from the layout before, for the boxes that look the same in this one
        private Dictionary<string, RouteSet> _keptRoutes; // while a box is dragged: the lines that do not touch it

        private RouteSet RoutesOf(Trunk t)
        {
            if (t.Routes is null || !ReferenceEquals(t.Routes.Of, _routes)) t.Routes = Routes(t.Box, t.Box, t.Box);
            return t.Routes;
        }

        private RouteSet RoutesOf(Branch br)
        {
            if (br.Routes is null || !ReferenceEquals(br.Routes.Of, _routes)) br.Routes = Routes(br.Box, _byId[br.N].Parent.Id, br.Box);
            return br.Routes;
        }

        // The boxes to go around are the ones inside `box`. One that holds an end is open, so it is what is inside it that counts.
        private RouteSet Routes(string box, string insideA, string insideB)
        {
            var key = box + "|" + (insideA == box ? "" : insideA) + "|" + (insideB == box ? "" : insideB);
            if (_routes.TryGetValue(key, out var found)) return found;

            var set    = new RouteSet { Key = key, Box = box, Of = _routes };
            var boxes  = new List<double[]>();
            var sits   = new List<double[]>();
            var around = new HashSet<string>(_chains[insideA]);
            foreach (var id in _chains[insideB]) around.Add(id);

            Action<BoxMapNode> collect = null;
            collect = n =>
            {
                var on = n != _root && _pos.TryGetValue(n.Id, out var p) ? new[] { p.X, p.Y, p.X + p.W, p.Y + p.H } : null;

                foreach (var c in n.Children)
                {
                    if (!_pos.TryGetValue(c.Id, out var r)) continue;
                    if (around.Contains(c.Id)) { collect(c); continue; }
                    set.Index[c.Id] = boxes.Count;
                    boxes.Add(new[] { r.X, r.Y, r.W, r.H });
                    sits.Add(on);
                }
            };
            collect(_byId[box]);

            if (_keptRoutes is object && _keptRoutes.TryGetValue(key, out var kept))
            {
                set.Points = kept.Points;
                set.Ends   = kept.Ends;
                set.Shape  = kept.Shape;
            }

            if (box != _root.Id && _pos.TryGetValue(box, out var at)) { set.X = at.X; set.Y = at.Y; }
            set.Boxes  = boxes;
            set.Around = sits;
            _routes[key] = set;
            return set;
        }

        private static BoxMapRouter.End RouteEnd(RouteSet set, string box, double[] at, bool isFixed)
            => new BoxMapRouter.End { Box = set.Index.TryGetValue(box, out var i) ? i : -1, X = at[0], Y = at[1], DX = at[2], DY = at[3], Fixed = isFixed };

        private BoxMapRouter.Line TrunkLine(RouteSet set, Trunk t) => new BoxMapRouter.Line
        {
            Key = t.Key,
            A   = RouteEnd(set, t.A, End(t.A, t.B), IsOpen(t.A)),
            B   = RouteEnd(set, t.B, End(t.B, t.A), IsOpen(t.B)),
        };

        private BoxMapRouter.Line BranchLine(RouteSet set, Branch br)
        {
            var pe = End(br.Box, br.Other);
            var s  = Side(_pos[br.N], new Rect(pe[0] - 1, pe[1] - 1, 2, 2));

            return new BoxMapRouter.Line
            {
                Key = br.Key,
                A   = RouteEnd(set, br.N, s, false),
                B   = RouteEnd(set, br.Box, new[] { pe[0], pe[1], -pe[2], -pe[3] }, true),
            };
        }

        // Finds every line of an open box that shows without a selection in one go, so that they keep clear of each other and
        // stay where they are when something is selected. A line only a selection brings up is found on its own when it is
        // drawn. An open box waits until its lines are on screen and big enough to be drawn, and with many of them only as many
        // are done at once as fit in ROUTE_NOW_MS, the nearest first; the rest follow in short turns. A line that is not found
        // yet is not drawn, rather than drawn somewhere it would then jump from.
        private void RouteLines(List<Inside> inside)
        {
            if (_routes is null || !ReferenceEquals(_routesFor, _pairs))
            {
                _lastRoutes = _routes ?? _lastRoutes;
                _routes     = new Dictionary<string, RouteSet>();
                _routesFor  = _pairs;
                _routed     = new HashSet<string>();
            }

            var queue = inside.Where(b => !_routed.Contains(b.Box) && InWindow(b.Box) && (b.Trunks.Any(t => !t.Quiet && Shows(t)) || b.Branches.Any(br => !br.Trunk.Quiet && Shows(br)))).ToList();
            foreach (var b in queue) b.Distance = _moving is object && Contains(b.Box, _moving) ? -1 : Distance(b.Box);
            queue.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            // What looks as it did before the layout changed keeps its lines at once, so dropping a box does not blink the rest.
            _due = _lastRoutes is null ? queue : queue.Where(b => !RouteBox(b, onlyKnown: true)).ToList();
            RouteFor(_lazy ? ROUTE_NOW_MS : double.MaxValue);

            _waiting = new HashSet<string>();
            foreach (var d in _due) _waiting.Add(d.Box);
            if (_due.Count == 0) _lastRoutes = null;

            if (_due.Count > 0 && _routeTimer == 0) NextRoutes(0);
        }

        // Routes box after box until the time is up: always one, however long it takes.
        private void RouteFor(double ms)
        {
            var until = window.performance.now() + ms;
            var done  = 0;

            while (done < _due.Count && (done == 0 || window.performance.now() < until)) RouteBox(_due[done++], onlyKnown: false);

            _due = _due.Skip(done).ToList();
        }

        // Drawing costs about as much as a turn of routing, so what was found is drawn when all of it is there, and now and
        // then on the way.
        private void NextRoutes(int turn)
        {
            var routes = _routes;

            _routeTimer = window.setTimeout(_ =>
            {
                _routeTimer = 0;
                if (!_mounted || _raw is null || _due.Count == 0) return;

                // Laid out again in the meantime, and not drawn yet: the drawing starts over.
                if (!ReferenceEquals(routes, _routes)) { NextRoutes(0); return; }
                if (!ReferenceEquals(_routesFor, _pairs) || !ReferenceEquals(_pairsFor, _pos)) return;

                RouteFor(ROUTE_TURN_MS);
                if (_due.Count == 0) _lastRoutes = null;

                if (_due.Count > 0 && turn < ROUTE_TURNS) NextRoutes(turn + 1);
                else RenderEdges();
            }, 0);
        }

        // False when only known lines will do and some of the box's are not.
        private bool RouteBox(Inside due, bool onlyKnown)
        {
            var groups = new Dictionary<RouteSet, List<BoxMapRouter.Line>>();

            Action<RouteSet, BoxMapRouter.Line, string[]> add = (set, line, ends) =>
            {
                if (set.Points.ContainsKey(line.Key)) return;
                set.Ends[line.Key] = ends;
                if (!groups.TryGetValue(set, out var list)) groups[set] = list = new List<BoxMapRouter.Line>();
                list.Add(line);
            };

            foreach (var t in due.Trunks)
            {
                if (t.Quiet) continue;
                var set = RoutesOf(t);
                add(set, TrunkLine(set, t), new[] { t.A, t.B });
            }

            foreach (var br in due.Branches)
            {
                if (br.Trunk.Quiet) continue;
                var set = RoutesOf(br);
                add(set, BranchLine(set, br), new[] { br.N, br.Box, br.Other });
            }

            foreach (var kv in groups)
            {
                if (kv.Key.Points.Count == 0 && kv.Key.Shape is null) kv.Key.Shape = Shape(kv.Key, kv.Value);
                if (onlyKnown && !Known(kv.Key, out _)) return false;
            }

            _routed.Add(due.Box);

            foreach (var kv in groups)
            {
                var set = kv.Key;

                if (Known(set, out var last))
                {
                    foreach (var line in kv.Value) set.Points[line.Key] = Moved(last.Points[line.Key], set.X - last.X, set.Y - last.Y);
                    continue;
                }

                set.Router.RouteAll(kv.Value);
                foreach (var line in kv.Value) set.Points[line.Key] = line.Points;
            }

            return true;
        }

        private bool Known(RouteSet set, out RouteSet last)
        {
            last = null;
            return set.Points.Count == 0 && set.Shape is object && _lastRoutes is object && _lastRoutes.TryGetValue(set.Key, out last) && last.Shape == set.Shape;
        }

        // What the lines of a box depend on, measured from its corner: with the same shape they are the same lines.
        private static string Shape(RouteSet set, List<BoxMapRouter.Line> lines)
        {
            var sb = new StringBuilder();
            foreach (var b in set.Boxes) sb.Append(F(b[0] - set.X)).Append(",").Append(F(b[1] - set.Y)).Append(",").Append(F(b[2])).Append(",").Append(F(b[3])).Append(";");

            foreach (var line in lines)
            {
                sb.Append(line.Key);
                foreach (var end in new[] { line.A, line.B }) sb.Append(" ").Append(end.Box).Append(",").Append(F(end.X - set.X)).Append(",").Append(F(end.Y - set.Y)).Append(",").Append(end.DX).Append(",").Append(end.DY);
                sb.Append(";");
            }

            return sb.ToString();
        }

        private static double[] Moved(double[] points, double dx, double dy)
        {
            if (points is null) return null;
            var moved = new double[points.Length];
            for (int i = 0; i < points.Length; i++) moved[i] = points[i] + (i % 2 == 0 ? dx : dy);
            return moved;
        }

        // From the middle of the viewport to the box; the map itself comes first.
        private double Distance(string box)
        {
            if (_shown is null || box == _root.Id || !_pos.TryGetValue(box, out var r)) return 0;
            var x  = _shown.X + _shown.W / 2;
            var y  = _shown.Y + _shown.H / 2;
            var dx = Math.Max(0, Math.Max(r.X - x, x - r.X - r.W));
            var dy = Math.Max(0, Math.Max(r.Y - y, y - r.Y - r.H));
            return Math.Sqrt(dx * dx + dy * dy);
        }

        // Whether a line is still to be found. One kept from before is not.
        private bool Waits(RouteSet set, string box, string key) => _waiting.Contains(box) && !set.Points.ContainsKey(key);

        private bool Shows(Trunk t) => BigEnough(_pos[t.A]) && BigEnough(_pos[t.B]) && InWindow(t.Box);

        private bool Shows(Branch br) => !(_lazy && _pos[br.Box].W * _k < MIN_BRANCH_PX) && BigEnough(_pos[br.N]) && InWindow(br.Box);

        private bool InWindow(string box) => !_lazy || _window is null || box == _root.Id || !_pos.TryGetValue(box, out var r) || Intersects(r, _window);

        // While a box is dragged only its own lines are found again; the rest hold still until it is dropped.
        private void RerouteMoved() => CarryRoutes(new HashSet<string>(_movingIds), keepLoose: true);

        // Takes over what was found for every open box in which nothing changed. With keepLoose, the lines of the others that
        // do not end at a changed box are kept too, though they no longer keep clear of everything.
        private void CarryRoutes(HashSet<string> changed, bool keepLoose)
        {
            if (_routes is null) return;

            _lastRoutes = _routes;
            _keptRoutes = keepLoose ? new Dictionary<string, RouteSet>() : null;
            _routes     = new Dictionary<string, RouteSet>();

            foreach (var kv in _lastRoutes)
            {
                var set = kv.Value;

                if (changed.Contains(set.Box)) { _routed.Remove(set.Box); continue; } // its lines move with it

                var ended = set.Ends.Keys.Where(key => set.Ends[key].Any(id => changed.Contains(id))).ToList();
                var same  = ended.Count == 0 && !set.Index.Keys.Any(id => changed.Contains(id));

                if (same && (keepLoose || set.Shape is object))
                {
                    set.Of          = _routes;
                    _routes[kv.Key] = set;
                    continue;
                }

                _routed.Remove(set.Box);
                if (!keepLoose) continue;

                _keptRoutes[kv.Key] = set;
                foreach (var key in ended) { set.Points.Remove(key); set.Ends.Remove(key); }
                set.Shape = null;
            }
        }

        private static double[] PointsOf(RouteSet set, string key, string[] ends, Func<BoxMapRouter.Line> make)
        {
            if (set.Points.TryGetValue(key, out var points)) return points;

            set.Ends[key] = ends;
            var line = make();
            points = set.Router.Route(line.A, line.B);
            set.Points[key] = points;
            return points;
        }

        // The path of a route with its corners taken off, and the middle of its longest stretch, where a label has the most
        // room. Where there is no way through (boxes dragged over each other) the line is the curve between the two ends.
        private static (string D, double MX, double MY) Path(double[] p, double[] a, double[] b)
        {
            if (p is null) return Curve(a[0], a[1], a[2], a[3], b[0], b[1], b[2], b[3]);

            var    d = new StringBuilder("M" + F(p[0]) + "," + F(p[1]));
            double longest = -1, mx = 0, my = 0;

            for (int i = 2; i < p.Length; i += 2)
            {
                double x0 = p[i - 2], y0 = p[i - 1], x = p[i], y = p[i + 1];
                var    length = Math.Abs(x - x0) + Math.Abs(y - y0);

                if (length > longest) { longest = length; mx = (x + x0) / 2; my = (y + y0) / 2; }

                if (i + 2 >= p.Length) { d.Append(" L").Append(F(x)).Append(",").Append(F(y)); break; }

                double nx = p[i + 2], ny = p[i + 3];
                var    next   = Math.Abs(nx - x) + Math.Abs(ny - y);
                var    corner = Math.Min(8, Math.Min(length, next) / 2);

                if (corner < 0.5) { d.Append(" L").Append(F(x)).Append(",").Append(F(y)); continue; }

                d.Append(" L").Append(F(x - Math.Sign(x - x0) * corner)).Append(",").Append(F(y - Math.Sign(y - y0) * corner))
                 .Append(" Q").Append(F(x)).Append(",").Append(F(y)).Append(" ").Append(F(x + Math.Sign(nx - x) * corner)).Append(",").Append(F(y + Math.Sign(ny - y) * corner));
            }

            return (d.ToString(), mx, my);
        }

        private bool OnScreen(double[] p, double[] a, double[] b)
        {
            if (p is null || !_lazy || _window is null) return OnScreen(a, b);

            double l = p[0], r = p[0], t = p[1], m = p[1];

            for (int i = 2; i < p.Length; i += 2)
            {
                l = Math.Min(l, p[i]);     r = Math.Max(r, p[i]);
                t = Math.Min(t, p[i + 1]); m = Math.Max(m, p[i + 1]);
            }

            return Intersects(new Rect(l - 10, t - 10, r - l + 20, m - t + 20), _window);
        }

        private void RenderEdges()
        {
            double W = 0, H = 0;
            foreach (var r in _pos.Values)
            {
                W = Math.Max(W, r.X + r.W);
                H = Math.Max(H, r.Y + r.H);
            }

            // While lazy, the drawing covers only the drawn window: an SVG the size of a large map is repainted whole on
            // every camera move.
            var frame = _lazy && _window is object ? _window : new Rect(0, 0, W, H);

            _svg.setAttribute("width", F(frame.W));
            _svg.setAttribute("height", F(frame.H));
            _svg.setAttribute("viewBox", F(frame.X) + " " + F(frame.Y) + " " + F(frame.W) + " " + F(frame.H));
            _svg.As<HTMLElement>().style.left     = F(frame.X) + "px";
            _svg.As<HTMLElement>().style.top      = F(frame.Y) + "px";
            _svg.As<HTMLElement>().style.overflow = ReferenceEquals(frame, _window) ? "hidden" : "visible";

            var hot = _sel is object;

            Func<Trunk, bool> hotTrunk = t => hot && (t.A == _sel || t.B == _sel || t.Ends.Contains(_sel));

            var bundles = Bundles();
            RouteLines(bundles);

            var drawn = bundles.Where(b => InWindow(b.Box)).ToList();

            var paths  = new StringBuilder();
            var dots   = new StringBuilder();
            var labels = new StringBuilder();
            var arrow  = _markerPrefix + "-a";
            var accent = _markerPrefix + "-n";

            foreach (var br in drawn.SelectMany(b => b.Branches))
            {
                if (br.Trunk.Quiet && !hotTrunk(br.Trunk)) continue;
                if (!Shows(br)) continue;

                var set = RoutesOf(br);
                if (Waits(set, br.Box, br.Key)) continue;

                var pe = End(br.Box, br.Other);
                var P  = new Rect(pe[0] - 1, pe[1] - 1, 2, 2);
                var s  = Side(_pos[br.N], P);
                var to = new[] { pe[0], pe[1], -pe[2], -pe[3] };

                var route = PointsOf(set, br.Key, new[] { br.N, br.Box, br.Other }, () => BranchLine(set, br));
                if (!OnScreen(route, s, to)) continue;

                var c     = Path(route, s, to);
                var isHot = hot && (br.N == _sel || br.Box == _sel || br.Other == _sel);

                paths.Append("<path class=\"tss-boxmap-e tss-boxmap-branch").Append(isHot ? " tss-boxmap-hot" : "").Append("\" stroke-width=\"")
                     .Append(F(Math.Min(2.2, 0.8 + Math.Log(br.W, 2) * 0.3))).Append("\" d=\"").Append(c.D).Append("\"/>");
            }

            var bare = Bare;

            foreach (var t in drawn.SelectMany(b => b.Trunks))
            {
                if (t.Quiet && !hotTrunk(t)) continue;
                if (!Shows(t)) continue;

                var set = RoutesOf(t);
                if (Waits(set, t.Box, t.Key)) continue;

                var a = End(t.A, t.B);
                var b = End(t.B, t.A);

                var route = PointsOf(set, t.Key, new[] { t.A, t.B }, () => TrunkLine(set, t));
                if (!OnScreen(route, a, b)) continue;

                var c     = Path(route, a, b);
                var isHot = hotTrunk(t);

                paths.Append("<path class=\"tss-boxmap-e").Append(isHot ? " tss-boxmap-hot" : "").Append(t.W <= 2 ? " tss-boxmap-weak" : "")
                     .Append("\" stroke-width=\"").Append(F(Math.Min(3, 1.1 + Math.Log(t.W, 2) * 0.45))).Append("\" d=\"").Append(c.D).Append("\"")
                     .Append(t.BA > 0 ? " marker-start=\"url(#" + arrow + ")\"" : "")
                     .Append(t.AB > 0 ? " marker-end=\"url(#" + arrow + ")\"" : "")
                     .Append("/>");

                if (IsOpen(t.A)) dots.Append("<circle class=\"tss-boxmap-gateway").Append(isHot ? " tss-boxmap-hot" : "").Append("\" cx=\"").Append(F(a[0])).Append("\" cy=\"").Append(F(a[1])).Append("\" r=\"4.5\"/>");
                if (IsOpen(t.B)) dots.Append("<circle class=\"tss-boxmap-gateway").Append(isHot ? " tss-boxmap-hot" : "").Append("\" cx=\"").Append(F(b[0])).Append("\" cy=\"").Append(F(b[1])).Append("\" r=\"4.5\"/>");

                var lab = string.Join(" · ", t.Labels.OrderBy(l => l).Take(2));

                if (!bare && lab.Length > 0 && ((Zone(t.A) != Zone(t.B) && t.W > 2) || isHot))
                {
                    var lw = lab.Length * 6.6 + 14;
                    labels.Append("<g class=\"tss-boxmap-label").Append(isHot ? " tss-boxmap-hot" : "").Append("\"><rect x=\"").Append(F(c.MX - lw / 2)).Append("\" y=\"").Append(F(c.MY - 11))
                          .Append("\" width=\"").Append(F(lw)).Append("\" height=\"22\" rx=\"11\"/><text x=\"").Append(F(c.MX)).Append("\" y=\"").Append(F(c.MY + 4))
                          .Append("\" text-anchor=\"middle\">").Append(Esc(lab)).Append("</text></g>");
                }
            }

            if (_changes is object)
            {
                foreach (var (list, cls) in new[] { (_newLinks, "tss-boxmap-new-link"), (_goneLinks, "tss-boxmap-gone-link") })
                {
                    var seen = new HashSet<string>();

                    foreach (var l in list)
                    {
                        var a = Rep(l.From);
                        var b = Rep(l.To);
                        if (a == b || !_pos.ContainsKey(a) || !_pos.ContainsKey(b) || Contains(a, b) || Contains(b, a) || !seen.Add(a + ">" + b)) continue;

                        var A  = _pos[a];
                        var B  = _pos[b];
                        var s1 = Side(A, B);
                        var s2 = Side(B, A);
                        if (!BigEnough(A) || !BigEnough(B)) continue;

                        var set   = Routes(CommonBox(a, b), _byId[a].Parent.Id, _byId[b].Parent.Id);
                        var route = PointsOf(set, "~" + a + "|" + b, new[] { a, b }, () => new BoxMapRouter.Line { A = RouteEnd(set, a, s1, false), B = RouteEnd(set, b, s2, false) });
                        if (!OnScreen(route, s1, s2)) continue;

                        paths.Append("<path class=\"tss-boxmap-e ").Append(cls).Append("\" stroke-width=\"2.2\" d=\"")
                             .Append(Path(route, s1, s2).D).Append("\"")
                             .Append(cls == "tss-boxmap-new-link" ? " marker-end=\"url(#" + accent + ")\"" : "").Append("/>");
                    }
                }
            }

            _svg.innerHTML = "<defs>"
                           + "<marker id=\"" + accent + "\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"11\" markerHeight=\"11\" markerUnits=\"userSpaceOnUse\" orient=\"auto-start-reverse\"><path class=\"tss-boxmap-arrow-new\" d=\"M0,1 L9,5 L0,9 z\"/></marker>"
                           + "<marker id=\"" + arrow + "\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"11\" markerHeight=\"11\" markerUnits=\"userSpaceOnUse\" orient=\"auto-start-reverse\"><path class=\"tss-boxmap-arrow\" d=\"M0,1 L9,5 L0,9 z\"/></marker>"
                           + "</defs>" + paths + dots + labels;
        }

        private void PaintSelection()
        {
            var hot = _sel is object ? HotSet() : new HashSet<string>();
            _hot = hot;
            _container.classList.toggle("tss-boxmap-dim", _sel is object);

            foreach (var kv in _els)
            {
                kv.Value.classList.toggle("tss-boxmap-hot", hot.Contains(kv.Key));
                kv.Value.classList.toggle("tss-boxmap-selected", kv.Key == _sel);
            }

            if (_raw is object) RenderEdges();
        }

        // ------------------------------------------------------------------------------------------------ camera

        private void ApplyCamera(bool ease)
        {
            _world.classList.toggle("tss-boxmap-ease", ease);
            _world.style.transform = "translate(" + F(_cx) + "px," + F(_cy) + "px) scale(" + (Math.Round(_k * 10000) / 10000).ToString() + ")";
            ScheduleRedraw(ease);
        }

        private void FitTo(Rect r, double pad, double maxK)
        {
            var vw     = Math.Max(1, _container.clientWidth);
            var vh     = Math.Max(1, _container.clientHeight);
            var bottom = _bottom.offsetHeight + 16;

            _k  = ZoomFor(r, pad, maxK);
            _cx = (vw - r.W * _k) / 2 - r.X * _k;
            _cy = pad + (vh - pad * 2 - bottom - r.H * _k) / 2 - r.Y * _k;
        }

        // The box with room around it, and its parent too while that still leaves the names readable.
        private void FocusCamera(string id)
        {
            if (!_pos.TryGetValue(id, out var r) || _container.clientWidth == 0) return;

            const double around = 120;
            var target = new Rect(r.X - around, r.Y - around, r.W + around * 2, r.H + around * 2);
            var parent = _byId[id].Parent;

            if (parent is object && parent != _root && _pos.TryGetValue(parent.Id, out var pr))
            {
                var both = Union(target, pr);
                if (ZoomFor(both, 40, 1) >= 0.6) target = both;
            }

            _fitted = true;
            FitTo(target, 40, 1);
            ApplyCamera(true);
        }

        private double ZoomFor(Rect r, double pad, double maxK)
        {
            var vw     = Math.Max(1, _container.clientWidth);
            var vh     = Math.Max(1, _container.clientHeight);
            var bottom = _bottom.offsetHeight + 16;
            return Math.Max(0.05, Math.Min(maxK, Math.Min((vw - pad * 2) / r.W, (vh - pad * 2 - bottom) / r.H)));
        }

        private void FitAll(bool ease)
        {
            if (_root is null || !_pos.TryGetValue(_root.Id, out var r)) return;
            if (_container.clientWidth == 0) return;
            _fitted = true;
            FitTo(r, 30, 1.2);
            ApplyCamera(ease);
        }

        private void ZoomAt(double px, double py, double f)
        {
            var k = Math.Max(0.05, Math.Min(2.5, _k * f));
            f   = k / _k;
            _cx = px - (px - _cx) * f;
            _cy = py - (py - _cy) * f;
            _k  = k;
            _fitted = true;
            ApplyCamera(false);
        }

        private void Refresh(string anchor, string focus, Action after = null)
        {
            if (_root is null || _busy) return;
            _busy = true;

            Rect before = null;
            if (anchor is object) _pos.TryGetValue(anchor, out before);

            ComputeLayout();
            _pos = Place();
            _svg.classList.add("tss-boxmap-hidden");

            var shownBefore = ViewRect(0);

            if (focus is object && before is object && _pos.TryGetValue(focus, out var r))
            {
                var vw   = _container.clientWidth;
                var vh   = _container.clientHeight;
                var fits = r.W * _k < vw - 60 && r.H * _k < vh - 100;

                if (fits)
                {
                    _cx += (before.X - r.X) * _k;
                    _cy += (before.Y - r.Y) * _k;
                    var nx = r.X * _k + _cx;
                    var ny = r.Y * _k + _cy;
                    _cx += Math.Min(0, vw - 30 - (nx + r.W * _k)) + Math.Max(0, 30 - nx);
                    _cy += Math.Min(0, vh - 70 - (ny + r.H * _k)) + Math.Max(0, 30 - ny);
                }
                else FitTo(r, 40, 1.15);
            }
            else if (before is object && anchor is object && _pos.TryGetValue(anchor, out var a))
            {
                _cx += (before.X - a.X) * _k;
                _cy += (before.Y - a.Y) * _k;
            }

            // Drawn over what the viewport showed before and what it shows after, so the move has both ends to slide between.
            var shownAfter = _lazy ? ViewRect(CULL_MARGIN) : null;
            SetWindow(shownAfter is object && shownBefore is object ? Union(shownAfter, shownBefore) : shownAfter);

            _animateFresh = true;
            RenderNodes();
            _animateFresh = false;

            ApplyCamera(true);
            PaintSelection();

            window.setTimeout(_ =>
            {
                _svg.classList.remove("tss-boxmap-hidden");
                _busy = false;
                if (_lazy) Redraw(null);
                after?.Invoke();
            }, ANIMATION_MS);
        }

        private void Toggle(string id)
        {
            var n = _byId[id];

            if (n.Kind == BoxMapKind.Table)
            {
                if (n.Columns.Count > TABLE_ROWS)
                {
                    if (!_wide.Remove(id)) _wide.Add(id);
                    Refresh(id, null);
                }
                return;
            }

            if (!CanOpen(id))
            {
                _onOpenLeaf?.Invoke(n);
                return;
            }

            if (IsOpen(id))
            {
                CloseTree(id);
                if (_sel is object && !Visible(_sel)) _sel = null;
                Refresh(id, null);
                _onToggle?.Invoke(n, false);
            }
            else
            {
                _open.Add(id);
                Refresh(id, id);
                _onToggle?.Invoke(n, true);
            }
        }

        // ------------------------------------------------------------------------------------------------ positions

        private void SavePlaced()
        {
            if (string.IsNullOrEmpty(_storageKey)) return;
            var text = string.Join("\n", _placed.Select(kv => kv.Key + "\t" + Math.Round(kv.Value.X) + "\t" + Math.Round(kv.Value.Y)));
            localStorage.setItem("tss-boxmap:" + _storageKey, text);
        }

        private Dictionary<string, Point> LoadPlaced()
        {
            var placed = new Dictionary<string, Point>();
            var text   = localStorage.getItem("tss-boxmap:" + _storageKey);
            if (string.IsNullOrEmpty(text)) return placed;

            foreach (var line in text.Split('\n'))
            {
                var parts = line.Split('\t');
                if (parts.Length == 3 && double.TryParse(parts[1], out var x) && double.TryParse(parts[2], out var y)) placed[parts[0]] = new Point(x, y);
            }

            return placed;
        }

        // ------------------------------------------------------------------------------------------------ toolbar and tooltip

        private void BuildToolbar()
        {
            Func<string, string, Action, HTMLElement> button = (text, tip, act) =>
            {
                var b = Button(Att("tss-boxmap-button"));
                b.type        = "button";
                b.textContent = text;
                b.title       = tip;
                // A word is the button's name as it stands; only a sign needs one
                if (text.Length == 1) b.setAttribute("aria-label", tip);
                b.addEventListener("click", (Action<Event>)(e => act()));
                return b;
            };

            // Shown while there are changes: walks them one at a time.
            _tourLabel = Span(Att("tss-boxmap-tour-label"));
            _tourBar   = Div(Att("tss-boxmap-tour tss-boxmap-hidden"),
                             button("‹", "Previous change (p)".t(), () => PreviousChange()),
                             _tourLabel,
                             button("›", "Next change (n)".t(), () => NextChange()));
            _toolbar.appendChild(_tourBar);

            _toolbar.appendChild(button("−", "Zoom out".t(), () => ZoomAt(_container.clientWidth / 2.0, _container.clientHeight / 2.0, 0.8)));
            _toolbar.appendChild(button("+", "Zoom in".t(), () => ZoomAt(_container.clientWidth / 2.0, _container.clientHeight / 2.0, 1.25)));
            _toolbar.appendChild(button("Fit".t(), "Fit the whole map (0)".t(), () => FitAll(true)));
            _toolbar.appendChild(button("Tidy".t(), "Put dragged boxes back".t(), () => Tidy()));
            _toolbar.appendChild(button("Close all".t(), "Close every box".t(), () => CloseAll()));
        }

        private string    _tipFor;
        private double    _tipTimer;

        private void Hover(MouseEvent e, string id)
        {
            if (id != _tipFor)
            {
                _tipFor = id;
                _tip.classList.remove("tss-boxmap-tip-on");
                window.clearTimeout(_tipTimer);
                if (id is object) _tipTimer = window.setTimeout(_ => ShowTip(id), 280);
            }

            if (_tip.classList.contains("tss-boxmap-tip-on") || id is object) MoveTip(e);
        }

        private void MoveTip(MouseEvent e)
        {
            var cr = _container.getBoundingClientRect().As<DOMRect>();
            var px = e.clientX - cr.left;
            var py = e.clientY - cr.top;
            var x  = Math.Max(4, Math.Min(px + 16, cr.width - _tip.offsetWidth - 12));
            var y  = py + 18 + _tip.offsetHeight > cr.height ? py - _tip.offsetHeight - 12 : py + 18;
            _tip.style.left = F(x) + "px";
            _tip.style.top  = F(Math.Max(4, y)) + "px";
        }

        private void HideTip()
        {
            _tipFor = null;
            window.clearTimeout(_tipTimer);
            _tip.classList.remove("tss-boxmap-tip-on");
        }

        private void ShowTip(string id)
        {
            if (!_byId.TryGetValue(id, out var n)) return;

            var sb = new StringBuilder();
            sb.Append("<b>").Append(Esc(n.Name)).Append("</b>");

            if (_changes is object && _changes.TryGetValue(id, out var cg))
            {
                sb.Append("<div class=\"tss-boxmap-tip-meta\">").Append(Esc(string.Format("+{0} −{1} in {2}".t(), cg.Added, cg.Removed, cg.Leaves.Count == 1 ? "1 file".t() : string.Format("{0} files".t(), cg.Leaves.Count))))
                  .Append(n.IsLeaf && _onOpenLeaf is object ? " · " + Esc("Double-click to open".t()) : "").Append("</div><div class=\"tss-boxmap-tip-meta\">");

                foreach (var (leafId, c) in cg.Leaves.Take(8))
                {
                    var what = c.IsNew ? "new ".t() : c.IsDeleted ? "deleted ".t() : c.IsMoved ? "moved ".t() : "";
                    sb.Append(Esc(what + _byId[leafId].Name + " +" + c.Added + " −" + c.Removed)).Append("<br>");
                }

                if (cg.Leaves.Count > 8) sb.Append(Esc(string.Format("…and {0} more".t(), cg.Leaves.Count - 8)));
                sb.Append("</div>");

                var only = cg.Leaves.Count == 1 ? cg.Leaves[0].Change : null;
                if (only is object && only.IsMoved) sb.Append("<div class=\"tss-boxmap-tip-meta\">").Append(Esc("Moved from".t())).Append("</div><code>").Append(Esc(only.MovedFrom)).Append("</code>");
                if (!string.IsNullOrEmpty(only?.Note)) sb.Append("<div class=\"tss-boxmap-tip-meta\">").Append(Esc(only.Note)).Append("</div>");
            }
            else
            {
                if (!string.IsNullOrEmpty(n.Summary)) sb.Append("<p>").Append(Esc(n.Summary)).Append("</p>");

                var meta = new List<string>();
                if (n.Kind == BoxMapKind.Table) meta.Add(string.Format("{0} columns".t(), n.Columns.Count) + (n.Columns.Count > TABLE_ROWS ? " · " + "Double-click for all".t() : ""));
                if (!string.IsNullOrEmpty(n.Meta)) meta.Add(n.Meta);
                else if (CanOpen(id)) meta.Add(string.Format("{0} inside".t(), n.Children.Count));
                if (CanOpen(id)) meta.Add(IsOpen(id) ? "Double-click to close".t() : "Double-click to open".t());
                else if (_onOpenLeaf is object && n.Kind != BoxMapKind.Table) meta.Add("Double-click to open".t());

                if (meta.Count > 0) sb.Append("<div class=\"tss-boxmap-tip-meta\">").Append(Esc(string.Join(" · ", meta))).Append("</div>");
                if (!string.IsNullOrEmpty(n.Detail)) sb.Append("<code>").Append(Esc(n.Detail)).Append("</code>");
            }

            _tip.innerHTML = sb.ToString();
            _tip.classList.add("tss-boxmap-tip-on");
        }

        // ------------------------------------------------------------------------------------------------ pointer

        private readonly Dictionary<int, double[]> _pointers = new Dictionary<int, double[]>();
        private bool          _dragged;
        private double[]      _last;
        private double        _pinchDistance, _pinchK;
        private string        _moving;
        private List<string>  _movingIds;
        private double        _lastPad = -1e9;

        private static int PointerId(Event e) => Script.Write<int>("{0}.pointerId", e);

        private double[] Local(MouseEvent e)
        {
            var r = _container.getBoundingClientRect().As<DOMRect>();
            return new[] { e.clientX - r.left, e.clientY - r.top };
        }

        private string NodeAt(Event e)
        {
            var me = e.As<MouseEvent>();
            var el = document.elementFromPoint(me.clientX, me.clientY)?.As<HTMLElement>()?.closest(".tss-boxmap-node");
            return el?.getAttribute("data-id");
        }

        private void HookInteractions()
        {
            DelegatedEvents.On(_stage, "pointerdown", (Action<Event>)(e =>
            {
                var me = e.As<MouseEvent>();
                if (me.button != 0) return;

                var id = PointerId(e);
                var p  = Local(me);
                _pointers[id] = p;
                Script.Write("try { {0}.setPointerCapture({1}); } catch (x) { }", _stage, id);

                _dragged = false;
                _last    = p;
                _moving  = null;

                if (_pointers.Count == 1)
                {
                    var nid = NodeAt(e);

                    if (nid is object)
                    {
                        var r = _els[nid].getBoundingClientRect().As<DOMRect>();
                        if (!IsOpen(nid) || me.clientY - r.top < 46 * _k)
                        {
                            _moving    = nid;
                            _movingIds = _pos.Keys.Where(x => Contains(nid, x)).ToList();
                        }
                    }
                }
                else if (_pointers.Count == 2)
                {
                    var pts = _pointers.Values.Take(2).ToArray();
                    _pinchDistance = Math.Max(1, Math.Sqrt(Math.Pow(pts[0][0] - pts[1][0], 2) + Math.Pow(pts[0][1] - pts[1][1], 2)));
                    _pinchK        = _k;
                    _moving        = null;
                }
            }));

            _stage.addEventListener("pointermove", (Action<Event>)(e =>
            {
                var me = e.As<MouseEvent>();
                var id = PointerId(e);

                if (!_pointers.ContainsKey(id))
                {
                    Hover(me, NodeAt(e));
                    return;
                }

                var p = Local(me);
                _pointers[id] = p;

                if (_pointers.Count >= 2)
                {
                    var pts = _pointers.Values.Take(2).ToArray();
                    var d   = Math.Sqrt(Math.Pow(pts[0][0] - pts[1][0], 2) + Math.Pow(pts[0][1] - pts[1][1], 2));
                    ZoomAt((pts[0][0] + pts[1][0]) / 2, (pts[0][1] + pts[1][1]) / 2, _pinchK * d / _pinchDistance / _k);
                    return;
                }

                var dx = p[0] - _last[0];
                var dy = p[1] - _last[1];

                if (!_dragged && Math.Abs(dx) + Math.Abs(dy) <= 3) return;

                if (_moving is object && _pos.ContainsKey(_moving))
                {
                    if (!_dragged) _container.classList.add("tss-boxmap-moving");
                    _dragged = true;
                    HideTip();

                    foreach (var mid in _movingIds)
                    {
                        var r = _pos[mid];
                        r.X += dx / _k;
                        r.Y += dy / _k;
                        if (_els.TryGetValue(mid, out var el))
                        {
                            el.style.left = F(r.X) + "px";
                            el.style.top  = F(r.Y) + "px";
                        }
                    }

                    _last = p;
                    RerouteMoved();
                    RenderEdges();
                    return;
                }

                _dragged = true;
                _container.classList.add("tss-boxmap-panning");
                _cx  += dx;
                _cy  += dy;
                _last = p;
                _fitted = true;
                ApplyCamera(false);
                HideTip();
            }));

            Action<Event> release = e =>
            {
                var id = PointerId(e);
                if (!_pointers.Remove(id)) return;
                _container.classList.remove("tss-boxmap-panning");

                if (e.type != "pointerup") { EndMove(); return; }

                if (_moving is object && _dragged)
                {
                    EndMove();
                    return;
                }

                _moving = null;
                if (_dragged || _pointers.Count > 0) return;

                var nid = NodeAt(e);
                _sel = nid is object ? (_sel == nid ? null : nid) : null;
                PaintSelection();
                _onSelect?.Invoke(Selected);
            };

            DelegatedEvents.On(_stage, "pointerup", release);
            _stage.addEventListener("pointercancel", release);
            _stage.addEventListener("pointerleave", (Action<Event>)(e => HideTip()));

            DelegatedEvents.On(_stage, "dblclick", (Action<Event>)(e =>
            {
                var nid = NodeAt(e);
                if (nid is null) return;
                e.preventDefault();
                if (CanOpen(nid)) _sel = null;
                Toggle(nid);
            }));

            _stage.addEventListener("contextmenu", (Action<Event>)(e =>
            {
                if (_onContextMenu is null) return;
                e.preventDefault();
                HideTip();
                var nid = NodeAt(e);
                _onContextMenu(nid is object ? _byId[nid] : _root, e.As<MouseEvent>());
            }));

            // A mouse wheel zooms; a trackpad pans with two fingers and zooms by pinching (which arrives as ctrl+wheel). Mouse
            // wheels send whole steps, trackpads small, fractional, often sideways deltas; a fling can end in big steps, so the
            // trackpad reading holds for a moment after one.
            _stage.addEventListener("wheel", (Action<Event>)(e =>
            {
                var we = e.As<WheelEvent>();
                we.preventDefault();
                HideTip();

                var now    = we.timeStamp;
                var padish = we.deltaMode == 0 && (we.deltaX != 0 || Math.Abs(we.deltaY - Math.Round(we.deltaY)) > 0.001 || Math.Abs(we.deltaY) < 50);
                if (padish) _lastPad = now;

                var p = Local(we);

                if (we.shiftKey && !we.ctrlKey && !we.metaKey)
                {
                    _cx -= we.deltaY != 0 ? we.deltaY : we.deltaX;
                    ApplyCamera(false);
                }
                else if (we.ctrlKey || we.metaKey || (!padish && now - _lastPad > 400))
                {
                    ZoomAt(p[0], p[1], Math.Exp(-we.deltaY * (we.deltaMode != 0 ? 0.05 : 0.0022)));
                }
                else
                {
                    _cx -= we.deltaX;
                    _cy -= we.deltaY;
                    _fitted = true;
                    ApplyCamera(false);
                }
            }), new AddEventListenerOptions { passive = false });

            _container.addEventListener("keydown", (Action<Event>)(e =>
            {
                var ke = e.As<KeyboardEvent>();
                if (ke.ctrlKey || ke.metaKey || ke.altKey) return;
                if (ke.target != _container) return;

                switch (ke.key)
                {
                    case "Escape": _sel = null; PaintSelection(); _onSelect?.Invoke(null); break;
                    case "0":
                    case "f":      FitAll(true); break;
                    case "+":
                    case "=":      ZoomAt(_container.clientWidth / 2.0, _container.clientHeight / 2.0, 1.25); break;
                    case "-":
                    case "_":      ZoomAt(_container.clientWidth / 2.0, _container.clientHeight / 2.0, 0.8); break;
                    case "n":      if (_tour.Count == 0) return; NextChange(); break;
                    case "p":      if (_tour.Count == 0) return; PreviousChange(); break;
                    default:       return;
                }

                ke.preventDefault();
            }));
        }

        private void EndMove()
        {
            _container.classList.remove("tss-boxmap-moving");

            if (_moving is object && _dragged && _pos.ContainsKey(_moving))
            {
                var r   = _pos[_moving];
                var par = _pos[_byId[_moving].Parent.Id];
                _placed[_moving] = new Point(Math.Round(r.X - par.X), Math.Round(r.Y - par.Y));
                SavePlaced();

                var before = _pos;
                _pos = Place();

                CarryRoutes(new HashSet<string>(_pos.Keys.Where(id => !before.TryGetValue(id, out var was) || !Same(was, _pos[id]))), keepLoose: false);
                _routesFor = VisibleLinks();

                RenderNodes();
                RenderEdges();
            }

            _moving = null;
        }
    }
}
