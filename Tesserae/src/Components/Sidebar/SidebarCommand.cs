using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A Command component for use within a Sidebar, typically appearing as a small action button.
    /// </summary>
    public class SidebarCommand : IComponent
    {
        private readonly Button               _button;
        private readonly IComponent           _renderedComponent;
        private          Action<Button>       _tooltip;
        private          bool                 _tooltipIsGenerated;
        private          Func<ISidebarItem[]> _menuGenerator;
        private          bool                 _hookParentContextMenu;

        internal bool ShouldHookToContextMenu => _hookParentContextMenu;

        /// <summary>A command drawn as an icon.</summary>
        public SidebarCommand(UIcons icon, UIconsWeight weight = UIconsWeight.Regular) : this(null, Button().SetIcon(icon, weight: weight)) { }

        /// <summary>A command drawn as an icon that is a link to <paramref name="href"/>.</summary>
        public SidebarCommand(string href, UIcons icon, UIconsWeight weight = UIconsWeight.Regular) : this(href, Button().SetIcon(icon, weight: weight)) { }

        /// <summary>A command drawn as an emoji.</summary>
        public SidebarCommand(Emoji  icon) : this(null, Button().SetIcon(icon)) { }

        /// <summary>A command drawn as an emoji that is a link to <paramref name="href"/>.</summary>
        public SidebarCommand(string href, Emoji  icon) : this(href, Button().SetIcon(icon)) { }

        /// <summary>A command drawn as a custom icon.</summary>
        public SidebarCommand(ISidebarIcon image) : this(null, image) { }

        /// <summary>A command drawn as a custom icon that is a link to <paramref name="href"/>.</summary>
        public SidebarCommand(string href, ISidebarIcon image)
        {
            _button = Button().ReplaceContent(image).Class("tss-sidebar-command");
            _renderedComponent = string.IsNullOrWhiteSpace(href) ? (IComponent)_button : Raw(A(Att("tss-link-no-underline", href: href), _button.Render()));
        }

        private SidebarCommand(Button buttonWithIcon) : this(null, buttonWithIcon) { }
        private SidebarCommand(string href, Button buttonWithIcon)
        {
            _button = buttonWithIcon.Class("tss-sidebar-command");
            _renderedComponent = string.IsNullOrWhiteSpace(href) ? (IComponent)_button : Raw(A(Att("tss-link-no-underline", href: href), _button.Render()));
        }

        /// <summary>
        /// Sets the foreground color of the command button.
        /// </summary>
        /// <param name="color">The color.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Foreground(string color)
        {
            _button.Foreground(color);
            return this;
        }

        /// <summary>
        /// Makes a right click on the sidebar item do what a click on this command does. Only the item's first command marked
        /// like this counts.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand HookToParentContextMenu()
        {
            _hookParentContextMenu = true;
            return this;
        }

        /// <summary>
        /// Sets the background color of the command button.
        /// </summary>
        /// <param name="color">The color.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Background(string color)
        {
            _button.Background(color);
            return this;
        }

        /// <summary>
        /// Sets the command to use the default style.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Default()
        {
            _button.IsPrimary = false;
            return this;
        }

        /// <summary>
        /// Sets the command to use the primary style.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Primary()
        {
            _button.IsPrimary = true;
            return this;
        }

        /// <summary>
        /// Sets the command to use the success style.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Success()
        {
            _button.IsSuccess = true;
            return this;
        }

        /// <summary>
        /// Sets the command to use the danger style.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Danger()
        {
            _button.IsDanger = true;
            return this;
        }

        /// <summary>
        /// Sets the command to use the warning style.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Warning()
        {
            _button.IsWarning = true;
            return this;
        }

        /// <summary>
        /// Sets a tooltip for the command.
        /// </summary>
        /// <param name="text">The tooltip text.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Tooltip(string text)
        {
            _tooltip = (b) => b.Tooltip(text, placement: TooltipPlacement.Top);
            _tooltipIsGenerated = false;
            ApplyTooltip();
            return this;
        }

        /// <summary>
        /// Sets a tooltip component for the command.
        /// </summary>
        /// <param name="tooltip">The tooltip component.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Tooltip(IComponent tooltip)
        {
            _tooltip = (b) => b.Tooltip(tooltip, placement: TooltipPlacement.Top);
            _tooltipIsGenerated = false;
            ApplyTooltip();
            return this;
        }

        /// <summary>
        /// Sets a tooltip generator function for the command.
        /// </summary>
        /// <param name="tooltip">The tooltip generator function.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand Tooltip(Func<IComponent> tooltip)
        {
            _tooltip = (b) => b.Tooltip(tooltip(), placement: TooltipPlacement.Top);
            _tooltipIsGenerated = true;
            ApplyTooltip();
            return this;
        }

        /// <summary>
        /// Opens a menu of sidebar items on a click. The generator runs on every click, so the menu can follow the current state.
        /// </summary>
        /// <param name="generator">A function that generates the sidebar items for the menu.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand OnClickMenu(Func<ISidebarItem[]> generator)
        {
            _menuGenerator = generator;
            _button.OnClick(() => ShowMenu());
            return this;
        }

        /// <summary>
        /// Shows the associated menu for the command.
        /// </summary>
        public void ShowMenu()
        {
            if (_menuGenerator is null) throw new NullReferenceException("Need to configure the menu first");

            var items = _menuGenerator();

            var menuDiv = Div(Att("tss-sidebar-menu"));

            foreach (var item in items)
            {
                if (item is SidebarCommands sbc)
                {
                    menuDiv.appendChild(sbc.RenderOpenFull().Render());
                }
                else
                {
                    menuDiv.appendChild(item.RenderOpen().Render());
                }
            }

            DomObserver.WhenMounted(menuDiv, () =>
            {
                _button.Render().parentElement.classList.add("tss-sidebar-command-menu-is-open");

                DomObserver.WhenRemoved(menuDiv, () =>
                {
                    _button.Render().parentElement.classList.remove("tss-sidebar-command-menu-is-open");
                    ApplyTooltip(); //The menu's tippy replaced the tooltip's on this button
                });
            });

            Tippy.ShowFor(_button.Render(), menuDiv, out Action hide, placement: TooltipPlacement.BottomStart, maxWidth: 500, delayHide: 1000, theme: "tss-sidebar-tippy");

        }

        /// <summary>
        /// Programmatically raises the click event.
        /// </summary>
        /// <param name="mouseEvent">The mouse event arguments.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand RaiseOnClick(MouseEvent mouseEvent)
        {
            _button.RaiseOnClick(mouseEvent);
            return this;
        }

        /// <summary>
        /// Programmatically raises the context menu event.
        /// </summary>
        /// <param name="mouseEvent">The mouse event arguments.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand RaiseOnContextMenu(MouseEvent mouseEvent)
        {
            _button.RaiseOnContextMenu(mouseEvent);
            return this;
        }

        /// <summary>
        /// Adds a click event handler.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand OnClick(Action action)
        {
            _button.OnClick(action);
            return this;
        }

        /// <summary>
        /// Adds a context menu event handler.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand OnContextMenu(Action action)
        {
            _button.OnContextMenu(action);
            return this;
        }

        /// <summary>
        /// Adds a click event handler with button and mouse event arguments.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand OnClick(Action<Button, MouseEvent> action)
        {
            _button.OnClick((b, e) => action(b, e));
            return this;
        }

        /// <summary>
        /// Adds a context menu event handler with button and mouse event arguments.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand OnContextMenu(Action<Button, MouseEvent> action)
        {
            _button.OnContextMenu((b, e) => action(b, e));
            return this;
        }

        /// <summary>
        /// Sets the icon for the command.
        /// </summary>
        /// <param name="icon">The icon.</param>
        /// <param name="color">The color of the icon.</param>
        /// <param name="weight">The weight of the icon.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand SetIcon(UIcons icon, string color = "", UIconsWeight weight = UIconsWeight.Regular)
        {
            _button.SetIcon(icon, color, weight: weight);
            return this;
        }

        /// <summary>
        /// Sets an emoji icon for the command.
        /// </summary>
        /// <param name="icon">The emoji icon.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarCommand SetIcon(Emoji icon)
        {
            _button.SetIcon(icon);
            return this;
        }

        //A tooltip is set once: Tooltip(...) re-arms itself when the button leaves the page, so a render
        //(the sidebar rail opening or closing, the button moving into an overflow list) has nothing to set
        //again. Only a generator is asked again, since a fresh component on each render is what it is for.
        internal void RefreshTooltip()
        {
            if (_tooltipIsGenerated) ApplyTooltip();
        }

        private void ApplyTooltip() => _tooltip?.Invoke(_button);

        /// <summary>
        /// Renders the sidebar command.
        /// </summary>
        /// <returns>The rendered HTMLElement.</returns>
        public HTMLElement Render() => _renderedComponent.Render();
    }
}