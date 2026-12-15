using System;
using System.Collections.Generic;

namespace Tesserae
{
    /// <summary>What a box in a <see cref="BoxMap"/> stands for. It decides its shape and how it is drawn, nothing else.</summary>
    public enum BoxMapKind
    {
        /// <summary>A meaningful part of something bigger: a module, a feature, a folder. The default.</summary>
        Group,
        /// <summary>The whole system being mapped: drawn with the heaviest border.</summary>
        System,
        /// <summary>A part a person would name (Frontend, Server, Worker): a heavier border than a group.</summary>
        Container,
        /// <summary>A database or another store: drawn on the data tint with a rounded base.</summary>
        Datastore,
        /// <summary>Somebody or something that uses the system: drawn as a pill.</summary>
        Actor,
        /// <summary>The box holding the services the system talks to outside itself: dashed.</summary>
        Outside,
        /// <summary>One outside service: dashed.</summary>
        External,
        /// <summary>A file, or any other leaf that only shows its name.</summary>
        File,
        /// <summary>A table: its name over its first columns (<see cref="BoxMapNode.Columns"/>).</summary>
        Table
    }

    /// <summary>What a column of a <see cref="BoxMapKind.Table"/> box is to its table.</summary>
    public enum BoxMapColumnKey
    {
        /// <summary>An ordinary column.</summary>
        None,
        /// <summary>Part of the primary key: marked PK.</summary>
        Primary,
        /// <summary>A foreign key: marked FK.</summary>
        Foreign
    }

    /// <summary>One column of a <see cref="BoxMapKind.Table"/> box.</summary>
    [Transpose.Name("tss.BoxMapColumn")]
    public sealed class BoxMapColumn
    {
        /// <summary>Creates a column called <paramref name="name"/> of type <paramref name="type"/>.</summary>
        public BoxMapColumn(string name, string type = null, BoxMapColumnKey key = BoxMapColumnKey.None)
        {
            Name = name ?? "";
            Type = type ?? "";
            Key  = key;
        }

        /// <summary>The column's name.</summary>
        public string Name { get; }

        /// <summary>Its type, drawn on the right in the secondary colour.</summary>
        public string Type { get; }

        /// <summary>Whether it is a primary or a foreign key.</summary>
        public BoxMapColumnKey Key { get; }
    }

    /// <summary>
    /// One box of a <see cref="BoxMap"/>. A box with children can be opened in place; a box without is a leaf. Build a tree
    /// with <see cref="Add(BoxMapNode[])"/> and hand its root to <see cref="BoxMap.Data"/>: the root is the canvas itself and is
    /// never drawn as a box.
    /// </summary>
    [Transpose.Name("tss.BoxMapNode")]
    public sealed class BoxMapNode
    {
        private readonly List<BoxMapNode> _children = new List<BoxMapNode>();

        /// <summary>Creates a box.</summary>
        /// <param name="id">Unique across the whole tree: links, changes, <see cref="BoxMap.Open"/> and the remembered positions name boxes by it.</param>
        /// <param name="name">One to three words.</param>
        /// <param name="summary">One short line on what the box does; shown under the name and in the hover card.</param>
        /// <param name="kind">What the box stands for.</param>
        public BoxMapNode(string id, string name, string summary = null, BoxMapKind kind = BoxMapKind.Group)
        {
            Id      = id ?? throw new ArgumentNullException(nameof(id));
            Name    = name ?? "";
            Summary = summary ?? "";
            Kind    = kind;
        }

        /// <summary>The id the box is named by everywhere else.</summary>
        public string Id { get; }

        /// <summary>The name drawn on the box.</summary>
        public string Name { get; set; }

        /// <summary>The line under the name (not drawn on files and actors, which only show their name).</summary>
        public string Summary { get; set; }

        /// <summary>What the box stands for.</summary>
        public BoxMapKind Kind { get; set; }

        /// <summary>
        /// The small count in the corner of a closed box. Null, the default, counts the leaves under it; an empty string draws
        /// nothing.
        /// </summary>
        public string Badge { get; set; }

        /// <summary>A monospace line for the hover card, such as a file's path.</summary>
        public string Detail { get; set; }

        /// <summary>An extra line for the hover card, such as "120 lines".</summary>
        public string Meta { get; set; }

        /// <summary>
        /// A utility everything uses (shared helpers, a logging package): its arrows are not drawn and do not shape the layout
        /// until the box, or one at the other end, is selected.
        /// </summary>
        public bool Quiet { get; set; }

        /// <summary>The columns of a <see cref="BoxMapKind.Table"/>.</summary>
        public List<BoxMapColumn> Columns { get; } = new List<BoxMapColumn>();

        /// <summary>Anything the application wants to find again in a callback.</summary>
        public object Data { get; set; }

