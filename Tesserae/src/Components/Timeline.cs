using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A Timeline component that displays events in chronological order.
    /// </summary>
    [Transpose.Name("tss.Timeline")]
    public class Timeline : IContainer<Timeline, IComponent>, IHasBackgroundColor, IHasMarginPadding
    {
        private readonly HTMLElement _timeline;
        private readonly HTMLElement _timelineOwner;

        /// <summary>
        /// Gets or sets the background color of the timeline.
        /// </summary>
        public string Background { get => _timelineOwner.style.background; set => _timelineOwner.style.background = value; }

        /// <summary>
        /// Gets or sets the margin of the timeline.
        /// </summary>
        public string Margin     { get => _timelineOwner.style.margin;     set => _timelineOwner.style.margin = value; }

        /// <summary>
        /// Gets or sets the padding of the timeline.
        /// </summary>
        public string Padding    { get => _timelineOwner.style.padding;    set => _timelineOwner.style.padding = value; }

        /// <summary>
        /// Gets or sets whether the timeline items should all be on the same side.
        /// </summary>
        public bool IsSameSide
        {
            get => _timelineOwner.classList.contains("tss-left");
            set
            {
                _sameSide = value;
                UpdateSide();
            }
        }

        /// <summary>
        /// The width below which a timeline pins its items to one side, unless <see cref="SameSideIf"/> says otherwise:
        /// on half of anything narrower an item is a few words wide.
        /// </summary>
        public const int DEFAULT_SAME_SIDE_WIDTH = 520;

        // Once it has switched, a timeline has to grow this much past the limit to switch back: the two layouts differ
        // in height, so a scrollbar that comes and goes with them must not flip it forever.
        private const int SAME_SIDE_HYSTERESIS = 32;

        private bool left = true;
        private bool _sameSide;
        private bool _isNarrow;
        private int  _sameSideBelow = -1;

        /// <summary>
        /// Initializes a new instance of the Timeline class.
        /// </summary>
        public Timeline()
        {
            _timeline      = Div(Att("tss-timeline"));
            _timelineOwner = Div(Att("tss-timeline-owner"), _timeline);

            // The timeline decides from its own width, not the window's: one in a side panel is as narrow as one on a phone.
            var resizeObserver = new ResizeObserver((entries, obs) => UpdateNarrow());
            DomObserver.WhenMounted(_timelineOwner, () =>
            {
                resizeObserver.observe(_timelineOwner);
                UpdateNarrow();
                DomObserver.WhenRemoved(_timelineOwner, () => resizeObserver.unobserve(_timelineOwner));
            });
        }

        /// <summary>
        /// Adds a component to the timeline.
        /// </summary>
        /// <param name="component">The component to add.</param>
        public void Add(IComponent component)
        {
            _timeline.appendChild(Wrap(component, null));
            PlaceLast();
        }

        /// <summary>
        /// Adds a component to the timeline with a specified color.
        /// </summary>
        /// <param name="component">The component to add.</param>
        /// <param name="color">The color of the timeline circle.</param>
        public void Add(IComponent component, string color)
        {
            _timeline.appendChild(Wrap(component, color));
            PlaceLast();
        }

        /// <summary>
        /// Sets the timeline to display items on the same side.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Timeline SameSide()
        {
            IsSameSide = true;
            return this;
        }

        /// <summary>
        /// Pins the items to one side while the timeline is at most the given width in pixels, instead of below
        /// <see cref="DEFAULT_SAME_SIDE_WIDTH"/>. 0 always alternates them.
        /// </summary>
        public Timeline SameSideIf(int minWidthPixels)
        {
            _sameSideBelow = minWidthPixels;
            _isNarrow      = false;
            UpdateNarrow();

            return this;
        }

        private void UpdateNarrow()
        {
            double width = _timelineOwner.clientWidth;

            // Hidden or not in the page yet: nothing to decide on.
            if (width <= 0) return;

            // The default also looks at TimelineWidth, which can make the timeline narrower than its box.
            if (_sameSideBelow < 0) width = Math.Min(width, _timeline.offsetWidth);

            var limit = _sameSideBelow < 0 ? DEFAULT_SAME_SIDE_WIDTH : _sameSideBelow;

            if (_isNarrow && limit > 0) limit += SAME_SIDE_HYSTERESIS;

            _isNarrow = limit > 0 && width <= limit;
            UpdateSide();
        }

        private void UpdateSide() => _timelineOwner.UpdateClassIf(_sameSide || _isNarrow, "tss-left");

        /// <summary>
        /// Sets the maximum width of the timeline.
        /// </summary>
        /// <param name="maxWidth">The maximum width.</param>
        /// <returns>The current instance of the type.</returns>
        public Timeline TimelineWidth(UnitSize maxWidth)
        {
            _timeline.style.maxWidth = maxWidth.ToString();
            return this;
        }

        private void PlaceLast()
        {
            _timeline.lastElementChild.classList.add(left ? "tss-left" : "tss-right");
            left = !left;
        }

        private HTMLElement Wrap(IComponent component, string color = null)
        {
            var container = Div(Att("tss-timeline-container"), Div(Att("tss-timeline-content"), component.Render()));
            if (!string.IsNullOrEmpty(color))
            {
                container.style.setProperty("--tss-timeline-circle-color", color);
            }
            return container;
        }

        /// <summary>
        /// Clears all items from the timeline.
        /// </summary>
        public void Clear()
        {
            ClearChildren(_timeline);
            left = true;
        }

        /// <summary>
        /// Renders the timeline.
        /// </summary>
        /// <returns>The rendered HTMLElement.</returns>
        public HTMLElement Render() => _timelineOwner;

        /// <summary>
        /// Replaces an existing component in the timeline with a new one.
        /// </summary>
        /// <param name="newComponent">The new component.</param>
        /// <param name="oldComponent">The old component to be replaced.</param>
        public void Replace(IComponent newComponent, IComponent oldComponent)
        {
            // The item's own box stays, and with it its place, its side and the colour of its marker.
            var oldElement = oldComponent.Render();
            oldElement.parentElement.replaceChild(newComponent.Render(), oldElement);
        }
    }
}