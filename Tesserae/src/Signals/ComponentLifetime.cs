using System;
using System.Collections.Generic;
using Transpose.Signals;
using static Transpose.Core.dom;

namespace Tesserae.Signals
{
    /// <summary>What happens to a component's bindings when it leaves the page.</summary>
    internal enum LifetimeMode
    {
        /// <summary>Stop for good. Mounting the component again logs a warning.</summary>
        StopOnRemove,

        /// <summary>Keep running while the component is off the page.</summary>
        KeepAlive,

        /// <summary>Stop, and start again from the current values when it is mounted again.</summary>
        RestartOnMount
    }

    /// <summary>
    /// The reactive lifetime of one component: the scope its bindings run in, and what happens to them when
    /// the component's element leaves the document. Found through the component itself, so any
    /// <see cref="IComponent"/> gets one the first time something binds to it, with nothing to declare.
    ///
    /// <para>
    /// Two scopes: <c>_outer</c> belongs to the owner that was current when the component got its first
    /// binding (a list row, a boundary, a watch that built the component), so disposing that owner stops
    /// the component too. <c>_run</c> is one mounted period inside it: what <see cref="LifetimeMode.RestartOnMount"/>
    /// throws away on removal and builds again on mount.
    /// </para>
    /// </summary>
    internal sealed class ComponentLifetime
    {
        private readonly HTMLElement  _element;
        private readonly Scope        _outer;
        private readonly List<Action> _binders = new List<Action>();
        private Scope                 _run;
        private bool                  _watchingRemoval;
        private bool                  _warned;

        internal LifetimeMode Mode { get; private set; }

        private ComponentLifetime(IComponent component)
        {
            _element   = component.Render();
            _outer     = new Scope(Describe(_element));
            _run       = _outer.Run(() => new Scope());
        }

        /// <summary>The component's lifetime, created on first use.</summary>
        internal static ComponentLifetime For(IComponent component)
        {
            if (component is null) throw new ArgumentNullException(nameof(component));

            var existing = Transpose.Script.Write<ComponentLifetime>("{0}.__tssSignals || null", component);
            if (existing != null) return existing;

            var created = new ComponentLifetime(component);
            Transpose.Script.Write("Object.defineProperty({0}, '__tssSignals', { value: {1}, enumerable: false, configurable: true })", component, created);
            return created;
        }

        /// <summary>The component's lifetime if something has bound to it, or null.</summary>
        internal static ComponentLifetime Find(IComponent component)
            => component is null ? null : Transpose.Script.Write<ComponentLifetime>("{0}.__tssSignals || null", component);

        /// <summary>Whether the bindings run now. False once they stopped for good.</summary>
        internal bool IsRunning => !_outer.IsDisposed && _run != null && !_run.IsDisposed;

        /// <summary>The scope a binding added right now runs in.</summary>
        internal Scope CurrentScope => _run;

        /// <summary>
        /// Adds a binding: <paramref name="binder"/> runs now inside the component's scope, and again on
        /// every mount when the component restarts on mount.
        /// </summary>
        internal void Add(Action binder)
        {
            _binders.Add(binder);

            if (!IsRunning)
            {
                Warn("a binding was added to a component whose bindings have stopped; it will not run.");
                return;
            }

            _run.Run(binder);
            WatchRemoval();
        }

        internal void SetMode(LifetimeMode mode)
        {
            Mode = mode;
            if (mode != LifetimeMode.KeepAlive) WatchRemoval();
        }

        private void WatchRemoval()
        {
            if (_watchingRemoval || Mode == LifetimeMode.KeepAlive || _binders.Count == 0) return;
            _watchingRemoval = true;
            DomObserver.WhenRemoved(_element, Removed);
        }

        private void Removed()
        {
            _watchingRemoval = false;

            switch (Mode)
            {
                case LifetimeMode.KeepAlive:
                    return;

                case LifetimeMode.RestartOnMount:
                    _run?.Dispose();
                    _run = null;
                    if (!_outer.IsDisposed) DomObserver.WhenMounted(_element, Restart);
                    return;

                default:
                    _outer.Dispose();
                    DomObserver.WhenMounted(_element, MountedAfterStop);
                    return;
            }
        }

        private void Restart()
        {
            if (_outer.IsDisposed)
            {
                Warn("it was mounted again after the owner it was created in was disposed; its bindings stay stopped.");
                return;
            }

            if (Mode != LifetimeMode.RestartOnMount)
            {
                // The mode changed while the component was off the page.
                if (Mode == LifetimeMode.StopOnRemove) MountedAfterStop();
                return;
            }

            _run = _outer.Run(() => new Scope());
            foreach (var binder in _binders.ToArray()) _run.Run(binder);
            WatchRemoval();
        }

        private void MountedAfterStop()
        {
            if (_warned) return;
            _warned = true;
            Warn("it was mounted again after it was removed, and its bindings stopped at the removal. Call .KeepAlive() or .RestartOnMount() on it to reuse it.");
        }

        private void Warn(string message)
            => Transpose.Signals.Signals.Warn("Tesserae.Signals: the component " + Describe(_element) + ": " + message);

        /// <summary>The element as a selector (<c>div#id.tss-textblock</c>): the C# type name is not available
        /// at run time without reflection metadata, and the element is what a developer finds in the inspector.</summary>
        internal static string Describe(HTMLElement element)
        {
            if (element is null) return "(none)";
            return Transpose.Script.Write<string>(
                "(function(e){ if (!e || !e.tagName) return 'node'; var s = e.tagName.toLowerCase(); if (e.id) s += '#' + e.id; if (e.classList && e.classList.length) s += '.' + e.classList[0]; return s; })({0})", element);
        }
    }
}
