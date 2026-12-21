using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// Moves the cards of a <see cref="TaskBoard"/> without a pointer. Each column is one Tab stop; the arrows walk its cards and
    /// step to the columns beside it. Space picks up the card, the arrows then carry it, Space or Enter puts it down and Escape
    /// brings it back. Every step is announced, and a card put down somewhere else raises the same callbacks as a dragged one.
    /// </summary>
    [Transpose.Name("tss.TaskBoardKeyboard")]
    internal sealed class TaskBoardKeyboard
    {
        internal const string LIFTED_CLASS = "tss-taskboard-card-lifted";

        private readonly TaskBoard _board;

        private TaskBoardCard   _lifted;
        private TaskBoardColumn _fromColumn;
        private int             _fromIndex;
        private bool            _isMoving;

        internal TaskBoardKeyboard(TaskBoard board, HTMLElement root)
        {
            _board = board;

            root.addEventListener("keydown", e => OnKeyDown(e.As<KeyboardEvent>()));

            root.addEventListener("focusin", e =>
            {
                var card = CardAt(e);
                if (card is null) return;

                card.Column.SetTabStop(card);
                card.UpdateName();
            });

            // Wherever the focus went, the arrows no longer reach the card: it cannot stay in the air.
            root.addEventListener("focusout", e =>
            {
                if (_lifted is object && !_isMoving) Cancel(takesFocus: false);
            });
        }

        /// <summary>Puts a lifted card back, for a board that turns read-only under it.</summary>
        internal void Cancel(bool takesFocus = true)
        {
            if (_lifted is null) return;

            var card   = _lifted;
            var column = _fromColumn;

            Place(card, column, _fromIndex, takesFocus);
            End();
            LiveAnnouncer.Say(t($"Move cancelled. {card.Name} is back in {column.Title}."));
        }

        private static TaskBoardCard CardAt(Event e)
        {
            var card = TaskBoardCard.Of(e.target.As<HTMLElement>());

            // The card itself, not a control inside it: those keep their own keys.
            return card is object && card.Column is object && card.Column.Board is object ? card : null;
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;

            var card = CardAt(e);
            if (card is null || card.Column.IsReadOnly) return;

            if (_lifted is object)
            {
                CarryKey(e, card);
                return;
            }

            if (e.key == " ")
            {
                StopEvent(e);
                Lift(card);
                return;
            }

            if (!Step(e, card, out var column, out var index)) return;

            StopEvent(e);

            var cards = column.GetCards();

            // Beside this column there may be an empty one: the next one with a card in it takes the focus.
            if (column != card.Column)
            {
                var direction = _board.GetColumns().ToList().IndexOf(column) - _board.GetColumns().ToList().IndexOf(card.Column);

                while (column is object && column.CardCount == 0) column = Neighbour(column, direction);

                if (column is null) return;

                cards = column.GetCards();
                _board.ShowColumnIfCompact(column);
            }

            if (cards.Count > 0) cards[Math.Max(0, Math.Min(index, cards.Count - 1))].Render().focus();
        }

        private void CarryKey(KeyboardEvent e, TaskBoardCard card)
        {
            if (e.key == "Tab" || e.key == " " || e.key == "Enter" || e.key == "Escape")
            {
                StopEvent(e);

                if (e.key == "Escape") Cancel();
                else if (e.key != "Tab" && !e.repeat) Drop();
                return;
            }

            if (!Step(e, card, out var column, out var index)) return;

            StopEvent(e);

            // Columns that take no cards are passed over; the one the card came from always takes it back.
            if (column != card.Column)
            {
                var direction = _board.GetColumns().ToList().IndexOf(column) - _board.GetColumns().ToList().IndexOf(card.Column);

                while (column is object && column != _fromColumn && !column.Accepts(_fromColumn)) column = Neighbour(column, direction);

                if (column is null) return;
            }

            index = Math.Max(0, Math.Min(index, column == card.Column ? column.CardCount - 1 : column.CardCount));

            if (column == card.Column && index == column.IndexOf(card)) return;

            Place(card, column, index, takesFocus: true);
            LiveAnnouncer.Say(t($"{column.Title}, position {index + 1} of {column.CardCount}"));
        }

        /// <summary>Where a key leads to from a card. In row mode a column lies on its side, and so do the arrows.</summary>
        private bool Step(KeyboardEvent e, TaskBoardCard card, out TaskBoardColumn column, out int index)
        {
            column = card.Column;
            index  = column.IndexOf(card);

            var within = _board.IsRowMode ? new[] { "ArrowLeft", "ArrowRight" } : new[] { "ArrowUp", "ArrowDown" };
            var across = _board.IsRowMode ? new[] { "ArrowUp", "ArrowDown" } : new[] { "ArrowLeft", "ArrowRight" };

            if      (e.key == within[0]) index--;
            else if (e.key == within[1]) index++;
            else if (e.key == "Home")    index = 0;
            else if (e.key == "End")     index = column.CardCount - 1;
            else if (e.key == across[0] || e.key == across[1])
            {
                var next = Neighbour(column, e.key == across[0] ? -1 : 1);
                if (next is object) column = next;
            }
            else return false;

            return true;
        }

        private TaskBoardColumn Neighbour(TaskBoardColumn column, int direction)
        {
            var columns = _board.GetColumns();

            for (var i = 0; i < columns.Count; i++)
            {
                if (columns[i] == column) return i + direction >= 0 && i + direction < columns.Count ? columns[i + direction] : null;
            }

            return null;
        }

        private void Lift(TaskBoardCard card)
        {
            if (card.IsLocked)
            {
                LiveAnnouncer.Say(t($"{card.Name} is locked"));
                return;
            }

            _lifted     = card;
            _fromColumn = card.Column;
            _fromIndex  = card.Column.IndexOf(card);

            card.Render().classList.add(LIFTED_CLASS);
            LiveAnnouncer.Say(t($"Picked up {card.Name}. {card.Column.Title}, position {_fromIndex + 1} of {card.Column.CardCount}. Arrow keys move it, Space drops it, Escape cancels."));
        }

        private void Drop()
        {
            var card  = _lifted;
            var from  = _fromColumn;
            var index = card.Column.IndexOf(card);
            var old   = _fromIndex;

            End();
            LiveAnnouncer.Say(t($"Dropped {card.Name}. {card.Column.Title}, position {index + 1} of {card.Column.CardCount}."));

            if (card.Column != from || index != old) TaskBoardColumn.RaiseMoved(card, from, old, index);
        }

        private void End()
        {
            _lifted.Render().classList.remove(LIFTED_CLASS);
            _lifted     = null;
            _fromColumn = null;
        }

        private void Place(TaskBoardCard card, TaskBoardColumn column, int index, bool takesFocus)
        {
            var element = card.Render();

            // Moving the element in the page drops its focus, which is not the user leaving it.
            _isMoving = true;
            column.InsertCard(index, card);
            if (takesFocus) element.focus();
            _isMoving = false;

            _board.ShowColumnIfCompact(column);
            Transpose.Script.Write("{0}.scrollIntoView({ block: 'nearest', inline: 'nearest' })", element);
        }
    }
}
