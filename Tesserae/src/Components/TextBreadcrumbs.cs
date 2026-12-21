using System;
using System.Linq;
using static Tesserae.UI;
using static TNT.T;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Represents an item in a <see cref="TextBreadcrumbs"/> component.
    /// </summary>
    [Transpose.Name("tss.TextBreadcrumb")]
    public class TextBreadcrumb : ComponentBase<TextBreadcrumb, HTMLSpanElement>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TextBreadcrumb"/> class.
        /// </summary>
        /// <param name="text">The breadcrumb text.</param>
        public TextBreadcrumb(string text)
        {
            InnerElement = Span(Att("tss-textbreadcrumb", text: text));

            AttachClick();
        }

        /// <summary>
        /// Registers a callback invoked when the level is clicked, which also makes it a link the keyboard can reach. The
        /// current level usually has none.
        /// </summary>
        public override TextBreadcrumb OnClick(ComponentEventHandler<TextBreadcrumb, MouseEvent> onClick, bool clearPrevious = true)
        {
            if (InnerElement.getAttribute("role") != "link") KeyboardNavigation.ActAsButton(InnerElement, role: "link");

            return base.OnClick(onClick, clearPrevious);
        }

        /// <summary>
        /// Renders the component.
        /// </summary>
        /// <returns>The rendered HTML element.</returns>
        public override HTMLElement Render()
        {
            return InnerElement;
        }
    }

    /// <summary>
    /// A breadcrumb component that displays a path as a sequence of text links.
    /// </summary>
    [Transpose.Name("tss.TextBreadcrumbs")]
    public class TextBreadcrumbs : IComponent, IContainer<TextBreadcrumbs, TextBreadcrumb>, ITextFormating, IHasForegroundColor
    {
        private readonly HTMLElement  InnerElement;
        private readonly ItemOverflow _overflow;

        /// <summary>
        /// Initializes a new instance of the <see cref="TextBreadcrumbs"/> class.
        /// </summary>
        public TextBreadcrumbs()
        {
            InnerElement = Nav(Att("tss-textbreadcrumb-container tss-fontsize-small tss-fontweight-regular", ariaLabel: "Breadcrumb".t()));

            _overflow = new ItemOverflow(InnerElement, "tss-textbreadcrumb-collapse", "tss-textbreadcrumb-more", fromEnd: false, entries: ReadEntries, wrapMore: more =>
                Div(Att("tss-textbreadcrumb-wrap tss-textbreadcrumb-wrap-more"), Span(Att("tss-textbreadcrumb-sep"), I(Att())), more));
        }

        /// <summary>
        /// Clears all breadcrumbs.
        /// </summary>
        public void Clear()
        {
            ClearChildren(InnerElement);
            _overflow.Recompute();
        }

        /// <summary>
        /// Replaces a breadcrumb.
        /// </summary>
        /// <param name="newComponent">The new breadcrumb.</param>
        /// <param name="oldComponent">The old breadcrumb.</param>
        public void Replace(TextBreadcrumb newComponent, TextBreadcrumb oldComponent)
        {
            // Each level sits in a wrapper of its own, with its separator
            var old = oldComponent.Render();
            old.parentElement.replaceChild(newComponent.Render(), old);
            _overflow.Recompute();
        }

        /// <summary>
        /// Adds a breadcrumb.
        /// </summary>
        /// <param name="component">The breadcrumb to add.</param>
        public void Add(TextBreadcrumb component)
        {
            if (InnerElement.childElementCount == 0)
            {
                InnerElement.appendChild(
                    Div(Att("tss-textbreadcrumb-wrap"),
                        component.Render()
                    ));
            }
            else
            {
                InnerElement.appendChild(
                    Div(Att("tss-textbreadcrumb-wrap"),
                        Span(Att("tss-textbreadcrumb-sep"),
                            I(Att())
                        ),
                        component.Render())
                );
            }

            _overflow.Recompute();
        }

        private System.Collections.Generic.List<ItemOverflow.Entry> ReadEntries()
        {
            var entries = InnerElement.children
               .Select(c => c.As<HTMLElement>())
               .Where(c => !c.classList.contains("tss-textbreadcrumb-wrap-more"))
               .Select(c => new ItemOverflow.Entry() { Element = c, Content = c.querySelector(".tss-textbreadcrumb").As<HTMLElement>() })
               .ToList();

            for (var i = 0; i < entries.Count; i++)
            {
                if (i == entries.Count - 1) entries[i].Content.setAttribute("aria-current", "page");
                else entries[i].Content.removeAttribute("aria-current");
            }

            return entries;
        }

        /// <summary>
        /// Adds multiple breadcrumbs.
        /// </summary>
        /// <param name="children">The breadcrumbs to add.</param>
        /// <returns>The current instance.</returns>
        public TextBreadcrumbs Items(params TextBreadcrumb[] children)
        {
            children.ForEach(x => Add(x));
            return this;
        }

        /// <summary>
        /// Renders the component.
        /// </summary>
        /// <returns>The rendered HTML element.</returns>
        public HTMLElement Render()
        {
            return InnerElement;
        }

        /// <summary>Gets or sets the text size.</summary>
        public virtual TextSize Size
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextSize.Small);
            set
            {
                InnerElement.classList.remove(Size.ToString());
                InnerElement.classList.add(value.ToString());
            }
        }

        /// <summary>Gets or sets the text weight.</summary>
        public virtual TextWeight Weight
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextWeight.Regular);
            set
            {
                InnerElement.classList.remove(Weight.ToString());
                InnerElement.classList.add(value.ToString());
            }
        }

        /// <summary>Gets or sets the text alignment.</summary>
        public TextAlign TextAlign
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextAlign.Left);
            set
            {
                InnerElement.classList.remove(TextAlign.ToString());
                InnerElement.classList.add(value.ToString());
            }
        }

        /// <summary>Gets or sets the foreground color.</summary>
        public string Foreground { get => InnerElement.style.color; set => InnerElement.style.color = value; }
    }
}