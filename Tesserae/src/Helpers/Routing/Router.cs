using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Transpose;
using Transpose.Core;
using Tesserae;
using static Transpose.Core.dom;

namespace Tesserae
{
    [Transpose.Name("tss.Router")]
    public static class Router
    {
        public delegate void   NavigatedHandler(State               toState, State fromState);
        public delegate bool   CanNavigateHandler(State             toState, State fromState, bool isBack);
        public delegate bool   WillNavigate(string                  url);
        public delegate string TransformRoute(string                url);
        public delegate void   NoMatchHandler(ReadOnlyArray<string> routeParts);

        private static event NavigatedHandler Navigated;
        private static event NoMatchHandler   NotMatched;

        private static State              _lastState    { get; set; }
        private static State              _currentState { get; set; }
        private static CanNavigateHandler _beforeNavigate; // 2020-06-16 DWR: We previously used an event for this but only allowed a single delegate to bind to it, so there is no need for it to be multi-dispatch and so now it's just a field instead of an event
        private static WillNavigate       _onWillNavigate; // same here
        private static TransformRoute     _transformRoute = (s) => s;

        public static void OnBeforeNavigate(CanNavigateHandler onBeforeNavigate) => _beforeNavigate = onBeforeNavigate;
        public static void OnTransformRoutes(TransformRoute    transformRoute)   => _transformRoute = transformRoute;

        public static void OnWíllNavigate(WillNavigate  onWillNavigate) => _onWillNavigate = onWillNavigate;
        public static void OnNavigated(NavigatedHandler onNavigated)    => Navigated += onNavigated;
        public static void OnNotMatched(NoMatchHandler  notMatched)     => NotMatched += notMatched;

