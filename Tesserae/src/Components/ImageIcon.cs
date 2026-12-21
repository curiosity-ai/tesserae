using static Transpose.Core.dom;
using static Tesserae.UI;

#if DEBUG
using System;
using Transpose.Core;
#endif

namespace Tesserae
{
    /// <summary>
    /// An icon backed by an emoji glyph (or an arbitrary image URL), useful as a lightweight stand-in for full icon
    /// sets.
    /// </summary>
    [Transpose.Name("tss.EmojiImageIcon")]
    public class EmojiImageIcon : ISidebarIcon
    {
        private HTMLElement _img;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public EmojiImageIcon(string icon)
        {
#if DEBUG
            var emojiregExp = new es5.RegExp("\\p{Extended_Pictographic}", "u");

            if (!emojiregExp.test(icon))
            {
                throw new ArgumentException("Not an emoji");
            }

#endif

            _img = Span(Att("tss-image", text: icon));
        }
        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _img;

        /// <summary>
        /// Makes a second icon with the same emoji: one element cannot be in the open and the closed sidebar at once.
        /// </summary>
        public ISidebarIcon Clone() => new EmojiImageIcon(_img.textContent);
    }

    [Transpose.Name("tss.IconImageIcon")]
    public class IconImageIcon : ISidebarIcon
    {
        private HTMLElement _img;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public IconImageIcon(string icon)
        {
            _img                 = I(Att("tss-image tss-icon " + icon));
            _img.dataset["icon"] = icon;

        }
        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _img;

        /// <summary>
        /// Makes a second icon with the same classes: one element cannot be in the open and the closed sidebar at once.
        /// </summary>
        public ISidebarIcon Clone() => new IconImageIcon((string)_img.dataset["icon"]);
    }


    [Transpose.Name("tss.ImageIcon")]
    public class ImageIcon : ISidebarIcon
    {
        private HTMLImageElement _img;
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ImageIcon(string source, string backgroundColor = null)
        {
            _img = Image(string.IsNullOrWhiteSpace(backgroundColor)
                ? Att("tss-image", src: source)
                : Att("tss-image", src: source, styles: s => s.backgroundColor = backgroundColor));

            _img.alt = ""; // Decorative, like every icon: it sits beside the text that names the row

        }
        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _img;

        /// <summary>
        /// Makes a second icon with the same image and background: one element cannot be in the open and the closed sidebar at
        /// once.
        /// </summary>
        public ISidebarIcon Clone() => new ImageIcon(_img.src, _img.style.backgroundColor);

        /// <summary>
        /// Sets the image src of the component.
        /// </summary>
        public void SetImageSrc(string src)
        {
            _img.src = src;
        }
    }

    public interface ISidebarIcon : IComponent
    {
        ISidebarIcon Clone();
    }
}