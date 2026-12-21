using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A titled group of tools in a <see cref="Toolbox"/>, folded and unfolded from its header. When the toolbox is
    /// closed the header gives way to a divider between the groups' icons.
    /// </summary>
    [Transpose.Name("tss.ToolboxGroup")]
    public sealed class ToolboxGroup : IComponent
    {
        private readonly HTMLElement       _root;
        private readonly HTMLElement       _header;
        private readonly HTMLElement       _items;
        private readonly List<ToolboxItem> _tools = new List<ToolboxItem>();

        private bool _collapsed;
        private bool _searching;

        /// <summary>Creates a group; a null or empty title makes a group with no header.</summary>
        public ToolboxGroup(string title, params ToolboxItem[] items)
        {
            Title = title ?? "";

            _header = Button(Att("tss-toolbox-group-header", type: "button"),
                I(UIcons.AngleSmallDown, cssClass: "tss-toolbox-group-caret"),
                Span(Att("tss-toolbox-group-title", text: Title)));

            _items = Div(Att("tss-toolbox-group-items"));
            _root  = Div(Att("tss-toolbox-group"), _header, _items);

            _items.setAttribute("role", "group");
            _items.setAttribute("aria-label", Title);

            if (string.IsNullOrEmpty(Title)) _root.classList.add("tss-toolbox-group-untitled");

            _header.onclick = e =>
            {
                StopEvent(e);
                Collapsed(!_collapsed);
            };

            UpdateHeader();
            Add(items);
        }

        /// <summary>The group's title, or an empty string.</summary>
        public string Title { get; }

        /// <summary>The group's tools.</summary>
        public IReadOnlyList<ToolboxItem> Items => _tools;

        /// <summary>Whether the group is folded.</summary>
        public bool IsCollapsed => _collapsed;

        internal Toolbox Toolbox { get; set; }

        /// <summary>Adds tools to the end of the group.</summary>
        public ToolboxGroup Add(params ToolboxItem[] items)
        {
            foreach (var item in items ?? new ToolboxItem[0])
            {
                if (item is null) continue;

                item.Group = this;
                _tools.Add(item);
                _items.appendChild(item.Render());

                Toolbox?.Adopt(item);
            }

            return this;
        }

        /// <summary>Folds the group to its header, or unfolds it.</summary>
        public ToolboxGroup Collapsed(bool collapsed = true)
        {
            _collapsed = collapsed;
            UpdateHeader();
            return this;
        }

        /// <inheritdoc/>
        public HTMLElement Render() => _root;

        /// <summary>Shows the tools matching <paramref name="term"/> (lower case, empty for all); answers how many.</summary>
        internal int Filter(string term)
        {
            _searching = !string.IsNullOrEmpty(term);

            var visible = 0;

            foreach (var item in _tools)
            {
                var match = item.Matches(term);

                item.Visible = match;

                if (match) visible++;
            }

            _root.classList.toggle("tss-toolbox-group-hidden", visible == 0 && _tools.Count > 0);
            UpdateHeader();

            return visible;
        }

        private void UpdateHeader()
        {
            //A search shows its matches in every group, folded or not: a tool hidden by a fold is not "no match".
            var folded = _collapsed && !_searching;

            _root.classList.toggle("tss-toolbox-group-collapsed", folded);
            _header.setAttribute("aria-expanded", folded ? "false" : "true");
            _header.setAttribute("aria-label", (folded ? "Expand " : "Collapse ") + Title);
        }
    }
}