        public static void Initialize()
        {
            if (!_initialized)
            {
                //We overload 'pushState' because on some browsers 'locationchange' is not properly triggered.
                //However, not on 'replaceState' because we do not want to reload the page.
                Script.Write(
                    @"
    window.history.pushState = ( f => function pushState(){
        var ret = f.apply(this, arguments);
        window.dispatchEvent(new Event('pushstate'));
        let e = new Event('locationchange');
        e.trigger = 'pushstate';
        window.dispatchEvent(e);
        return ret;
    })(window.history.pushState);

    window.history.replaceState = ( f => function replaceState(state, title, url){
        //An entry keeps its place in the history when its state is replaced (see StampHistoryEntry)
        let place = this.state && this.state.tssPlace;
        if (place !== undefined && (state === null || state === undefined)) state = { tssPlace: place };
        else if (place !== undefined && Object.getPrototypeOf(state) === Object.prototype && state.tssPlace === undefined) state = Object.assign({ tssPlace: place }, state);
        var ret = f.call(this, state, title, url);
        window.dispatchEvent(new Event('replacestate'));
        return ret;
    })(window.history.replaceState);

    window.addEventListener('popstate',()=>{
        let e = new Event('locationchange');
        e.trigger = 'popstate';
        window.dispatchEvent(e);
    });
");
                window.addEventListener("locationchange", (Action<Event>)(e => LocationChanged(allowCallbackEvenIfLocationUnchanged: false, trigger: e["trigger"].As<string>()))); // By default we'll ignore any events where the hash value hasn't actually changed
            }
            _initialized = true;

            // After a reload the entry still has its place, and the count goes on from there
            if (Layers.CloseOnNavigation) StampHistoryEntry();
        }

        // Where the entry on screen is in the history. An entry is marked with its place the first time it is seen, so
        // one that has a mark was come back to (Back, Forward), and one that has none is new (a link, Navigate). The
        // browser raises the same popstate for all of them.
        private static int _historyPlace;

        // The page asked for the entry it is on, after Back closed a layer rather than leave it.
        private static bool _returning;

        // What Back is to close. It is closed only once the entry it was opened on is back: what runs as it closes may
        // rewrite the URL (a page that keeps its state there), and must not rewrite the entry Back had moved to.
        private static HTMLElement _closeOnReturn;

        /// <summary>
        /// Marks the entry on screen, and answers how far it is from the one that was there before: negative after
        /// Back, positive after Forward, 0 for a new entry or the same one.
        /// </summary>
        private static int StampHistoryEntry()
        {
            var place = Script.Write<int?>("(window.history.state && typeof window.history.state.tssPlace === 'number') ? window.history.state.tssPlace : null");

            if (place is object)
            {
                var moved = place.Value - _historyPlace;
                _historyPlace = place.Value;
                return moved;
            }

            _historyPlace++;

            Script.Write("window.history.replaceState(Object.assign(new Object(), (window.history.state && Object.getPrototypeOf(window.history.state) === Object.prototype) ? window.history.state : null, Object.fromEntries([['tssPlace', {0}]])), '')", _historyPlace);

            return 0;
        }

        private static          bool                                       _initialized                          = false;
        private static readonly Dictionary<string, Func<Parameters, bool>> _registedRoutesMappedToActions        = new Dictionary<string, Func<Parameters, bool>>();
        private static readonly Dictionary<string, string>                 _paths                                = new Dictionary<string, string>();
        private static          List<Route>                                _routesToTryMatchingOnLocationChanged = new List<Route>();

        /// <summary>
        /// Pushes a new history entry for <paramref name="path"/> without re-matching routes.
        /// Returns false when an <see cref="OnBeforeNavigate"/> guard refused the navigation, in
        /// which case the URL is left alone and the caller must not show the new view either
        /// (see <see cref="UnsavedChangesGuard"/>); true otherwise, including when the browser
        /// was already at <paramref name="path"/> and there was nothing to do.
        /// </summary>
        public static bool Push(string path)
        {
            if (AlreadyThere(path))
            {
                // Nothing to do
                return true;
            }

            var toState = StateFromPath(path);

            if (!AllowedToNavigateTo(toState)) return false;

            var openLayers = LayerRoutes.Snapshot();

            _lastState    = _currentState;
            _currentState = toState;
            _entryBase    = null;

            window.history.pushState(null, "", path);

            LayerRoutes.UrlChanged(openLayers);
            return true;
        }

        /// <summary>
        /// Replaces the current history entry with <paramref name="path"/> without re-matching
        /// routes. Returns false when an <see cref="OnBeforeNavigate"/> guard refused it — see
        /// <see cref="Push"/>.
        /// </summary>
        public static bool Replace(string path)
        {
            if (AlreadyThere(path))
            {
                // Nothing to do
                return true;
            }

            var toState = StateFromPath(path);

            if (!AllowedToNavigateTo(toState)) return false;

            var openLayers = LayerRoutes.Snapshot();

            _lastState    = _currentState;
            _currentState = toState;
            _entryBase    = null;

            window.history.replaceState(null, "", path);

            LayerRoutes.UrlChanged(openLayers);
            return true;
        }

        /// <summary>
        /// Asks the <see cref="OnBeforeNavigate"/> guard about a navigation that doesn't go
        /// through route matching. Push/Replace skip the matcher, but they are still navigation
        /// as far as a guard is concerned: an app that renders the new view itself after pushing
        /// would otherwise walk straight past a guard that wanted to stop it.
        /// </summary>
        private static bool AllowedToNavigateTo(State toState)
        {
            if (_beforeNavigate is null) return true;

            var isBack = _lastState is object && _lastState.Path == toState.Path;

            return _beforeNavigate(toState, _currentState, isBack: isBack);
        }

        // Push/Replace bypass route matching, so derive the state's Path and Parameters from the pushed
        // path itself - otherwise GetQueryParameters would keep returning the previous route's values and
        // the next SetQueryParameters would resurrect them into the URL.
        private static State StateFromPath(string fullPath)
        {
            var hashIndex  = fullPath.IndexOf('#');
            var hash       = hashIndex >= 0 ? fullPath.Substring(hashIndex + 1) : fullPath;
            var queryStart = hash.IndexOf('?');
            var path       = queryStart >= 0 ? hash.Substring(0, queryStart) : hash;

            var par = new Dictionary<string, string>();

            if (queryStart >= 0)
            {
                ParseQueryInto(hash.Substring(queryStart + 1), par);
            }

            return new State(new Parameters(par), _currentState?.RouteName, path, fullPath);
        }

        private static void ParseQueryInto(string query, Dictionary<string, string> par)
        {
            var queryParts = query.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var qp in queryParts)
            {
                // Split on the first '=' only, so values containing '=' survive intact
                var eq = qp.IndexOf('=');

                if (eq < 0)
                {
                    par[Script.DecodeURIComponent(qp)] = "";
                }
                else if (eq > 0)
                {
                    par[Script.DecodeURIComponent(qp.Substring(0, eq))] = Script.DecodeURIComponent(qp.Substring(eq + 1));
                }
            }
        }

