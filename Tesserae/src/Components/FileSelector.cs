using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A form control that lets the user pick one or more files from disk, with optional drag-and-drop support.
    /// </summary>
    [Transpose.Name("tss.FileSelector")]
    public sealed class FileSelector : IComponent, ICanValidate<FileSelector>, IAccessibility, IObservableComponent<File>
    {
        // A name set from outside goes on the box that shows the file, which is what gets the focus, and not on the element around it.
        string IAccessibility.AriaRole        { set => _textBox.InnerElement.setAttribute("role",             value); }
        string IAccessibility.AriaLabel       { set => _textBox.InnerElement.setAttribute("aria-label",       value); }
        string IAccessibility.AriaLabelledBy  { set => _textBox.InnerElement.setAttribute("aria-labelledby",  value); }
        string IAccessibility.AriaDescribedBy { set => _textBox.InnerElement.setAttribute("aria-describedby", value); }

        public delegate void              FileSelectedHandler(FileSelector sender, File file);
        private event FileSelectedHandler FileSelected;

        private readonly HTMLInputElement         _fileInput;
        private readonly IComponent               _stack;
        private readonly TextBox                  _textBox;
        private readonly Button                   _browse;
        private readonly HTMLElement              _container;
        private readonly SettableObservable<File> _observable = new SettableObservable<File>();
        private          File                     _selectedFile;

        /// <summary>
        /// Gets or sets the selected file.
        /// </summary>
        public File SelectedFile
        {
            get => _selectedFile;
            private set
            {
                _selectedFile     = value;
                _observable.Value = value;
                FileSelected?.Invoke(this, value);
            }
        }

        /// <summary>
        /// Returns an observable that tracks the currently selected file (read-only — browser security
        /// prevents pushing a File value back into the input).
        /// </summary>
        public IObservable<File> AsObservable() => _observable;

        /// <summary>
        /// Gets or sets the placeholder text shown when the component is empty.
        /// </summary>
        public string Placeholder
        {
            get => _textBox.Placeholder;
            set => _textBox.Placeholder = value;
        }

        /// <summary>
        /// Gets or sets the validation error message displayed beneath the component.
        /// </summary>
        public string Error
        {
            get => _textBox.Error;
            set => _textBox.Error = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is currently in an invalid state.
        /// </summary>
        public bool IsInvalid
        {
            get => _textBox.IsInvalid;
            set => _textBox.IsInvalid = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is required for form submission.
        /// </summary>
        public bool IsRequired
        {
            get => _textBox.IsRequired;
            set => _textBox.IsRequired = value;
        }


        /// <summary>
        /// Gets or sets the type of files accepted by this selector. See https://www.w3schools.com/tags/att_input_accept.asp for more information.
        /// Valid values are a list of extensions, like ".txt|.doc|.docx", of media type, such as  "audio/*|video/*|image/*", or a combination of both
        /// </summary>
        public string Accepts
        {
            get => _fileInput.accept;
            set => _fileInput.accept = value;
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public FileSelector()
        {
            _fileInput = FileInput(Att("tss-file-input"));
            _textBox   = TextBox().ReadOnly().Grow(1).AlignCenter().Class("tss-file-input-text");

            _browse    = Button().InField().SetTitle("Click to select file...").NoWrap().SetIcon(UIcons.Folder).OnClick((s, e) => _fileInput.click()).NoBorder().NoBackground();

            _stack = HStack().WS()
               .Children(_textBox,
                    _browse,
                    Raw(_fileInput));

            // The folder button opens the dialog, so the hidden input behind it is not a Tab stop of its own.
            _fileInput.tabIndex = -1;
            _fileInput.setAttribute("aria-hidden", "true");
            AccessibleName.SetDefault(_textBox.InnerElement, "Selected file");

            // The whole field reads as one control, so a click anywhere on it opens the dialog.
            _textBox.OnClick((_, __) => _fileInput.click());

            _fileInput.onchange = _ => updateFile();

            _container = Div(Att("tss-fileselector"), _stack.Render());

            void updateFile()
            {
                if (_fileInput.files.length > 0)
                {
                    SelectedFile  = _fileInput.files[0];
                    _textBox.Text = GetFileName(_fileInput.value);
                }
            }
            ;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => _textBox.IsEnabled;
            set
            {
                _textBox.IsEnabled  = value;
                _browse.IsEnabled   = value;
                _fileInput.disabled = !value;
                _container.UpdateClassIf(!value, "tss-disabled");
            }
        }

        /// <summary>
        /// Disables the component.
        /// </summary>
        public FileSelector Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        /// <summary>
        /// Removes / disables the text box on the component.
        /// </summary>
        public FileSelector NoTextBox()
        {
            _textBox.Collapse();
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the file selected event fires.
        /// </summary>
        public FileSelector OnFileSelected(FileSelectedHandler handler)
        {
            FileSelected += handler;
            return this;
        }

        /// <summary>
        /// Sets the placeholder of the component.
        /// </summary>
        public FileSelector SetPlaceholder(string placeholder)
        {
            Placeholder = placeholder;
            return this;
        }

        /// <summary>
        /// Sets the type of files accepted by this selector. See https://www.w3schools.com/tags/att_input_accept.asp for more information.
        /// Valid values are a list of extensions, like ".txt|.doc|.docx", of media type, such as  "audio/*|video/*|image/*", or a combination of both
        /// </summary>
        /// <param name="accepts"></param>
        /// <returns></returns>
        public FileSelector SetAccepts(string accepts)
        {
            Accepts = accepts;
            return this;
        }

        /// <summary>
        /// Marks the component as required.
        /// </summary>
        public FileSelector Required()
        {
            IsRequired = true;
            return this;
        }

        /// <summary>
        /// Resets the component to its initial state.
        /// </summary>
        public void Reset()
        {
            _fileInput.value  = null;
            _selectedFile     = null;
            _observable.Value = null;
            _textBox.ClearText();
        }

        /// <summary>
        /// Attaches a handler to the component's value-changed event.
        /// </summary>
        public void Attach(ComponentEventHandler<FileSelector> handler)
        {
            FileSelected += (s, _) => handler(s);
        }

        private string GetFileName(string value)
        {
            var lastSep = value.LastIndexOfAny(new[] { '/', '\\' });
            return value.Substring(lastSep + 1);
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            return _container;
        }
    }
}