using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// What a list shows in place of rows that could not be fetched: one line and Retry. The same line wherever the toolkit
    /// fetches rows by itself, and in the space those rows would have used, so nothing else moves.
    /// </summary>
    [Transpose.Name("tss.LoadFailedRow")]
    internal static class LoadFailedRow
    {
        public static IComponent Create(string message, Action onRetry)
        {
            LiveAnnouncer.Say(message);

            return HStack().Class("tss-load-failed").AlignItemsCenter().Gap(8.px()).Children(
                Icon(UIcons.TriangleWarning).Class("tss-load-failed-icon"),
                TextBlock(message),
                Button("Retry".t()).Compact().OnClick(() => onRetry()));
        }
    }
}
