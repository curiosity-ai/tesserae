using Transpose;
using System;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A right-click / hover-driven popup menu with support for items, headers, dividers and arbitrarily deep nested
    /// submenus.
    /// </summary>
    public sealed partial class ContextMenu
    {

        [Enum(Emit.StringName)] //Don't change the emit type without updating the FromClassList method
        public enum ItemType
        {
            [Name("tss-contextmenu-item")]    Item,
            [Name("tss-contextmenu-header")]  Header,
            [Name("tss-contextmenu-divider")] Divider
        }

        public class Item : ComponentBase<Item, HTMLElement>
        {
            private readonly HTMLElement              _innerComponent;
            private readonly bool                     _isSeparator;
            private readonly bool                     _isLink;
            internal         ContextMenu              _subMenu;
            private event ComponentEventHandler<Item> PossiblyOpenSubMenu;
            internal bool                             CurrentlyMouseovered = false;

            /// <summary>
            /// Whether pointing at or choosing the item opens a further menu.
            /// </summary>
            public bool HasSubMenu => _subMenu != null;

            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Item(string text = string.Empty)
            {
                _innerComponent = null;
                InnerElement    = Button(Att("tss-contextmenu-item", role: "menuitem", text: text));
                AttachClick();
                InnerElement.addEventListener("mouseenter", OnItemMouseEnter);
                InnerElement.addEventListener("mouseleave", OnItemMouseLeave);
            }

            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Item(IComponent component)
            {
                if (component is ITextFormating itf && itf is Button)
                {
                    itf.SetTextAlign(TextAlign.Left);
                }

                // A HorizontalSeparator is a labelled divider, not a command: it has nothing to click. Left as an
                // ordinary row it would still claim a command row's 36px, light up under the pointer, take the
                // focus on mouseenter and stop the arrow keys on their way past. tabIndex -1 is what the keyboard
                // walk in OnPopupKeyDown skips on, and the class is what the stylesheet sizes the row by.
                _isSeparator    = component is HorizontalSeparator;
                _innerComponent = component.Render();
                InnerElement    = Div(Att("tss-contextmenu-item", role: "menuitem"), _innerComponent);
                InnerElement.appendChild(_innerComponent);

                if (_isSeparator)
                {
                    InnerElement.classList.add("tss-contextmenu-item-separator");
                    InnerElement.tabIndex = -1;
                    return;
                }

                // A div is not focusable on its own, and the arrow keys walk the rows by tab index - without
                // this a menu made of component rows had nothing to focus and the walk threw.
                InnerElement.tabIndex = 0;

                AttachClick();
                InnerElement.addEventListener("mouseenter", OnItemMouseEnter);
                InnerElement.addEventListener("mouseleave", OnItemMouseLeave);
            }

            // A row that is itself the link, showing content that holds no control. A plain click runs the handler instead
            // of following the link; a modified or middle click is the browser's.
            internal Item(HTMLAnchorElement link, HTMLElement content)
            {
                _isLink      = true;
                InnerElement = link;
                link.classList.add("tss-contextmenu-item");
                link.setAttribute("role", "menuitem");
                link.appendChild(content);
                link.tabIndex = 0;

                AttachClick();
                InnerElement.addEventListener("mouseenter", OnItemMouseEnter);
                InnerElement.addEventListener("mouseleave", OnItemMouseLeave);
            }

            /// <summary>
            /// Gets or sets the type of the item.
            /// </summary>
            public ItemType Type
            {
                get
                {
                    if (InnerElement.classList.contains("tss-contextmenu-item")) return ItemType.Item;
                    if (InnerElement.classList.contains("tss-contextmenu-header")) return ItemType.Header;
                    return ItemType.Divider;
                }
                set
                {
                    InnerElement.classList.remove(Type.ToString());
                    InnerElement.classList.add(value.ToString());

                    if (value == ItemType.Item && !_isSeparator) InnerElement.tabIndex = 0;
                    else InnerElement.tabIndex                                         = -1;
                }
            }

            /// <summary>
            /// Gets or sets a value indicating whether the component is interactive (enabled).
            /// </summary>
            public bool IsEnabled
            {
                get => !InnerElement.classList.contains("tss-disabled");
                set
                {
                    if (value)
                    {
                        InnerElement.classList.remove("tss-disabled");
                        if (Type == ItemType.Item && !_isSeparator) InnerElement.tabIndex = 0;
                    }
                    else
                    {
                        InnerElement.classList.add("tss-disabled");
                        InnerElement.tabIndex = -1;
                    }
                }
            }

            /// <summary>
            /// Gets or sets the text shown in the component.
            /// </summary>
            public string Text
            {
                get => InnerElement.innerText;
                set => InnerElement.innerText = value;
            }

            /// <summary>
            /// Changes the text of the item. It replaces what the item shows, an icon included.
            /// </summary>
            public Item SetText(string text)
            {
                Text = text;
                return this;
            }

            /// <summary>
            /// Renders the component's root HTML element.
            /// </summary>
            public override HTMLElement Render()
            {
                return InnerElement;
            }

            /// <summary>
            /// Shows the item as a heading for the ones below it. It cannot be chosen.
            /// </summary>
            public Item Header()
            {
                Type = ItemType.Header;
                return this;
            }

            /// <summary>
            /// Shows the item as a line between groups. It cannot be chosen.
            /// </summary>
            public Item Divider()
            {
                Type = ItemType.Divider;
                return this;
            }

            /// <summary>
            /// Disables the component.
            /// </summary>
            public Item Disabled(bool value = true)
            {
                IsEnabled = !value;
                return this;
            }

            /// <summary>
            /// Attaches a nested <see cref="ContextMenu"/> to this item. The submenu opens beside the item
            /// when the user hovers over it. Submenus may themselves contain items with submenus — the
            /// existing mouse-tracking and hide-cascade machinery operates recursively, so arbitrarily deep
            /// menu trees are supported. (For application-style dropdown menus opened via an explicit
            /// trigger, consider the newer <see cref="Menu"/> component, which is built on
            /// <see cref="Popover"/> instead of bespoke mouse-tracking.)
            /// </summary>
            /// <param name="cm">The submenu to attach. May itself contain items with further submenus.</param>
            public Item SubMenu(ContextMenu cm)
            {
                _subMenu = cm;
                InnerElement.setAttribute("aria-haspopup", "menu");
                InnerElement.setAttribute("aria-expanded", "false");
                InnerElement.appendChild(I(Att($"{UIcons.AngleRight.ToCssClass()} tss-contextmenu-submenu-button-icon")));
                return this;
            }

            /// <summary>
            /// Registers a callback invoked when the click event fires.
            /// </summary>
            public override Item OnClick(ComponentEventHandler<Item, MouseEvent> e, bool clearPrevious = true)
            {
                if (_isSeparator) return this;

                if (Type == ItemType.Item)
                {
                    if (HasSubMenu)
                    {
                        _subMenu.OnItemClick(e, clearPrevious);
                    }
                    else
                    {
                        SubscribeClicked(e);

                        if (_innerComponent is object)
                        {
                            if (clearPrevious)
                            {
                                _innerComponent.onclick = (e2) =>
                                {
                                    if (_innerComponent.tagName != "A" || string.IsNullOrWhiteSpace(_innerComponent.As<HTMLAnchorElement>().href))
                                    {
                                        StopEvent(e2); //Stop double calling the click handler for anything but links
                                    }

                                    e.Invoke(this, e2);
                                };
                            }
                            else
                            {
                                _innerComponent.onclick += (e2) =>
                                {
                                    if (_innerComponent.tagName != "A" || string.IsNullOrWhiteSpace(_innerComponent.As<HTMLAnchorElement>().href))
                                    {
                                        StopEvent(e2); //Stop double calling the click handler for anything but links
                                    }

                                    e.Invoke(this, e2);
                                };
                            }
                        }
                    }
                }

                return this;
            }

            /// <summary>
            /// Registers a callback invoked when the click event fires.
            /// </summary>
            public Item OnClick(Action action, bool clearPrevious = true) => OnClick((_, __) => action.Invoke(), clearPrevious);

            // Enter or Space on a row built from a component. The row is a div, so the browser clicks nothing
            // for it, and the click handlers live on the component inside it. Answers whether it did anything;
            // a text row is a button and is clicked natively.
            internal bool ActivateFromKeyboard()
            {
                if (_isLink)
                {
                    InnerElement.click(); // a link answers Enter by itself, but not Space
                    return true;
                }

                if (_innerComponent is null || _isSeparator) return false;

                _innerComponent.click();
                return true;
            }

            /// <summary>
            /// Closes the menu this item opened, if any.
            /// </summary>
            public void HideSubmenus()
            {
                if (_subMenu != null)
                {
                    _subMenu.Hide();
                    InnerElement.classList.remove("tss-selected");
                    InnerElement.setAttribute("aria-expanded", "false");
                }
            }

            internal void HookMouseEnter(ComponentEventHandler<Item> mouseEventCallback)
            {
                PossiblyOpenSubMenu += mouseEventCallback;
            }

            internal void UnHookMouseEnter(ComponentEventHandler<Item> mouseEventCallback)
            {
                PossiblyOpenSubMenu -= mouseEventCallback;
            }

            private void OnItemMouseEnter(Event mouseEvent)
            {
                if (mouseEvent is MouseEvent e)
                {
                    if (Type == ItemType.Item)
                    {
                        InnerElement.focus();
                        CurrentlyMouseovered = true;
                        PossiblyOpenSubMenu?.Invoke(this);
                    }
                }
            }

            private void OnItemMouseLeave(Event mouseEvent)
            {
                if (mouseEvent is MouseEvent e)
                {
                    CurrentlyMouseovered = false;
                }
            }
        }
    }
}