        public static Parameters GetQueryParameters() => _currentState?.Parameters ?? new Parameters();

        public static void SetQueryParameters(Parameters parameters, bool pushToHistory = false)
        {
            if (_currentState is null)
            {
                // No route matched yet, so there is no URL to anchor the query to
                return;
            }

            // Query parameters are only ever read back out of the URL hash (see LocationChanged),
            // so they must be written *into* the hash. This method used to append the query string
            // to the end of the full path, which placed it in the document query string (before the
            // '#') whenever the current route had no hash - for example the home route - a location
            // the router never inspects, so the parameters silently failed to round-trip. Keep
            // everything before the hash untouched and rebuild only the hash's query segment.
            //
            // The base is _currentState.FullPath (the router's own source of truth, which Push/Replace
            // may have set to a relative path), NOT window.location.href - the two are not equivalent.
            var fullPath = _currentState.FullPath ?? "";

            var hashIndex  = fullPath.IndexOf('#');
            var beforeHash = hashIndex >= 0 ? fullPath.Substring(0, hashIndex) : fullPath;
            var hash       = hashIndex >= 0 ? fullPath.Substring(hashIndex) : "";

            var queryStart = hash.IndexOf('?');

            if (queryStart >= 0)
            {
                hash = hash.Substring(0, queryStart);
            }

            var queryString = parameters.ToQueryString();

            if (hash.Length == 0 && queryString.Length > 0)
            {
                // No hash yet (e.g. the home route): give the query a fragment to attach to,
                // otherwise it would fall into the document query string.
                hash = "#";
            }
            else if (hash == "#" && queryString.Length == 0)
            {
                // Clearing the last parameter: drop the now-empty bare '#'.
                hash = "";
            }

            var stateBefore = _currentState;
            _currentState = new State(parameters, _currentState.RouteName, _currentState.Path, beforeHash + hash + queryString);
            _lastState    = stateBefore;

            var openLayers = LayerRoutes.Snapshot();

            _entryBase = null;

            if (pushToHistory)
            {
                window.history.pushState(null, "", _currentState.FullPath);
            }
            else
            {
                window.history.replaceState(null, "", _currentState.FullPath);
            }

            LayerRoutes.UrlChanged(openLayers);
        }

        /// <summary>
        /// Registers something shown over the page - a <see cref="Modal"/>, <see cref="Panel"/>,
        /// <see cref="Drawer"/>, <see cref="Dialog"/> or any other layer - under the name of a query parameter.
        /// From then on the URL and the layer are the same thing: <see cref="OpenLayer"/> or a link carrying
        /// <c>?key=value</c> opens it, Back closes it without re-rendering the page under it, Forward and a
        /// refresh open it again, closing it by hand takes the parameter out, and navigating to another page
        /// closes it.
        /// </summary>
        /// <param name="key">The query parameter; one per layer across the application. Registering it again replaces it.</param>
        /// <param name="create">
        /// Given the parameter's value, returns the layer to show, not yet shown - or null when there is nothing to
        /// show for that value, which takes the parameter out of the URL.
        /// </param>
        public static void RegisterLayer(string key, Func<string, IRoutableLayer> create)
        {
            LayerRoutes.Register(key, value => Task.FromResult(create(value)));
        }

