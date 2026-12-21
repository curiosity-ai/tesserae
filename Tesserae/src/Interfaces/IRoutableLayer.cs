namespace Tesserae
{
    /// <summary>
    /// Something shown over the page that the <see cref="Router"/> can name in the URL, open and close. Every
    /// <see cref="Layer{T}"/> is one, and so is a <see cref="Dialog"/>; an application does not implement it.
    /// </summary>
    [Transpose.Name("tss.IRoutableLayer")]
    public interface IRoutableLayer
    {
        /// <summary>Gets whether the layer is on screen, in whichever form it is shown.</summary>
        bool IsShown { get; }

        /// <summary>Sets the query parameter that names this layer while it is shown.</summary>
        void AssignRoute(string key, string value);

        /// <summary>Shows the layer because the URL names it.</summary>
        void OpenFromRoute();

        /// <summary>Hides the layer because the URL no longer names it, or because the page under it changed.</summary>
        void CloseFromRoute();
    }
}
