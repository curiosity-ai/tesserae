using Transpose;
using System;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A masonry (Pinterest-style) layout that flows items of varying heights into columns of equal width.
    /// </summary>
    [Transpose.Name("tss.Masonry")]
    public class Masonry : IContainer<Masonry, IComponent>, IHasBackgroundColor, IHasMarginPadding, ISpecialCaseStyling
    {
        // Every item reads its width from the masonry, so a change of the column count is one write.
        private const string COLUMN_WIDTH = "var(--tss-masonry-column)";

        private readonly int         _columns;
        private readonly HTMLElement _masonry;
        private readonly object      _masonryObj;
        private readonly int         _gutter;
        private          UnitSize    _minColumnWidth;
        private          int         _columnCount;
        private          bool        _isObserved;

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public string Background { get => _masonry.style.background; set => _masonry.style.background = value; }
        /// <summary>
        /// Gets or sets the CSS margin of the component.
        /// </summary>
        public string Margin     { get => _masonry.style.margin;     set => _masonry.style.margin = value; }
        /// <summary>
        /// Gets or sets the CSS padding of the component.
        /// </summary>
        public string Padding    { get => _masonry.style.padding;    set => _masonry.style.padding = value; }

        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public  HTMLElement StylingContainer => _masonry;
        private double      _timeout;
        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public  bool        PropagateStylesToWrapper => false;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Masonry(int columns, int gutter = 10)
        {
            _columns    = columns;
            _gutter     = gutter;
            _masonry    = Div(Att("tss-masonry"));
            SetColumnCount(columns);
            _masonryObj = Script.Write<object>("new Masonry({0}, { itemSelector: '.tss-masonry-item', columnWidth: '.tss-masonry-item', gutter: {1}, percentPosition: true })", _masonry, gutter);
            DomObserver.WhenMounted(_masonry, () => Layout());
        }

        /// <summary>
        /// Adds the given item to the component.
        /// </summary>
        public void Add(IComponent component)
        {
            var el = GetItem(component, true);
            el.style.marginBottom = _gutter + "px";
            _masonry.appendChild(el);
            Script.Write("{0}.appended({1})", _masonryObj, el);
            Layout();
        }

        /// <summary>
        /// Lets the number of columns follow the width of the masonry: as many as fit without one getting narrower than
        /// <paramref name="width"/>, up to the number it was created with. Null goes back to that number.
        /// </summary>
        public Masonry MinColumnWidth(UnitSize width)
        {
            _minColumnWidth = width;

            if (!_isObserved)
            {
                _isObserved = true;

                // It measures itself, not the window: in a side panel it is as narrow as on a phone.
                var observer = new ResizeObserver((entries, obs) => UpdateColumnCount());

                DomObserver.WhenMounted(_masonry, () => Observe(observer));
            }

            UpdateColumnCount();
            return this;
        }

        private void Observe(ResizeObserver observer)
        {
            observer.observe(_masonry);

            DomObserver.WhenRemoved(_masonry, () =>
            {
                observer.unobserve(_masonry);
                DomObserver.WhenMounted(_masonry, () => Observe(observer));
            });
        }

        private void UpdateColumnCount()
        {
            var count = _columns;

            if (_minColumnWidth is object)
            {
                var available = _masonry.clientWidth;

                if (available == 0) return; // not laid out yet

                count = Math.Max(1, Math.Min(_columns, (int)Math.Floor(available / (MinColumnPixels() + _gutter))));
            }

            if (count == _columnCount) return;

            SetColumnCount(count);
            Layout();
        }

        private double MinColumnPixels()
        {
            if (_minColumnWidth.Unit == Unit.Pixels) return _minColumnWidth.Size;

            var probe = Div(Att(styles: s =>
            {
                s.position   = "absolute";
                s.visibility = "hidden";
                s.width      = _minColumnWidth.ToString();
            }));

            _masonry.appendChild(probe);
            var pixels = probe.offsetWidth;
            _masonry.removeChild(probe);
            return pixels;
        }

        private void SetColumnCount(int count)
        {
            _columnCount = count;
            _masonry.style.setProperty("--tss-masonry-column", $"calc({(100f / count):0.00}% - {_gutter}px)");
        }

        private void Layout()
        {
            if (_masonry.IsMounted())
            {
                window.clearTimeout(_timeout);

                _timeout = window.setTimeout((_) =>
                {
                    Script.Write("{0}.layout()", _masonryObj);
                }, 16);
            }
        }

        internal HTMLElement GetItem(IComponent component, bool forceAdd = false)
        {
            HTMLElement item = null;

            if (component.HasOwnProperty("MasonryItem"))
            {
                item = component["MasonryItem"] as HTMLElement;
            }

            if (item is null)
            {
                var rendered = component.Render();

                if (forceAdd || (rendered.parentElement is object))
                {
                    item = Div(Att("tss-masonry-item", styles: s =>
                    {
                        s.alignSelf  = "auto";
                        s.width      = COLUMN_WIDTH;
                        s.height     = "auto";
                        s.flexShrink = "1";
                    }), component.Render());

                    component["MasonryItem"] = item;

                    if (forceAdd)
                    {
                        CopyStylesDefinedWithExtension(rendered, item);

                        // A component that fills its container fills its column, not the row: hoisted as it is, the
                        // 100% would make every item as wide as the masonry and leave a single column.
                        if (item.style.width == "100%") item.style.width = COLUMN_WIDTH;
                    }

                }
                else
                {
                    item = rendered;
                }
            }
            return item;
        }

        internal static void CopyStylesDefinedWithExtension(HTMLElement from, HTMLElement to)
        {
            //Copy base-styles using same method from Stack
            Stack.CopyStylesDefinedWithExtension(from, to);

            var fs = from.style;
            var ts = to.style;

            bool has(string att)
            {
                bool ha = from.hasAttribute(att);

                if (ha)
                {
                    from.removeAttribute(att);
                }
                return ha;
            }
        }

        /// <summary>
        /// Clears the component's current state.
        /// </summary>
        public virtual void Clear()
        {
            ClearChildren(_masonry);
            Layout();
        }

        /// <summary>
        /// Replaces an existing item with a new one.
        /// </summary>
        public void Replace(IComponent newComponent, IComponent oldComponent)
        {
            _masonry.replaceChild(GetItem(newComponent), GetItem(oldComponent));
            Layout();
        }

        /// <summary>
        /// Removes the given item from the component.
        /// </summary>
        public void Remove(IComponent component)
        {
            Script.Write("{0}.remove({1})", _masonryObj, GetItem(component));
            Layout();
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public virtual HTMLElement Render() => _masonry;
    }
}