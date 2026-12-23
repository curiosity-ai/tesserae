using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// The keyboard side of a table's rows, shared by <see cref="DetailsList{T}"/> and <see cref="DataTable"/>: the rows
    /// are one Tab stop (a roving tabindex), the arrow keys, Home and End move between them, and Enter clicks the row.
    /// </summary>
    [Transpose.Name("tss.RowKeys")]
    internal sealed class RowKeys
    {
        // What a click can be meant for besides the row. The last two are how the toolkit marks something clickable that
        // is no control by its markup: a TextBlock or an Icon with an OnClick.
        private const string Controls = "a[href], button, input, select, textarea, label, summary, audio, video, [contenteditable='true'], "
                                      + "[role='button'], [role='link'], [role='checkbox'], [role='switch'], [role='radio'], [role='combobox'], [role='listbox'], [role='option'], "
                                      + "[role='menuitem'], [role='tab'], [role='slider'], [role='spinbutton'], [role='textbox'], [tabindex]:not([tabindex='-1']), "
                                      + ".tss-cursor-pointer, [style*='cursor: pointer']";

        private readonly HTMLElement        _body;
        private readonly string             _rowClass;
        private readonly Func<RowSelection> _selection;

        private HTMLElement _tabStop;

        public RowKeys(HTMLElement body, string rowClass, Func<RowSelection> selection)
        {
            _body      = body;
            _rowClass  = rowClass;
            _selection = selection;

            // One listener for every row, present and future: rows come and go with sorting and paging.
            DelegatedEvents.On(body, "keydown", e => OnKeyDown(e.As<KeyboardEvent>()));
            DelegatedEvents.On(body, "focusin", OnFocusIn);
        }

        /// <summary>Focuses an element without scrolling it into view: it was just clicked, so it is where the user is looking.</summary>
        public static void FocusInPlace(HTMLElement element) => Transpose.Script.Write("{0}.focus({ preventScroll: true })", element);

        /// <summary>Whether the event began on a control inside the row, so it is that control's and not the row's.</summary>
        public static bool StartedOnControl(Event e, HTMLElement row)
        {
            var target  = e.target.As<HTMLElement>();
            var control = target?.closest(Controls).As<HTMLElement>();

            return control != null && control != row && row.contains(control);
        }

        // Keeps the row the keyboard was last on as the Tab stop (rows are reused, so it survives a sort), or the
        // first row when that one is gone.
        public void Refresh()
        {
            if (_tabStop is object && _tabStop.parentElement == _body) return;

            _tabStop = Rows().FirstOrDefault();

            if (_tabStop is object) _tabStop.tabIndex = 0;
        }

        /// <summary>Puts the replacement of a row where the keyboard was on the old one.</summary>
        public void Replaced(HTMLElement oldRow, HTMLElement newRow)
        {
            if (oldRow != _tabStop) return;

            _tabStop        = newRow;
            newRow.tabIndex = 0;
        }

        /// <summary>Moves the focus to the row the keyboard was last on. False when there are no rows.</summary>
        public bool Focus()
        {
            Refresh();

            if (_tabStop is null) return false;

            FocusInPlace(_tabStop);
            return true;
        }

        private List<HTMLElement> Rows()
        {
            var rows     = new List<HTMLElement>();
            var children = _body.children;

            for (uint i = 0; i < children.length; i++)
            {
                var child = (HTMLElement)children[i];
                if (child.classList.contains(_rowClass)) rows.Add(child);
            }

            return rows;
        }

        private void MoveTo(HTMLElement row)
        {
            if (row is null || row == _tabStop) return;

            if (_tabStop is object) _tabStop.tabIndex = -1;

            _tabStop     = row;
            row.tabIndex = 0;
        }

        // A click (or a Tab into something inside a row) makes that row the one the keyboard continues from.
        private void OnFocusIn(Event e)
        {
            var row = e.target.As<HTMLElement>()?.closest("." + _rowClass).As<HTMLElement>();

            if (row != null && row.parentElement == _body) MoveTo(row);
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            var row = e.target.As<HTMLElement>();

            // Only keys pressed on a row itself: a field or button inside a cell keeps its own keys.
            if (e.altKey || row == null || row.parentElement != _body || !row.classList.contains(_rowClass)) return;

            var selection = _selection();

            if (selection is object && selection.OnRowKeyDown(e, row))
            {
                UI.StopEvent(e);
                return;
            }

            if (e.ctrlKey || e.metaKey) return;

            var rows  = Rows();
            var index = rows.IndexOf(row);
            HTMLElement next = null;

            switch (e.key)
            {
                case "ArrowDown": next = index + 1 < rows.Count ? rows[index + 1] : null; break;
                case "ArrowUp":   next = index > 0 ? rows[index - 1] : null; break;
                case "Home":      next = rows.FirstOrDefault(); break;
                case "End":       next = rows.LastOrDefault(); break;
                case "Enter":
                case " ":
                    e.preventDefault();
                    row.click(); //Runs the row's click handler, when it has one
                    return;
                default: return;
            }

            e.preventDefault();

            if (next is null) return;

            MoveTo(next);
            next.focus();

            if (e.shiftKey) selection?.ExtendTo(row, next);
        }
    }
}
