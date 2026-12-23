using System;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A CSS-Grid container with explicit row and column tracks, gap and alignment, for two-dimensional layouts.
    /// </summary>
    [Transpose.Name("tss.Grid")]
    public class Grid : IContainer<Grid, IComponent>, IHasBackgroundColor, IHasMarginPadding, ISpecialCaseStyling
    {
        private readonly HTMLElement _grid;

        private UnitSize[] _columns;
        private UnitSize   _minColumnWidth;

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public string Background { get => _grid.style.background; set => _grid.style.background = value; }
        /// <summary>
        /// Gets or sets the CSS margin of the component.
        /// </summary>
        public string Margin     { get => _grid.style.margin;     set => _grid.style.margin = value; }
        /// <summary>
        /// Gets or sets the CSS padding of the component.
        /// </summary>
        public string Padding    { get => _grid.style.padding;    set => _grid.style.padding = value; }

        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public HTMLElement StylingContainer => _grid;

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper { get; private set; } = true;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Grid(params UnitSize[] columns)
        {
            _grid = Div(Att("tss-grid"));
            JustifyContent(ItemJustify.Start);

            SetColumns(columns);
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Grid(UnitSize[] columns, UnitSize[] rows)
        {
            _grid = Div(Att("tss-grid"));
            JustifyContent(ItemJustify.Start);

            SetColumns(columns);

            if (rows is object && rows.Any(c => c is object))
            {
                _grid.style.gridTemplateRows = string.Join(" ", rows.Where(c => c is object).Select(c => c.ToString()));
            }
            else
            {
                _grid.style.gridTemplateRows = "100%";
            }
        }

        /// <summary>
        /// Defines the columns of the grid (track sizes).
        /// </summary>
        public Grid Columns(params UnitSize[] columns)
        {
            SetColumns(columns);
            return this;
        }

        /// <summary>
        /// Lets the number of columns follow the width of the grid: as many equal columns as fit without one getting narrower
        /// than <paramref name="width"/>. The columns the grid was given are the most there will be; a grid given one column or
        /// none has no maximum. An item placed with <c>GridColumn(start, end)</c> past the last column adds one, so
        /// place items with <c>GridColumnStretch()</c> here. Null goes back to the fixed columns.
        /// </summary>
        public Grid MinColumnWidth(UnitSize width)
        {
            _minColumnWidth = width;
            SetColumns(_columns);
            return this;
        }

        private void SetColumns(UnitSize[] columns)
        {
            _columns = columns is object ? columns.Where(c => c is object).ToArray() : new UnitSize[0];

            if (_minColumnWidth is object)
            {
                // A column wider than the (n + 1)th part of the grid is one that n + 1 of them do not fit: a maximum that needs
                // no knowledge of the gap.
                var most = _columns.Length > 1 ? $", 100% / {_columns.Length + 1} + 0.1px" : "";

                _grid.style.gridTemplateColumns = $"repeat(auto-fill, minmax(min(100%, max({_minColumnWidth}{most})), 1fr))";
            }
            else
            {
                _grid.style.gridTemplateColumns = _columns.Length > 0 ? string.Join(" ", _columns.Select(c => c.ToString())) : "100%";
            }
        }

        /// <summary>
        /// Defines the rows of the grid (track sizes).
        /// </summary>
        public Grid Rows(UnitSize[] rows)
        {
            if (rows is object && rows.Any(c => c is object))
            {
                _grid.style.gridTemplateRows = string.Join(" ", rows.Where(c => c is object).Select(c => c.ToString()));
            }
            else
            {
                _grid.style.gridTemplateRows = "100%";
            }
            return this;
        }

        /// <summary>
        /// Adds the given item to the component.
        /// </summary>
        public void Add(IComponent component)
        {
            // A null is a part left out, as in Stack.Add.
            if (component is null) return;

            _grid.appendChild(GetItem(component, true));
        }

        internal static HTMLElement GetItem(IComponent component, bool forceAdd = false)
        {
            HTMLElement item = null;

            if (item is null)
            {
                var rendered = component.Render();

                // Same as Stack.GetItem: the rendered element is the grid child and carries the class,
                // and is marked with the component that rendered it.
                if ((forceAdd || (rendered.parentElement is object && rendered.parentElement.classList.contains("tss-stack"))) && !rendered.classList.contains("tss-stack-item"))
                {
                    rendered.classList.add("tss-stack-item");
                }

                UI.MarkComponent(rendered, component);

                item = rendered;
            }
            return item;
        }

        internal static void CopyStylesDefinedWithExtension(HTMLElement from, HTMLElement to)
        {
            //Copy base-styles using same method from Stack
            Stack.CopyStylesDefinedWithExtension(from, to);

            // Nothing to move when the child is its own grid item — see the note in Stack's copy.
            if (from == to) return;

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

            if (has("tss-grd-c"))
            {
                ts.gridColumn = fs.gridColumn;
                fs.gridColumn = "";
            }

            if (has("tss-grd-r"))
            {
                ts.gridRow = fs.gridRow;
                fs.gridRow = "";
            }
        }

        /// <summary>
        /// The grid half of <see cref="Stack.TransferItemStyles"/>: copies the placement a fluent
        /// helper asked for onto an element that is replacing <paramref name="from"/>, leaving alone a
        /// placement the new element already declares.
        /// </summary>
        internal static void TransferItemStyles(HTMLElement from, HTMLElement to)
        {
            if (from is null || to is null || from == to) return;

            if (from.hasAttribute("tss-grd-c") && to.style.gridColumn.Length == 0)
            {
                to.setAttribute("tss-grd-c", "");
                to.style.gridColumn = from.style.gridColumn;
            }

            if (from.hasAttribute("tss-grd-r") && to.style.gridRow.Length == 0)
            {
                to.setAttribute("tss-grd-r", "");
                to.style.gridRow = from.style.gridRow;
            }
        }

        /// <summary>
        /// Needs to be called before the component is added to the Grid.
        /// </summary>
        public static void SetGridColumn(IComponent component, int start, int end)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.gridColumn      = $"{start} / {end}";

            if (markForWrapper)
            {
                item.setAttribute("tss-grd-c", "");
            }
        }

        /// <summary>
        /// Needs to be called before the component is added to the Grid.
        /// </summary>
        public static void SetGridRow(IComponent component, int start, int end)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.gridRow         = $"{start} / {end}";

            if (markForWrapper)
            {
                item.setAttribute("tss-grd-r", "");
            }
        }

        internal static (HTMLElement item, bool markForWrapper) GetCorrectItemToApplyStyle(IComponent component)
        {
            if (component is ISpecialCaseStyling specialCase)
            {
                return (specialCase.StylingContainer, specialCase.PropagateStylesToWrapper);
            }
            else
            {
                return (GetItem(component), true);
            }
        }

        /// <summary>
        /// Sets the align-items css property for this stack
        /// </summary>
        /// <param name="align"></param>
        /// <returns></returns>
        public Grid AlignItems(ItemAlign align)
        {
            _grid.style.alignItems = align.ToString();
            return this;
        }

        /// <summary>
        /// Sets the align-items css property for this stack
        /// </summary>
        /// <param name="align"></param>
        /// <returns></returns>
        public Grid AlignContent(ItemAlign align)
        {
            _grid.style.alignContent = align.ToString();
            return this;
        }

        /// <summary>
        /// Sets the justify-content css property for this stack
        /// </summary>
        /// <param name="justify"></param>
        /// <returns></returns>
        public Grid JustifyContent(ItemJustify justify)
        {
            _grid.style.justifyContent = justify.ToString();
            return this;
        }

        /// <summary>
        /// Sets the justify-content css property for this stack
        /// </summary>
        /// <param name="justify"></param>
        /// <returns></returns>
        public Grid JustifyItems(ItemJustify justify)
        {
            _grid.style.justifyItems = justify.ToString();
            return this;
        }

        /// <summary>
        /// Make this grid relative (i.e. position:relative)
        /// </summary>
        /// <returns></returns>
        public Grid Relative()
        {
            _grid.classList.add("tss-relative");
            return this;
        }

        /// <summary>
        /// Sets the align-items css property for this grid to 'center'
        /// </summary>
        /// <param name="align"></param>
        /// <returns></returns>
        public Grid AlignItemsCenter() => AlignItems(ItemAlign.Center);

        /// <summary>
        /// Hides any content that overflows the component's bounds.
        /// </summary>
        public Grid OverflowHidden()
        {
            _grid.style.overflow = "hidden";
            return this;
        }
        /// <summary>
        /// Sets the gap between rows and columns of the grid.
        /// </summary>
        public Grid Gap(UnitSize gapSize)
        {
            _grid.style.gap = gapSize.ToString();
            return this;
        }

        /// <summary>
        /// Sets the gap between rows of the grid.
        /// </summary>
        public Grid RowGap(UnitSize gapSize)
        {
            _grid.style.rowGap = gapSize.ToString();
            return this;
        }

        /// <summary>
        /// Sets the gap between columns of the grid.
        /// </summary>
        public Grid ColumnGap(UnitSize gapSize)
        {
            _grid.style.columnGap = gapSize.ToString();
            return this;
        }

        /// <summary>
        /// Sets the auto-generated row size of the grid.
        /// </summary>
        public Grid AutoRows(UnitSize autoRowValue)
        {
            _grid.style.gridAutoRows = autoRowValue.ToString();
            return this;
        }

        /// <summary>
        /// Sets the auto-generated column size of the grid.
        /// </summary>
        public Grid AutoColumn(UnitSize autoColumnValue)
        {
            _grid.style.gridAutoColumns = autoColumnValue.ToString();
            return this;
        }

        /// <summary>
        /// Switches the grid to column flow.
        /// </summary>
        public Grid FlowColumn()
        {
            _grid.style.gridAutoFlow = "column";
            return this;
        }

        /// <summary>
        /// Clears the component's current state.
        /// </summary>
        public virtual void Clear()
        {
            ClearChildren(_grid);
        }

        /// <summary>
        /// Keeps sizes set on this grid (<c>Width</c>, <c>Height</c>, …) on the grid itself when its container builds a wrapper
        /// around each item, as <c>Masonry</c> does.
        /// </summary>
        public Grid RemovePropagation()
        {
            PropagateStylesToWrapper = false;
            return this;
        }

        /// <summary>
        /// Removes / disables the default margin on the component.
        /// </summary>
        public Grid NoDefaultMargin()
        {
            _grid.classList.add("tss-default-component-no-margin");
            return this;
        }

        /// <summary>
        /// Replaces an existing item with a new one.
        /// </summary>
        public void Replace(IComponent newComponent, IComponent oldComponent)
        {
            _grid.replaceChild(GetItem(newComponent), GetItem(oldComponent));
        }

        /// <summary>
        /// Removes the given item from the component.
        /// </summary>
        public void Remove(IComponent component)
        {
            TryRemoveChild(_grid, GetItem(component));
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public virtual HTMLElement Render() => _grid;
    }
}