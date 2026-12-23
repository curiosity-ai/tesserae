using Transpose;
using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A Stack is a container-type component that abstracts the implementation of a flexbox in order to define the layout of its children components.
    /// </summary>
    [Transpose.Name("tss.S")]
    public class Stack : IContainer<Stack, IComponent>, IHasBackgroundColor, IHasMarginPadding, ISpecialCaseStyling, ICanWrap, IRoundedStyle
    {
        /// <summary>
        /// The direction the children are laid out in. The default is a column from top to bottom.
        /// </summary>
        public Orientation StackOrientation
        {
            get
            {
                switch (InnerElement.style.flexDirection)
                {
                    case "row":            return Orientation.Horizontal;
                    case "column":         return Orientation.Vertical;
                    case "row-reverse":    return Orientation.HorizontalReverse;
                    case "column-reverse": return Orientation.VerticalReverse;
                }

                return Orientation.Vertical;
            }
            set
            {
                switch (value)
                {
                    case Orientation.Horizontal:
                        InnerElement.style.flexDirection = "row";
                        break;
                    case Orientation.Vertical:
                        InnerElement.style.flexDirection = "column";
                        break;
                    case Orientation.HorizontalReverse:
                        InnerElement.style.flexDirection = "row-reverse";
                        break;
                    case Orientation.VerticalReverse:
                        InnerElement.style.flexDirection = "column-reverse";
                        break;
                }

                // The direction is an inline style, so a stylesheet cannot see it. The class is what lets
                // tss.stack.css say something about the items of a row in particular - see the width rule
                // there, which only makes sense on the main axis.
                InnerElement.UpdateClassIf(value == Orientation.Horizontal || value == Orientation.HorizontalReverse, "tss-stack-horizontal");
            }
        }

        /// <summary>
        /// Gets or sets whether the stack can wrap its children.
        /// </summary>
        public bool CanWrap
        {
            get => InnerElement.style.flexWrap != "nowrap";
            set => InnerElement.style.flexWrap = value ? "wrap" : "nowrap";
        }

        /// <summary>
        /// Gets or sets whether the stack is displayed as an inline-flex.
        /// </summary>
        public bool IsInline
        {
            get => InnerElement.style.display == "inline-flex";
            set => InnerElement.style.display = value ? "inline-flex" : "";
        }

        /// <summary>Gets the inner element.</summary>
        public HTMLElement InnerElement { get;                                  private set; }
        /// <summary>Gets or sets the background color.</summary>
        public string      Background   { get => InnerElement.style.background; set => InnerElement.style.background = value; }
        /// <summary>Gets or sets the margin.</summary>
        public string      Margin       { get => InnerElement.style.margin;     set => InnerElement.style.margin = value; }
        /// <summary>Gets or sets the padding.</summary>
        public string      Padding      { get => InnerElement.style.padding;    set => InnerElement.style.padding = value; }

        /// <summary>Gets the styling container.</summary>
        public HTMLElement StylingContainer => InnerElement;

        /// <summary>Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.</summary>
        public bool PropagateStylesToWrapper { get; private set; } = true;

        /// <summary>
        /// Sets the alignment for a component within a stack.
        /// </summary>
        /// <param name="component">The component.</param>
        /// <param name="align">The alignment.</param>
        public static void SetAlign(IComponent component, ItemAlign align)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            var cssAlign = align.ToString();

            if (cssAlign == "end" || cssAlign == "start")
            {
                cssAlign = $"flex-{cssAlign}";
            }

            item.style.alignSelf = cssAlign;

            if (markForWrapper)
            {
                Mark(item, "tss-stk-as");
            }
        }

        /// <summary>
        /// Sets the justification for a component within a stack.
        /// </summary>
        /// <param name="component">The component.</param>
        /// <param name="align">The justification.</param>
        public static void SetJustify(IComponent component, ItemJustify align)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            var cssAlign = align.ToString();

            if (cssAlign == "end" || cssAlign == "start")
            {
                cssAlign = $"flex-{cssAlign}";
            }

            item.style.justifySelf = cssAlign;

            if (markForWrapper)
            {
                Mark(item, "tss-stk-js");
            }
        }

        /// <summary>
        /// Sets the align-items CSS property for this stack.
        /// </summary>
        /// <param name="align">The alignment.</param>
        /// <returns>The current instance.</returns>
        public Stack AlignItems(ItemAlign align)
        {
            string cssAlign                                        = align.ToString().ToLower();
            if (cssAlign == "end" || cssAlign == "start") cssAlign = $"flex-{cssAlign}";
            InnerElement.style.alignItems = cssAlign;
            return this;
        }

        /// <summary>
        /// Sets the align-items CSS property for this stack to 'center'.
        /// </summary>
        /// <returns>The current instance.</returns>
        public Stack AlignItemsCenter() => AlignItems(ItemAlign.Center);

        /// <summary>
        /// Make this stack relative (i.e. position:relative).
        /// </summary>
        /// <returns>The current instance.</returns>
        public Stack Relative()
        {
            InnerElement.classList.add("tss-relative");
            return this;
        }

        /// <summary>
        /// Sets the gap between both rows and columns for the stack layout.
        /// </summary>
        /// <param name="gapSize">
        /// The size of the gap to apply between items.
        /// </param>
        /// <returns>
        /// <returns>The current instance.</returns>
        /// </returns>
        public Stack Gap(UnitSize gapSize)
        {
            InnerElement.style.gap = gapSize.ToString();
            return this;
        }

        /// <summary>
        /// Sets the vertical spacing (row gap) between items in the stack layout.
        /// </summary>
        /// <param name="gapSize">
        /// The size of the gap to apply between rows.
        /// </param>
        /// <returns>
        /// <returns>The current instance.</returns>
        /// </returns>
        public Stack RowGap(UnitSize gapSize)
        {
            InnerElement.style.rowGap = gapSize.ToString();
            return this;
        }

        /// <summary>
        /// Sets the horizontal spacing (column gap) between items in the stack layout.
        /// </summary>
        /// <param name="gapSize">
        /// The size of the gap to apply between columns.
        /// </param>
        /// <returns>
        /// <returns>The current instance.</returns>
        /// </returns>
        public Stack ColumnGap(UnitSize gapSize)
        {
            InnerElement.style.columnGap = gapSize.ToString();
            return this;
        }

        /// <summary>
        /// Sets the align-content CSS property for this stack.
        /// </summary>
        /// <param name="align">The alignment.</param>
        /// <returns>The current instance.</returns>
        public Stack AlignContent(ItemAlign align)
        {
            string cssAlign                                        = align.ToString().ToLower();
            if (cssAlign == "end" || cssAlign == "start") cssAlign = $"flex-{cssAlign}";
            InnerElement.style.alignContent = cssAlign;
            return this;
        }

        /// <summary>
        /// Sets the justify-content CSS property for this stack.
        /// </summary>
        /// <param name="justify">The justification.</param>
        /// <returns>The current instance.</returns>
        public Stack JustifyContent(ItemJustify justify)
        {
            string cssJustify                                                                           = justify.ToString().ToLower();
            if (cssJustify == "end"     || cssJustify == "start") cssJustify                            = $"flex-{cssJustify}";
            if (cssJustify == "between" || cssJustify == "around" || cssJustify == "evenly") cssJustify = $"space-{cssJustify}";
            InnerElement.style.justifyContent = cssJustify;
            return this;
        }

        /// <summary>
        /// Sets the justify-items CSS property for this stack.
        /// </summary>
        /// <param name="justify">The justification.</param>
        /// <returns>The current instance.</returns>
        public Stack JustifyItems(ItemJustify justify)
        {
            string cssJustify                                                                           = justify.ToString().ToLower();
            if (cssJustify == "end"     || cssJustify == "start") cssJustify                            = $"flex-{cssJustify}";
            if (cssJustify == "between" || cssJustify == "around" || cssJustify == "evenly") cssJustify = $"space-{cssJustify}";
            InnerElement.style.justifyItems = cssJustify;
            return this;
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
        /// Stops sizing helpers applied to this stack from being tagged for a wrapper-building container to hoist.
        /// </summary>
        /// <returns>The current instance.</returns>
        public Stack RemovePropagation()
        {
            PropagateStylesToWrapper = false;
            return this;
        }

        /// <summary>Sets the width of a component within a stack.</summary>
        // A component may declare an intrinsic minimum in its own CSS or inline style — a chart asks
        // for at least 120px, a text area for a line of text. That minimum is meant as a floor for
        // when nothing else decides the size, but it silently beat an explicit .Width()/.Height():
        // min-width/min-height win over width/height in CSS, so a chart told to be 80px tall stayed
        // 120px. The stack-item wrapper used to hide this, because the size landed on the wrapper and
        // the component was stretched to fill it; the moment the component is its own item, the
        // contradiction surfaces. An explicit size is the stronger statement, so it clears the
        // intrinsic floor — unless the caller asked for a minimum too, which these markers record.
        private const string ExplicitMinWidth  = "tss-min-w";
        private const string ExplicitMinHeight = "tss-min-h";

        public static void SetWidth(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.width           = unitSize.ToString();

            if (!item.hasAttribute(ExplicitMinWidth)) item.style.minWidth = "0";

            if (markForWrapper)
            {
                Mark(item, "tss-stk-w");
            }
        }

        /// <summary>Sets the minimum width of a component within a stack.</summary>
        public static void SetMinWidth(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.minWidth        = unitSize.ToString();
            item.setAttribute(ExplicitMinWidth, "");

            if (markForWrapper)
            {
                Mark(item, "tss-stk-mw");
            }
        }

        /// <summary>Sets the maximum width of a component within a stack.</summary>
        public static void SetMaxWidth(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.maxWidth        = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-mxw");
            }
        }

        /// <summary>Sets the height of a component within a stack.</summary>
        public static void SetHeight(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.height          = unitSize.ToString();

            if (!item.hasAttribute(ExplicitMinHeight)) item.style.minHeight = "0";

            if (markForWrapper)
            {
                Mark(item, "tss-stk-h");
            }
        }

        /// <summary>Sets the minimum height of a component within a stack.</summary>
        public static void SetMinHeight(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.minHeight       = unitSize.ToString();
            item.setAttribute(ExplicitMinHeight, "");

            if (markForWrapper)
            {
                Mark(item, "tss-stk-mh");
            }
        }

        /// <summary>Sets the maximum height of a component within a stack.</summary>
        public static void SetMaxHeight(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.maxHeight       = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-mxh");
            }
        }

        /// <summary>Sets the left margin of a component within a stack.</summary>
        public static void SetMarginLeft(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.marginLeft      = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-m");
            }
        }

        /// <summary>Sets the right margin of a component within a stack.</summary>
        public static void SetMarginRight(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.marginRight     = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-m");
            }
        }

        /// <summary>Sets the top margin of a component within a stack.</summary>
        public static void SetMarginTop(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.marginTop       = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-m");
            }
        }

        /// <summary>Sets the bottom margin of a component within a stack.</summary>
        public static void SetMarginBottom(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.marginBottom    = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-m");
            }
        }

        /// <summary>Sets the left padding of a component within a stack.</summary>
        public static void SetPaddingLeft(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.paddingLeft     = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-p");
            }
        }

        /// <summary>Sets the right padding of a component within a stack.</summary>
        public static void SetPaddingRight(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.paddingRight    = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-p");
            }
        }

        /// <summary>Sets the top padding of a component within a stack.</summary>
        public static void SetPaddingTop(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.paddingTop      = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-p");
            }

        }

        /// <summary>Sets the bottom padding of a component within a stack.</summary>
        public static void SetPaddingBottom(IComponent component, UnitSize unitSize)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.paddingBottom   = unitSize.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-p");
            }

        }

        /// <summary>Sets the flex-grow of a component within a stack.</summary>
        public static void SetGrow(IComponent component, int grow)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.flexGrow        = grow.ToString();

            if (markForWrapper)
            {
                Mark(item, "tss-stk-fg");
            }
        }

        /// <summary>Sets the flex-shrink of a component within a stack.</summary>
        public static void SetShrink(IComponent component, bool shrink)
        {
            var (item, markForWrapper) = GetCorrectItemToApplyStyle(component);
            item.style.flexShrink      = shrink ? "1" : "0";

            if (markForWrapper)
            {
                Mark(item, "tss-stk-fs");
            }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Stack"/> class.
        /// </summary>
        /// <param name="orientation">The stack orientation.</param>
        public Stack(Orientation orientation = Orientation.Vertical)
        {
            InnerElement     = Div(Att("tss-stack"));
            StackOrientation = orientation;
        }
        private event ComponentEventHandler<Stack, Event> MouseOver;
        private event ComponentEventHandler<Stack, Event> MouseOut;

        private void RaiseMouseOver(Event ev) => MouseOver?.Invoke((Stack)this, ev);
        private void RaiseMouseOut(Event  ev) => MouseOut?.Invoke((Stack)this, ev);

        /// <summary>
        /// Attaches a handler to the mouse over event.
        /// </summary>
        /// <param name="onMouseOver">The handler.</param>
        /// <returns>The current instance.</returns>
        public Stack OnMouseOver(ComponentEventHandler<Stack, Event> onMouseOver)
        {
            if (!(InnerElement.onmouseover is object))
            {
                InnerElement.onmouseover += s => RaiseMouseOver(s);
            }

            MouseOver += onMouseOver;
            return (Stack)this;
        }

        /// <summary>
        /// Attaches a handler to the mouse out event.
        /// </summary>
        /// <param name="onMouseOut">The handler.</param>
        /// <returns>The current instance.</returns>
        public Stack OnMouseOut(ComponentEventHandler<Stack, Event> onMouseOut)
        {
            if (!(InnerElement.onmouseout is object))
            {
                InnerElement.onmouseout += s => RaiseMouseOut(s);
            }

            MouseOut += onMouseOut;
            return (Stack)this;
        }

        /// <summary>
        /// Appends a component after the existing children. Null is ignored, so an optional part can be passed as it is.
        /// </summary>
        /// <param name="component">The component.</param>
        public void Add(IComponent component)
        {
            // A null is a part left out (Children(title, isAdmin ? menu : null)), not a mistake.
            if (component is null) return;

            InnerElement.appendChild(GetItem(component, true));
        }

        /// <summary>
        /// Adds a component to the beginning of the stack.
        /// </summary>
        /// <param name="component">The component.</param>
        public void Prepend(IComponent component)
        {
            var container = InnerElement;

            if (container.childElementCount > 0)
            {
                container.insertBefore(GetItem(component, true), container.firstElementChild);
            }
            else
            {
                container.appendChild(GetItem(component, true));
            }
        }

        /// <summary>
        /// Inserts a component before another component in the stack.
        /// </summary>
        /// <param name="component">The component to insert.</param>
        /// <param name="componentToInsertBefore">The reference component.</param>
        public void InsertBefore(IComponent component, IComponent componentToInsertBefore)
        {
            var container = InnerElement;

            var element               = GetItem(component,               true);
            var elementToInsertBefore = GetItem(componentToInsertBefore, true);

            if (!container.contains(elementToInsertBefore))
            {
                throw new Exception(nameof(componentToInsertBefore) + "is not a child of this stack");
            }

            container.insertBefore(element, elementToInsertBefore);
        }

        /// <summary>
        /// Inserts a component after another component in the stack.
        /// </summary>
        /// <param name="component">The component to insert.</param>
        /// <param name="componentToInsertBefore">The reference component.</param>
        public void InsertAfter(IComponent component, IComponent componentToInsertBefore)
        {
            var container = InnerElement;

            var element               = GetItem(component,               true);
            var elementToInsertBefore = GetItem(componentToInsertBefore, true);

            if (!container.contains(elementToInsertBefore))
            {
                throw new Exception(nameof(componentToInsertBefore) + "is not a child of this stack");
            }

            container.insertBefore(element, elementToInsertBefore.nextSibling);
        }

        /// <summary>
        /// Clears all children from the stack.
        /// </summary>
        public virtual void Clear() => ClearChildren(InnerElement);

        /// <summary>
        /// Replaces a component in the stack.
        /// </summary>
        /// <param name="newComponent">The new component.</param>
        /// <param name="oldComponent">The old component.</param>
        public void Replace(IComponent newComponent, IComponent oldComponent) => InnerElement.replaceChild(GetItem(newComponent), GetItem(oldComponent));

        /// <summary>
        /// Removes a component from the stack.
        /// </summary>
        /// <param name="component">The component.</param>
        public void Remove(IComponent component) => TryRemoveChild(InnerElement, GetItem(component));

        /// <summary>
        /// Renders the component.
        /// </summary>
        /// <returns>The rendered HTML element.</returns>
        public virtual HTMLElement Render() => InnerElement;

        /// <summary>Sets the stack orientation to horizontal.</summary>
        public Stack Horizontal()
        {
            StackOrientation = Stack.Orientation.Horizontal;
            return this;
        }

        /// <summary>Sets the stack orientation to vertical.</summary>
        public Stack Vertical()
        {
            StackOrientation = Stack.Orientation.Vertical;
            return this;
        }

        /// <summary>Sets the stack orientation to horizontal reverse.</summary>
        public Stack HorizontalReverse()
        {
            StackOrientation = Stack.Orientation.HorizontalReverse;
            return this;
        }

        /// <summary>Sets the stack orientation to vertical reverse.</summary>
        public Stack VerticalReverse()
        {
            StackOrientation = Stack.Orientation.VerticalReverse;
            return this;
        }

        /// <summary>Enables wrapping.</summary>
        public Stack Wrap()
        {
            CanWrap = true;
            return this;
        }

        /// <summary>Lets the stack sit in a line of text, as wide as its content (<c>inline-flex</c>).</summary>
        public Stack Inline()
        {
            IsInline = true;
            return this;
        }

        /// <summary>Disables wrapping.</summary>
        public Stack NoWrap()
        {
            CanWrap = false;
            return this;
        }

        /// <summary>Cuts off what does not fit instead of letting it spill out. This also clips shadows and focus rings at the edge.</summary>
        public Stack OverflowHidden()
        {
            InnerElement.style.overflow = "hidden";
            return this;
        }

        /// <summary>Removes the default component margin.</summary>
        public Stack NoDefaultMargin()
        {
            InnerElement.classList.add("tss-default-component-no-margin");
            return this;
        }

        internal static HTMLElement GetItem(IComponent component, bool forceAdd = false)
        {
            HTMLElement item = null;

            if (component.HasOwnProperty("SectionStackItem"))
            {
                if (forceAdd)
                {
                    Transpose.Script.Delete(component["SectionStackItem"]);
                }
                else
                {
                    item = component["SectionStackItem"] as HTMLElement;
                }
            }

            if (item is null)
            {
                // The rendered element is the flex child itself and carries the item class, rather
                // than being put inside a div that does. The wrapper existed so a size set on the
                // component could be moved onto the box the flexbox measures — with no wrapper the
                // component's own element *is* that box, so the size is already in the right place.
                // It cost a div per child: between a quarter and a third of every node on a
                // component-heavy screen. Keeping the class on the child is what lets the positional
                // CSS (.tss-sidebar > .tss-stack-item:nth-child(2) and friends) go on matching.
                var rendered = component.Render();

                if ((forceAdd || (rendered.parentElement is object && rendered.parentElement.classList.contains("tss-stack"))) && !rendered.classList.contains("tss-stack-item"))
                {
                    rendered.classList.add("tss-stack-item");
                }

                // Every child of a container comes through here as an IComponent, which is the only
                // place the element and the type that rendered it are both in hand. DeltaComponent
                // needs that to know it may not patch one component's node into another's, and this
                // is what lets it work for a component in an application we cannot see.
                UI.MarkComponent(rendered, component);

                item = rendered;
            }
            return item;
        }

        // Marks an element as carrying one of the sizing markers below, and records that fact under a
        // single umbrella attribute. Every child added to a Stack or Grid runs through
        // CopyStylesDefinedWithExtension, and most children were never given a sizing helper at all —
        // the umbrella lets that case cost one attribute lookup instead of thirteen.
        private const string AnyMarker = "tss-stk";

        private static void Mark(HTMLElement item, string marker)
        {
            if (!item.hasAttribute(marker))    item.setAttribute(marker,    "");
            if (!item.hasAttribute(AnyMarker)) item.setAttribute(AnyMarker, "");
        }

        internal static void CopyStylesDefinedWithExtension(HTMLElement from, HTMLElement to)
        {
            // RFO: this class does some magic to move any styles applied to an element using the extensions methods like Width, etc... to the actual StackItem HTML element
            // so that they're relevant on the flex-box and not only inside of each child item of the flexbox

            // Stack and Grid no longer wrap, so the child is its own item and there is nothing to
            // move: the sizing helpers already wrote to the element the container measures. Copying
            // onto itself would damage it — the width branch would overwrite the width it just read
            // with "100%". Masonry, SectionStack and KeyedObservableStack still build real wrappers.
            if (from == to) return;

            var fs = from.style;
            var ts = to.style;

            if (!from.hasAttribute(AnyMarker))
            {
                PropagateStyleClasses(from, to);
                return;
            }

            from.removeAttribute(AnyMarker);

            bool has(string att)
            {
                bool ha = from.hasAttribute(att);

                if (ha)
                {
                    from.removeAttribute(att);
                }
                return ha;
            }

            if (has("tss-stk-w"))
            {
                ts.width = fs.width;
                fs.width = "100%";
            }

            if (has("tss-stk-h"))
            {
                ts.height = fs.height;
                fs.height = "100%";
            }

            if (has("tss-stk-mw"))
            {
                ts.minWidth = fs.minWidth;
                fs.minWidth = fs.minWidth.Contains("%") ? "100%" : "inherit";
            }

            if (has("tss-stk-mxw"))
            {
                ts.maxWidth = fs.maxWidth;
                fs.maxWidth = fs.maxWidth.Contains("%") ? "100%" : "inherit";
            }

            if (has("tss-stk-mh"))
            {
                ts.minHeight = fs.minHeight;
                fs.minHeight = fs.minHeight.Contains("%") ? "100%" : "inherit";
            }

            if (has("tss-stk-mxh"))
            {
                ts.maxHeight = fs.maxHeight;
                fs.maxHeight = fs.maxHeight.Contains("%") ? "100%" : "inherit";
            }

            if (has("tss-stk-m"))
            {
                ts.marginLeft   = fs.marginLeft;
                ts.marginTop    = fs.marginTop;
                ts.marginRight  = fs.marginRight;
                ts.marginBottom = fs.marginBottom;
                fs.marginLeft   = fs.marginTop = fs.marginRight = fs.marginBottom = "";
            }

            if (has("tss-stk-p"))
            {
                ts.paddingLeft   = fs.paddingLeft;
                ts.paddingTop    = fs.paddingTop;
                ts.paddingRight  = fs.paddingRight;
                ts.paddingBottom = fs.paddingBottom;
                fs.paddingLeft   = fs.paddingTop = fs.paddingRight = fs.paddingBottom = "";
            }

            //TODO: check if should clear this here:
            if (has("tss-stk-fg")) { ts.flexGrow = fs.flexGrow; /*fs.flexGrow = ""; */ }

            if (has("tss-stk-fs")) { ts.flexShrink = fs.flexShrink; /*fs.flexShrink = ""; */ }

            if (has("tss-stk-as")) { ts.alignSelf = fs.alignSelf; /*fs.alignSelf = "";*/ }
            if (has("tss-stk-js")) { ts.justifySelf= fs.justifySelf; /*fs.justifySelf = "";*/ }

            PropagateStyleClasses(from, to);
        }

        // The same markers as above, paired with the properties each one tags. Only
        // TransferItemStyles reads this: CopyStylesDefinedWithExtension runs for every child added to
        // a Stack or Grid and stays hand-written, with its indexed loops and its umbrella
        // short-circuit, rather than being driven off a table for the sake of sharing one.
        private static readonly (string Marker, string[] Properties)[] _extensionStyles = new[]
        {
            ("tss-stk-w",   new[] { "width" }),
            ("tss-stk-h",   new[] { "height" }),
            ("tss-stk-mw",  new[] { "min-width" }),
            ("tss-stk-mxw", new[] { "max-width" }),
            ("tss-stk-mh",  new[] { "min-height" }),
            ("tss-stk-mxh", new[] { "max-height" }),
            ("tss-stk-m",   new[] { "margin-left", "margin-top", "margin-right", "margin-bottom" }),
            ("tss-stk-p",   new[] { "padding-left", "padding-top", "padding-right", "padding-bottom" }),
            ("tss-stk-fg",  new[] { "flex-grow" }),
            ("tss-stk-fs",  new[] { "flex-shrink" }),
            ("tss-stk-as",  new[] { "align-self" }),
            ("tss-stk-js",  new[] { "justify-self" }),
        };

        /// <summary>
        /// Copies onto <paramref name="to"/> what a container and the sizing helpers put on
        /// <paramref name="from"/>: the stack-item class, and every property a marker says was written
        /// by a fluent helper rather than by the component itself.
        /// </summary>
        /// <remarks>
        /// For a component that swaps out its own root element - <see cref="DeltaComponent"/> is the
        /// one that does - the alternative is losing all of it, because the root is the only place it
        /// was ever recorded. This copies rather than moves, unlike
        /// <see cref="CopyStylesDefinedWithExtension"/>: the old element is on its way out, and the
        /// markers have to survive on the new one so that a later container move still finds them.
        ///
        /// <para>A property the new element already declares is left alone. The markers say a fluent
        /// helper wrote the value, not <em>whose</em>: a size the outgoing content asked for looks
        /// exactly like one asked of the component holding it, and the content now on screen is the
        /// better authority on its own size.</para>
        /// </remarks>
        internal static void TransferItemStyles(HTMLElement from, HTMLElement to)
        {
            if (from is null || to is null || from == to) return;

            if (from.classList.contains("tss-stack-item")) to.classList.add("tss-stack-item");

            if (!from.hasAttribute(AnyMarker)) return;

            to.setAttribute(AnyMarker, "");

            for (int i = 0; i < _extensionStyles.Length; i++)
            {
                var entry = _extensionStyles[i];

                if (!from.hasAttribute(entry.Marker)) continue;

                for (int p = 0; p < entry.Properties.Length; p++)
                {
                    var property = entry.Properties[p];

                    if (to.style.getPropertyValue(property).Length > 0) continue;

                    to.style.setProperty(property, from.style.getPropertyValue(property));
                    to.setAttribute(entry.Marker, "");
                }
            }
        }

        //We need to propagate some styles otherwise they don't work if they were applied before adding to the stack
        private static void PropagateStyleClasses(HTMLElement from, HTMLElement to)
        {
            // Indexed rather than foreach — this runs for every child added to a Stack or Grid, and a
            // foreach over the array still costs an enumerator allocation and a try/finally.
            for (int i = 0; i < _stylesToPropagate.Length; i++)
            {
                var s = _stylesToPropagate[i];

                if (from.classList.contains(s))
                {
                    from.classList.remove(s);
                    to.classList.add(s);
                }
            }
        }

        private static readonly string[] _stylesToPropagate = new[] { "tss-default-component-margin", "tss-collapse", "tss-fade-light", "tss-fade", "tss-show" };

        /// <summary>
        /// Represents the orientation of a stack.
        /// </summary>
        public enum Orientation
        {
            /// <summary>Vertical.</summary>
            Vertical,
            /// <summary>Horizontal.</summary>
            Horizontal,
            /// <summary>Vertical reverse.</summary>
            VerticalReverse,
            /// <summary>Horizontal reverse.</summary>
            HorizontalReverse,
        }

        /// <summary>
        /// Represents the size of a stack item.
        /// </summary>
        public struct ItemSize
        {
            /// <summary>Gets or sets the unit type.</summary>
            public Unit  Type  { get; set; }
            /// <summary>Gets or sets the value.</summary>
            public float Value { get; set; }
        }

        /// <summary>Sets the skeleton state.</summary>
        public Stack Skeleton(bool enabled = true)
        {
            if (enabled)
            {
                InnerElement.classList.add("tss-skeleton-stack");
            }
            else
            {
                InnerElement.classList.remove("tss-skeleton-stack");
            }

            return this;
        }
    }

    /// <summary>
    /// Represents the alignment of an item.
    /// </summary>
    [Name("tss.ItemAlign")]
    [Enum(Emit.StringName)]
    public enum ItemAlign
    {
        /// <summary>Auto.</summary>
        [Name("auto")]       Auto,
        /// <summary>Stretch.</summary>
        [Name("stretch")]    Stretch,
        /// <summary>Baseline.</summary>
        [Name("baseline")]   Baseline,
        /// <summary>Start.</summary>
        [Name("flex-start")] Start,
        /// <summary>Center.</summary>
        [Name("center")]     Center,
        /// <summary>End.</summary>
        [Name("flex-end")]   End
    }

    /// <summary>
    /// Represents the justification of an item.
    /// </summary>
    [Name("tss.ItemJustify")]
    [Enum(Emit.StringName)]
    public enum ItemJustify
    {
        /// <summary>Space between.</summary>
        [Name("space-between")] Between,
        /// <summary>Space around.</summary>
        [Name("space-around")]  Around,
        /// <summary>Space evenly.</summary>
        [Name("space-evenly")]  Evenly,
        /// <summary>Start.</summary>
        [Name("flex-start")]    Start,
        /// <summary>Center.</summary>
        [Name("center")]        Center,
        /// <summary>End.</summary>
        [Name("flex-end")]      End
    }
}