using System;
using System.Collections.Generic;
using System.Linq;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// How the content of a <see cref="DataTable"/> column sits in its cells.
    /// </summary>
    [Enum(Emit.StringName)]
    public enum DataTableAlign
    {
        Start,
        Center,
        End
    }

    /// <summary>
    /// A table whose cells are components: a header band over rows that hold whatever the columns call for -
    /// a label, a <see cref="Sparkline"/>, a <see cref="TrendBadge"/>, a <see cref="TargetBar"/>. A row can
    /// carry a colored accent on its leading edge, to flag its state at a glance.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="DetailsList{T}"/>, which is driven by item objects, the rows here are just the
    /// components you hand it; there is no sorting or paging. It is the right size for a dashboard panel
    /// of a dozen rows. Rows can be selected (<see cref="Selectable"/>) and are told apart by the key given to
    /// <see cref="KeyedRow(string, IComponent[])"/>.
    /// </remarks>
    [Transpose.Name("tss.DataTable")]
    public sealed class DataTable : ComponentBase<DataTable, HTMLElement>
    {
        private readonly HTMLElement          _header;
        private readonly HTMLElement          _body;
        private readonly List<string>         _widths  = new List<string>();
        private readonly List<DataTableAlign> _aligns  = new List<DataTableAlign>();
        private readonly List<TableRow>       _rows    = new List<TableRow>();

        private int                                       _unkeyedRows;
        private RowSelection                              _selection;
        private RowKeys                                   _rowKeys;
        private Action<IReadOnlyList<string>>             _selectionChanged;
        private Func<IReadOnlyList<string>, IComponent[]> _selectionActions;
        private SelectionStrip                            _selectionStrip;
        private HTMLElement                               _frame;
        private Func<IComponent>                          _emptyMessage;
        private HTMLElement                               _emptyRow;
        private double                                    _pruneTimeout;

        private sealed class TableRow
        {
            public string      Key;
            public HTMLElement Element;
        }

        private readonly List<string>         _titles  = new List<string>();
        private          bool                 _stackWhenNarrow = true;

        // As wide as this, a table that does not fit is still better scrolled than taken apart.
        private const int StackBelow = 560;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public DataTable()
        {
            _header = Div(Att("tss-datatable-header", role: "row"));
            _body   = Div(Att("tss-datatable-body", role: "rowgroup"));

            InnerElement = Div(Att("tss-datatable", role: "table"), _header, _body);

            var resizeObserver = new ResizeObserver((entries, obs) => UpdateStacked());

            DomObserver.WhenMounted(InnerElement, () =>
            {
                resizeObserver.observe(InnerElement);
                UpdateStacked();
                DomObserver.WhenRemoved(InnerElement, () => resizeObserver.unobserve(InnerElement));
            });
        }

        /// <summary>
        /// Whether the table is drawn as a list of rows on a narrow screen (the default) rather than scrolled
        /// sideways: the first column becomes the row's title, the others a line each after their heading, and a last
        /// column without a heading, which is where the actions are, sits at the end. It goes by the table's own width
        /// and only when its columns do not fit, so one made to fit (<c>--tss-datatable-min-width</c>) stays a table.
        /// </summary>
        public DataTable StackWhenNarrow(bool value = true)
        {
            _stackWhenNarrow = value;
            UpdateStacked();
            return this;
        }

        private void UpdateStacked()
        {
            var width = InnerElement.clientWidth;

            if (width <= 0 && _stackWhenNarrow) return; // Not laid out: nothing to go by yet

            // The header keeps its minimum width while it is hidden, so it says what the columns need either way
            if (!double.TryParse((window.getComputedStyle(_header).minWidth ?? "").Replace("px", ""), out var needed)) needed = 0;

            InnerElement.UpdateClassIf(_stackWhenNarrow && width < needed && width < StackBelow, "tss-datatable-stacked");
        }

        /// <summary>
        /// Adds a column. Call it for every column before adding rows.
        /// </summary>
        /// <param name="title">The heading of the column, drawn in small capitals in the header band.</param>
        /// <param name="width">The width of the column. Columns without one share what is left equally.</param>
        /// <param name="align">How the heading and the cells of the column are aligned.</param>
        public DataTable Column(string title, UnitSize width = null, DataTableAlign align = DataTableAlign.Start)
        {
            _widths.Add(width is object ? width.ToString() : "minmax(0, 1fr)");
            _aligns.Add(align);
            _titles.Add(title ?? string.Empty);

            var cell = Div(Att("tss-datatable-cell tss-datatable-heading", role: string.IsNullOrEmpty(title) ? CellRole : "columnheader", text: title ?? string.Empty));
            ApplyAlign(cell, align);
            _header.appendChild(cell);

            ApplyColumns();

            return this;
        }

        private string CellRole => _selection is object ? "gridcell" : "cell";

        private bool HasCheckColumn => _selection is object && _selection.IsMultiple;

        private void ApplyColumns()
        {
            if (_widths.Count == 0) return;

            InnerElement.style.setProperty("--tss-datatable-columns", (HasCheckColumn ? "24px " : "") + string.Join(" ", _widths));
        }

        /// <summary>
        /// Adds a row, one component per column.
        /// </summary>
        public DataTable Row(params IComponent[] cells) => Row(null, cells);

        /// <summary>
        /// Adds a row with a colored accent on its leading edge, one component per column.
        /// </summary>
        /// <param name="accent">Any CSS color, or a theme variable; null leaves the edge bare.</param>
        public DataTable Row(string accent, params IComponent[] cells) => AddRow(NextUnkeyed(), accent, cells);

        /// <summary>
        /// Adds a row under a key of its own, one component per column. The key is what the selection holds on to and
        /// reports; a row that is there under the same key already is replaced in place, and stays selected.
        /// </summary>
        public DataTable KeyedRow(string key, params IComponent[] cells) => KeyedRow(key, null, cells);

        /// <summary>
        /// Adds a row under a key of its own, with a colored accent on its leading edge.
        /// </summary>
        /// <param name="key">What identifies the row, such as the id of the record it shows.</param>
        /// <param name="accent">Any CSS color, or a theme variable; null leaves the edge bare.</param>
        public DataTable KeyedRow(string key, string accent, params IComponent[] cells) => AddRow(key ?? throw new ArgumentNullException(nameof(key)), accent, cells);

        private string NextUnkeyed()
        {
            string key;

            do key = (_unkeyedRows++).ToString();
            while (_rows.Any(r => r.Key == key));

            return key;
        }

        private DataTable AddRow(string key, string accent, IComponent[] cells)
        {
            var row = Div(Att("tss-datatable-row", role: "row"));

            if (!string.IsNullOrEmpty(accent))
            {
                row.classList.add("tss-datatable-accented");
                row.style.setProperty("--tss-datatable-accent", accent);
            }

            for (int i = 0; i < cells.Length; i++)
            {
                var cell = Div(Att("tss-datatable-cell", role: CellRole));
                ApplyAlign(cell, i < _aligns.Count ? _aligns[i] : DataTableAlign.Start);

                if (i > 0 && i < _titles.Count && _titles[i].Length > 0) cell.setAttribute("data-heading", _titles[i]);

                cell.UpdateClassIf(cells[i] is null, "tss-datatable-cell-empty");

                if (cells[i] is object)
                {
                    cell.appendChild(cells[i].Render());
                }

                row.appendChild(cell);
            }

            var existing = _rows.FirstOrDefault(r => r.Key == key);

            if (existing is object)
            {
                var old      = existing.Element;
                var hadFocus = document.activeElement == old;

                _selection?.Detach(old);
                _body.replaceChild(row, old);
                existing.Element = row;
                MakeSelectable(existing);
                _rowKeys?.Replaced(old, row);

                if (hadFocus) RowKeys.FocusInPlace(row);
            }
            else
            {
                var added = new TableRow { Key = key, Element = row };

                _rows.Add(added);
                _body.appendChild(row);
                MakeSelectable(added);
                _rowKeys?.Refresh();
            }

            RowsChanged();

            return this;
        }

        /// <summary>
        /// Removes the row with the given key, if there is one.
        /// </summary>
        public DataTable RemoveRow(string key)
        {
            var row = _rows.FirstOrDefault(r => r.Key == key);

            if (row is null) return this;

            _rows.Remove(row);
            _selection?.Detach(row.Element);
            row.Element.remove();
            _rowKeys?.Refresh();

            RowsChanged();

            return this;
        }

        /// <summary>
        /// Removes every row, keeping the columns. Rows added back under the same key straight away stay selected.
        /// </summary>
        public DataTable Clear()
        {
            _rows.Clear();
            _selection?.DetachAll();

            while (_body.firstChild != null)
            {
                _body.removeChild(_body.firstChild);
            }

            _emptyRow = null;

            // Rows without a key are told apart by the order they were added in, which starts again here: "0" is another
            // row from now on, so it does not take over the selection of the old one.
            if (_selection is object && _unkeyedRows > 0)
            {
                var unkeyed = Enumerable.Range(0, _unkeyedRows).Select(i => i.ToString()).ToArray();
                foreach (var key in unkeyed) _selection.Forget(key);
            }

            _unkeyedRows = 0;

            RowsChanged();

            return this;
        }

        /// <summary>
        /// Sets what the table shows while it has no rows, such as an <see cref="EmptyState"/>.
        /// </summary>
        public DataTable WithEmptyMessage(Func<IComponent> emptyMessageGenerator)
        {
            _emptyMessage = emptyMessageGenerator ?? throw new ArgumentNullException(nameof(emptyMessageGenerator));

            _emptyRow?.remove();
            _emptyRow = null;
            ShowEmptyMessage();

            return this;
        }

        private void ShowEmptyMessage()
        {
            if (_rows.Count > 0)
            {
                _emptyRow?.remove();
                _emptyRow = null;
                return;
            }

            if (_emptyMessage is null || _emptyRow is object) return;

            _emptyRow = Div(Att("tss-datatable-empty", role: "row"), Div(Att(role: CellRole), _emptyMessage().Render()));
            _body.appendChild(_emptyRow);
        }

        /// <summary>
        /// Lets the user select rows. <see cref="RowSelectionMode.Multiple"/> adds a checkbox column with a select-all in
        /// the header; Shift takes a range, by click or from the keyboard (Space, Shift and the arrow keys, Ctrl+A,
        /// Escape). The selection is by the key of <see cref="KeyedRow(string, IComponent[])"/>; a row without one is
        /// known by the position it was added at ("0", "1", ...) until the next <see cref="Clear"/>.
        /// </summary>
        public DataTable Selectable(RowSelectionMode mode = RowSelectionMode.Multiple)
        {
            if (_selection is object) throw new InvalidOperationException("The rows are selectable already");
            if (mode == RowSelectionMode.None) return this;

            _selection = new RowSelection(mode, () => _rows.Select(r => (object)r.Key), OnSelectionChange);
            _rowKeys   = new RowKeys(_body, "tss-datatable-row", () => _selection);

            // Rows that can be selected make it a widget that is operated, which is what a grid is and a table is not.
            InnerElement.setAttribute("role", "grid");
            InnerElement.classList.add("tss-datatable-selectable");
            foreach (var cell in InnerElement.querySelectorAll(".tss-datatable-cell[role='cell'], .tss-datatable-empty > [role='cell']")) cell.As<HTMLElement>().setAttribute("role", "gridcell");

            if (HasCheckColumn)
            {
                InnerElement.setAttribute("aria-multiselectable", "true");

                var selectAll = _selection.AttachSelectAll(Div(Att("tss-datatable-cell tss-datatable-heading tss-selection-cell", role: "columnheader")));
                selectAll.setAttribute("data-label", "Select all".t()); // Drawn beside it when the table is a list
                _header.insertBefore(selectAll, _header.firstChild);

                ApplyColumns();
            }

            foreach (var row in _rows) MakeSelectable(row);

            _rowKeys.Refresh();
            _selection.Refresh();

            return this;
        }

        /// <summary>
        /// Registers a callback for every change of the selection, whether the user or the application made it. It is
        /// given the keys of the selected rows, in the order of the table.
        /// </summary>
        public DataTable OnSelectionChanged(Action<IReadOnlyList<string>> onSelectionChanged)
        {
            _selectionChanged += onSelectionChanged;
            return this;
        }

        /// <summary>
        /// Adds a strip above the table that shows, while rows are selected, how many there are, a button to clear them and
        /// the actions to run on them. It takes the place of <paramref name="toolbar"/>, so nothing moves when it appears.
        /// </summary>
        /// <param name="actions">The actions for the selected keys, asked for again on every change of the selection.</param>
        /// <param name="toolbar">What the strip shows while nothing is selected.</param>
        public DataTable SelectionBar(Func<IReadOnlyList<string>, IComponent[]> actions, IComponent toolbar = null)
        {
            if (_selection is null) Selectable();

            _selectionActions = actions ?? throw new ArgumentNullException(nameof(actions));

            var strip = new SelectionStrip(toolbar, () => _selection.Clear(), () => _rowKeys.Focus());

            if (_frame is null)
            {
                // The strip is not part of the table, so from here on a frame around the two is what gets laid out. It
                // takes over the sizing the table was given, and its place if it is on the page already.
                _frame = Div(Att("tss-datatable-frame"));

                var parent = InnerElement.parentElement;
                if (parent != null) parent.replaceChild(_frame, InnerElement);

                Stack.CopyStylesDefinedWithExtension(InnerElement, _frame);
                _frame.appendChild(InnerElement);
            }
            else
            {
                _selectionStrip.Element.remove();
            }

            _selectionStrip = strip;
            _frame.insertBefore(strip.Element, InnerElement);

            ShowSelection();

            return this;
        }

        /// <summary>
        /// Gets the keys of the selected rows, in the order of the table.
        /// </summary>
        public IReadOnlyList<string> SelectedKeys => _selection is null ? new List<string>() : _rows.Where(r => _selection.IsSelected(r.Key)).Select(r => r.Key).ToList();

        /// <summary>
        /// Makes the rows with the given keys the selection.
        /// </summary>
        public DataTable SelectKeys(params string[] keys)
        {
            _selection?.Replace(keys);
            return this;
        }

        /// <summary>
        /// Selects every row.
        /// </summary>
        public DataTable SelectAll()
        {
            _selection?.SelectAll();
            return this;
        }

        /// <summary>
        /// Clears the selection.
        /// </summary>
        public DataTable ClearSelection()
        {
            _selection?.Clear();
            return this;
        }

        private void MakeSelectable(TableRow row)
        {
            if (_selection is null) return;

            var element   = row.Element;
            var firstCell = element.firstElementChild;
            var name      = firstCell?.textContent;

            HTMLElement checkCell = null;

            if (HasCheckColumn)
            {
                checkCell = Div(Att("tss-datatable-cell tss-selection-cell", role: "gridcell"));
                element.insertBefore(checkCell, firstCell);
            }

            element.tabIndex = -1; //Roving: RowKeys gives one row 0

            var selectable = _selection.Attach(element, row.Key, checkCell, name);

            DelegatedEvents.On(element, "click", e =>
            {
                if (!RowKeys.StartedOnControl(e, element)) _selection.OnRowClick(e.As<MouseEvent>(), selectable, rowHasOwnClick: false);
            });
        }

        private void RowsChanged()
        {
            ShowEmptyMessage();

            if (_selection is null) return;

            _selection.Refresh();

            if (!_selection.NeedsPrune) return;

            // Rows come one call at a time, often right after a Clear: what the selection has lost is settled once they
            // are all in.
            window.clearTimeout(_pruneTimeout);
            _pruneTimeout = window.setTimeout(_ =>
            {
                if (_selection.Prune()) OnSelectionChange();
            }, 0);
        }

        private void OnSelectionChange()
        {
            ShowSelection();
            _selectionChanged?.Invoke(SelectedKeys);
        }

        private void ShowSelection()
        {
            if (_selectionStrip is null) return;

            var keys = SelectedKeys;

            _selectionStrip.Show(keys.Count, keys.Count > 0 ? _selectionActions(keys) : null);
        }

        /// <summary>
        /// Tightens the padding of the header and the rows.
        /// </summary>
        public DataTable Compact(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-datatable-compact");

            return this;
        }

        private static void ApplyAlign(HTMLElement cell, DataTableAlign align)
        {
            cell.UpdateClassIf(align == DataTableAlign.Center, "tss-datatable-align-center");
            cell.UpdateClassIf(align == DataTableAlign.End,    "tss-datatable-align-end");
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => _frame ?? InnerElement;
    }
}
