using System;
using System.Collections.Generic;
using System.Linq;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A form built from a JSON Schema: the questions an agent asks, the arguments of a tool, the settings of a plugin -
    /// anything whose fields are only known at run time. It reads an <c>object</c> whose properties are text, numbers,
    /// booleans, one choice or several, checks the answers against the schema's own rules and hands them back as JSON. For
    /// a C# type known at compile time use <see cref="PropertyGrid{T}"/>.
    /// </summary>
    /// <remarks>
    /// Read: <c>string</c> (<c>format</c> email, uri, date, date-time; <c>minLength</c>, <c>maxLength</c>, <c>pattern</c>), <c>number</c> and
    /// <c>integer</c> (<c>minimum</c>, <c>maximum</c>), <c>boolean</c>, choices (<c>enum</c>, or <c>oneOf</c> of <c>const</c> and <c>title</c>), an <c>array</c> of
    /// choices (<c>minItems</c>, <c>maxItems</c>), and <c>title</c>, <c>description</c>, <c>default</c>, <c>required</c>. A property it cannot draw - a
    /// nested object, say - is named with a note, and when that one is required the form cannot be sent.
    /// </remarks>
    [Transpose.Name("tss.SchemaForm")]
    public sealed class SchemaForm : ComponentBase<SchemaForm, HTMLElement>
    {
        private const int  RADIO_CHOICES = 5;
        private const int  LONG_TEXT     = 200;

        private static int _nextId;

        private readonly HTMLElement _fieldsHost;
        private readonly HTMLElement _message;
        private readonly HTMLElement _footer;
        private readonly Button      _submit;
        private readonly List<Field> _fields = new List<Field>();

        private Action<string> _onSubmit;
        private Action         _onChange;
        private bool           _isEnabled = true;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        /// <param name="schema">The JSON Schema, as text.</param>
        public SchemaForm(string schema = null)
        {
            _fieldsHost = Div(Att("tss-schemaform-fields"));
            _message    = Div(Att("tss-schemaform-message", role: "alert"));
            _submit     = Button("Submit".t()).Primary().NoMargin().OnClick(() => Submit());
            _footer     = Div(Att("tss-schemaform-footer"), _submit.Render());

            InnerElement = Div(Att("tss-schemaform", role: "form"), _message, _fieldsHost, _footer);

            if (schema is object) Schema(schema);
        }

        /// <summary>What is wrong with the schema itself, or null when it was read.</summary>
        public string SchemaError { get; private set; }

        /// <summary>
        /// Reads the schema and builds its fields, with their defaults filled in. Text that is no such schema shows the reason
        /// instead (<see cref="SchemaError"/>); it never throws.
        /// </summary>
        public SchemaForm Schema(string schema)
        {
            ClearChildren(_fieldsHost);
            _fields.Clear();
            InnerElement.removeAttribute("aria-label");

            var root       = Json.Parse(schema);
            var properties = Json.Get(root, "properties");

            SchemaError = Json.IsObject(root) && Json.IsObject(properties) && (Json.Text(root, "type") ?? "object") == "object" ? null : "This form could not be read".t();

            _message.textContent   = SchemaError ?? "";
            _footer.style.display  = SchemaError is null ? "" : "none";

            if (SchemaError is object) return this;

            var title = Json.Text(root, "title");
            if (title is object) InnerElement.setAttribute("aria-label", TextDirectionMarks.Reveal(title));

            var required = new HashSet<string>(Json.Items(Json.Get(root, "required")).Where(Json.IsText).Select(r => (string)r));

            foreach (var key in Json.Keys(properties))
            {
                var field = Field.Read(key, Json.Get(properties, key), required.Contains(key));
                field.Build("tss-schemaform-" + (++_nextId), () => Changed(field));
                _fields.Add(field);
                _fieldsHost.appendChild(field.Element);
            }

            Enable();
            return this;
        }

        /// <summary>Calls <paramref name="onSubmit"/> with the answers as a JSON object once they all pass. An empty optional field is left out.</summary>
        public SchemaForm OnSubmit(Action<string> onSubmit)
        {
            _onSubmit = onSubmit;
            return this;
        }

        /// <summary>Calls <paramref name="onChange"/> whenever an answer changes.</summary>
        public SchemaForm OnChange(Action onChange)
        {
            _onChange = onChange;
            return this;
        }

        /// <summary>Names the submit button after what it does: "Send answers", "Run tool".</summary>
        public SchemaForm SubmitText(string text)
        {
            _submit.SetText(text);
            return this;
        }

        /// <summary>Puts more buttons after the submit button, such as "Decline".</summary>
        public SchemaForm Commands(params IComponent[] commands)
        {
            foreach (var command in commands) _footer.appendChild(command.Render());
            return this;
        }

        /// <summary>Leaves the form's own buttons out, for a dialog that has its own: call <see cref="Submit"/> from there.</summary>
        public SchemaForm HideFooter(bool value = true)
        {
            _footer.UpdateClassIf(value, "tss-schemaform-hidden");
            return this;
        }

        /// <summary>Disables or enables every field and the submit button.</summary>
        public SchemaForm Disabled(bool value = true)
        {
            _isEnabled = !value;
            Enable();
            return this;
        }

        /// <summary>Whether every answer passes as it is. Shows nothing; <see cref="Validate"/> does.</summary>
        public bool IsValid => SchemaError is null && _fields.All(f => f.Check() is null);

        /// <summary>Checks every answer and writes under each field what is wrong with it. True when nothing is.</summary>
        public bool Validate()
        {
            if (SchemaError is object) return false;

            foreach (var field in _fields) field.ShowError(field.Check());

            return _fields.All(f => !f.HasError);
        }

        /// <summary>The answers as a JSON object, whether or not they pass. An empty optional field is left out.</summary>
        public string ToJson() => "{" + string.Join(",", _fields.Select(f => new { f.Key, Value = f.ToJson() }).Where(f => f.Value is object).Select(f => Json.Write(f.Key) + ":" + f.Value)) + "}";

        /// <summary>
        /// Checks the answers and hands them to <see cref="OnSubmit"/>, or takes the reader to the first that does not pass. Returns
        /// whether they passed.
        /// </summary>
        public bool Submit()
        {
            if (!_isEnabled) return false;

            if (!Validate())
            {
                _fields.FirstOrDefault(f => f.HasError)?.Focus();
                return false;
            }

            _onSubmit?.Invoke(ToJson());
            return true;
        }

        // A field is only judged once it was submitted: nobody is told off for a word they are still typing. From then on the
        // message goes as soon as the answer passes.
        private void Changed(Field field)
        {
            if (field.HasError) field.ShowError(field.Check());
            _onChange?.Invoke();
        }

        private void Enable()
        {
            foreach (var field in _fields) field.Enable(_isEnabled);
            _submit.IsEnabled = _isEnabled && !_fields.Any(f => f.IsRequired && f is UnreadableField);
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;

        // ── the fields ───────────────────────────────────────────────────

        private sealed class Option
        {
            public string Value;
            public string Label;
            public string Detail;
        }

        private abstract class Field
        {
            private HTMLElement _error;

            public string Key;
            public string Label;
            public string Detail;
            public bool   IsRequired;
            public bool   HasError { get; private set; }

            public HTMLElement Element { get; private set; }

            /// <summary>The control, telling <paramref name="changed"/> when its answer changes.</summary>
            protected abstract IComponent BuildControl(Action changed);

            /// <summary>What is wrong with the answer, or null.</summary>
            public abstract string Check();

            /// <summary>The answer as JSON, or null to leave the key out.</summary>
            public abstract string ToJson();

            public abstract void Enable(bool enabled);

            /// <summary>Whether the control is several inputs, named together, or one the label belongs to.</summary>
            protected virtual bool IsGroup => false;

            /// <summary>Whether the control writes the label itself, as a check box does.</summary>
            protected virtual bool LabelsItself => false;

            public static Field Read(string key, object property, bool required)
            {
                var type  = Json.Text(property, "type");
                var field = Create(property, type);

                field.Key        = key;
                field.Label      = TextDirectionMarks.Reveal(Json.Text(property, "title") ?? key);
                field.Detail     = TextDirectionMarks.Reveal(Json.Text(property, "description"));
                field.IsRequired = required;
                return field;
            }

            private static Field Create(object property, string type)
            {
                switch (type)
                {
                    case "string":
                    {
                        var options = OptionsOf(property, "oneOf");
                        return options is null
                            ? (Field)new TextField(property)
                            : options.Length == 0 ? new UnreadableField("Its choices could not be read".t()) : (Field)new ChoiceField(options, Json.Text(property, "default"));
                    }
                    case "number":
                    case "integer": return new NumberField(property, type == "integer");
                    case "boolean": return new BooleanField(Json.IsTrue(Json.Get(property, "default")));
                    case "array":
                    {
                        var options = OptionsOf(Json.Get(property, "items"), "anyOf") ?? OptionsOf(Json.Get(property, "items"), "oneOf");
                        return options is null || options.Length == 0 ? new UnreadableField("Its choices could not be read".t()) : (Field)new ChoicesField(property, options);
                    }
                    default: return new UnreadableField("This kind of answer cannot be given here".t());
                }
            }

            // Null when the property is not a choice at all, empty when it is one that cannot be read
            private static Option[] OptionsOf(object property, string titled)
            {
                if (!Json.IsObject(property)) return null;

                var entries = Json.Items(Json.Get(property, titled));
                if (entries.Length == 0 && titled == "anyOf" && Json.Get(property, "enum") is null) return null;

                if (entries.Length > 0)
                {
                    if (entries.Any(e => Json.Text(e, "const") is null)) return new Option[0];
                    return entries.Select(e => new Option { Value = Json.Text(e, "const"), Label = TextDirectionMarks.Reveal(Json.Text(e, "title") ?? Json.Text(e, "const")), Detail = TextDirectionMarks.Reveal(Json.Text(e, "description")) }).ToArray();
                }

                var values = Json.Items(Json.Get(property, "enum"));
                if (values.Length == 0) return null;
                if (!values.All(Json.IsText)) return new Option[0];

                var names = Json.Items(Json.Get(property, "enumNames"));
                return values.Select((v, i) => new Option { Value = (string)v, Label = TextDirectionMarks.Reveal(names.Length == values.Length && Json.IsText(names[i]) ? (string)names[i] : (string)v) }).ToArray();
            }

            public void Build(string id, Action changed)
            {
                var control = BuildControl(changed).Render();
                var detail  = Div(Att("tss-schemaform-detail", text: Detail ?? ""));
                _error      = Div(Att("tss-schemaform-error"));
                detail.id   = id + "-detail";
                _error.id   = id + "-error";

                Element = Div(Att("tss-schemaform-field"));

                if (!LabelsItself)
                {
                    var label = IsGroup ? (HTMLElement)Div(Att("tss-schemaform-label", text: Label)) : UI.Label(Att("tss-schemaform-label", text: Label));
                    label.id = id + "-label";
                    if (IsRequired) label.classList.add("tss-schemaform-required");
                    Element.appendChild(label);

                    if (IsGroup)
                    {
                        control.setAttribute("role", "group");
                        control.setAttribute("aria-labelledby", label.id);
                    }
                    else if (FirstInput(control) is HTMLElement input)
                    {
                        input.id = id;
                        label.setAttribute("for", id);
                    }
                }

                if (!string.IsNullOrEmpty(Detail)) Element.appendChild(detail);
                Element.appendChild(control);
                Element.appendChild(_error);

                foreach (var input in Inputs(control))
                {
                    input.setAttribute("aria-describedby", string.IsNullOrEmpty(Detail) ? _error.id : detail.id + " " + _error.id);
                    if (IsRequired && !IsGroup && !LabelsItself) input.setAttribute("aria-required", "true");
                }
            }

            public void ShowError(string error)
            {
                HasError           = error is object;
                _error.textContent = error ?? "";
                Element.UpdateClassIf(HasError, "tss-schemaform-invalid");

                foreach (var input in Inputs(Element))
                {
                    if (HasError) input.setAttribute("aria-invalid", "true");
                    else input.removeAttribute("aria-invalid");
                }
            }

            public void Focus() => FirstInput(Element)?.focus();

            private const string CONTROLS = "input, textarea, select, [tabindex], button";

            private static HTMLElement FirstInput(HTMLElement within) => within.matches(CONTROLS) ? within : within.querySelector(CONTROLS).As<HTMLElement>();

            private static IEnumerable<HTMLElement> Inputs(HTMLElement within)
            {
                if (within.matches(CONTROLS)) yield return within;
                foreach (var input in within.querySelectorAll(CONTROLS)) yield return input.As<HTMLElement>();
            }
        }

        private sealed class TextField : Field
        {
            private readonly string _format;
            private readonly int?   _shortest;
            private readonly int?   _longest;
            private readonly string _pattern;
            private readonly string _default;
            private          TextBox  _line;
            private          TextArea _lines;

            public TextField(object property)
            {
                _format   = Json.Text(property, "format");
                _shortest = Json.Whole(property, "minLength");
                _longest  = Json.Whole(property, "maxLength");
                _pattern  = Json.Text(property, "pattern");
                _default  = Json.Text(property, "default") ?? "";
            }

            private bool IsDate => _format == "date" || _format == "date-time";

            private string Text => (_line is object ? _line.Text : _lines.Text) ?? "";

            protected override IComponent BuildControl(Action changed)
            {
                if (_longest > LONG_TEXT && _format is null)
                {
                    _lines = TextArea(_default).WS();
                    _lines.OnInput((_, __) => changed());
                    return _lines;
                }

                _line = TextBox().WS();

                var input = _line.Render().querySelector("input").As<HTMLInputElement>();
                input.type  = _format == "date" ? "date" : _format == "date-time" ? "datetime-local" : _format == "email" ? "email" : _format == "uri" ? "url" : "text";
                _line.Text  = _format == "date-time" ? LocalTime(_default) : _default;
                _line.OnInput((_, __) => changed());
                return _line;
            }

            // The control holds wall time, the answer is an instant
            private static string LocalTime(string iso) => Transpose.Script.Write<string>("(function (t) { var d = new Date(t); if (!t || isNaN(d)) return ''; return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16); })({0})", iso);

            private static string Instant(string local) => Transpose.Script.Write<string>("(function (t) { var d = new Date(t); return isNaN(d) ? '' : d.toISOString(); })({0})", local);

            private string Answer => _format == "date-time" ? Instant(Text) : _format is null ? Text : Text.Trim();

            public override string Check()
            {
                if (Text.Trim().Length == 0)
                {
                    // A half-typed date reads as empty: the browser keeps what was typed to itself
                    if (IsDate && Transpose.Script.Write<bool>("!!({0}.querySelector('input').validity.badInput)", _line.Render())) return "Enter a full date".t();
                    return IsRequired ? "Enter an answer".t() : null;
                }

                var answer = Answer;

                if (_format == "email" && !Transpose.Script.Write<bool>("/^[^\\s@]+@[^\\s@]+$/.test({0})", answer)) return "Enter an email address".t();
                if (_format == "uri" && !Transpose.Script.Write<bool>("(function (t) { try { new URL(t); return !/\\s/.test(t); } catch (e) { return false; } })({0})", answer)) return "Enter a full address, such as https://example.com".t();
                if (IsDate && answer.Length == 0) return "Enter a full date".t();

                // Counted as a person counts them: an emoji is one character
                var length = Transpose.Script.Write<int>("Array.from({0}).length", answer);
                if (length < _shortest) return string.Format("At least {0} characters".t(), _shortest);
                if (length > _longest)  return string.Format("At most {0} characters".t(), _longest);

                // A pattern the browser cannot read is not the reader's mistake
                if (_pattern is object && !Transpose.Script.Write<bool>("(function (p, t) { try { return new RegExp(p, 'u').test(t); } catch (e) { return true; } })({0}, {1})", _pattern, answer)) return "This is not in the expected format".t();

                return null;
            }

            public override string ToJson() => Text.Trim().Length == 0 ? null : Json.Write(Answer);

            public override void Enable(bool enabled)
            {
                if (_line is object) _line.IsEnabled = enabled;
                else _lines.IsEnabled = enabled;
            }
        }

        private sealed class NumberField : Field
        {
            private readonly bool    _whole;
            private readonly double? _least;
            private readonly double? _most;
            private readonly double? _default;
            private          TextBox _box;

            public NumberField(object property, bool whole)
            {
                _whole   = whole;
                _least   = Json.Number(property, "minimum");
                _most    = Json.Number(property, "maximum");
                _default = Json.Number(property, "default");
            }

            protected override IComponent BuildControl(Action changed)
            {
                // Not a number input: that one hides what it cannot read, and changes under the wheel
                _box = TextBox(_default.HasValue ? Json.Write(_default.Value) : "").W(200);
                ((HTMLElement)_box.Render().querySelector("input")).setAttribute("inputmode", _whole && !(_least < 0) ? "numeric" : "text");
                _box.OnInput((_, __) => changed());
                return _box;
            }

            private double Value
            {
                get
                {
                    var text = (_box.Text ?? "").Trim();
                    return Transpose.Script.Write<double>("(/^[+-]?(\\d+\\.?\\d*|\\.\\d+)([eE][+-]?\\d+)?$/.test({0}) && isFinite({0}) ? Number({0}) : NaN)", text);
                }
            }

            private bool IsEmpty => (_box.Text ?? "").Trim().Length == 0;

            public override string Check()
            {
                var ask = _whole ? "Enter a whole number".t() : "Enter a number".t();

                if (IsEmpty) return IsRequired ? ask : null;

                var value = Value;
                if (double.IsNaN(value) || (_whole && !Transpose.Script.Write<bool>("Number.isSafeInteger({0})", value))) return ask;
                if (value < _least) return string.Format("Enter {0} or more".t(), Json.Write(_least.Value));
                if (value > _most)  return string.Format("Enter {0} or less".t(), Json.Write(_most.Value));

                return null;
            }

            public override string ToJson() => IsEmpty || double.IsNaN(Value) ? null : Json.Write(Value);

            public override void Enable(bool enabled) => _box.IsEnabled = enabled;
        }

        private sealed class BooleanField : Field
        {
            private readonly bool     _default;
            private          CheckBox _box;

            public BooleanField(bool value) { _default = value; }

            protected override bool LabelsItself => true;

            protected override IComponent BuildControl(Action changed)
            {
                _box = CheckBox(Label).Checked(_default);
                _box.OnChange((_, __) => changed());
                return _box;
            }

            // Unticked is an answer too
            public override string Check() => null;

            public override string ToJson() => _box.IsChecked ? "true" : "false";

            public override void Enable(bool enabled) => _box.IsEnabled = enabled;
        }

        private sealed class ChoiceField : Field
        {
            private readonly Option[] _options;
            private readonly string   _default;
            private readonly List<CheckBoxOrRadio> _radios = new List<CheckBoxOrRadio>();
            private          Dropdown        _dropdown;
            private          Dropdown.Item[] _items;

            public ChoiceField(Option[] options, string value)
            {
                _options = options;
                _default = value;
            }

            protected override bool IsGroup => _options.Length <= RADIO_CHOICES;

            protected override IComponent BuildControl(Action changed)
            {
                if (IsGroup)
                {
                    var name = "tss-schemaform-choice-" + (++_nextId);
                    return Raw(CheckBoxOrRadio.List("radio", name, _options, new[] { _default }, _radios, changed));
                }

                _items = _options.Select(o =>
                {
                    var item = DropdownItem(o.Label);
                    return o.Value == _default ? item.Selected() : item;
                }).ToArray();

                _dropdown = Dropdown().WS().Placeholder("Choose one".t()).Items(_items);
                _dropdown.OnChange((_, __) => changed());
                return _dropdown;
            }

            private string Chosen
            {
                get
                {
                    if (_dropdown is null) return _radios.FirstOrDefault(r => r.IsChecked)?.Value;

                    var selected = _dropdown.SelectedItems.FirstOrDefault();
                    var index    = selected is null ? -1 : Array.IndexOf(_items, selected);
                    return index < 0 ? null : _options[index].Value;
                }
            }

            public override string Check() => IsRequired && Chosen is null ? "Choose one".t() : null;

            public override string ToJson() => Chosen is null ? null : Json.Write(Chosen);

            public override void Enable(bool enabled)
            {
                if (_dropdown is object) _dropdown.IsEnabled = enabled;
                foreach (var radio in _radios) radio.Enable(enabled);
            }
        }

        private sealed class ChoicesField : Field
        {
            private readonly Option[] _options;
            private readonly int?     _fewest;
            private readonly int?     _most;
            private readonly string[] _default;
            private readonly List<CheckBoxOrRadio> _boxes = new List<CheckBoxOrRadio>();

            public ChoicesField(object property, Option[] options)
            {
                _options = options;
                _fewest  = Json.Whole(property, "minItems");
                _most    = Json.Whole(property, "maxItems");
                _default = Json.Items(Json.Get(property, "default")).Where(Json.IsText).Select(v => (string)v).ToArray();
            }

            protected override bool IsGroup => true;

            protected override IComponent BuildControl(Action changed) => Raw(CheckBoxOrRadio.List("checkbox", null, _options, _default, _boxes, changed));

            public override string Check()
            {
                var count = _boxes.Count(b => b.IsChecked);
                if (count == 0 && !IsRequired) return null;

                var fewest = Math.Max(IsRequired ? 1 : 0, _fewest ?? 0);
                if (count < fewest) return string.Format("Choose at least {0}".t(), fewest);
                if (count > _most)  return string.Format("Choose at most {0}".t(), _most);

                return null;
            }

            public override string ToJson() => _boxes.Any(b => b.IsChecked) || IsRequired ? "[" + string.Join(",", _boxes.Where(b => b.IsChecked).Select(b => Json.Write(b.Value))) + "]" : null;

            public override void Enable(bool enabled)
            {
                foreach (var box in _boxes) box.Enable(enabled);
            }
        }

        // An option with a line under it saying what it means, on the toolkit's own check box and radio button
        private sealed class CheckBoxOrRadio
        {
            private CheckBox           _box;
            private ChoiceGroup.Choice _radio;

            public string Value;

            public bool IsChecked => _box is object ? _box.IsChecked : _radio.IsSelected;

            public void Enable(bool enabled)
            {
                if (_box is object) _box.IsEnabled = enabled;
                else _radio.IsEnabled = enabled;
            }

            public static HTMLElement List(string type, string name, Option[] options, string[] ticked, List<CheckBoxOrRadio> into, Action changed)
            {
                var list = Div(Att("tss-schemaform-options"));

                foreach (var option in options)
                {
                    var entry = new CheckBoxOrRadio { Value = option.Value };
                    var isOn  = ticked.Contains(option.Value);
                    HTMLElement control;

                    if (type == "radio")
                    {
                        entry._radio = Choice(option.Label);
                        if (isOn) entry._radio.Selected();
                        control = entry._radio.Render();
                        ((HTMLElement)control.querySelector("input")).setAttribute("name", name);
                    }
                    else
                    {
                        entry._box = CheckBox(option.Label).Checked(isOn);
                        control    = entry._box.Render();
                    }

                    control.addEventListener("change", _ => changed());
                    into.Add(entry);

                    var row = Div(Att("tss-schemaform-option"), control);
                    if (!string.IsNullOrEmpty(option.Detail)) row.appendChild(Div(Att("tss-schemaform-option-detail", text: option.Detail)));
                    list.appendChild(row);
                }

                return list;
            }
        }

        private sealed class UnreadableField : Field
        {
            private readonly string _reason;

            public UnreadableField(string reason) { _reason = reason; }

            protected override bool IsGroup => true;

            protected override IComponent BuildControl(Action changed) => Raw(Div(Att("tss-schemaform-unreadable", text: _reason)));

            public override string Check() => IsRequired ? _reason : null;

            public override string ToJson() => null;

            public override void Enable(bool enabled) { }
        }

        // ── the schema, read as the plain JavaScript values JSON.parse returns ──
        // Untyped on purpose: it is whatever someone else sent, so every read says what it expects and gives null otherwise.
        private static class Json
        {
            public static object Parse(string text) => Transpose.Script.Write<object>("(function (t) { try { return JSON.parse(t); } catch (e) { return null; } })({0})", text ?? "");

            public static bool IsObject(object value) => Transpose.Script.Write<bool>("({0} !== null && typeof {0} === 'object' && !Array.isArray({0}))", value);

            public static bool IsText(object value) => Transpose.Script.Write<bool>("(typeof {0} === 'string')", value);

            public static bool IsTrue(object value) => Transpose.Script.Write<bool>("({0} === true)", value);

            public static object Get(object value, string key) => IsObject(value) && Transpose.Script.Write<bool>("Object.prototype.hasOwnProperty.call({0}, {1})", value, key) ? Transpose.Script.Write<object>("{0}[{1}]", value, key) : null;

            public static string[] Keys(object value) => Transpose.Script.Write<string[]>("Object.keys({0})", value);

            public static object[] Items(object value) => Transpose.Script.Write<object[]>("(Array.isArray({0}) ? {0} : [])", value);

            public static string Text(object value, string key)
            {
                var text = Get(value, key);
                return IsText(text) && Transpose.Script.Write<bool>("({0}.trim() !== '')", text) ? (string)text : null;
            }

            public static double? Number(object value, string key)
            {
                var number = Get(value, key);
                return Transpose.Script.Write<bool>("(typeof {0} === 'number' && isFinite({0}))", number) ? Transpose.Script.Write<double>("{0}", number) : (double?)null;
            }

            public static int? Whole(object value, string key)
            {
                var number = Number(value, key);
                return number >= 0 && number == Math.Floor(number.Value) ? (int)number.Value : (int?)null;
            }

            public static string Write(string value) => Transpose.Script.Write<string>("JSON.stringify({0})", value);

            public static string Write(double value) => Transpose.Script.Write<string>("JSON.stringify({0} === 0 ? 0 : {0})", value);
        }
    }
}
