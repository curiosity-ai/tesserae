using System;
using TNT;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// One setting as a line to read: its name, the value in force and where that came from, with the controls that
    /// change it out of sight until they are asked for. A page of them says what is set; a page of open forms does not.
    /// <para>
    /// A value that is not this page's own names its source with <see cref="From"/> ("From Acme"), and one that
    /// replaces an inherited value offers the way back with <see cref="Reset"/>.
    /// </para>
    /// </summary>
    /// <example>
    /// <code>
    /// SettingRow("Model", "What Sudo writes code with")
    ///    .Value("claude-sonnet")
    ///    .From("Acme")
    ///    .Editor(() =&gt; ModelPicker());
    /// </code>
    /// </example>
    [Transpose.Name("tss.SettingRow")]
    public sealed class SettingRow : ComponentBase<SettingRow, HTMLElement>
    {
        private static int _count;

        private readonly HTMLElement _title;
        private readonly HTMLElement _description;
        private readonly HTMLElement _value;
        private readonly HTMLElement _source;
        private readonly HTMLElement _actions;
        private readonly HTMLElement _editorHost;
        private readonly string      _name;

        private Func<IComponent>   _editor;
        private Button             _change;
        private Button             _reset;
        private string             _changeText;
        private Action<SettingRow> _onOpen;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        /// <param name="title">What the setting is called.</param>
        /// <param name="description">A quieter line under it, for what the name alone does not say.</param>
        public SettingRow(string title, string description = null)
        {
            _name        = title ?? string.Empty;
            _title       = Div(Att("tss-settingrow-title", text: _name));
            _description = Div(Att("tss-settingrow-description", text: description ?? string.Empty));
            _value       = Div(Att("tss-settingrow-value"));
            _source      = Div(Att("tss-settingrow-source"));
            _actions     = Div(Att("tss-settingrow-actions"));
            _editorHost  = Div(Att("tss-settingrow-editor"));

            _editorHost.id           = $"tss-settingrow-{++_count}";
            _editorHost.hidden       = true;
            _description.hidden      = string.IsNullOrEmpty(description);
            _source.hidden           = true;

            InnerElement = Div(Att("tss-settingrow"),
                Div(Att("tss-settingrow-line"),
                    Div(Att("tss-settingrow-text"), _title, _description),
                    Div(Att("tss-settingrow-state"), _value, _source),
                    _actions),
                _editorHost);
        }

        /// <summary>Whether the controls that change the setting are showing.</summary>
        public bool IsOpen => !_editorHost.hidden;

        /// <summary>Sets the value in force, in words. Replaces the one before it.</summary>
        public SettingRow Value(string value) => Value(TextBlock(value).Small().BreakSpaces());

        /// <summary>Sets the value in force as a component: a quiet <see cref="Badge"/>, a <see cref="Toggle"/>.</summary>
        public SettingRow Value(IComponent value)
        {
            ClearChildren(_value);
            if (value is object) _value.appendChild(value.Render());
            return this;
        }

        /// <summary>
        /// Says the value comes from somewhere else - the organization, a default - and is only in force here. Null for
        /// one that is set here.
        /// </summary>
        public SettingRow From(string source)
        {
            _source.hidden      = string.IsNullOrEmpty(source);
            _source.textContent = string.IsNullOrEmpty(source) ? string.Empty : "From {0}".t().Replace("{0}", source);
            return this;
        }

        /// <summary>
        /// The controls that change the setting, built each time they are opened and shown under the row, so nothing
        /// above it moves.
        /// </summary>
        /// <param name="editor">Builds them.</param>
        /// <param name="text">The button that opens them: "Change" unless said otherwise.</param>
        public SettingRow Editor(Func<IComponent> editor, string text = null)
        {
            _editor     = editor;
            _changeText = text ?? "Change".t();

            if (_change is null)
            {
                _change = Button().Compact().Class("tss-settingrow-change").OnClick(() => { if (IsOpen) Close(); else Open(); });
                _actions.appendChild(_change.Render());
                _change.Render().setAttribute("aria-controls", _editorHost.id);
            }

            UpdateChange();
            return this;
        }

        /// <summary>
        /// Offers to go back to the inherited value, for a setting that replaces one. A null <paramref name="onReset"/>
        /// takes the offer away.
        /// </summary>
        /// <param name="text">The button, naming where the value goes back to: "Use Acme's".</param>
        /// <param name="onReset">Puts the inherited value back.</param>
        public SettingRow Reset(string text, Action onReset)
        {
            if (_reset is object)
            {
                _reset.Render().remove();
                _reset = null;
            }

            if (onReset is null) return this;

            _reset = Button(text).Compact().NoBorder().NoBackground().Class("tss-settingrow-reset").OnClick(() => onReset());
            _actions.insertBefore(_reset.Render(), _actions.firstChild);
            return this;
        }

        /// <summary>Adds something of its own to the end of the row: a menu, a link to another page.</summary>
        public SettingRow Action(IComponent action)
        {
            if (action is object) _actions.appendChild(action.Render());
            return this;
        }

        /// <summary>Registers a callback for when the controls open.</summary>
        public SettingRow OnOpen(Action<SettingRow> onOpen)
        {
            _onOpen += onOpen;
            return this;
        }

        /// <summary>Shows the controls and puts the focus in the first one.</summary>
        public SettingRow Open()
        {
            if (_editor is null || IsOpen) return this;

            _editorHost.appendChild(_editor().Render());
            _editorHost.hidden = false;
            UpdateChange();

            (_editorHost.querySelector("input:not([type=hidden]):not([disabled]), textarea:not([disabled]), select:not([disabled]), button:not([disabled]), [tabindex='0']") as HTMLElement)?.focus();

            _onOpen?.Invoke(this);
            return this;
        }

        /// <summary>Puts the controls away: a save that went through calls it, after setting the new <see cref="Value(string)"/>.</summary>
        public SettingRow Close()
        {
            if (!IsOpen) return this;

            var hadFocus = _editorHost.contains(document.activeElement);

            ClearChildren(_editorHost);
            _editorHost.hidden = true;
            UpdateChange();

            if (hadFocus) _change?.Render().focus();
            return this;
        }

        private void UpdateChange()
        {
            if (_change is null) return;

            _change.SetText(IsOpen ? "Close".t() : _changeText);
            _change.Render().setAttribute("aria-expanded", IsOpen ? "true" : "false");
            _change.Render().setAttribute("aria-label", (IsOpen ? "Close".t() : _changeText) + ": " + _name);
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
