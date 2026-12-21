using System.Collections.Generic;

namespace Tesserae
{
    /// <summary>
    /// A component that draws a list of items in elements of its own (a rail, a row, a pill, a nav entry), so a
    /// reactive list is bound through it rather than put inside it. <c>host.ForEach(items, key, render)</c>
    /// (<see cref="Signals.SignalExtensions"/>) builds one item per key and hands the host the current list on
    /// every change. <see cref="Conversation"/>, <see cref="ChatArea"/>, <see cref="ContextCards"/> and
    /// <see cref="SidebarNav"/> implement it; a component of an application can too.
    /// </summary>
    /// <typeparam name="T">The type of the items the host draws.</typeparam>
    [Transpose.Name("tss.IItemsHost")]
    public interface IItemsHost<in T>
    {
        /// <summary>
        /// Makes the host's items exactly <paramref name="items"/>, in that order. An item that is already there
        /// keeps its element (and so its focus, scroll and state), an item that is not in the list any more is
        /// removed, and a new one is added the way the host adds an item by hand.
        /// </summary>
        void ReplaceItems(IReadOnlyList<T> items);
    }
}
