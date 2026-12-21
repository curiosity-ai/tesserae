using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A column of tools to click or drag into a work area - the components of a page builder, the blocks of a
    /// document editor, the nodes of a diagram - in titled groups that fold.
    /// <para>
    /// It has two states. <b>Open</b>, each tool is a row with its icon, label and description, under a header with
    /// the toolbox's title and, when <see cref="Searchable"/> is on, a search box. <b>Closed</b>, it is a narrow rail
    /// of icons: the groups are separated by dividers and each label is the icon's tooltip. The toggle in the header
    /// switches between the two (<see cref="Collapsible"/>), and so does <see cref="Closed"/>.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.Toolbox")]
    public sealed class Toolbox : IComponent
    {
        private readonly HTMLElement        _root;
        private readonly HTMLElement        _header;
        private readonly HTMLElement        _title;
        private readonly HTMLElement        _searchHost;
        private readonly HTMLElement        _body;
        private readonly HTMLElement        _empty;
        private readonly HTMLElement        _footer;
        private readonly Button             _toggle;
        private readonly List<ToolboxGroup> _groups = new List<ToolboxGroup>();

        private event Action<Toolbox, bool> Toggled;
        private event Action<ToolboxItem>   Activated;

        private SearchBox _search;
        private string    _term         = "";
        private string    _emptyMessage = "Nothing here";
        private bool      _closed;

        /// <summary>Creates an empty, open toolbox.</summary>
        public Toolbox()
        {
            _toggle = UI.Button().SetIcon(UIcons.AngleDoubleSmallLeft).NoBorder().NoBackground().LessPadding().Class("tss-toolbox-toggle");
            _toggle.OnClick(() => Closed(!_closed));

            _title      = Div(Att("tss-toolbox-title"));
            _header     = Div(Att("tss-toolbox-header"), _title, _toggle.Render());
            _searchHost = Div(Att("tss-toolbox-search"));
            _body       = Div(Att("tss-toolbox-body"));
            _empty      = Div(Att("tss-toolbox-empty"));
            _footer     = Div(Att("tss-toolbox-footer"));
            _root       = Div(Att("tss-toolbox"), _header, _searchHost, _body, _empty, _footer);

            _root.setAttribute("role", "toolbar");
            _root.setAttribute("aria-orientation", "vertical");

            _searchHost.style.display = "none";
            _footer.style.display     = "none";
            _title.style.display      = "none";

            UpdateState();
        }

        /// <summary>Whether the toolbox is closed to its rail of icons.</summary>
        public bool IsClosed
        {
            get => _closed;
            set => Closed(value);
        }

        /// <summary>The toolbox's groups, the untitled one of loose tools included.</summary>
        public IReadOnlyList<ToolboxGroup> Groups => _groups;

        /// <summary>Every tool in the toolbox, in order.</summary>
        public IEnumerable<ToolboxItem> Items => _groups.SelectMany(g => g.Items);

        /// <summary>Sets the title shown in the header while the toolbox is open; also its accessible name.</summary>
        public Toolbox Title(string title)
        {
            _title.textContent    = title ?? "";
            _title.style.display  = string.IsNullOrEmpty(title) ? "none" : "";
            _root.setAttribute("aria-label", title ?? "");
            return this;
        }

        /// <summary>
        /// Shows a search box under the header while the toolbox is open. It filters the tools as you type, by label,
        /// description and keywords; Enter uses the first match and Escape clears it.
        /// </summary>
        public Toolbox Searchable(string placeholder = "Find a tool…")
        {
            if (_search is null)
            {
                _search = UI.SearchBox(placeholder).SearchAsYouType().Underlined().WS();
                _search.OnSearch((_, term) => Filter(term));

                _search.Render().addEventListener("keydown", e =>
                {
                    var key = e.As<KeyboardEvent>().key;

                    if (key == "Enter")
                    {
                        var first = Items.FirstOrDefault(i => !i.IsDisabled && i.Matches(_term));

                        if (first is object)
                        {
                            StopEvent(e);
                            first.Render().click();
                        }
                    }
                    else if (key == "Escape" && _term.Length > 0)
                    {
                        StopEvent(e);
                        _search.Text = "";
                        Filter("");
                    }
                });

                _searchHost.appendChild(_search.Render());
            }
            else
            {
                _search.SetPlaceholder(placeholder);
            }

            _searchHost.style.display = "";
            return this;
        }

        /// <summary>Shows or hides the toggle that opens and closes the toolbox (shown by default).</summary>
        public Toolbox Collapsible(bool collapsible = true)
        {
            _toggle.Render().style.display = collapsible ? "" : "none";
            return this;
        }

        /// <summary>Closes the toolbox to its rail of icons, or opens it.</summary>
        public Toolbox Closed(bool closed = true)
        {
            if (_closed == closed) return this;

            _closed = closed;

            //Closed, there is no search box to show what filters the rail, so nothing does.
            if (closed && _term.Length > 0)
            {
                _search.Text = "";
                Filter("");
            }

            UpdateState();
            Toggled?.Invoke(this, closed);
            return this;
        }

        /// <summary>Opens the toolbox.</summary>
        public Toolbox Open() => Closed(false);

        /// <summary>Hides each tool's description, one line per tool.</summary>
        public Toolbox Compact(bool compact = true)
        {
            _root.classList.toggle("tss-toolbox-compact", compact);
            return this;
        }

        /// <summary>Called when the toolbox opens or closes, with whether it is now closed.</summary>
        public Toolbox OnToggle(Action<Toolbox, bool> onToggle)
        {
            Toggled += onToggle;
            return this;
        }

        /// <summary>Called when any tool is clicked or activated with the keyboard.</summary>
        public Toolbox OnItemClick(Action<ToolboxItem> onItemClick)
        {
            Activated += onItemClick;
            return this;
        }

        /// <summary>Adds groups at the end.</summary>
        public Toolbox Add(params ToolboxGroup[] groups)
        {
            foreach (var group in groups ?? new ToolboxGroup[0])
            {
                if (group is null) continue;

                group.Toolbox = this;
                _groups.Add(group);
                _body.appendChild(group.Render());

                foreach (var item in group.Items) Adopt(item);

                group.Filter(_term);
            }

            UpdateEmpty();
            return this;
        }

        /// <summary>Adds tools at the end, outside any titled group.</summary>
        public Toolbox Add(params ToolboxItem[] items)
        {
            var last = _groups.LastOrDefault();

            if (last is null || !string.IsNullOrEmpty(last.Title))
            {
                last = new ToolboxGroup(null);
                Add(last);
            }

            last.Add(items);
            last.Filter(_term);
            UpdateEmpty();
            return this;
        }

        /// <summary>Removes every group and tool.</summary>
        public Toolbox Clear()
        {
            _groups.Clear();
            ClearChildren(_body);
            UpdateEmpty();
            return this;
        }

        /// <summary>Sets the line shown when the toolbox has no tools.</summary>
        public Toolbox EmptyMessage(string message)
        {
            _emptyMessage = message ?? "";
            UpdateEmpty();
            return this;
        }

        /// <summary>Shows <paramref name="footer"/> under the tools while the toolbox is open (a hint, a status line).</summary>
        public Toolbox Footer(IComponent footer)
        {
            ClearChildren(_footer);

            if (footer is object) _footer.appendChild(footer.Render());

            _footer.style.display = footer is object ? "" : "none";
            return this;
        }

        /// <inheritdoc/>
        public HTMLElement Render() => _root;

        internal void Adopt(ToolboxItem item)
        {
            item.SetClosed(_closed);
            item.OnClick(i => Activated?.Invoke(i));
        }

        private void Filter(string term)
        {
            _term = (term ?? "").Trim().ToLower();

            foreach (var group in _groups) group.Filter(_term);

            UpdateEmpty();
        }

        private void UpdateEmpty()
        {
            var total   = _groups.Sum(g => g.Items.Count);
            var visible = Items.Count(i => i.Matches(_term));

            _empty.textContent   = total == 0 ? _emptyMessage : "No matches";
            _empty.style.display = visible == 0 && (total == 0 ? _emptyMessage.Length > 0 : true) ? "" : "none";
        }

        private void UpdateState()
        {
            _root.classList.toggle("tss-toolbox-closed", _closed);

            _toggle.SetIcon(_closed ? UIcons.AngleDoubleSmallRight : UIcons.AngleDoubleSmallLeft);
            _toggle.Tooltip(_closed ? "Open" : "Close", placement: TooltipPlacement.Right);
            _toggle.Render().setAttribute("aria-expanded", _closed ? "false" : "true");

            foreach (var item in Items) item.SetClosed(_closed);
        }
    }
}
