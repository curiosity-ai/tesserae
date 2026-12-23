using System;
using System.Collections.Generic;
using System.Linq;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// What <see cref="UptimeBars"/>, <see cref="UptimeCalendar"/> and <see cref="RunTape"/> share: the cells of one are a single tab stop the
    /// arrow keys move inside, rather than ninety, and each says its status in words, since a colour says nothing to
    /// a screen reader.
    /// </summary>
    internal sealed class UptimeCells
    {
        private readonly HTMLElement       _container;
        private readonly int               _perRow;
        private readonly List<HTMLElement> _cells = new List<HTMLElement>();
        private          Action            _hideTooltip;

        /// <param name="container">The element the cells are in.</param>
        /// <param name="perRow">How many cells Up and Down skip, or 0 when there is one row.</param>
        public UptimeCells(HTMLElement container, int perRow)
        {
            _container = container;
            _perRow    = perRow;
            _container.setAttribute("role", "group");
            _container.addEventListener("keydown", (Action<Event>)(e => OnKeyDown(e.As<KeyboardEvent>())));
        }

        public void Clear()
        {
            HideTooltip();
            _cells.Clear();
        }

        public void Add(HTMLElement cell, UptimeStatus status, IComponent tooltipContent) => Add(cell, NameOf(status), tooltipContent);

        public void Add(HTMLElement cell, string name, IComponent tooltipContent)
        {
            cell.setAttribute("role",       "img");
            cell.setAttribute("aria-label", name);

            if (tooltipContent is null) return;

            cell.onmouseenter = e => ShowTooltip(cell, tooltipContent);
            cell.onmouseleave = e => HideTooltip();
            cell.onfocus      = e => ShowTooltip(cell, tooltipContent);
            cell.onblur       = e => HideTooltip();
            cell.tabIndex     = _cells.Count == 0 ? 0 : -1;
            _cells.Add(cell);
        }

        /// <summary>Names the group after what it adds up to, e.g. "82 operational, 5 minor, 3 major".</summary>
        public void Describe(IEnumerable<UptimeStatus> statuses)
        {
            var parts = statuses.Where(s => s != UptimeStatus.None && s != UptimeStatus.Future)
               .GroupBy(s => s)
               .OrderByDescending(g => g.Count())
               .Select(g => g.Count() + " " + NameOf(g.Key).ToLower())
               .ToArray();

            Describe(parts.Length == 0 ? NameOf(UptimeStatus.None) : string.Join(", ", parts));
        }

        public void Describe(string summary) => _container.setAttribute("aria-label", summary);

        private static string NameOf(UptimeStatus status)
        {
            switch (status)
            {
                case UptimeStatus.Operational: return "Operational".t();
                case UptimeStatus.Minor:       return "Minor issue".t();
                case UptimeStatus.Major:       return "Major outage".t();
                case UptimeStatus.Maintenance: return "Maintenance".t();
                case UptimeStatus.Future:      return "Not yet".t();
                default:                       return "No data".t();
            }
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            var at = _cells.IndexOf(e.target.As<HTMLElement>());

            if (at < 0 || e.ctrlKey || e.metaKey || e.altKey) return;

            var to = at;

            switch (e.key)
            {
                case "ArrowRight": to = at + 1; break;
                case "ArrowLeft":  to = at - 1; break;
                case "ArrowDown":  if (_perRow == 0) return; to = at + _perRow; break;
                case "ArrowUp":    if (_perRow == 0) return; to = at - _perRow; break;
                case "Home":       to = 0; break;
                case "End":        to = _cells.Count - 1; break;
                case "Escape":
                {
                    if (_hideTooltip is null) return;
                    HideTooltip();
                    StopEvent(e);
                    return;
                }
                default: return;
            }

            StopEvent(e);

            if (to < 0 || to >= _cells.Count || to == at) return;

            _cells[at].tabIndex = -1;
            _cells[to].tabIndex = 0;
            _cells[to].focus();
        }

        private void ShowTooltip(HTMLElement target, IComponent content)
        {
            HideTooltip();
            Tippy.ShowFor(target, content.Render(), out _hideTooltip, placement: TooltipPlacement.Bottom, delayShow: 0, delayHide: 0, arrow: true, theme: "uptime", maxWidth: 320);
        }

        private void HideTooltip()
        {
            _hideTooltip?.Invoke();
            _hideTooltip = null;
        }
    }
}
