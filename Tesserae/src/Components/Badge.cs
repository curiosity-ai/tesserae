using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// Predefined visual tones used to color the <see cref="Badge"/> component.
    /// </summary>
    public enum BadgeTone
    {
        Neutral,
        Primary,
        Success,
        Warning,
        Danger,
        Info,
        AI
    }

    public abstract class TokenBase<T> : ComponentBase<T, HTMLElement> where T : TokenBase<T>
    {
        protected readonly HTMLSpanElement _textSpan;
        protected readonly HTMLElement     _content;
        protected          HTMLElement     _icon;
        protected          HTMLElement     _dot;
        protected          HTMLButtonElement _removeButton;
        private            string          _variantClass;
        private            Action<T>       _removeRequested;

        protected TokenBase(string cssClass, string text)
        {
            _textSpan  = Span(Att("tss-token-text", text: text ?? string.Empty));
            _content   = Span(Att("tss-token-content"), _textSpan);
            InnerElement = Span(Att($"tss-token {cssClass}"), _content);

            //Records the intent only: the listener is installed when OnClick gives the token a handler.
            AttachClick();
        }

        /// <summary>
        /// Registers a callback invoked when the token is clicked, and shows it as clickable. A click on the remove
        /// button does not count: that one raises <see cref="OnRemove"/> only.
        /// </summary>
        public override T OnClick(ComponentEventHandler<T, MouseEvent> onClick, bool clearPrevious = true)
        {
            if (!InnerElement.classList.contains("tss-token-clickable"))
            {
                InnerElement.classList.add("tss-token-clickable");

                //The label is the button, not the whole token: the remove button beside it is a button of its own.
                KeyboardNavigation.ActAsButton(_content);
            }

            return base.OnClick(onClick, clearPrevious);
        }

        /// <summary>
        /// Gets or sets the text shown in the component.
        /// </summary>
        public string Text
        {
            get => _textSpan.innerText;
            set
            {
                _textSpan.innerText = value ?? string.Empty;
                NameRemoveButton();
            }
        }

        // Tokens come in rows, so each remove button says what it removes.
        private void NameRemoveButton()
        {
            if (_removeButton is null) return;

            var text = _textSpan.textContent;
            _removeButton.setAttribute("aria-label", string.IsNullOrEmpty(text) ? "Remove".t() : "Remove".t() + " " + text);
        }

        /// <summary>
        /// Gets or sets the icon shown by the component.
        /// </summary>
        public string Icon
        {
            get => _icon?.className;
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    if (_icon != null)
                    {
                        _content.removeChild(_icon);
                        _icon = null;
                    }
                    return;
                }

                if (_icon == null)
                {
                    _icon = I(Att("tss-token-icon"));
                    _content.insertBefore(_icon, _textSpan);
                }

                _icon.className = $"tss-token-icon {value}";
            }
        }

        /// <summary>
        /// Returns a value indicating whether the component is pill.
        /// </summary>
        public bool IsPill
        {
            get => InnerElement.classList.contains("tss-token-pill");
            set => InnerElement.UpdateClassIf(value, "tss-token-pill");
        }

        /// <summary>
        /// Returns a value indicating whether the component is outline.
        /// </summary>
        public bool IsOutline
        {
            get => InnerElement.classList.contains("tss-token-outline");
            set => InnerElement.UpdateClassIf(value, "tss-token-outline");
        }

        /// <summary>
        /// Returns a value indicating whether the component is filled.
        /// </summary>
        public bool IsFilled
        {
            get => InnerElement.classList.contains("tss-token-filled");
            set => InnerElement.UpdateClassIf(value, "tss-token-filled");
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is drawn quietly - see <see cref="Quiet"/>.
        /// </summary>
        public bool IsQuiet
        {
            get => InnerElement.classList.contains("tss-token-quiet");
            set => InnerElement.UpdateClassIf(value, "tss-token-quiet");
        }

        /// <summary>
        /// Draws the token as words rather than as a plate: no fill, no frame, the page's own lettering, and a small dot in
        /// the tone's colour before it (none for a neutral one). For a status that stands beside what it is about, many
        /// times on a page, where a filled badge each would shout over the content.
        /// </summary>
        public T Quiet(bool value = true)
        {
            IsQuiet = value;
            return (T)this;
        }

        /// <summary>
        /// Sets the text of the component.
        /// </summary>
        public T SetText(string text)
        {
            Text = text;
            return (T)this;
        }

        /// <summary>
        /// Sets the icon of the component.
        /// </summary>
        public T SetIcon(string icon)
        {
            Icon = icon;
            return (T)this;
        }

        /// <summary>
        /// Sets the icon of the component.
        /// </summary>
        public T SetIcon(UIcons icon, UIconsWeight weight = UIconsWeight.Regular) => SetIcon(Tesserae.Icon.Transform(icon, weight));

        /// <summary>
        /// Puts a small status dot before the text - the legend swatch of a filter pill, a state marker
        /// ("19 on track"). The dot takes the given CSS color, or the text's own color when none is given.
        /// </summary>
        public T Dot(string color = null)
        {
            if (_dot == null)
            {
                _dot = Span(Att("tss-token-dot"));
                _content.insertBefore(_dot, _icon ?? _textSpan);
            }

            if (string.IsNullOrEmpty(color))
            {
                _dot.style.removeProperty("background");
            }
            else
            {
                _dot.style.background = color;
            }

            return (T)this;
        }

        /// <summary>
        /// Takes the status dot away again.
        /// </summary>
        public T NoDot()
        {
            if (_dot != null)
            {
                _content.removeChild(_dot);
                _dot = null;
            }

            return (T)this;
        }

        /// <summary>
        /// Rounds the ends into a full pill shape.
        /// </summary>
        public T Pill(bool value = true)
        {
            IsPill = value;
            return (T)this;
        }

        /// <summary>
        /// Draws a border in the tone's colour with no fill. Turns <see cref="Filled"/> off.
        /// </summary>
        public T Outline(bool value = true)
        {
            IsOutline = value;
            if (value)
            {
                IsFilled = false;
            }
            return (T)this;
        }

        /// <summary>
        /// Fills the background with the secondary background colour. Turns <see cref="Outline"/> off.
        /// </summary>
        public T Filled(bool value = true)
        {
            IsFilled = value;
            if (value)
            {
                IsOutline = false;
            }
            return (T)this;
        }

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public T Background(string color)
        {
            InnerElement.style.backgroundColor = color;
            return (T)this;
        }

        /// <summary>
        /// Gets or sets the CSS color (foreground) of the component.
        /// </summary>
        public T Foreground(string color)
        {
            InnerElement.style.color = color;
            return (T)this;
        }

        /// <summary>
        /// Tints the token with any CSS colour: a translucent fill and border of it, and text mixed from it and the
        /// page's foreground, so it stays readable in light and dark mode - the way an issue tracker draws a label
        /// whose colour a user picked. Pass <c>null</c> to remove the tint.
        /// </summary>
        public T Tint(string color)
        {
            if (string.IsNullOrEmpty(color))
            {
                InnerElement.style.removeProperty("--tss-token-tint");
                InnerElement.classList.remove("tss-token-tinted");
            }
            else
            {
                InnerElement.style.setProperty("--tss-token-tint", color);
                InnerElement.classList.add("tss-token-tinted");
            }
            return (T)this;
        }

        /// <summary>
        /// Colours the token by meaning. It replaces the previous tone; the default is <see cref="BadgeTone.Neutral"/>.
        /// </summary>
        public T Tone(BadgeTone tone)
        {
            var className = tone == BadgeTone.Neutral ? null : $"tss-token-{tone.ToString().ToLower()}";
            SetVariantClass(className);
            InnerElement.classList.remove("tss-ai-strong");
            return (T)this;
        }

        /// <summary>
        /// Styles the component using the primary tone.
        /// </summary>
        public T Primary() => Tone(BadgeTone.Primary);
        /// <summary>
        /// Styles the component using the success tone.
        /// </summary>
        public T Success() => Tone(BadgeTone.Success);
        /// <summary>
        /// Styles the component using the warning tone.
        /// </summary>
        public T Warning() => Tone(BadgeTone.Warning);
        /// <summary>
        /// Styles the component using the danger tone.
        /// </summary>
        public T Danger()  => Tone(BadgeTone.Danger);
        /// <summary>
        /// Styles the component using the informational tone.
        /// </summary>
        public T Info()    => Tone(BadgeTone.Info);
        /// <summary>
        /// Goes back to the default grey, removing any tone set before.
        /// </summary>
        public T Neutral() => Tone(BadgeTone.Neutral);
        /// <summary>
        /// Styles the component using the AI tone - the filled purple-to-blue gradient, or the tint and
        /// accent when combined with <see cref="Outline"/>. A badge is small enough that the tint alone
        /// would not read, which is why this one fills.
        /// </summary>
        /// <param name="strongEffect">Asks for the louder form of the AI styling. A custom theme that tones the AI
        /// look down (e.g. Tesserae.Themes.Curiosity) brings more of it back for this element; the default theme
        /// draws both forms the same today. Sets the <c>tss-ai-strong</c> class.</param>
        public T AI(bool strongEffect = false)
        {
            Tone(BadgeTone.AI);
            InnerElement.UpdateClassIf(strongEffect, "tss-ai-strong");
            return (T)this;
        }

        /// <summary>
        /// Registers a callback invoked when the remove event fires.
        /// </summary>
        public T OnRemove(Action<T> onRemove)
        {
            _removeRequested += onRemove;
            EnsureRemoveButton();
            return (T)this;
        }

        /// <summary>
        /// Shows or hides an x button at the end. The button only raises the remove callback: taking the token off the page is up
        /// to you.
        /// </summary>
        public T Removable(bool value = true)
        {
            if (value)
            {
                EnsureRemoveButton();
            }
            else if (_removeButton != null)
            {
                InnerElement.classList.remove("tss-token-removable");
                InnerElement.removeChild(_removeButton);
                _removeButton = null;
            }

            return (T)this;
        }

        protected void EnsureRemoveButton()
        {
            if (_removeButton != null)
            {
                return;
            }

            _removeButton = Button(Att("tss-token-remove", type: "button"), I(UIcons.CrossSmall));
            NameRemoveButton();
            _removeButton.addEventListener("click", ev =>
            {
                StopEvent(ev);
                _removeRequested?.Invoke((T)this);
            });

            InnerElement.appendChild(_removeButton);
            InnerElement.classList.add("tss-token-removable");
        }

        protected void SetVariantClass(string className)
        {
            if (!string.IsNullOrEmpty(_variantClass))
            {
                InnerElement.classList.remove(_variantClass);
            }

            _variantClass = className;

            if (!string.IsNullOrEmpty(_variantClass))
            {
                InnerElement.classList.add(_variantClass);
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }

    [Transpose.Name("tss.Badge")]
    public sealed class Badge : TokenBase<Badge>
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Badge(string text = null) : base("tss-badge", text)
        {
        }
    }

    [Transpose.Name("tss.Tag")]
    public sealed class Tag : TokenBase<Tag>
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Tag(string text = null) : base("tss-tag", text)
        {
        }
    }

    [Transpose.Name("tss.Chip")]
    public sealed class Chip : TokenBase<Chip>
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Chip(string text = null) : base("tss-chip", text)
        {
        }
    }
}
