using System.Collections.Generic;
using System.Linq;

namespace Tesserae
{
    /// <summary>
    /// How wide the rows of a <see cref="DetailsList{T}"/> are when some of its columns are percentages.
    /// </summary>
    /// <remarks>
    /// Percentages beside fixed widths can add up to more than the list. The rows then have to be wider than the list, but
    /// a percentage in a row is one of the row, so widening the row alone would widen the columns, and the row again. The
    /// width of the rows is therefore written from the columns, and a percentage column works back from the row to the
    /// list: every column is as wide as its share of the list, and the rows end where the columns do. All of it is CSS,
    /// computed once from the column definitions, so nothing is measured and a resize of the list needs no script.
    /// </remarks>
    [Transpose.Name("tss.ColumnShares")]
    internal sealed class ColumnShares
    {
        private readonly string _shared; // What a percentage is a percentage of: the list, less the checkbox column

        public ColumnShares(IEnumerable<IDetailsListColumn> columns, int checkColumnWidth)
        {
            _shared   = checkColumnWidth > 0 ? "(100% - " + checkColumnWidth + "px)" : "100%";
            RowsWidth = "100%";

            var list = _shared;
            var fix  = new List<string>();
            var open = 0d;                                 // Percent, of the columns that have no maximum
            var caps = new List<(double Percent, double Max)>();

            foreach (var column in columns)
            {
                var width = column.Width;
                var max   = column.MaxWidth;

                if (max is object && max.Unit != Unit.Pixels) return; // Not something to add up here: the rows stay as wide as the list

                if (width.Unit == Unit.Percent)
                {
                    if (max is object) caps.Add((width.Size, max.Size)); else open += width.Size;
                }
                else if (width.Unit == Unit.FR)
                {
                    fix.Add("10px"); // Where it starts before it grows into the space left, see DetailsList.SizeToColumn
                }
                else if (width.Unit == Unit.Default || width.Unit == Unit.Auto || width.Unit == Unit.Inherit)
                {
                    return;
                }
                else
                {
                    fix.Add(max is object ? "min(" + width + ", " + max + ")" : width.ToString());
                }
            }

            var percent = open + caps.Sum(c => c.Percent);

            if (percent <= 0 || (fix.Count == 0 && percent <= 100))
            {
                if (fix.Count > 0) RowsWidth = "max(100%, " + checkColumnWidth + "px + " + string.Join(" + ", fix) + ")";
                return;
            }

            var columnsWidth = new List<string>(fix);
            if (open > 0) columnsWidth.Add(list + " * " + open + " / 100");
            columnsWidth.AddRange(caps.Select(c => "min(" + list + " * " + c.Percent + " / 100, " + c.Max + "px)"));

            RowsWidth = "max(100%, " + checkColumnWidth + "px + " + string.Join(" + ", columnsWidth) + ")";

            // From the row back to the list. The columns reach their maximum one after the other as the list gets wider, and
            // between two of those points the rows grow evenly with it; the largest of the answers is the one that holds.
            var answers = new List<string>();
            var reached = new List<string>(fix);

            foreach (var cap in caps.OrderBy(c => c.Max / c.Percent).Concat(new[] { (Percent: 0d, Max: 0d) }))
            {
                if (percent < 0.001) break;

                answers.Add("(" + list + (reached.Count > 0 ? " - (" + string.Join(" + ", reached) + ")" : "") + ") * 100 / " + percent);

                percent -= cap.Percent;
                reached.Add(cap.Max + "px");
            }

            _shared = "min(" + list + ", max(" + string.Join(", ", answers) + "))";
        }

        /// <summary>The width of the header and of every row, as CSS, where 100% is the list.</summary>
        public string RowsWidth { get; }

        /// <summary>The width of a percentage column, as CSS, where 100% is the row.</summary>
        public string WidthOf(double percent) => _shared == "100%" ? percent + "%" : "calc(" + _shared + " * " + percent + " / 100)";
    }
}
