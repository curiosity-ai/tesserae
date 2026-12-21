using System;
using System.Collections.Generic;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The data behind a chart as rows and columns, read when it is asked for: a monitoring series holds tens of
    /// thousands of samples, and formatting all of them for a table nobody opened would cost more than the chart.
    /// </summary>
    internal sealed class ChartDataRows
    {
        public ChartDataRows(string[] columns, int rowCount, Func<int, int, object> raw, Func<int, int, string> text)
        {
            Columns  = columns;
            if (columns.Length > 0 && string.IsNullOrEmpty(columns[0])) columns[0] = "Category";
            RowCount = rowCount;
            Raw      = raw;
            Text     = text;
        }

        /// <summary>The column headers. The first column names the row.</summary>
        public string[] Columns { get; }

        public int RowCount { get; }

        /// <summary>The value of a cell (row, column) as it is exported: a double, a string, or null for no value.</summary>
        public Func<int, int, object> Raw { get; }

        /// <summary>The text of a cell (row, column) as the table shows it.</summary>
        public Func<int, int, string> Text { get; }

        /// <summary>The rows as CSV (RFC 4180), numbers in full and with a decimal point whatever the language of the page.</summary>
        public string ToCsv()
        {
            var lines = new List<string>();
            var cells = new string[Columns.Length];

            for (int c = 0; c < Columns.Length; c++) cells[c] = CsvText(Columns[c]);
            lines.Add(string.Join(",", cells));

            for (int r = 0; r < RowCount; r++)
            {
                for (int c = 0; c < Columns.Length; c++)
                {
                    var value = Raw(r, c);

                    if (value is null) cells[c] = "";
                    else if (IsNumber(value)) cells[c] = Script.Write<string>("String({0})", value);
                    else cells[c] = CsvText(value.ToString());
                }

                lines.Add(string.Join(",", cells));
            }

            return string.Join("\r\n", lines) + "\r\n";
        }

        internal static bool IsNumber(object value) => Script.Write<bool>("typeof {0} === 'number'", value);

        private static string CsvText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            //A label that starts like a formula is run as one by a spreadsheet, and labels are often somebody else's data.
            if (Script.Write<bool>("/^[=@\\t\\r]|^[+-](?![\\d.,\\s]*%?$)/.test({0})", text)) text = "'" + text;

            return text.IndexOf(',') >= 0 || text.IndexOf('"') >= 0 || text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0
                ? "\"" + text.Replace("\"", "\"\"") + "\""
                : text;
        }

        /// <summary>Saves the rows as a CSV file.</summary>
        public void Download(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) fileName = "chart";
            if (!fileName.EndsWith(".csv")) fileName += ".csv";

            var csv = ToCsv();

            //The byte order mark is what makes Excel read the file as UTF-8
            Script.Write(@"(function () {
                var url = URL.createObjectURL(new Blob(['\ufeff', {0}], { type: 'text/csv;charset=utf-8' }));
                var link = document.createElement('a');
                link.href = url;
                link.download = {1};
                document.body.appendChild(link);
                link.click();
                document.body.removeChild(link);
                window.setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
            })();", csv, fileName);
        }
    }

    /// <summary>
    /// The "show as table" switch of a chart and the table it shows. The table lies over the drawing, which stays laid
    /// out under it: the chart keeps its size, and going back to it draws nothing again.
    /// </summary>
    internal sealed class ChartDataView
    {
        private const int RowsPerPage = 200;

        private readonly HTMLElement         _host;
        private readonly HTMLElement         _actions;
        private readonly Func<ChartDataRows> _read;
        private readonly Func<string>        _name;
        private readonly Button              _toggle;
        private readonly Button              _save;

        private HTMLElement   _view;
        private HTMLElement   _body;
        private ChartDataRows _rows;
        private int           _drawn;

        /// <param name="host">The chart's root element, positioned.</param>
        /// <param name="actions">The chart's group of corner buttons.</param>
        /// <param name="read">Reads the data. Null when the chart cannot tell what it draws, which hides the switch.</param>
        /// <param name="name">What the chart is called, for the table's accessible name.</param>
        /// <param name="save">Saves the data as CSV.</param>
        public ChartDataView(HTMLElement host, HTMLElement actions, Func<ChartDataRows> read, Func<string> name, Action save)
        {
            _host    = host;
            _actions = actions;
            _read    = read;
            _name    = name;

            //Through a local, so that the handlers keep this view as their receiver
            var view = this;

            _toggle = Button().Compact().SetIcon(UIcons.Table).Tooltip("Show as table").OnClick(() => view.Show(!view.IsShown));
            _save   = Button().Compact().SetIcon(UIcons.FileCsv).Tooltip("Save as CSV").OnClick(save);

            var saveElement = _save.Render();
            saveElement.classList.add("tss-chart-save-csv");

            var toggleElement = _toggle.Render();
            toggleElement.classList.add("tss-chart-toggle-table");
            toggleElement.setAttribute("aria-pressed", "false");

            //Before the export button, whichever of the two was asked for first
            _actions.insertBefore(toggleElement, _actions.firstChild);
            _actions.insertBefore(saveElement, toggleElement);
        }

        public bool IsShown => _view is object;

        public void Show(bool show)
        {
            if (show == IsShown) return;

            _toggle.Render().setAttribute("aria-pressed", show ? "true" : "false");
            _host.UpdateClassIf(show, "tss-chart-as-table");

            if (!show)
            {
                _view.remove();
                _view = null;
                _body = null;
                _rows = null;
                return;
            }

            _view = Div(Att("tss-chart-table"));
            _view.setAttribute("role", "region");
            _view.setAttribute("tabindex", "0");
            _view.addEventListener("scroll", (Action<Event>)(_ => DrawRowsInReach()));
            _host.insertBefore(_view, _actions);
            Fill();
        }

        /// <summary>Brings the switch, and the table when it is showing, up to date with the chart's data.</summary>
        public void Refresh()
        {
            var rows      = _read();
            var available = rows is object;

            _toggle.Render().style.display = available ? "" : "none";

            if (!available) Show(false);
            else if (IsShown) Fill(rows);
        }

        /// <summary>Takes the switch and the table away.</summary>
        public void Remove()
        {
            Show(false);
            _toggle.Render().remove();
            _save.Render().remove();
        }

        private void Fill(ChartDataRows rows = null)
        {
            _rows = rows ?? _read();

            if (_rows is null)
            {
                Show(false);
                return;
            }

            var top  = _view.scrollTop;
            var keep = Math.Max(RowsPerPage, _drawn);

            ClearChildren(_view);
            _view.setAttribute("aria-label", _name() + ", data");
            _drawn = 0;

            var table = document.createElement("table").As<HTMLElement>();
            table.setAttribute("aria-rowcount", (_rows.RowCount + 1).ToString());

            var head = document.createElement("thead").As<HTMLElement>();
            var row  = document.createElement("tr").As<HTMLElement>();

            for (int c = 0; c < _rows.Columns.Length; c++)
            {
                var cell = document.createElement("th").As<HTMLElement>();
                cell.setAttribute("scope", "col");
                cell.textContent = _rows.Columns[c];
                if (c > 0 && _rows.RowCount > 0 && ColumnIsNumeric(c)) cell.classList.add("tss-chart-table-number");
                row.appendChild(cell);
            }

            head.appendChild(row);
            table.appendChild(head);

            _body = document.createElement("tbody").As<HTMLElement>();
            table.appendChild(_body);
            _view.appendChild(table);

            DrawRows(keep);
            _view.scrollTop = top;
        }

        //By the first value there is: a column's first rows may be gaps
        private bool ColumnIsNumeric(int column)
        {
            for (int r = 0; r < _rows.RowCount; r++)
            {
                var value = _rows.Raw(r, column);
                if (value is object) return ChartDataRows.IsNumber(value);
            }

            return false;
        }

        //A row per sample of a dense series would be a page of its own, so rows are drawn as the reader gets to them
        private void DrawRowsInReach()
        {
            if (_view.scrollTop + _view.clientHeight > _view.scrollHeight - 400) DrawRows(RowsPerPage);
        }

        private void DrawRows(int count)
        {
            if (_rows is null) return;

            var end = Math.Min(_rows.RowCount, _drawn + count);

            for (int r = _drawn; r < end; r++)
            {
                var row = document.createElement("tr").As<HTMLElement>();
                row.setAttribute("aria-rowindex", (r + 2).ToString());

                for (int c = 0; c < _rows.Columns.Length; c++)
                {
                    var cell = document.createElement(c == 0 ? "th" : "td").As<HTMLElement>();
                    if (c == 0) cell.setAttribute("scope", "row");
                    else if (_rows.Raw(r, c) is object value && ChartDataRows.IsNumber(value)) cell.classList.add("tss-chart-table-number");
                    cell.textContent = _rows.Text(r, c) ?? "";
                    row.appendChild(cell);
                }

                _body.appendChild(row);
            }

            _drawn = end;
        }
    }
}