        /// <summary>
        /// <see cref="RegisterLayer(string, Func{string, IRoutableLayer})"/> for a layer that has to load
        /// something before it can be shown. When the URL has moved on by the time it is ready, it is not shown.
        /// </summary>
        public static void RegisterLayerAsync(string key, Func<string, Task<IRoutableLayer>> create)
        {
            LayerRoutes.Register(key, create);
        }

        /// <summary>
        /// Opens a layer registered with <see cref="RegisterLayer"/> over the current page, adding a history
        /// entry for it. Opening the next one under the same name takes the place of the one that is open.
        /// </summary>
        public static void OpenLayer(string key, string value = "")
        {
            NameLayer(key, value);
            LayerRoutes.Open(key, value);
        }

        // The entry a layer added to the history remembers the URL it was added over. Once the layer is closed by
        // hand that entry says the same as the one below it, and Back would seem to do nothing: it is skipped on
        // the way back, and used again by the next layer opened from it. Kept in history.state so it survives a
        // refresh, and here because leaving an entry replaces history.state before anyone is told.
        private static string _entryBase;

        internal static bool CanNameLayers => _currentState is object;

        internal static bool TryGetLayerValue(string key, out string value)
        {
            value = null;
            return _currentState is object && QueryOf(_currentState.FullPath).TryGetValue(key, out value);
        }

        /// <summary>
        /// Puts a layer's name in the URL, unless it is what put the layer on screen.
        /// </summary>
        internal static void NameLayer(string key, string value)
        {
            if (_currentState is null || !IsSettled()) return;

            var alreadyNamed = TryGetLayerValue(key, out var current);

            if (alreadyNamed && current == value) return;

            var fullPath = WithQuery(_currentState.FullPath, key, value);

            // The next thing under the same name is not somewhere new to come back from, and neither is an entry
            // the last layer left behind
            if (alreadyNamed || EntryIsLeftover())
            {
                WriteLayerEntry(fullPath, key, value, _entryBase, push: false);
            }
            else
            {
                WriteLayerEntry(fullPath, key, value, window.location.href, push: true);
            }
        }

        /// <summary>
        /// Takes a layer's name out of the URL, unless its going is what closed the layer.
        /// </summary>
        internal static void UnnameLayer(string key)
        {
            if (!IsSettled() || !TryGetLayerValue(key, out _)) return;

            WriteLayerEntry(WithQuery(_currentState.FullPath, key, null), key, null, _entryBase, push: false);
        }

        private static void WriteLayerEntry(string fullPath, string key, string value, string entryBase, bool push)
        {
            var parameters = _currentState.Parameters?.Clone() ?? new Parameters();

            if (value is null) parameters.Remove(key);
            else parameters.With(key, value);

            _currentState = new State(parameters, _currentState.RouteName, _currentState.Path, fullPath);
            _entryBase    = entryBase;

            // Beside the entry's place in the history (see StampHistoryEntry), which replaceState keeps on its own
            var state = entryBase is null ? null : Script.Write<object>("Object.fromEntries([['tssLayerOver', {0}]])", entryBase);

            // An empty URL would leave the fragment where it is
            if (fullPath.Length == 0) fullPath = window.location.pathname + window.location.search;

            if (push) window.history.pushState(state, "", fullPath);
            else window.history.replaceState(state, "", fullPath);
        }

        private static bool EntryIsLeftover() => _entryBase is object && SameUrl(_entryBase, window.location.href);

        private static void ReadEntryBase()
        {
            _entryBase = Script.Write<string>("(window.history.state && typeof window.history.state.tssLayerOver === 'string') ? window.history.state.tssLayerOver : null");
        }

        // Whether the browser is where the router thinks it is. In between, the URL is somebody else's.
        private static bool IsSettled() => _currentState is object && SameUrl(HashOf(_currentState.FullPath), window.location.hash);

        private static string HashOf(string fullPath)
        {
            var hashIndex = (fullPath ?? "").IndexOf('#');

            return hashIndex < 0 ? "" : fullPath.Substring(hashIndex);
        }

