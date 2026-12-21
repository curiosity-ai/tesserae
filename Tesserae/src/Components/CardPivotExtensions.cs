using System;

namespace Tesserae
{
    /// <summary>
    /// Fluent extension methods for <see cref="CardPivot"/>.
    /// </summary>
    [Transpose.Name("tss.CardPivotX")]
    public static class CardPivotExtensions
    {
        /// <summary>
        /// Adds a tab. Its content is built when the tab is opened: every time, or once and then kept with
        /// <paramref name="cached"/>. <paramref name="id"/> is what selects it from code.
        /// </summary>
        public static CardPivot CardPivot(this CardPivot pivot, string id, Func<IComponent> titleCreator, Func<IComponent> contentCreator, bool cached = false)
        {
            return pivot.Add(new CardPivot.Tab(id, titleCreator, contentCreator, cached));
        }
    }
}
