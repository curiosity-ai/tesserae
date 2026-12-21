using System;
using static Tesserae.UI;
using static TNT.T;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// The strip above a table that a selection bar shares with the table's toolbar: both sit in the same box, so the
    /// bar takes the toolbar's place while rows are selected and nothing below it moves. It is drawn as a <see cref="SaveBar"/> is.
    /// </summary>
    [Transpose.Name("tss.SelectionStrip")]
    internal sealed class SelectionStrip
    {
        private readonly HTMLElement _bar;
        private readonly HTMLElement _count;
        private readonly HTMLElement _actions;
        private readonly HTMLElement _live;
        private readonly Func<bool>  _focusRows;

        public SelectionStrip(IComponent toolbar, Action clear, Func<bool> focusRows)
        {
            _focusRows = focusRows;

            var clearButton = UI.Button().SetIcon(UIcons.Cross).NoBorder().NoBackground().Tooltip("Clear selection".t()).OnClick((_, e) =>
            {
                StopEvent(e);
                clear();
            });

            var rest = Div(Att("tss-selectionbar-rest"));

            // Without a toolbar the strip still says what it is for, in the words the bar will use.
            if (toolbar is object) rest.appendChild(toolbar.Render());
            else                   rest.appendChild(Span(Att("tss-selectionbar-count", text: CountText(0))));

            _count   = Span(Att("tss-selectionbar-count"));
            _actions = Div(Att("tss-selectionbar-actions"));
            _bar     = Div(Att("tss-savebar-box tss-selectionbar", role: "group", ariaLabel: "Selected rows".t()), clearButton.Render(), _count, _actions);

            // Announces the count from an element that is always there: one that appears with its text is often not read.
            _live = Span(Att("tss-selectionbar-live", role: "status"));

            Element = Div(Att("tss-selectionbar-host"), rest, _bar, _live);
        }

        public HTMLElement Element { get; }

        public void Show(int count, IComponent[] actions)
        {
            var hadFocus = document.activeElement != null && _bar.contains(document.activeElement);

            ClearChildren(_actions);

            foreach (var action in actions ?? new IComponent[0])
            {
                if (action is object) _actions.appendChild(action.Render());
            }

            _count.textContent = CountText(count);
            _count.setAttribute("data-count", count.ToString());
            _live.textContent  = count > 0 || Element.classList.contains("tss-selectionbar-active") ? CountText(count) : string.Empty;

            Element.UpdateClassIf(count > 0, "tss-selectionbar-active");

            // The button that was pressed is gone with the selection it acted on.
            if (hadFocus && (count == 0 || !_bar.contains(document.activeElement))) _focusRows();
        }

        private static string CountText(int count) => string.Format("{0} selected".t(), count);
    }
}