        private static Dictionary<string, string> QueryOf(string fullPath)
        {
            var query      = new Dictionary<string, string>();
            var hash       = HashOf(fullPath);
            var queryStart = hash.IndexOf('?');

            if (queryStart >= 0) ParseQueryInto(hash.Substring(queryStart + 1), query);

            return query;
        }

        // Edits the query in the URL rather than writing out the state's parameters, which also hold what the
        // route captured from its path
        private static string WithQuery(string fullPath, string key, string value)
        {
            fullPath = fullPath ?? "";

            var query = QueryOf(fullPath);

            if (value is null) query.Remove(key);
            else query[key] = value;

            var hashIndex  = fullPath.IndexOf('#');
            var beforeHash = hashIndex >= 0 ? fullPath.Substring(0, hashIndex) : fullPath;
            var hash       = HashOf(fullPath).Split(new[] { '?' }, count: 2)[0];

            if (hash.Length == 0) hash = "#";

            var result = hash + new Parameters(query).ToQueryString();

            return beforeHash + (result == "#" ? "" : result);
        }

        private static bool SamePath(State a, State b) => a is null || b is null || SameUrl((a.Path ?? "").Trim('/'), (b.Path ?? "").Trim('/'));

        // The browser escapes what it is given, so the same place can be written two ways
        private static bool SameUrl(string a, string b) => a == b || Unescape(a) == Unescape(b);

        private static string Unescape(string url)
        {
            try
            {
                return Script.DecodeURIComponent(url);
            }
            catch
            {
                return url;
            }
        }

        /// <summary>
        /// Whether two states show the same page, with nothing between them but which layers are open over it.
        /// </summary>
        private static bool OnlyLayersDiffer(State from, State to)
        {
            if (from is null || !SamePath(from, to)) return false;

            var before = QueryOf(from.FullPath);
            var after  = QueryOf(to.FullPath);

            var changed = before.Keys.Concat(after.Keys).Distinct()
               .Where(k => !before.TryGetValue(k, out var was) || !after.TryGetValue(k, out var now) || was != now)
               .ToArray();

            return changed.Length > 0 && changed.All(LayerRoutes.IsLayerKey);
        }

        public static void ReplaceQueryParameters(Func<Parameters, Parameters> updateFn, bool pushToHistory = false)
        {
            if (_currentState is null)
            {
                // No route matched yet, so there is no URL to anchor the query to
                return;
            }

            var currentParameters = _currentState.Parameters ?? new Parameters();
            var newParameters     = updateFn(currentParameters.Clone());

            if (newParameters.SameAs(currentParameters))
            {
                // Nothing to do
                return;
            }
            SetQueryParameters(newParameters, pushToHistory);
        }

        /// <summary>
        /// Sometimes it is desirable to forcibly rematch the current path as if it was a new location, even if it hasn't changed - depending upon how routing is configured and how views are rendererd according to those routes, this can be useful after
        /// all of the routes have been configured as the callback from the 'Refresh' method. It can also useful if you have a path that you would like to replace with another without performing a redirect that will appear in the browser history; in that
        /// case, call Replace and then this. Note: This is equivalent to calling the Navigate method and with the current window.location.hash value and specifying reload as true.
        /// </summary>
        public static void ForceMatchCurrent() => Navigate(window.location.hash, reload: true);

        /// <summary>
        /// This will navigate the User to the specified path (pushing a new entry in the navigation history stack, so the current page / URL will appear in the browser's back button history) unless the path is that which the browser is already at - this
        /// behaviour may be overridden by setting the optional <paramref name="reload"/> to true (this does not force a reload of the page, it forces a reload of the current view by firing an OnNavigated event whether the specified path is 'new' or not)
        /// </summary>
        public static void Navigate(string path, bool reload = false)
        {
            if (_onWillNavigate is object)
            {
                if (!_onWillNavigate(path)) return;
            }

            var windowLocationSaysAlreadyThere = AlreadyThere(path);

            if (reload)
            {
                ExecuteTheNavigation();
                return;
            }

            var currentStateSaysAlreadyThere = AlreadyThere(_currentState?.FullPath, path);

            if (windowLocationSaysAlreadyThere || currentStateSaysAlreadyThere)
            {
                // Nothing to do - we're already at the right point and we're not forcing a reload
                return;
            }

            ExecuteTheNavigation();

            void ExecuteTheNavigation()
            {
                if (!windowLocationSaysAlreadyThere)
                {
                    // If the window.location doesn't indicate that we're already at the desired path then update that and the "locationchange" event listener will fire off the LocationChanged method
                    window.location.href = path;

                    return;
                }

                // If the window.location DOES indicate that we're already at the desired path then changing the path isn't going to do anything, so we'll have to force the LocationChanged call ourselves
                LocationChanged(allowCallbackEvenIfLocationUnchanged: reload, trigger: "navigate");
            }
        }

