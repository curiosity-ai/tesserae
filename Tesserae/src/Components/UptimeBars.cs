using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A horizontal series of small status bars showing per-period uptime / availability over a time window.
    /// </summary>
    [Transpose.Name("tss.UptimeBars")]
    public class UptimeBars : IComponent, IHasMarginPadding
    {
        private readonly HTMLElement _container;
        private readonly HTMLElement _barsContainer;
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
        public UptimeBars()
        {
            _barsContainer = Div(Att("tss-uptime-bars"));
            _cells         = new UptimeCells(_barsContainer, perRow: 0);
            _container = Div(Att("tss-uptime-row"), _barsContainer);
        }

        /// <summary>
        /// Adds the given items to the component.
        /// </summary>
        public UptimeBars Items(IEnumerable<(UptimeStatus status, IComponent tooltipContent)> items)
        {
            ClearChildren(_barsContainer);
            _cells.Clear();

            var all = items.ToList();

            foreach (var item in all)
            {
                var bar = Span(Att(GetStatusClass(item.status)));

                _cells.Add(bar, item.status, item.tooltipContent);

                _barsContainer.appendChild(bar);
            }

            _cells.Describe(all.Select(i => i.status));

            return this;
        }

        /// <summary>
        /// Renders the component in a compact form.
        /// </summary>
        public UptimeBars Compact()
        {
            _barsContainer.classList.add("tss-uptime-bars-compact");
            return this;
        }

        private string GetStatusClass(UptimeStatus status)
        {
            switch (status)
            {
                case UptimeStatus.Operational: return "operational";
                case UptimeStatus.Minor: return "minor";
                case UptimeStatus.Major: return "major";
                case UptimeStatus.Maintenance: return "maintenance";
                case UptimeStatus.Future: return "future";
                case UptimeStatus.None:
                default:
                    return "none";
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;
    }
}
