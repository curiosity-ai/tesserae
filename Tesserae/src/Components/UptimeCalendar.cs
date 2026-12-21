using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A calendar-grid visualisation of daily uptime / availability over a multi-month window.
    /// </summary>
    [Transpose.Name("tss.UptimeCalendar")]
    public class UptimeCalendar : IComponent, IHasMarginPadding
    {
        private readonly HTMLElement _container;
        private readonly HTMLElement _grid;
        private readonly UptimeCells _cells;

        /// <summary>
        /// Gets or sets the CSS margin of the component.
        /// </summary>
        public string Margin  { get => _container.style.margin;  set => _container.style.margin = value; }
        /// <summary>
        /// Gets or sets the CSS padding of the component.
        /// </summary>
        public string Padding { get => _container.style.padding; set => _container.style.padding = value; }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public UptimeCalendar(string title, string subtitle)
        {
            _grid  = Div(Att("tss-uptime-month-grid"));
            _cells = new UptimeCells(_grid, perRow: 7);

            var header = Div(Att("tss-uptime-month-header"),
                Span(Att(text: title)),
                Span(Att(text: subtitle))
            );

            _container = Div(Att("tss-uptime-month-card"), header, _grid);
        }

        /// <summary>
        /// Adds the given items to the component.
        /// </summary>
        public UptimeCalendar Items(IEnumerable<(UptimeStatus status, IComponent tooltipContent)> items)
        {
            ClearChildren(_grid);
            _cells.Clear();

            var all = items.ToList();

            foreach (var item in all)
            {
                var day = Div(Att(GetStatusClass(item.status)));

                if (item.status != UptimeStatus.None) _cells.Add(day, item.status, item.status == UptimeStatus.Future ? null : item.tooltipContent);

                _grid.appendChild(day);
            }

            _cells.Describe(all.Select(i => i.status));

            return this;
        }

        private string GetStatusClass(UptimeStatus status)
        {
            var baseClass = status == UptimeStatus.None ? "tss-uptime-month-empty" : "tss-uptime-month-day";

            switch (status)
            {
                case UptimeStatus.Operational: return $"{baseClass} operational";
                case UptimeStatus.Minor: return $"{baseClass} minor";
                case UptimeStatus.Major: return $"{baseClass} major";
                case UptimeStatus.Maintenance: return $"{baseClass} maintenance";
                case UptimeStatus.Future: return $"{baseClass} future";
                case UptimeStatus.None:
                default:
                    return baseClass;
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;
    }
}