        private static bool AlreadyThere(string path)
        {
            return window.location.href == path || window.location.hash == path;
        }

        private static bool AlreadyThere(string candidatePath, string hashOrPath)
        {
            if (string.IsNullOrEmpty(candidatePath)) return false;

            if (candidatePath == hashOrPath) return true;

            if (hashOrPath.StartsWith("#") || candidatePath.StartsWith("#"))
            {
                var ix1 = candidatePath.IndexOf('#');
                var ix2 = hashOrPath.IndexOf('#');

                if (ix1 < 0 && ix2 < 0) return false;

                return candidatePath.Substring(ix1) == hashOrPath.Substring(ix2);
            }

            return false;
        }

        private static string LowerCasePath(string path)
        {
            var  sb          = new StringBuilder();
            bool inParameter = false;

            foreach (var c in path)
            {
                if (c == ':')
                {
                    inParameter = true;
                    sb.Append(':');
                }
                else if (c == '/')
                {
                    inParameter = false;
                    sb.Append('/');
                }
                else
                {
                    if (inParameter) sb.Append(c);
                    else sb.Append(char.ToLower(c));
                }
            }
            return sb.ToString();
        }

        public static void Register(string uniqueIdentifier, string path, Func<Parameters, Task> actionTask)
        {
            Register(uniqueIdentifier, path, (p) => actionTask(p).FireAndForget());
        }

        public static void Register(string uniquePath, Action<Parameters> action)
        {
            Register(uniquePath, uniquePath, action);
        }

        public static void Register(string uniquePath, Func<Parameters, bool> action)
        {
            Register(uniquePath, uniquePath, action, replace: false);
        }

        public static void Register(string uniquePath, Func<Parameters, Task> actionTask)
        {
            Register(uniquePath, uniquePath, (p) => actionTask(p).FireAndForget());
        }

        public static void Register(string uniqueIdentifier, string path, Action<Parameters> action, bool replace = false)
        {
            Register(uniqueIdentifier, path, (p) =>
            {
                action(p);
                return true;
            }, replace);
        }

        public static void Register(string uniqueIdentifier, string path, Func<Parameters, bool> action, bool replace = false)
        {
            path = path.Trim();
            if (path.StartsWith("#")) path  = path.TrimStart('#');
            if (!path.StartsWith("/")) path = "/" + path;

            uniqueIdentifier = uniqueIdentifier.ToLower();

            if (_registedRoutesMappedToActions.ContainsKey(uniqueIdentifier) && !replace)
            {
                // 2020-02-12 DWR: The last thing that the Mosaik App class does is register default routes - this means that the default routes are declared after any routes custom to the current app and this means that it
                // wouldn't be possible to have custom home pages (for example).. unless we ignore any repeat calls that specify the same uniqueIdentifier. Ignoring them allows the current app to specify a "home" route and
                // for the "home" route in the DefaultRouting.Initialize to then be ignored.
                return;
            }

            var lowerCaseID = $"path-{uniqueIdentifier}";
            var upperCaseID = $"PATH-{uniqueIdentifier.ToUpper()}";

            _paths.Remove(uniqueIdentifier);
            _paths.Remove(lowerCaseID);
            _paths.Remove(upperCaseID);
            _registedRoutesMappedToActions.Remove(uniqueIdentifier);
            _registedRoutesMappedToActions.Remove(lowerCaseID);
            _registedRoutesMappedToActions.Remove(upperCaseID);

            var lowerCasePath = LowerCasePath(path);

            if (path != lowerCasePath)
            {
                _registedRoutesMappedToActions[lowerCaseID] = action;
                _paths[lowerCaseID]                         = lowerCasePath;
            }

            _registedRoutesMappedToActions[uniqueIdentifier] = action;
            _paths[uniqueIdentifier]                         = path;

            Refresh();
        }

