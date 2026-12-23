using System.Collections.Generic;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The <see cref="AttentionCard"/>s that wait on a person, in the order they came in. Only the first card that is
    /// <see cref="WorkStatus.Blocked"/> has a primary button, so a long queue still shows one thing to do next.
    /// </summary>
    [Transpose.Name("tss.AttentionQueue")]
    public sealed class AttentionQueue : ComponentBase<AttentionQueue, HTMLElement>
    {
        private readonly List<AttentionCard> _cards = new List<AttentionCard>();
        private readonly HTMLElement         _empty;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public AttentionQueue(params AttentionCard[] cards)
        {
            _empty       = Div(Att("tss-attentionqueue-empty", text: "Nothing waits for you".t()));
            InnerElement = Div(Att("tss-attentionqueue", role: "list"), _empty);

            foreach (var card in cards) Add(card);
        }

        /// <summary>The cards, first to last.</summary>
        public IReadOnlyList<AttentionCard> Cards => _cards;

        /// <summary>Adds a card at the end, where it moves nothing that is already being read.</summary>
        public AttentionQueue Add(AttentionCard card)
        {
            if (card.Queue is object) card.Queue.Remove(card);

            card.Queue = this;
            _cards.Add(card);
            InnerElement.appendChild(card.Render());
            ChoosePrimary();
            return this;
        }

        /// <summary>
        /// Takes a card out, once it is settled. When the keyboard was on one of its buttons it goes on to the next card.
        /// </summary>
        public AttentionQueue Remove(AttentionCard card)
        {
            var index = _cards.IndexOf(card);
            if (index < 0) return this;

            var hadFocus = card.Render().contains(document.activeElement);

            _cards.RemoveAt(index);
            card.Queue = null;
            card.Render().remove();
            card.Primary(false);
            ChoosePrimary();

            if (hadFocus && _cards.Count > 0)
            {
                var next   = _cards[index < _cards.Count ? index : _cards.Count - 1].Render();
                var button = (HTMLElement)next.querySelector("button");
                if (button != null) button.focus();
            }

            return this;
        }

        /// <summary>Removes every card.</summary>
        public AttentionQueue Clear()
        {
            foreach (var card in _cards.ToArray()) Remove(card);
            return this;
        }

        /// <summary>Sets what the queue says when nothing waits.</summary>
        public AttentionQueue EmptyMessage(string message)
        {
            _empty.textContent = message ?? "";
            return this;
        }

        internal void ChoosePrimary()
        {
            var found = false;

            foreach (var card in _cards)
            {
                var first = !found && card.Status == WorkStatus.Blocked;
                card.Primary(first);
                found |= first;
            }

            _empty.style.display = _cards.Count == 0 ? "" : "none";
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
