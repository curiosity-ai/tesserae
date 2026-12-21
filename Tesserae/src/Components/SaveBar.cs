using System;
using System.Threading.Tasks;
using TNT;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// The one place a page of settings is saved from: a bar at the foot of the page that says how many changes have
    /// not been saved, with Save and Discard. It stays at the bottom edge of what scrolls, and its place is kept while
    /// there is nothing to save, so appearing moves nothing.
    /// <para>
    /// While it is on the page it answers for its changes to <see cref="UnsavedChangesGuard"/>, so leaving asks first
    /// (once the application has wired the guard into <see cref="Router.OnBeforeNavigate"/>).
    /// </para>
    /// </summary>
    /// <example>
    /// <code>
    /// var bar = SaveBar("Policies", SaveAsync, () =&gt; Load());
    /// approvals.OnChange((_, __) =&gt; bar.Changes(CountChanges()));
    /// </code>
    /// </example>
    [Transpose.Name("tss.SaveBar")]
    public sealed class SaveBar : ComponentBase<SaveBar, HTMLElement>
    {
        private static int _count;

        private readonly HTMLElement      _text;
        private readonly Button           _save;
        private readonly Button           _discard;
        private readonly Func<Task<bool>> _onSave;
        private readonly Action           _onDiscard;
        private readonly string           _key;

        private int  _changes;
        private Task<bool> _saving;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        /// <param name="name">What is being edited, for the question asked on the way out: "Policies".</param>
        /// <param name="onSave">Saves, answering whether it went through; what went wrong is for it to say.</param>
        /// <param name="onDiscard">Puts back what was saved last.</param>
        public SaveBar(string name, Func<Task<bool>> onSave, Action onDiscard)
        {
            _onSave    = onSave;
            _onDiscard = onDiscard;
            _key       = $"tss-savebar-{++_count}";

            _text = Div(Att("tss-savebar-text"));
            _text.setAttribute("role", "status");

            _discard = Button("Discard".t()).NoBorder().NoBackground().Class("tss-savebar-discard").OnClick(() =>
            {
                Changes(0);
                _onDiscard?.Invoke();
            });

            _save = Button("Save".t()).Primary().Class("tss-savebar-save").OnClickSpinWhile(async () => { await SaveAsync(); });

            InnerElement = Div(Att("tss-savebar"), Div(Att("tss-savebar-box"), _text, _discard.Render(), _save.Render()));
            Show(false);

            DomObserver.WhenMounted(InnerElement, () =>
            {
                UnsavedChangesGuard.Track(_key, () => name, () => _changes > 0 || _saving is object, SaveAsync);
                DomObserver.WhenRemoved(InnerElement, () => UnsavedChangesGuard.Forget(_key));
            });
        }

        /// <summary>How many changes have not been saved.</summary>
        public int Count => _changes;

        /// <summary>Says how many changes have not been saved; 0 puts the bar away.</summary>
        public SaveBar Changes(int count)
        {
            _changes = Math.Max(0, count);

            // The words stay while the bar goes away
            if (_changes > 0) _text.textContent = _changes == 1 ? "1 unsaved change".t() : "{0} unsaved changes".t().Replace("{0}", _changes.ToString());

            Show(_changes > 0);
            return this;
        }

        private void Show(bool value)
        {
            InnerElement.UpdateClassIf(value, "tss-savebar-visible");
        }

        // What changes while a save is under way was not in it, so it is still there to save afterwards.
        // One that is asked for meanwhile, by the guard on the way out, is the one under way.
        private async Task<bool> SaveAsync()
        {
            if (_saving is object) return await _saving;
            if (_changes == 0) return true; // Saved while the question on the way out was on screen

            var saving = SaveChangesAsync();

            if (!saving.IsCompleted) _saving = saving;

            try
            {
                return await saving;
            }
            finally
            {
                _saving = null;
            }
        }

        private async Task<bool> SaveChangesAsync()
        {
            _discard.Disabled();

            var before = _changes;
            _changes = 0;

            var saved = false;

            try
            {
                saved = await _onSave();
            }
            finally
            {
                _discard.Disabled(false);

                Changes(saved || _changes > 0 ? _changes : before);
            }

            return saved;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
