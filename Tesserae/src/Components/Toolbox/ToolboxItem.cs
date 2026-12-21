using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// One tool in a <see cref="Toolbox"/>: an icon, a label and an optional one-line description. It is clicked
    /// (or activated with Enter / Space) to use it, and can be dragged out when a drag handler or drag data is set.
    /// </summary>
    [Transpose.Name("tss.ToolboxItem")]
    public sealed class ToolboxItem : IComponent
    {
        private readonly HTMLElement _root;
        private readonly HTMLElement _label;
        private readonly HTMLElement _description;
        private readonly Raw         _component;

        private event Action<ToolboxItem>            Activated;
        private event Action<ToolboxItem, DragEvent> DragStarted;
        private event Action<ToolboxItem, DragEvent> DragEnded;

        private string             _dragFormat;
        private string             _dragData;
        private Func<IComponent>   _preview;
        private IComponent         _previewComponent;
        private bool               _disabled;
        private bool               _closed;
        private bool               _dragWired;

        /// <summary>Creates a tool with the given icon, label and optional description.</summary>
        public ToolboxItem(UIcons icon, string label, string description = null)
        {
            Icon        = icon;
            Label       = label ?? "";
            Description = description ?? "";

            _label       = Div(Att("tss-toolbox-item-label", text: Label));
            _description = Div(Att("tss-toolbox-item-description", text: Description));

            _root = Div(Att("tss-toolbox-item"),
                Div(Att("tss-toolbox-item-icon"), I(icon)),
                Div(Att("tss-toolbox-item-text"), _label, _description));

            _description.parentElement.insertBefore(Text(" "), _description); // apart as words, not only on screen

            if (string.IsNullOrEmpty(Description)) _description.style.display = "none";

            _root.setAttribute("role",       "button");
            _root.setAttribute("tabindex",   "0");
            _root.setAttribute("aria-label", string.IsNullOrEmpty(Description) ? Label : Label + ", " + Description);

            _root.addEventListener("click", e =>
            {
                if (_disabled) return;

                StopEvent(e);
                Activated?.Invoke(this);
            });

            _root.addEventListener("keydown", e =>
            {
                var key = e.As<KeyboardEvent>().key;

                if (_disabled || (key != "Enter" && key != " ")) return;

                StopEvent(e);
                Activated?.Invoke(this);
            });

            _component = UI.Raw(_root);
        }

        /// <summary>The tool's icon.</summary>
        public UIcons Icon { get; }

        /// <summary>The tool's label, shown beside the icon when the toolbox is open and as a tooltip when it is closed.</summary>
        public string Label { get; }

        /// <summary>The tool's one-line description, or an empty string.</summary>
        public string Description { get; }

        /// <summary>A value of the host's own that identifies the tool (an element name, a command id).</summary>
        public string Key { get; private set; }

        /// <summary>Extra words the toolbox search matches, beside the label and description.</summary>
        public string Keywords { get; private set; } = "";

        /// <summary>Whether the tool is disabled: drawn faded, not clickable and not draggable.</summary>
        public bool IsDisabled => _disabled;

        internal ToolboxGroup Group { get; set; }

        /// <summary>Sets a value of the host's own that identifies the tool.</summary>
        public ToolboxItem SetKey(string key)
        {
            Key = key;
            return this;
        }

        /// <summary>Adds words the toolbox search matches, beside the label and description.</summary>
        public ToolboxItem SetKeywords(params string[] keywords)
        {
            Keywords = string.Join(" ", keywords ?? new string[0]);
            return this;
        }

        /// <summary>Called when the tool is clicked, or activated with Enter or Space.</summary>
        public ToolboxItem OnClick(Action<ToolboxItem> onClick)
        {
            Activated += onClick;
            return this;
        }

        /// <summary>Makes the tool draggable, calling <paramref name="onDragStart"/> as a drag starts (set the drag's data there).</summary>
        public ToolboxItem OnDragStart(Action<ToolboxItem, DragEvent> onDragStart)
        {
            DragStarted += onDragStart;
            WireDrag();
            return this;
        }

        /// <summary>Called when a drag of the tool ends, dropped or not.</summary>
        public ToolboxItem OnDragEnd(Action<ToolboxItem, DragEvent> onDragEnd)
        {
            DragEnded += onDragEnd;
            WireDrag();
            return this;
        }

        /// <summary>Makes the tool draggable, carrying <paramref name="data"/> as <paramref name="format"/> (copy).</summary>
        public ToolboxItem DragData(string data, string format = "text/plain")
        {
            _dragFormat = format;
            _dragData   = data;
            WireDrag();
            return this;
        }

        /// <summary>
        /// Shows what <paramref name="preview"/> builds as the tool's tooltip, beside the toolbox: what the tool makes.
        /// When the toolbox is closed it is shown under the label.
        /// </summary>
        public ToolboxItem Preview(Func<IComponent> preview)
        {
            _preview          = preview;
            _previewComponent = null;
            UpdateTooltip();
            return this;
        }

        /// <summary>Disables or enables the tool.</summary>
        public ToolboxItem Disabled(bool disabled = true)
        {
            _disabled = disabled;
            _root.classList.toggle("tss-toolbox-item-disabled", disabled);
            _root.setAttribute("aria-disabled", disabled ? "true" : "false");
            _root.setAttribute("tabindex", disabled ? "-1" : "0");

            if (_dragWired) _root.setAttribute("draggable", disabled ? "false" : "true");

            return this;
        }

        /// <summary>Whether <paramref name="term"/> (lower case) is in the tool's label, description or keywords.</summary>
        public bool Matches(string term)
        {
            if (string.IsNullOrEmpty(term)) return true;

            return Label.ToLower().Contains(term) || Description.ToLower().Contains(term) || Keywords.ToLower().Contains(term);
        }

        /// <inheritdoc/>
        public HTMLElement Render() => _root;

        internal bool Visible
        {
            set => _root.classList.toggle("tss-toolbox-item-hidden", !value);
        }

        internal void SetClosed(bool closed)
        {
            _closed = closed;
            UpdateTooltip();
        }

        private void UpdateTooltip()
        {
            if (_closed)
            {
                var tip = VStack().Children(TextBlock(Label).SemiBold());

                if (!string.IsNullOrEmpty(Description)) tip.Add(TextBlock(Description).Small().Secondary());
                if (_preview is object)                 tip.Add(UI.Raw(Div(Att("tss-toolbox-item-preview"), PreviewComponent().Render())));

                _component.Tooltip(tip, placement: TooltipPlacement.Right, maxWidth: 460);
            }
            else if (_preview is object)
            {
                _component.Tooltip(PreviewComponent(), placement: TooltipPlacement.Right, maxWidth: 460);
            }
            else
            {
                _component.RemoveTooltip();
            }
        }

        private IComponent PreviewComponent() => _previewComponent ??= _preview();

        private void WireDrag()
        {
            if (_dragWired) return;

            _dragWired = true;
            _root.setAttribute("draggable", _disabled ? "false" : "true");

            _root.addEventListener("dragstart", e =>
            {
                var drag = e.As<DragEvent>();

                if (_disabled)
                {
                    e.preventDefault();
                    return;
                }

                if (_dragData is object && drag.dataTransfer is object)
                {
                    drag.dataTransfer.setData(_dragFormat, _dragData);
                    drag.dataTransfer.effectAllowed = "copy";
                }

                _root.classList.add("tss-toolbox-item-dragging");
                DragStarted?.Invoke(this, drag);
            });

            _root.addEventListener("dragend", e =>
            {
                _root.classList.remove("tss-toolbox-item-dragging");
                DragEnded?.Invoke(this, e.As<DragEvent>());
            });
        }
    }
}