        public static void Refresh(Action onDone = null)
        {
            if (!_initialized)
                return;

            _routesToTryMatchingOnLocationChanged.Clear();

            foreach (var kv in _paths)
            {
                _routesToTryMatchingOnLocationChanged.Add(new Route(kv.Key, kv.Value, _registedRoutesMappedToActions[kv.Key]));
            }

            onDone?.Invoke();
        }

        public static bool Exists(string hashRoute)
        {
            hashRoute = hashRoute.Split(new[] { '?' }, count: 2).First();
            return _paths.Values.Contains(hashRoute);
        }

        /// <summary>
        /// Back closes what is open over the page, and returns to the entry it left, whose page is still on screen. What is
        /// not saved is for the guard to ask about, on the way that leads there.
        /// </summary>
        private static bool CloseTopmostInstead(int moved, HTMLElement[] blocking)
        {
            if (moved >= 0 || blocking.Length == 0 || UnsavedChangesGuard.HasUnsaved || !Layers.CanClose(blocking[0])) return false;

            _returning     = true;
            _closeOnReturn = blocking[0];
            window.history.go(-moved);
            return true;
        }

        private static void LocationChanged(bool allowCallbackEvenIfLocationUnchanged, string trigger)
        {
            var moved = Layers.CloseOnNavigation ? StampHistoryEntry() : 0;

            var cameFromLeftover = _entryBase is object && _currentState is object && SameUrl(HashOf(_entryBase), HashOf(_currentState.FullPath));

            ReadEntryBase();

            if (_returning)
            {
                _returning = false;

                var layer = _closeOnReturn;
                _closeOnReturn = null;

                if (layer is object) Layers.TryClose(layer);
                return;
            }

            var blocking = Layers.CloseOnNavigation ? Layers.Blocking() : new HTMLElement[0];

            if (cameFromLeftover && trigger == "popstate" && !EntryIsLeftover() && _currentState is object && SameUrl(HashOf(_currentState.FullPath), window.location.hash))
            {
                // Back from what a closed layer left behind, onto the page it was opened over: nothing the user
                // can see has happened, so go where they meant to
                if (!CloseTopmostInstead(moved, blocking)) window.history.back();
                return;
            }

            var currentPathFromHash = (window.location.hash ?? "");

            if (_transformRoute is object)
            {
                currentPathFromHash = _transformRoute(currentPathFromHash);
            }

            if (!allowCallbackEvenIfLocationUnchanged && (_currentState is object))
            {
                if (AlreadyThere(_currentState.FullPath, currentPathFromHash))
                {
                    return;
                }
            }

            if (CloseTopmostInstead(moved, blocking)) return;

            //The call to AlreadyThere above expects the hash to be still in the URL, so we only remove it here
            currentPathFromHash = currentPathFromHash.TrimStart('#');

            var p = currentPathFromHash.Split(new[] { '?' }, count: 2); // Do not remove empty entries, as we need the empty entry in the array

            var hash = (p.Length == 0) ? "" : p[0];

            var par   = new Dictionary<string, string>();
            var parts = hash.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var r in _routesToTryMatchingOnLocationChanged)
            {
                par.Clear();

                if (!r.IsMatch(parts, par))
                    continue;

                if (p.Length > 1)
                {
                    ParseQueryInto(p[1], par);
                }

                var toState = new State(
                    parameters: new Parameters(par),
                    path: hash,
                    fullPath: window.location.href,
                    routeName: r.Name
                );

                var openLayers = LayerRoutes.Snapshot();

                if (!allowCallbackEvenIfLocationUnchanged && OnlyLayersDiffer(_currentState, toState))
                {
                    // The page is the one already showing, so neither the guard nor the route has anything to say
                    _currentState = toState;
                    LayerRoutes.UrlChanged(openLayers);
                    return;
                }

                var isBack = (_lastState is object && _lastState.Path == toState.Path);

                if ((_beforeNavigate is null) || _beforeNavigate(toState, _currentState, isBack: isBack))
                {
                    // Allowed to navigate - do it!
                    var oldState = _currentState;
                    _currentState = toState;

                    if (r.Activate(toState.Parameters))
                    {
                        // Those of the page that was left, not what the new one opened as it was shown. The same page
                        // with other parameters is not left.
                        if (oldState is object && oldState.Path != toState.Path)
                        {
                            foreach (var layer in blocking) Layers.TryClose(layer);
                        }

                        Navigated?.Invoke(toState, oldState);
                        _lastState = oldState;

                        LayerRoutes.UrlChanged(openLayers);
                    }
                    else
                    {
                        _currentState = oldState;

                        // New route was matched but refused to activate, so revert the current URL back to the "current state" (ie. the last state that was matched before this navigation attempt)
                        if ((_currentState is object) && !string.IsNullOrEmpty(_currentState.FullPath))
                        {
                            window.location.href = _currentState.FullPath;
                        }
                    }
                }
                else
                {
                    // New route was matched but onBeforeNavigate denied navigation, so revert the current URL back to the "current state" (ie. the last state that was matched before this navigation attempt)
                    if ((_currentState is object) && !string.IsNullOrEmpty(_currentState.FullPath))
                    {
                        window.location.href = _currentState.FullPath;
                    }
                }
                return;
            }

