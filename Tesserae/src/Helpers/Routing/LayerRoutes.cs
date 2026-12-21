using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Tesserae
{
    /// <summary>
    /// Keeps the layers on screen and the URL in step: a layer with a route is open exactly while the query
    /// segment names it, and a layer that closes on navigation goes when the page under it does. The
    /// <see cref="Router"/> says when the URL changed, <see cref="Layer{T}"/> says when a layer was shown or
    /// hidden, and neither knows the other.
    /// </summary>
    [Transpose.Name("tss.LayerRoutes")]
    internal static class LayerRoutes
    {
        private sealed class OpenLayer
        {
            public IRoutableLayer Layer;
            public string         Key;
            public string         Value;
        }

        private static readonly List<OpenLayer>                                _open       = new List<OpenLayer>();
        private static readonly Dictionary<string, Func<string, Task<IRoutableLayer>>> _registered = new Dictionary<string, Func<string, Task<IRoutableLayer>>>();

        // What is being created right now, by key: a factory that loads something first must not be asked twice
        private static readonly Dictionary<string, string> _opening = new Dictionary<string, string>();

        public static bool IsLayerKey(string key) => _registered.ContainsKey(key);

        public static void Register(string key, Func<string, Task<IRoutableLayer>> create)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A layer needs a name to be routed by", nameof(key));

            _registered[key] = create;

            // The page may register its layers after its route has matched. Deferred, so a layer that registers
            // itself in the middle of a fluent chain is not shown before the rest of the chain has run.
            Transpose.Core.dom.window.setTimeout(_ => OpenNamed(), 0);
        }

        /// <summary>
        /// Called by a layer as it is shown.
        /// </summary>
        public static void Shown(IRoutableLayer layer, string key, string value)
        {
            var entry = _open.FirstOrDefault(o => o.Layer == layer);

            if (entry is null)
            {
                entry = new OpenLayer { Layer = layer };
                _open.Add(entry);
            }

            entry.Key   = key;
            entry.Value = value;

            if (key is null) return;

            // One layer per name: showing the next one takes the place of the one before it
            foreach (var other in _open.Where(o => o != entry && o.Key == key).ToArray())
            {
                Close(other);
            }

            Router.NameLayer(key, value);
        }

        /// <summary>
        /// Called by a layer as it is hidden. Does nothing for one that is not on screen.
        /// </summary>
        public static void Hidden(IRoutableLayer layer)
        {
            var entry = _open.FirstOrDefault(o => o.Layer == layer);

            if (entry is null) return;

            _open.Remove(entry);

            if (entry.Key is null || _open.Any(o => o.Key == entry.Key)) return;

            // Already opening something else under the same name: the URL is that one's
            if (_opening.TryGetValue(entry.Key, out var opening) && opening != entry.Value) return;

            Router.UnnameLayer(entry.Key);
        }

        /// <summary>
        /// What is open before a route is activated. A layer the new page opens while activating belongs to the
        /// new page, so only these can be closed by the navigation.
        /// </summary>
        public static object[] Snapshot() => _open.ToArray();

        /// <summary>
        /// Brings the layers in line with the URL, after it changed.
        /// </summary>
        public static void UrlChanged(object[] openBefore, bool pathChanged)
        {
            // Last opened first, so a chain unwinds in the order it would by hand
            foreach (var entry in openBefore.Cast<OpenLayer>().Reverse())
            {
                if (!_open.Contains(entry)) continue;

                var stays = entry.Key is null ? !pathChanged : Router.TryGetLayerValue(entry.Key, out var value) && value == entry.Value;

                if (!stays) Close(entry);
            }

            OpenNamed();
        }

        public static void Open(string key, string value)
        {
            if (!_registered.TryGetValue(key, out var create)) throw new InvalidOperationException($"No layer is registered as '{key}'");

            if (_open.Any(o => o.Key == key && o.Value == value && o.Layer.IsShown)) return;
            if (_opening.TryGetValue(key, out var opening) && opening == value) return;

            OpenAsync(key, value, create).FireAndForget();
        }

        private static void OpenNamed()
        {
            foreach (var key in _registered.Keys.ToArray())
            {
                if (Router.TryGetLayerValue(key, out var value)) Open(key, value);
            }
        }

        private static async Task OpenAsync(string key, string value, Func<string, Task<IRoutableLayer>> create)
        {
            _opening[key] = value;

            IRoutableLayer layer = null;

            try
            {
                var creating = create(value);

                // Nothing to wait for: shown in the same turn, so the page never paints without it
                layer = creating.IsCompleted && !creating.IsFaulted ? creating.Result : await creating;
            }
            finally
            {
                var superseded = !_opening.TryGetValue(key, out var opening) || opening != value;

                if (!superseded) _opening.Remove(key);

                if (superseded)
                {
                    layer = null;
                }
                else if (layer is null)
                {
                    // Nothing to show for that value, so the URL must not go on naming it
                    Router.UnnameLayer(key);
                }
            }

            if (layer is null) return;

            // Gone back, or on to another page, while it was loading
            if (Router.CanNameLayers && (!Router.TryGetLayerValue(key, out var named) || named != value)) return;

            layer.AssignRoute(key, value);
            layer.OpenFromRoute();
        }

        private static void Close(OpenLayer entry)
        {
            // Taken away without being hidden (a sheet a ModalStack dropped): there is nothing to close, and
            // running its hide handlers now would be a surprise
            if (entry.Layer.IsShown) entry.Layer.CloseFromRoute();

            _open.Remove(entry);
        }
    }
}
