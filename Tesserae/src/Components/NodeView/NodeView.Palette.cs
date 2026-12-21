using System;
using TNT;
using static TNT.T;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    public partial class NodeView
    {
        private const string NARROW_CLASS       = "tss-nodeview-narrow";
        private const string PALETTE_OPEN_CLASS = "tss-nodeview-palette-open";

        // Narrower than this and the 250px palette leaves less than a node's width to work in on either side of one.
        private const int PALETTE_FITS_FROM = 640;

        private Button _paletteToggle;
        private int    _addedFromPalette;

        private bool IsNarrow => _owner.classList.contains(NARROW_CLASS);

        // By the view's own width, not the window's: a view in a side pane is as cramped as one on a phone.
        private void HookPalette()
        {
            _paletteToggle = Button().SetIcon(UIcons.Plus).Primary().Tooltip("Add node".t()).OnClick(() => ShowPalette(!_owner.classList.contains(PALETTE_OPEN_CLASS)));

            var toggle = _paletteToggle.Render();
            toggle.classList.add("tss-nodeview-palette-toggle");
            toggle.setAttribute("aria-expanded", "false");
            _owner.insertBefore(toggle, _owner.firstChild); // before the palette, so that Tab goes from the button into it

            var resizeObserver = new ResizeObserver((entries, obs) => FitPalette());
            resizeObserver.observe(_owner);
            DomObserver.WhenRemoved(_owner, () => resizeObserver.disconnect());
            FitPalette();

            // In a narrow view the palette lies over the canvas, so there is nowhere to drag a node to, and a finger moving
            // over it is scrolling it. A tap adds the node instead.
            _owner.addEventListener("pointerdown", (Action<Event>)(e =>
            {
                if (IsNarrow && PaletteEntry(e) is object) { e.stopPropagation(); return; }

                if (_owner.classList.contains(PALETTE_OPEN_CLASS) && e.target.As<HTMLElement>().closest(".baklava-node-palette, .tss-nodeview-palette-toggle") is null) ShowPalette(false);
            }), true);

            _owner.addEventListener("click", (Action<Event>)(e =>
            {
                var entry = IsNarrow ? PaletteEntry(e) : null;
                if (entry is object) AddFromPalette(entry);
            }));

            _owner.addEventListener("keydown", (Action<Event>)(e =>
            {
                var key = e.As<KeyboardEvent>().key;

                if (key == "Escape" && _owner.classList.contains(PALETTE_OPEN_CLASS))
                {
                    e.stopPropagation();
                    ShowPalette(false);
                    toggle.focus();
                    return;
                }

                if (key != "Enter" && key != " ") return;
                var entry = PaletteEntry(e);
                if (entry is null || entry != e.target.As<HTMLElement>()) return;

                e.preventDefault();
                e.stopPropagation();
                AddFromPalette(entry);
            }), true);

            // The entries are drawn by Baklava as types are registered; they become buttons when the focus or the pointer gets near.
            _owner.addEventListener("focusin", (Action<Event>)(_ => NamePaletteEntries()));
        }

        private static HTMLElement PaletteEntry(Event e)
        {
            var target = e.target.As<HTMLElement>();
            return target is null || target.closest(".__menu") is object ? null : target.closest(".baklava-node.--palette").As<HTMLElement>();
        }

        private void NamePaletteEntries()
        {
            foreach (HTMLElement entry in _owner.querySelectorAll(".baklava-node-palette .baklava-node.--palette"))
            {
                entry.setAttribute("role", "button");
                entry.tabIndex = 0;
            }
        }

        private void FitPalette()
        {
            if (_owner.clientWidth == 0) return;

            var narrow = _owner.clientWidth < PALETTE_FITS_FROM;
            if (narrow == IsNarrow) return;

            _owner.classList.toggle(NARROW_CLASS, narrow);
            if (!narrow) ShowPalette(false);
            ApplyZoomPadding();
        }

        // Zoom To Fit leaves room for the palette, which a narrow view has closed.
        private void ApplyZoomPadding()
        {
            if (_readOnly || _editableZoomToFit is null) return;

            _viewModel.settings.zoomToFit = !IsNarrow ? _editableZoomToFit : new ZoomToFitSettings()
            {
                paddingLeft   = Math.Min(24, _editableZoomToFit.paddingLeft),
                paddingRight  = Math.Min(24, _editableZoomToFit.paddingRight),
                paddingTop    = _editableZoomToFit.paddingTop,
                paddingBottom = _editableZoomToFit.paddingBottom
            };
        }

        private void ShowPalette(bool show)
        {
            if (_owner.classList.contains(PALETTE_OPEN_CLASS) == show) return;

            _owner.classList.toggle(PALETTE_OPEN_CLASS, show);
            _paletteToggle.SetIcon(show ? UIcons.Cross : UIcons.Plus);
            _paletteToggle.Render().setAttribute("aria-expanded", show ? "true" : "false");
            if (show) NamePaletteEntries();
        }

        // In the middle of what is on screen, each a step from the last so that two do not look like one.
        private void AddFromPalette(HTMLElement entry)
        {
            var type = entry.getAttribute("data-node-type");
            if (string.IsNullOrEmpty(type) || !_nodeConstructors.ContainsKey(type)) return;

            var graph = _viewModel.displayedGraph;
            var scale = Script.Write<double>("{0}.scaling", graph);
            var step  = _addedFromPalette++ % 5 * 24;
            var width = _nodeDefinitions[type].width;
            var x     = (_owner.clientWidth - width * scale) / 2 / scale - Script.Write<double>("{0}.panning.x", graph) + step;
            var y     = _owner.clientHeight / 3.0 / scale - Script.Write<double>("{0}.panning.y", graph) + step;

            AddNode(type, Guid.NewGuid().ToString(), null, x, y);

            if (IsNarrow)
            {
                ShowPalette(false);
                _paletteToggle.Focus();
            }
        }
    }
}
