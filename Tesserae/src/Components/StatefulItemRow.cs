using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The tone a <see cref="StatefulItemRow"/> is washed in - the same set a <see cref="Banner"/> has, so a row and
    /// the notice explaining it can be told to mean the same thing.
    /// </summary>
    [Transpose.Name("tss.RowTone")]
    public enum RowTone
    {
        /// <summary>No wash: an ordinary row.</summary>
        None,

        /// <summary>The accent tone: the row is selected, or has changed.</summary>
        Primary,

        /// <summary>Something that was added, or went right.</summary>
        Success,

        /// <summary>Something that needs care but hasn't failed.</summary>
        Warning,

        /// <summary>Something that is being taken away, or failed.</summary>
        Danger,

        /// <summary>The row is still worth showing but cannot be acted on.</summary>
        Muted
    }

    /// <summary>
    /// One row of a list: a leading visual (an <see cref="Avatar"/>, an <see cref="Icon"/>, anything),
    /// a title with a quieter line under it, and whatever the row is acted on with at the far end.
    /// <para>
    /// Where <see cref="ListItemText"/> is only the two lines of text, a <see cref="StatefulItemRow"/> is the whole
    /// row: it fills its container's width, keeps the trailing content pinned right, ellipsizes the text
    /// rather than pushing the controls off the edge, and can be washed in a <see cref="RowTone"/> to say
    /// what is happening to it - a person being added to a list reads green before anything is saved.
    /// </para>
    /// </summary>
    /// <example>
    /// <code>
    /// StatefulItemRow(Avatar(initials: "DK"))
    ///    .SetTitle("Dana Kaur")
    ///    .SetSubtitle("dana.kaur@curiosity.ai")
    ///    .Tone(RowTone.Success)
    ///    .Trailing(Badge("Added").Pill().Outline().Success(), Button("Undo").Link());
    /// </code>
    /// </example>
    [Transpose.Name("tss.StatefulItemRow")]
    public sealed class StatefulItemRow : ComponentBase<StatefulItemRow, HTMLElement>
    {
        private readonly HTMLElement _leadingContainer;
        private readonly HTMLElement _title;
        private readonly HTMLElement _subtitle;
        private readonly HTMLElement _content;
        private readonly HTMLElement _trailingContainer;
        private readonly HTMLElement _end;

        private RowTone _tone = RowTone.None;
        private bool    _isPressable;
        private RowTone _toneBeforeSelected = RowTone.None;
        private bool    _isSelected;
        private Func<ContextMenu.Item[]> _menu;
        private HTMLElement _menuButton;
        private HTMLElement _dot;

        /// <summary>
        /// Initializes a new instance of this class, with the given leading visual - which may be left out
        /// for a row that starts at its text.
        /// </summary>
        public StatefulItemRow(IComponent leading = null)
        {
            _leadingContainer  = Div(Att("tss-statefulitemrow-leading"));
            _title             = Div(Att("tss-statefulitemrow-title"));
            _subtitle          = Div(Att("tss-statefulitemrow-subtitle"));
            _content           = Div(Att("tss-statefulitemrow-content"), _title, _subtitle);
            _trailingContainer = Div(Att("tss-statefulitemrow-trailing"));

            _end               = Div(Att("tss-statefulitemrow-end"), _trailingContainer);

            // The text and the trailing controls share a box of their own, so that controls that no longer fit beside the text
            // go under it and not under the leading visual.
            InnerElement = Div(Att("tss-statefulitemrow"), _leadingContainer, Div(Att("tss-statefulitemrow-main"), _content, _end));

            SetLeading(leading);
            SetTitle((string)null);
            SetSubtitle((string)null);
            UpdateEnd();

            AttachClick();
            AttachContextMenu();

            InnerElement.addEventListener("keydown", e =>
            {
                var keyboardEvent = e.As<KeyboardEvent>();

                // A key pressed on something inside the row is that control's own.
                if (!_isPressable || keyboardEvent.target != InnerElement) return;

                if (keyboardEvent.key != "Enter" && keyboardEvent.key != " ") return;

                StopEvent(keyboardEvent);
                InnerElement.click();
            });
        }

        /// <summary>
        /// Sets the leading visual. Passing null takes it out and the row starts at its text.
        /// </summary>
        public StatefulItemRow SetLeading(IComponent leading)
        {
            ClearChildren(_leadingContainer);

            if (leading != null) _leadingContainer.appendChild(leading.Render());

            _leadingContainer.style.display = leading is null ? "none" : "";

            return this;
        }

        /// <summary>Sets the title. Null or empty leaves the line out.</summary>
        public StatefulItemRow SetTitle(string title)
        {
            var isEmpty = string.IsNullOrEmpty(title);

            ClearChildren(_title);

            if (!isEmpty) _title.appendChild(Span(Att("tss-statefulitemrow-title-text", text: title)));

            _title.style.display = isEmpty ? "none" : "";

            return this;
        }

        /// <summary>Sets the title to whatever the host built - a name with a quieter suffix, a highlighted match.</summary>
        public StatefulItemRow SetTitle(IComponent title)
        {
            ClearChildren(_title);

            if (title != null) _title.appendChild(title.Render());

            _title.style.display = title is null ? "none" : "";

            return this;
        }

        /// <summary>Sets the quieter second line. Null or empty leaves the line out and the row draws as one line.</summary>
        public StatefulItemRow SetSubtitle(string subtitle)
        {
            var isEmpty = string.IsNullOrEmpty(subtitle);

            ClearChildren(_subtitle);

            if (!isEmpty) _subtitle.appendChild(Span(Att("tss-statefulitemrow-subtitle-text", text: subtitle)));

            _subtitle.style.display = isEmpty ? "none" : "";

            return this;
        }

        /// <summary>Sets the quieter second line to whatever the host built.</summary>
        public StatefulItemRow SetSubtitle(IComponent subtitle)
        {
            ClearChildren(_subtitle);

            if (subtitle != null) _subtitle.appendChild(subtitle.Render());

            _subtitle.style.display = subtitle is null ? "none" : "";

            return this;
        }

        /// <summary>
        /// Sets what the row is acted on with - a badge, a menu, a remove button - replacing whatever was
        /// there. It sits at the far end and keeps its size while the text ellipsizes.
        /// </summary>
        public StatefulItemRow Trailing(params IComponent[] trailing)
        {
            ClearChildren(_trailingContainer);

            return AddTrailing(trailing);
        }

        /// <summary>Appends to the trailing content, keeping what is already there.</summary>
        public StatefulItemRow AddTrailing(params IComponent[] trailing)
        {
            if (trailing != null)
            {
                foreach (var component in trailing)
                {
                    if (component != null) _trailingContainer.appendChild(component.Render());
                }
            }

            UpdateEnd();
            UpdateRole();

            return this;
        }

        /// <summary>Gets the tone the row is washed in.</summary>
        public RowTone CurrentTone => _tone;

        /// <summary>Washes the row in the given tone.</summary>
        public StatefulItemRow Tone(RowTone tone)
        {
            _tone = tone;

            InnerElement.classList.remove("tss-statefulitemrow-primary", "tss-statefulitemrow-success", "tss-statefulitemrow-warning", "tss-statefulitemrow-danger", "tss-statefulitemrow-muted");

            switch (tone)
            {
                case RowTone.Primary: InnerElement.classList.add("tss-statefulitemrow-primary"); break;
                case RowTone.Success: InnerElement.classList.add("tss-statefulitemrow-success"); break;
                case RowTone.Warning: InnerElement.classList.add("tss-statefulitemrow-warning"); break;
                case RowTone.Danger: InnerElement.classList.add("tss-statefulitemrow-danger"); break;
                case RowTone.Muted: InnerElement.classList.add("tss-statefulitemrow-muted"); break;
            }

            return this;
        }

        /// <summary>Draws the row with no wash.</summary>
        public StatefulItemRow Neutral() => Tone(RowTone.None);

        /// <summary>Draws the row in the theme's primary color - selected, or changed.</summary>
        public StatefulItemRow Primary() => Tone(RowTone.Primary);

        /// <summary>Draws the row as something that was added.</summary>
        public StatefulItemRow Success() => Tone(RowTone.Success);

        /// <summary>Draws the row as something that needs care.</summary>
        public StatefulItemRow Warning() => Tone(RowTone.Warning);

        /// <summary>Draws the row as something being taken away.</summary>
        public StatefulItemRow Danger() => Tone(RowTone.Danger);

        /// <summary>Draws the row faded - still worth showing, but not something that can be acted on.</summary>
        public StatefulItemRow Muted() => Tone(RowTone.Muted);

        /// <summary>
        /// Strikes the title through, for a row naming something that is on its way out. The subtitle is
        /// left alone: it is what identifies the row while it is being removed.
        /// </summary>
        public StatefulItemRow Struck(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-statefulitemrow-struck");
            return this;
        }

        /// <summary>Draws the row tighter, for a dense list.</summary>
        public StatefulItemRow Compact(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-statefulitemrow-compact");
            return this;
        }

        /// <summary>
        /// Gives the row a hover wash and a pointer cursor, for a row that is itself clickable, and makes it a button to
        /// the keyboard and to a screen reader: it takes the focus, and Enter or Space clicks it. Wire the click with
        /// <c>OnClick</c>.
        /// </summary>
        public StatefulItemRow Interactive(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-statefulitemrow-interactive");

            _isPressable = value;

            if (value)
            {
                InnerElement.tabIndex = 0;
            }
            else
            {
                InnerElement.removeAttribute("role");
                InnerElement.removeAttribute("aria-labelledby");
                InnerElement.removeAttribute("tabindex");
            }

            UpdateRole();

            return this;
        }

        /// <summary>
        /// Says whether the row was read: an unread one has a dot before it and a bold title, a read one keeps the dot's
        /// place and a plain title, so a list lines up either way. A row this was never called on has neither.
        /// </summary>
        public StatefulItemRow Unread(bool value = true)
        {
            if (_dot is null)
            {
                // An element rather than a ::before: a theme may already draw its own mark for a toned row with that.
                _dot = Div(Att("tss-statefulitemrow-dot"));
                InnerElement.insertBefore(_dot, _leadingContainer);
            }

            InnerElement.classList.add("tss-statefulitemrow-tracked");
            InnerElement.UpdateClassIf(value, "tss-statefulitemrow-unread");
            return this;
        }

        /// <summary>Marks the row as the one that is open, in the primary tone and to a screen reader. False gives back the tone it had.</summary>
        public StatefulItemRow Selected(bool value = true)
        {
            if (value && !_isSelected) _toneBeforeSelected = _tone;
            if (value || _isSelected) Tone(value ? RowTone.Primary : _toneBeforeSelected);

            _isSelected = value;

            if (value) InnerElement.setAttribute("aria-current", "true");
            else InnerElement.removeAttribute("aria-current");

            return this;
        }

        /// <summary>
        /// A menu for the row, behind a "…" button that takes the trailing content's place while the row is hovered or
        /// focused, so the row says one thing at its end and never gets wider for the button. Always there on a touch
        /// screen, beside the trailing content. <paramref name="items"/> is asked each time the menu opens; null removes it.
        /// </summary>
        public StatefulItemRow Menu(Func<ContextMenu.Item[]> items)
        {
            _menu = items;
            InnerElement.UpdateClassIf(items is object, "tss-statefulitemrow-hasmenu");

            if (items is null)
            {
                _menuButton?.remove();
                _menuButton = null;
                UpdateEnd();
                UpdateRole();
                return this;
            }

            if (_menuButton is object) return this;

            _menuButton = UI.Button(Att("tss-statefulitemrow-menu", type: "button", ariaLabel: "More"), I(UIcons.MenuDots));
            _menuButton.setAttribute("aria-haspopup", "menu");

            _menuButton.addEventListener("click", ev =>
            {
                StopEvent(ev);

                var entries = _menu?.Invoke();
                if (entries is null || entries.Length == 0) return;

                ContextMenu().Items(entries).ShowFor(_menuButton);
            });

            _end.appendChild(_menuButton);
            UpdateEnd();
            UpdateRole();

            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the row is clicked, or when Enter or Space is pressed while it has focus.
        /// The row becomes a tab stop and shows that it can be clicked, as <see cref="Interactive"/> does.
        /// </summary>
        public override StatefulItemRow OnClick(ComponentEventHandler<StatefulItemRow, MouseEvent> onClick, bool clearPrevious = true)
        {
            base.OnClick(onClick, clearPrevious);

            return Interactive();
        }

        private void UpdateEnd()
        {
            var isEmpty = _trailingContainer.childElementCount == 0;

            _trailingContainer.style.display = isEmpty ? "none" : "";
            _end.style.display               = isEmpty && _menuButton is null ? "none" : "";
        }

        // A button may hold no controls, so a row with some at its end is a group named after its title.
        private void UpdateRole()
        {
            if (!_isPressable) return;

            if (_trailingContainer.childElementCount == 0 && _menuButton is null)
            {
                InnerElement.setAttribute("role", "button");
                InnerElement.removeAttribute("aria-labelledby");
                return;
            }

            if (string.IsNullOrEmpty(_title.id)) _title.id = "tss-statefulitemrow-title-" + (++_nextTitleId);

            InnerElement.setAttribute("role", "group");
            InnerElement.setAttribute("aria-labelledby", _title.id);
        }

        private static int _nextTitleId;

        /// <summary>Runs the given action when the row is clicked.</summary>
        public StatefulItemRow OnClick(System.Action action) => OnClick((_, __) => action());

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
