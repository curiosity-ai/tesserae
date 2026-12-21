using System;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A borderless, lightweight button typically used for inline actions inside cards, lists or toolbars.
    /// </summary>
    [Transpose.Name("tss.ActionButton")]
    public class ActionButton : IComponent, IHasBackgroundColor
    {
        /// <summary>
        /// The root element: the label half and the icon half side by side.
        /// </summary>
        public HTMLDivElement    Container          { get; protected set; }
        /// <summary>
        /// The label half of the control, which raises <see cref="OnClickDisplay"/>.
        /// </summary>
        public HTMLDivElement    DisplayButton      { get; protected set; }
        /// <summary>
        /// The icon half of the control, which raises <see cref="OnClickAction"/>. Screen readers hear "More options" until it
        /// has a tooltip.
        /// </summary>
        public HTMLButtonElement ActionBtn          { get; protected set; }
        /// <summary>
        /// <see cref="ActionBtn"/> as a component, so extension methods such as <c>Tooltip</c> can be applied to the icon half
        /// alone.
        /// </summary>
        public IComponent        ActionBtnComponent { get; protected set; }

        private readonly IComponent  _content;
        private          HTMLElement _iconSpan;

        public delegate void ActionButtonEventHandler<TSender, TEventArgs>(TSender element, TEventArgs e);

        protected event ActionButtonEventHandler<HTMLDivElement, MouseEvent>    ClickedDisplay;
        protected event ActionButtonEventHandler<HTMLDivElement, MouseEvent>    ContextMenuDisplay;
        protected event ActionButtonEventHandler<HTMLButtonElement, MouseEvent> ClickedAction;
        protected event ActionButtonEventHandler<HTMLButtonElement, MouseEvent> ContextMenuAction;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ActionButton(
            string       textContent,
            UIcons       displayIcon,
            UIconsWeight displayIconWeight = UIconsWeight.Regular,
            string       displayColor      = null,
            TextSize     displayIconSize   = TextSize.Small,
            UIconsWeight actionIconWeight  = UIconsWeight.Regular,
            UIcons       actionIcon        = UIcons.AngleCircleDown,
            string       actionColor       = null,
            TextSize     actionIconSize    = TextSize.Small)
            : this(HStack().Children(Icon(displayIcon, displayIconWeight, displayIconSize, displayColor), TextBlock(textContent).PL(8)),
                Icon.Transform(actionIcon, actionIconWeight),
                actionColor,
                actionIconSize)
        {
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ActionButton(
            string       textContent,
            UIcons       displayIcon,
            UIconsWeight actionIconWeight = UIconsWeight.Regular,
            UIcons       actionIcon       = UIcons.AngleCircleDown,
            string       actionColor      = null,
            TextSize     actionIconSize   = TextSize.Small)
            : this(HStack().Children(Icon(displayIcon), TextBlock(textContent).PL(8)),
                Icon.Transform(actionIcon, actionIconWeight),
                actionColor,
                actionIconSize)
        {
        }
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ActionButton(
            string       textContent,
            UIcons       actionIcon       = UIcons.AngleCircleDown,
            UIconsWeight actionIconWeight = UIconsWeight.Regular,
            string       actionColor      = null,
            TextSize     actionIconSize   = TextSize.Small)
            : this(TextBlock(textContent),
                Icon.Transform(actionIcon, actionIconWeight),
                actionColor,
                actionIconSize)
        {
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ActionButton(
            IComponent contnent,
            string     actionIcon     = null,
            string     actionColor    = null,
            TextSize   actionIconSize = TextSize.Small)
        {
            if (string.IsNullOrWhiteSpace(actionIcon)) actionIcon = Icon.Transform(UIcons.AngleCircleDown, UIconsWeight.Regular);

            _content = contnent;

            DisplayButton = Div(Att("tss-actionbutton-displaybutton"), _content.Render());

            _iconSpan = I(Att("tss-icon " + actionIcon + " " + actionIconSize));

            if (actionColor is object)
            {
                _iconSpan.SetStyle(s => s.color = actionColor);
            }

            _iconSpan.dataset["icon"] = actionIcon;

            ActionBtn          = Button(Att("tss-btn-remove-padding tss-actionbutton-actionbtn"), _iconSpan);
            ActionBtnComponent = Raw(ActionBtn);

            // Two controls side by side, so two Tab stops: the label half works as a button, the icon half is one and needs a name.
            KeyboardNavigation.ActAsButton(DisplayButton);
            IComponentExtensions.NameUntilTooltip(ActionBtn, "More options".t());

            Container = Div(Att("tss-actionbutton-container tss-default-component-margin"), DisplayButton, ActionBtnComponent.Render());

            DisplayButton.addEventListener("click",       @event => ClickedDisplay?.Invoke(DisplayButton, @event.As<MouseEvent>()));
            DisplayButton.addEventListener("contextmenu", @event => ContextMenuDisplay?.Invoke(DisplayButton, @event.As<MouseEvent>()));

            ActionBtn.addEventListener("click",       @event => ClickedAction?.Invoke(ActionBtn, @event.As<MouseEvent>()));
            ActionBtn.addEventListener("contextmenu", @event => ContextMenuAction?.Invoke(ActionBtn, @event.As<MouseEvent>()));

        }

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public string Background
        {
            get => DisplayButton.style.background;
            set
            {
                DisplayButton.style.background = value;
                ActionBtn.style.background = value;
                DisplayButton.UpdateClassIf(!string.IsNullOrWhiteSpace(value), "tss-filter-effects");
                ActionBtn.UpdateClassIf(!string.IsNullOrWhiteSpace(value), "tss-btn-filter-effects");
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            return Container;
        }

        /// <summary>
        /// Runs the callback when the label half is clicked. It replaces earlier ones unless <paramref name="clearPrevious"/> is
        /// false.
        /// </summary>
        public virtual ActionButton OnClickDisplay(ActionButtonEventHandler<HTMLDivElement, MouseEvent> onClick, bool clearPrevious = true)
        {
            if (ClickedDisplay != null && clearPrevious)
            {
                foreach (Delegate d in ClickedDisplay.GetInvocationList())
                {
                    ClickedDisplay -= (ActionButtonEventHandler<HTMLDivElement, MouseEvent>)d;
                }
            }

            ClickedDisplay += onClick;

            return this;
        }

        /// <summary>
        /// Runs the callback when the icon half is clicked. It replaces earlier ones unless <paramref name="clearPrevious"/> is
        /// false.
        /// </summary>
        public virtual ActionButton OnClickAction(ActionButtonEventHandler<HTMLButtonElement, MouseEvent> onClick, bool clearPrevious = true)
        {
            if (ClickedAction != null && clearPrevious)
            {
                foreach (Delegate d in ClickedAction.GetInvocationList())
                {
                    ClickedAction -= (ActionButtonEventHandler<HTMLButtonElement, MouseEvent>)d;
                }
            }

            ClickedAction += onClick;

            return this;
        }

        /// <summary>
        /// Hands the icon half to <paramref name="modify"/> straight away, for example to give it a tooltip of its own.
        /// </summary>
        public ActionButton ModifyActionButton(Action<IComponent> modify)
        {
            modify(ActionBtnComponent);
            return this;
        }

        /// <summary>
        /// Gets or set whenever button is danger
        /// </summary>
        public bool IsDanger
        {
            get => DisplayButton.classList.contains("tss-btn-danger");
            set
            {
                if (value)
                {
                    DisplayButton.classList.add("tss-btn-danger");
                    DisplayButton.classList.remove("tss-btn-default", "tss-btn-primary", "tss-btn-success", "tss-btn-warning");
                    ActionBtn.classList.add("tss-btn-danger");
                    ActionBtn.classList.remove("tss-btn-default", "tss-btn-primary", "tss-btn-success", "tss-btn-warning");
                }
                else
                {
                    DisplayButton.classList.add("tss-btn-default");
                    DisplayButton.classList.remove("tss-btn-success", "tss-btn-danger", "tss-btn-primary", "tss-btn-warning");
                    ActionBtn.classList.add("tss-btn-default");
                    ActionBtn.classList.remove("tss-btn-success", "tss-btn-danger", "tss-btn-primary", "tss-btn-warning");
                }
            }
        }

        /// <summary>
        /// Gets or set whenever button is warning
        /// </summary>
        public bool IsWarning
        {
            get => DisplayButton.classList.contains("tss-btn-warning");
            set
            {
                if (value)
                {
                    DisplayButton.classList.add("tss-btn-warning");
                    DisplayButton.classList.remove("tss-btn-default", "tss-btn-primary", "tss-btn-success", "tss-btn-danger");
                    ActionBtn.classList.add("tss-btn-warning");
                    ActionBtn.classList.remove("tss-btn-default", "tss-btn-primary", "tss-btn-success", "tss-btn-danger");
                }
                else
                {
                    DisplayButton.classList.add("tss-btn-default");
                    DisplayButton.classList.remove("tss-btn-success", "tss-btn-danger", "tss-btn-primary", "tss-btn-warning");
                    ActionBtn.classList.add("tss-btn-default");
                    ActionBtn.classList.remove("tss-btn-success", "tss-btn-danger", "tss-btn-primary", "tss-btn-warning");
                }
            }
        }

        /// <summary>
        /// Gets or set whenever button is primary
        /// </summary>
        public bool IsPrimary
        {
            get => DisplayButton.classList.contains("tss-btn-primary");
            set
            {
                if (value)
                {
                    DisplayButton.classList.add("tss-btn-primary");
                    DisplayButton.classList.remove("tss-btn-default", "tss-btn-success", "tss-btn-danger", "tss-btn-warning");
                    ActionBtn.classList.add("tss-btn-primary");
                    ActionBtn.classList.remove("tss-btn-default", "tss-btn-success", "tss-btn-danger", "tss-btn-warning");
                }
                else
                {
                    DisplayButton.classList.add("tss-btn-default");
                    DisplayButton.classList.remove("tss-btn-success", "tss-btn-danger", "tss-btn-primary", "tss-btn-warning");
                    ActionBtn.classList.add("tss-btn-default");
                    ActionBtn.classList.remove("tss-btn-success", "tss-btn-danger", "tss-btn-primary", "tss-btn-warning");
                }
            }
        }


        /// <summary>
        /// Styles the component using the primary tone.
        /// </summary>
        public ActionButton Primary()
        {
            IsPrimary = true;
            return this;
        }

        /// <summary>
        /// Styles the component using the danger tone.
        /// </summary>
        public ActionButton Danger()
        {
            IsDanger = true;
            return this;
        }

        /// <summary>
        /// Styles the component using the warning tone.
        /// </summary>
        public ActionButton Warning()
        {
            IsWarning = true;
            return this;
        }

        /// <summary>
        /// Disables the component.
        /// </summary>
        public ActionButton Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        /// <summary>
        /// Gets or sets whenever button is enabled
        /// </summary>
        public bool IsEnabled
        {
            get => !Container.classList.contains("tss-disabled");
            set
            {
                Container.UpdateClassIfNot(value, "tss-disabled");
                DisplayButton.tabIndex = value ? 0 : -1;
                DisplayButton.setAttribute("aria-disabled", value ? "false" : "true");
                ActionBtn.disabled = !value;
            }
        }
    }
}