        /// <summary>The box this one is drawn inside; null for the root.</summary>
        public BoxMapNode Parent { get; private set; }

        /// <summary>The boxes inside this one, in the order they were added. The order is a hint to the layout.</summary>
        public IReadOnlyList<BoxMapNode> Children => _children;

        /// <summary>Whether the box has nothing inside it to open.</summary>
        public bool IsLeaf => _children.Count == 0;

        /// <summary>Adds boxes inside this one and returns it, so a tree can be written as one expression.</summary>
        public BoxMapNode Add(params BoxMapNode[] children)
        {
            if (children is null) return this;

            foreach (var child in children)
            {
                if (child is null) continue;
                child.Parent = this;
                _children.Add(child);
            }

            return this;
        }

        /// <summary>Sets <see cref="Badge"/>.</summary>
        public BoxMapNode WithBadge(string badge)
        {
            Badge = badge;
            return this;
        }

        /// <summary>Sets <see cref="Detail"/>.</summary>
        public BoxMapNode WithDetail(string detail)
        {
            Detail = detail;
            return this;
        }

        /// <summary>Sets <see cref="Meta"/>.</summary>
        public BoxMapNode WithMeta(string meta)
        {
            Meta = meta;
            return this;
        }

        /// <summary>Marks the box <see cref="Quiet"/>.</summary>
        public BoxMapNode AsQuiet(bool quiet = true)
        {
            Quiet = quiet;
            return this;
        }

        /// <summary>Adds columns to a table box.</summary>
        public BoxMapNode WithColumns(params BoxMapColumn[] columns)
        {
            if (columns is object) Columns.AddRange(columns);
            return this;
        }

        /// <summary>Attaches application data, handed back in the callbacks.</summary>
        public BoxMapNode WithData(object data)
        {
            Data = data;
            return this;
        }
    }

    /// <summary>
    /// A connection between two boxes of a <see cref="BoxMap"/>, usually between two leaves (a file importing another). The map
    /// draws it at the deepest open box on each side, adding up links that land on the same pair.
    /// </summary>
    [Transpose.Name("tss.BoxMapLink")]
    public sealed class BoxMapLink
    {
        /// <summary>Creates a link from <paramref name="from"/> to <paramref name="to"/> (box ids).</summary>
        /// <param name="from">The id of the box that depends, calls or sends.</param>
        /// <param name="to">The id of the box it depends on.</param>
        /// <param name="weight">How strong it is (the number of references): it decides the line's width and which links shape the layout.</param>
        /// <param name="label">How the two talk (HTTPS, SQL, imports); drawn on an arrow between two areas of the map.</param>
        public BoxMapLink(string from, string to, double weight = 1, string label = null)
        {
            From   = from ?? "";
            To     = to ?? "";
            Weight = weight <= 0 ? 1 : weight;
            Label  = label;
        }

        /// <summary>The id of the box the link leaves.</summary>
        public string From { get; }

        /// <summary>The id of the box the link arrives at.</summary>
        public string To { get; }

        /// <summary>How strong the link is.</summary>
        public double Weight { get; }

        /// <summary>How the two talk, or null.</summary>
        public string Label { get; }
    }

    /// <summary>What changed in one leaf of a <see cref="BoxMap"/>, given to <see cref="BoxMap.Changes"/>. The map adds them up for every box above.</summary>
    [Transpose.Name("tss.BoxMapChange")]
    public sealed class BoxMapChange
    {
        /// <summary>Creates a change of <paramref name="added"/> lines added and <paramref name="removed"/> removed.</summary>
        public BoxMapChange(int added, int removed, bool isNew = false, bool isDeleted = false)
        {
            Added     = Math.Max(0, added);
            Removed   = Math.Max(0, removed);
            IsNew     = isNew;
            IsDeleted = isDeleted;
        }

        /// <summary>Lines added.</summary>
        public int Added { get; }

        /// <summary>Lines removed.</summary>
        public int Removed { get; }

        /// <summary>The leaf did not exist before: drawn dashed.</summary>
        public bool IsNew { get; }

        /// <summary>The leaf is gone (it is still in the tree so the change can be shown).</summary>
        public bool IsDeleted { get; }

        /// <summary>A line for the hover card, such as the commits that made it; null draws nothing.</summary>
        public string Note { get; set; }

        /// <summary>
        /// Where the leaf was before, when it moved or was renamed (a file's previous path): it is marked moved rather than new,
        /// and its lines count only what changed in the move. Null for a leaf that stayed where it was.
        /// </summary>
        public string MovedFrom { get; set; }

        /// <summary>Whether <see cref="MovedFrom"/> is set.</summary>
        public bool IsMoved => !string.IsNullOrEmpty(MovedFrom);
    }
}
