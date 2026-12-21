using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{

    /// <summary>
    /// A responsive image element with optional sizing, fit-mode and lazy-loading support.
    /// </summary>
    [Transpose.Name("tss.Image")]
    public class Image : ComponentBase<Image, HTMLImageElement>, ISpecialCaseStyling, IHasBackgroundColor
    {
        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public HTMLElement StylingContainer => InnerElement;

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper { get; private set; }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Image(string source, string fallback = null)
        {
            if (!string.IsNullOrEmpty(fallback))
            {
                InnerElement = UI.Image(Att("tss-image", src: fallback));

                InnerElement.onerror = _ => //Need to be hooked before setting src
                {
                    if (InnerElement.src != fallback)
                    {
                        InnerElement.src = fallback;
                    }

                };

                InnerElement.src = source;
            }
            else
            {
                InnerElement = UI.Image(Att("tss-image", src: source));
            }

            PropagateStylesToWrapper = true;
            AttachClick();
            AttachContextMenu();
        }

        /// <summary>
        /// Gets or sets the source.
        /// </summary>
        public string Source
        {
            get => InnerElement.src;
            set => InnerElement.src = value;
        }

        /// <summary>
        /// Changes the address the image is loaded from.
        /// </summary>
        public Image SetSource(string source)
        {
            Source = source;
            return this;
        }

        /// <summary>
        /// Gets or sets the text that stands for the image where it is not seen: a screen reader, a failed load. Empty
        /// by default, which marks the image as decorative.
        /// </summary>
        public string AlternativeText
        {
            get => InnerElement.alt;
            set => InnerElement.alt = value ?? string.Empty;
        }

        /// <summary>
        /// Sets the <see cref="AlternativeText"/>. Say what the image shows, not that it is one; leave it out for an
        /// image that repeats the text beside it.
        /// </summary>
        public Image Alt(string text)
        {
            AlternativeText = text;
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS cursor of the component.
        /// </summary>
        public string Cursor
        {
            get => InnerElement.style.cursor;
            set => InnerElement.style.cursor = value;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render()
        {
            return InnerElement;
        }

        /// <summary>
        /// Configures the component to position.
        /// </summary>
        public Image Position(string objectPosition)
        {
            InnerElement.style.objectPosition = objectPosition;
            return this;
        }

        /// <summary>
        /// Configures the component to contain.
        /// </summary>
        public Image Contain()
        {
            InnerElement.style.objectFit = "contain";
            return this;
        }

        /// <summary>
        /// Configures the component to cover.
        /// </summary>
        public Image Cover()
        {
            InnerElement.style.objectFit = "cover";
            return this;
        }

        /// <summary>
        /// Configures the component to fill.
        /// </summary>
        public Image Fill()
        {
            InnerElement.style.objectFit = "fill";
            return this;
        }

        /// <summary>
        /// Removes / disables the fit on the component.
        /// </summary>
        public Image NoFit()
        {
            InnerElement.style.objectFit = "none";
            return this;
        }

        /// <summary>
        /// Configures the scale down on the component.
        /// </summary>
        public Image ScaleDown()
        {
            InnerElement.style.objectFit = "scale-down";
            return this;
        }

        /// <summary>
        /// Configures the component to circle.
        /// </summary>
        public Image Circle()
        {
            InnerElement.style.borderRadius = "50%";
            PropagateStylesToWrapper      = false;
            return this;
        }

        /// <summary>
        /// Configures the component to circle.
        /// </summary>
        public Image Circle(int pixels)
        {
            InnerElement.style.borderRadius = $"{pixels}px";
            return this;
        }
        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public string Background
        {
            get => InnerElement.style.background;
            set => InnerElement.style.background = value;
        }
    }
}