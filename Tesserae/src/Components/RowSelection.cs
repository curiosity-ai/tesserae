using System;
using System.Collections.Generic;
using System.Linq;
using static Tesserae.UI;
using static TNT.T;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// How many rows of a table (a <see cref="DetailsList{T}"/> or a <see cref="DataTable"/>) can be selected.
    /// </summary>
    [Transpose.Name("tss.RowSelectionMode")]
    public enum RowSelectionMode
    {
        /// <summary>Rows cannot be selected.</summary>
        None,
        /// <summary>One row at a time: a click or Space selects it. No checkbox column.</summary>
        Single,
        /// <summary>Any number of rows, through a checkbox column with a select-all in the header.</summary>
        Multiple
    }

    /// <summary>
    /// The row selection shared by <see cref="DetailsList{T}"/> and <see cref="DataTable"/>. It holds the identities
    /// of the selected rows, never their positions or elements: a sort, a loaded page or a replaced row changes which
    /// element draws an identity and where, and the selection is read back through it.
    /// </summary>
    [Transpose.Name("tss.RowSelection")]
    internal sealed class RowSelection
    {
        internal sealed class Row
        {
            public object      Key;
            public HTMLElement Element;
            public CheckBox    Check;
        }

        private readonly HashSet<object>           _selected = new HashSet<object>();
        private readonly List<Row>                 _rows     = new List<Row>(); // The rows drawn so far, in no order
        private readonly Func<IEnumerable<object>> _keysInOrder;                // Every row there is, drawn or not, as displayed
        private readonly Action                    _changed;

        // Where a Shift range starts, the state it spreads, and the rows the last range flipped: a second Shift
        // click from the same anchor replaces that range instead of adding to it.
        private object       _anchor;
        private bool         _anchorState;
        private object       _rangeEnd;
        private List<object> _rangeFlipped = new List<object>();

        private CheckBox _selectAll;
        private bool     _forgotten;

        /// <summary>Whether <see cref="Prune"/> has something to look at.</summary>
        public bool NeedsPrune => Count > 0 || _forgotten;

        public RowSelection(RowSelectionMode mode, Func<IEnumerable<object>> keysInOrder, Action changed)
        {
            Mode         = mode;
            _keysInOrder = keysInOrder;
            _changed     = changed;
        }

        public RowSelectionMode Mode       { get; }
        public bool             IsMultiple => Mode == RowSelectionMode.Multiple;
        public int              Count      => _selected.Count;

        public bool IsSelected(object key) => _selected.Contains(key);

        /// <summary>Fills the header's cell with the select-all, for <see cref="RowSelectionMode.Multiple"/>.</summary>
        public HTMLElement AttachSelectAll(HTMLElement cell)
        {
            _selectAll = CreateCheck("Select all".t());
            cell.appendChild(_selectAll.Render());

            cell.addEventListener("click", e =>
            {
                e.stopPropagation();
                if (e.target != _selectAll.InnerElement) e.preventDefault();

                if (AllSelected()) Clear();
                else               SelectAll();

                RefreshSelectAll(); // The browser has ticked the box already, whatever became of the selection
            });

            RefreshSelectAll();

            return cell;
        }

        /// <summary>
        /// Takes on a drawn row, and fills the cell its checkbox goes in (null for <see cref="RowSelectionMode.Single"/>).
        /// </summary>
        public Row Attach(HTMLElement element, object key, HTMLElement checkCell, string name)
        {
            var row = new Row { Element = element, Key = key };

            element.classList.add("tss-selectable-row");

            if (checkCell is object)
            {
                row.Check = CreateCheck(string.IsNullOrWhiteSpace(name) ? "Select row".t() : string.Format("Select {0}".t(), name.Trim()));

                // The rows are one Tab stop, and Space on a row ticks its box.
                row.Check.InnerElement.tabIndex = -1;

                checkCell.appendChild(row.Check.Render());

                // The whole cell is the target, not only the 20px box.
                checkCell.addEventListener("click", e =>
                {
                    e.stopPropagation();
                    if (e.target != row.Check.InnerElement) e.preventDefault(); // or the label ticks the box a second time

                    if (e.As<MouseEvent>().shiftKey) SelectRange(row.Key);
                    else                             Toggle(row.Key);

                    Draw(row, force: true);
                    RowKeys.FocusInPlace(row.Element); // The keyboard goes on from this row
                });
            }

            // Shift marks a range of rows here, not of text.
            element.addEventListener("mousedown", e =>
            {
                if (IsMultiple && e.As<MouseEvent>().shiftKey && !RowKeys.StartedOnControl(e, element)) e.preventDefault();
            });

            _rows.Add(row);
            Draw(row, force: true);

            return row;
        }

        public void Detach(HTMLElement element) => _rows.RemoveAll(r => r.Element == element);

        public void DetachAll() => _rows.Clear();

        /// <summary>
        /// A click on the row outside its checkbox and its controls. True when the click was about the selection, so
        /// the row's own click handler does not run.
        /// </summary>
        public bool OnRowClick(MouseEvent e, Row row, bool rowHasOwnClick)
        {
            var toggles = e.ctrlKey || e.metaKey;

            if (Mode == RowSelectionMode.Single)
            {
                if (toggles && IsSelected(row.Key))
                {
                    Toggle(row.Key);
                    return true;
                }

                if (!IsSelected(row.Key)) Toggle(row.Key);
                return false;
            }

            if (e.shiftKey)
            {
                SelectRange(row.Key);
                RowKeys.FocusInPlace(row.Element);
                return true;
            }

            if (!toggles && rowHasOwnClick) return false;

            // Dragging over a cell's text to copy it ends in a click too.
            if (!toggles && window.getSelection()?.isCollapsed == false) return true;

            Toggle(row.Key);
            return true;
        }

        /// <summary>A key pressed on a row itself. True when it was the selection's.</summary>
        public bool OnRowKeyDown(KeyboardEvent e, HTMLElement element)
        {
            var row = _rows.FirstOrDefault(r => r.Element == element);

            if (row is null) return false;

            if (e.key == " ")
            {
                if (IsMultiple && e.shiftKey) SelectRange(row.Key);
                else                          Toggle(row.Key);
                return true;
            }

            if (e.key == "Escape" && Count > 0)
            {
                Clear();
                return true;
            }

            if (IsMultiple && (e.ctrlKey || e.metaKey) && (e.key == "a" || e.key == "A"))
            {
                SelectAll();
                return true;
            }

            return false;
        }

        /// <summary>Shift with an arrow key moved from one row to the next: the range follows.</summary>
        public void ExtendTo(HTMLElement from, HTMLElement to)
        {
            if (!IsMultiple) return;

            var fromRow = _rows.FirstOrDefault(r => r.Element == from);
            var toRow   = _rows.FirstOrDefault(r => r.Element == to);

            if (fromRow is null || toRow is null) return;

            // Unless the keyboard is where the last range ended, a new one starts here.
            if (_anchor is null || !_anchorState || !Equals(_rangeEnd, fromRow.Key)) SetAnchor(fromRow.Key, true);

            SelectRange(toRow.Key);
        }

        public void Toggle(object key)
        {
            var select = !_selected.Contains(key);

            if (Mode == RowSelectionMode.Single) _selected.Clear();

            if (select) _selected.Add(key);
            else        _selected.Remove(key);

            SetAnchor(key, select);
            Changed();
        }

        public void SelectRange(object to)
        {
            var keys = _keysInOrder().ToList();
            var end  = keys.IndexOf(to);
            var from = _anchor is null ? -1 : keys.IndexOf(_anchor);

            if (end < 0) return;

            if (from < 0)
            {
                Toggle(to);
                return;
            }

            _rangeEnd = to;

            foreach (var key in _rangeFlipped) Set(key, !_anchorState);
            _rangeFlipped = new List<object>();

            for (var i = Math.Min(from, end); i <= Math.Max(from, end); i++)
            {
                if (_selected.Contains(keys[i]) == _anchorState) continue;

                Set(keys[i], _anchorState);
                if (i != from) _rangeFlipped.Add(keys[i]);
            }

            Changed();
        }

        public void SelectAll()
        {
            if (!IsMultiple) return;
            Replace(_keysInOrder());
        }

        public void Clear() => Replace(new object[0]);

        /// <summary>Makes exactly these rows the selection; a key no row has is left out.</summary>
        public void Replace(IEnumerable<object> keys)
        {
            var wanted = new HashSet<object>(keys);
            var next   = _keysInOrder().Where(k => wanted.Contains(k)).Distinct().ToList();

            if (!IsMultiple) next = next.Take(1).ToList();

            _anchor       = null;
            _rangeFlipped = new List<object>();

            if (next.Count == _selected.Count && next.All(k => _selected.Contains(k))) return;

            _selected.Clear();
            foreach (var key in next) _selected.Add(key);

            Changed();
        }

        /// <summary>
        /// The rows were replaced or some were taken out: what is no longer there is no longer selected, so an action
        /// never reaches a row the user cannot see. Returns whether that changed the selection.
        /// </summary>
        public bool Prune()
        {
            var present = new HashSet<object>(_keysInOrder());
            var gone    = _selected.Where(k => !present.Contains(k)).ToList();

            foreach (var key in gone) _selected.Remove(key);

            _rangeFlipped = new List<object>();
            if (_anchor is object && !present.Contains(_anchor)) _anchor = null;

            Refresh();

            var changed = gone.Count > 0 || _forgotten;
            _forgotten = false;

            return changed;
        }

        // Drops a key without a word: the next Prune reports the change.
        public void Forget(object key)
        {
            if (_selected.Contains(key)) _forgotten = true;
            _selected.Remove(key);
        }

        /// <summary>Draws the current selection on the rows and the header.</summary>
        public void Refresh()
        {
            foreach (var row in _rows) Draw(row, force: false);
            RefreshSelectAll();
        }

        private void Changed()
        {
            Refresh();
            _changed();
        }

        private void Set(object key, bool selected)
        {
            if (selected) _selected.Add(key);
            else          _selected.Remove(key);
        }

        private void SetAnchor(object key, bool state)
        {
            _anchor       = key;
            _anchorState  = state;
            _rangeEnd     = key;
            _rangeFlipped = new List<object>();

            if (state) _selected.Add(key);
        }

        private bool AllSelected()
        {
            var any = false;

            foreach (var key in _keysInOrder())
            {
                if (!_selected.Contains(key)) return false;
                any = true;
            }

            return any;
        }

        private void Draw(Row row, bool force)
        {
            var selected = _selected.Contains(row.Key);

            if (!force && row.Element.classList.contains("tss-selected") == selected) return;

            row.Element.UpdateClassIf(selected, "tss-selected");
            row.Element.setAttribute("aria-selected", selected ? "true" : "false");

            if (row.Check is object) row.Check.IsChecked = selected;
        }

        private void RefreshSelectAll()
        {
            if (_selectAll is null) return;

            var all = AllSelected();

            _selectAll.IsChecked                  = all;
            _selectAll.InnerElement.indeterminate = !all && Count > 0;
            _selectAll.InnerElement.disabled      = !_keysInOrder().Any();
        }

        private static CheckBox CreateCheck(string name)
        {
            var check = CheckBox();
            check.Render().classList.add("tss-selection-check");
            check.InnerElement.setAttribute("aria-label", name);
            return check;
        }
    }
}
