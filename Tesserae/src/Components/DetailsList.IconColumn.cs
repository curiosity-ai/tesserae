using System;
using static Tesserae.UI;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// A specialized <see cref="DetailsList{T}"/> column that renders a single icon per row.
    /// </summary>
    [Transpose.Name("tss.DetailsListIconColumn")]
    public class DetailsListIconColumn : IDetailsListColumn
    {
        private readonly Action      _onColumnClick;
        private readonly HTMLElement InnerElement;

        /// <summary>
        /// Initializes a new instance of this class. <paramref name="title"/> names the column for screen readers and
        /// as the header icon's tooltip.
        /// </summary>
        public DetailsListIconColumn(Icon icon, UnitSize width, UnitSize maxWidth, bool enableColumnSorting = false, string sortingKey = null, Action onColumnClick = null, string title = null)
        {
            if (enableColumnSorting && string.IsNullOrWhiteSpace(sortingKey))
            {
                throw new ArgumentException(nameof(sortingKey));
            }

            Icon                = icon;
            Width               = width ?? throw new ArgumentNullException(nameof(width));
            MaxWidth            = maxWidth;
            SortingKey          = sortingKey ?? string.Empty;
            EnableColumnSorting = enableColumnSorting;

            if (onColumnClick != null)
            {
                _onColumnClick           = onColumnClick;
                EnableOnColumnClickEvent = true;
            }
            InnerElement = Div(Att("tss-detailslist-icon-header"), Icon.Render());

            // The header shows a glyph only, so its name is there as text for screen readers and as a tooltip.
            if (!string.IsNullOrWhiteSpace(title))
            {
                InnerElement.title = title;
                InnerElement.appendChild(Span(Att("tss-detailslist-icon-header-title", text: title)));
            }
        }

        /// <summary>
        /// Gets or sets the sorting key.
        /// </summary>
        public string      SortingKey               { get; }
        /// <summary>
        /// Gets or sets the icon shown by the component.
        /// </summary>
        public Icon        Icon                     { get; }
        /// <summary>
        /// Gets or sets the CSS width of the component.
        /// </summary>
        public UnitSize    Width                    { get; }
        /// <summary>
        /// Gets or sets the CSS max-width of the component.
        /// </summary>
        public UnitSize    MaxWidth                 { get; }
        /// <summary>
        /// Always false: an icon does not name its row.
        /// </summary>
        public bool        IsRowHeader              => false;
        /// <summary>
        /// Whether clicking the header sorts the list by <see cref="SortingKey"/>; a second click reverses it.
        /// </summary>
        public bool        EnableColumnSorting      { get; }
        /// <summary>
        /// Whether clicking the header calls <see cref="OnColumnClick"/>. True when the column was given a click handler.
        /// </summary>
        public bool        EnableOnColumnClickEvent { get; }
        /// <summary>
        /// Registers a callback invoked when the column click event fires.
        /// </summary>
        public void        OnColumnClick()          => _onColumnClick?.Invoke();
        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()                 => InnerElement;
    }
}