            // If we got here without any of the routes being matched then it means we couldn't match the new URL
            NotMatched?.Invoke(parts);
        }

        public sealed class State
        {
            public State(string fullPath) : this(null, null, null, fullPath) { }
            public State(Parameters parameters, string routeName, string path, string fullPath)
            {
                Parameters = parameters;
                RouteName  = routeName;
                Path       = path;
                FullPath   = fullPath;
            }

            public Parameters Parameters { get; }
            public string     RouteName  { get; }
            public string     Path       { get; }
            public string     FullPath   { get; }

            public State WithFullPath(string fullPath) => new State(Parameters, RouteName, Path, fullPath);
        }

        private sealed class RoutePart
        {
            public RoutePart(string path)
            {
                Path         = path;
                IsVariable   = path.StartsWith(":");
                VariableName = IsVariable ? path.TrimStart(':') : "";
            }

            public string Path         { get; }
            public bool   IsVariable   { get; }
            public string VariableName { get; }

            public bool IsMatch(string pathPart, out string capturedVariable)
            {
                if (IsVariable)
                {
                    capturedVariable = pathPart;
                    return true;
                }
                else
                {
                    capturedVariable = null;
                    return string.Equals(pathPart, Path, StringComparison.InvariantCultureIgnoreCase);
                }
            }
        }

        private sealed class Route
        {
            private readonly RoutePart[]            _parts;
            private readonly Func<Parameters, bool> _action;
            public Route(string name, string path, Func<Parameters, bool> action)
            {
                Name = name;
                Path = path;

                _parts  = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Select(p => new RoutePart(p)).ToArray();
                _action = action;
            }

            public string Name { get; }
            public string Path { get; }

            public bool IsMatch(string[] parts, Dictionary<string, string> parameters)
            {
                if (parts.Length == _parts.Length)
                {
                    var isMatch = true;

                    for (var i = 0; i < _parts.Length; i++)
                    {
                        isMatch &= _parts[i].IsMatch(parts[i], out var variable);

                        if (isMatch && _parts[i].IsVariable)
                        {
                            parameters.Add(_parts[i].VariableName, variable);
                        }

                        if (!isMatch)
                        {
                            return false;
                        }
                    }

                    return isMatch;
                }
                else
                {
                    return false;
                }
            }

            public bool Activate(Parameters parameters) => _action(parameters);
        }
    }
}