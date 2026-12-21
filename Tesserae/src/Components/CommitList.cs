using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>What a commit's checks (CI, a policy, a review) say, drawn as an icon beside it.</summary>
    public enum CommitCheckState
    {
        /// <summary>No checks: nothing is drawn.</summary>
        None,
        /// <summary>Checks are still running.</summary>
        Pending,
        /// <summary>Every check passed.</summary>
        Success,
        /// <summary>At least one check failed.</summary>
        Failure
    }

    /// <summary>One commit in a <see cref="CommitList"/>.</summary>
    [Transpose.Name("tss.CommitListEntry")]
    public sealed class CommitListEntry
    {
        /// <summary>Creates an entry for commit <paramref name="sha"/>, written by <paramref name="author"/> at <paramref name="time"/>.</summary>
        public CommitListEntry(string sha, string message, string author, DateTime time)
        {
            Sha     = sha ?? "";
            Message = message ?? "";
            Author  = author ?? "";
            Time    = time;
        }

        /// <summary>The full commit id; the list shows its first seven characters and copies all of it.</summary>
        public string Sha { get; set; }

        /// <summary>The whole commit message: the first line is the title, the rest is shown when the row is expanded.</summary>
        public string Message { get; set; }

        /// <summary>The author's display name.</summary>
        public string Author { get; set; }

        /// <summary>The address of the author's picture; without one the avatar shows initials.</summary>
        public string AuthorAvatar { get; set; }

        /// <summary>When the commit was made; it decides the day group too.</summary>
        public DateTime Time { get; set; }

        /// <summary>True when the commit's signature was verified.</summary>
        public bool IsVerified { get; set; }

        /// <summary>What the commit's checks say.</summary>
        public CommitCheckState Checks { get; set; }

        /// <summary>The tooltip of the checks icon ("3 of 4 checks passed").</summary>
        public string ChecksText { get; set; }

        /// <summary>Branch and tag names that point at this commit, drawn as small labels after the title.</summary>
        public string[] Refs { get; set; }

        /// <summary>Anything the application wants to find again in a callback.</summary>
        public object Data { get; set; }

        /// <summary>Sets the author's picture.</summary>
        public CommitListEntry WithAvatar(string url)
        {
            AuthorAvatar = url;
            return this;
        }

        /// <summary>Marks the signature verified.</summary>
        public CommitListEntry Verified(bool verified = true)
        {
            IsVerified = verified;
            return this;
        }

        /// <summary>Sets what the commit's checks say, and the tooltip that explains it.</summary>
        public CommitListEntry WithChecks(CommitCheckState state, string text = null)
        {
            Checks     = state;
            ChecksText = text;
            return this;
        }

        /// <summary>Sets the branch and tag names that point at this commit.</summary>
        public CommitListEntry WithRefs(params string[] refs)
        {
            Refs = refs;
            return this;
        }

        /// <summary>Attaches application data, handed back in the callbacks.</summary>
        public CommitListEntry WithData(object data)
        {
            Data = data;
            return this;
        }

        /// <summary>The first line of the message.</summary>
        public string Title
        {
            get
            {
                var newLine = Message.IndexOf('\n');
                return (newLine < 0 ? Message : Message.Substring(0, newLine)).Trim();
            }
        }

        /// <summary>The message after its first line, trimmed; empty when there is none.</summary>
        public string Body
        {
            get
            {
                var newLine = Message.IndexOf('\n');
                return newLine < 0 ? "" : Message.Substring(newLine + 1).Trim();
            }
        }

        /// <summary>The first seven characters of the id.</summary>
        public string ShortSha => Sha.Length > 7 ? Sha.Substring(0, 7) : Sha;
    }

    /// <summary>
    /// A repository's history, as a code host draws it: commits grouped by the day they were made ("Commits on Dec 10, 2026"),
    /// each row with its title, the author, how long ago, the short id with a copy button, optional verified and checks
    /// badges and an optional "browse the files at this commit" action. The body of a message opens under its title.
    /// <para>
    /// Commits are added newest first, a page at a time: <see cref="Add(IEnumerable{CommitListEntry})"/> appends, joining
    /// the last day group when the page continues it, and <see cref="LoadMore"/> asks for the next page from a button or,
    /// with <c>onScroll</c>, when the end of the list scrolls into view. Nothing already drawn is touched by either.
    /// </para>
    /// <para>
    /// The arrow keys move between commits. On a narrow container (under 600px) the id and actions wrap under the title.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.CommitList")]
    public sealed class CommitList : IComponent
    {
        private readonly HTMLElement _root;
        private readonly HTMLElement _header;
        private readonly HTMLElement _groups;
        private readonly HTMLElement _footer;
        private readonly HTMLElement _empty;

        private readonly List<CommitListEntry> _entries = new List<CommitListEntry>();
        private readonly List<HTMLElement>     _titles  = new List<HTMLElement>();

        private HTMLElement _lastGroupRows;
        private DateTime    _lastGroupDay;

        private Func<CommitListEntry, string> _href;
        private Func<CommitListEntry, string> _authorHref;
        private Func<CommitListEntry, string> _browseHref;
        private Action<CommitListEntry>       _onOpen;
        private Action<CommitListEntry>       _onBrowse;
        private Action<CommitListEntry>       _onCopy;
        private Func<DateTime, string>        _timeFormatter;
        private Func<DateTime, string>        _groupTitle;
        private DateTime?                     _now;

        private Func<Task<IEnumerable<CommitListEntry>>> _loadMore;
        private bool                                     _loadOnScroll;
        private bool                                     _loadingMore;
        private Button                                   _moreButton;
        private IntersectionObserver                     _observer;
        private int                                      _active;

        /// <summary>Creates an empty commit list.</summary>
        public CommitList()
        {
            _header = Div(Att("tss-commitlist-header"));
            _groups = Div(Att("tss-commitlist-groups"));
            _footer = Div(Att("tss-commitlist-footer"));
            _empty  = Div(Att("tss-commitlist-empty", text: "No commits".t()));
            _root   = Div(Att("tss-commitlist"), _header, _groups, _empty, _footer);

            _header.style.display = "none";
            _footer.style.display = "none";

            _groups.addEventListener("keydown", e => OnKeyDown((KeyboardEvent)e));
        }

        /// <summary>The commits, in the order they are shown.</summary>
        public IReadOnlyList<CommitListEntry> Items => _entries;

        /// <summary>Appends commits (newest first). A commit made on the day of the last group joins it.</summary>
        public CommitList Add(IEnumerable<CommitListEntry> entries)
        {
            if (entries is null) return this;

            foreach (var entry in entries)
            {
                if (entry is null) continue;

                var day = entry.Time.Date;

                if (_lastGroupRows is null || day != _lastGroupDay)
                {
                    _lastGroupDay  = day;
                    _lastGroupRows = Div(Att("tss-commitlist-rows", role: "list"));
                    var title      = document.createElement("h3");
                    title.className   = "tss-commitlist-day-title";
                    title.textContent = _groupTitle is object ? _groupTitle(day) : t($"Commits on {day.ToString("MMM d, yyyy")}");

                    _groups.appendChild(Section(Att("tss-commitlist-day"),
                        Div(Att("tss-commitlist-day-head"), I(UIcons.CodeCommit, cssClass: "tss-commitlist-day-icon"), title),
                        _lastGroupRows));
                }

                _entries.Add(entry);
                _lastGroupRows.appendChild(CreateRow(entry));
            }

            _empty.style.display = _entries.Count == 0 ? "" : "none";
            UpdateTabStop();
            return this;
        }

        /// <summary>Appends commits (newest first).</summary>
        public CommitList Add(params CommitListEntry[] entries) => Add((IEnumerable<CommitListEntry>)entries);

        /// <summary>Removes every commit; the next <see cref="Add(IEnumerable{CommitListEntry})"/> starts afresh.</summary>
        public CommitList Clear()
        {
            while (_groups.lastChild is object) _groups.removeChild(_groups.lastChild);
            _entries.Clear();
            _titles.Clear();
            _lastGroupRows       = null;
            _active              = 0;
            _empty.style.display = "";
            return this;
        }

        /// <summary>Puts a component above the list: a branch picker, a path filter, an author filter. Null removes it.</summary>
        public CommitList Header(IComponent header)
        {
            while (_header.lastChild is object) _header.removeChild(_header.lastChild);

            if (header is object)
            {
                _header.appendChild(header.Render());
                _header.style.display = "";
            }
            else
            {
                _header.style.display = "none";
            }

            return this;
        }

        /// <summary>Makes each title (and the short id) a link to the commit at the address this returns. Set it before adding commits.</summary>
        public CommitList Href(Func<CommitListEntry, string> href)
        {
            _href = href;
            return this;
        }

        /// <summary>Called when a commit is opened from its title or id. With <see cref="Href"/> the browser also follows the link.</summary>
        public CommitList OnOpen(Action<CommitListEntry> onOpen)
        {
            _onOpen = onOpen;
            return this;
        }

        /// <summary>Makes the author's name a link. Set it before adding commits.</summary>
        public CommitList AuthorHref(Func<CommitListEntry, string> href)
        {
            _authorHref = href;
            return this;
        }

        /// <summary>Adds a "browse the files at this commit" link to each row. Set it before adding commits.</summary>
        public CommitList BrowseHref(Func<CommitListEntry, string> href)
        {
            _browseHref = href;
            return this;
        }

        /// <summary>Adds a "browse the files at this commit" button to each row. Set it before adding commits.</summary>
        public CommitList OnBrowse(Action<CommitListEntry> onBrowse)
        {
            _onBrowse = onBrowse;
            return this;
        }

        /// <summary>Called after a commit id was copied, to show a toast of the application's own, say.</summary>
        public CommitList OnCopy(Action<CommitListEntry> onCopy)
        {
            _onCopy = onCopy;
            return this;
        }

        /// <summary>The clock the relative times are measured against. Defaults to the current time. Set it before adding commits.</summary>
        public CommitList Now(DateTime now)
        {
            _now = now;
            return this;
        }

        /// <summary>Replaces "3 days ago" with the application's own wording. Set it before adding commits.</summary>
        public CommitList TimeFormatter(Func<DateTime, string> formatter)
        {
            _timeFormatter = formatter;
            return this;
        }

        /// <summary>Replaces "Commits on Dec 10, 2026" with the application's own wording. Set it before adding commits.</summary>
        public CommitList GroupTitle(Func<DateTime, string> title)
        {
            _groupTitle = title;
            return this;
        }

        /// <summary>The text shown when there are no commits.</summary>
        public CommitList EmptyMessage(string text)
        {
            _empty.textContent = text ?? "";
            return this;
        }

        /// <summary>What is shown when there are no commits, such as an <see cref="EmptyState"/> with an action.</summary>
        public CommitList WithEmptyMessage(Func<IComponent> emptyMessageGenerator)
        {
            if (emptyMessageGenerator is null) throw new ArgumentNullException(nameof(emptyMessageGenerator));

            _empty.textContent = "";
            _empty.appendChild(emptyMessageGenerator().Render());
            return this;
        }

        /// <summary>
        /// Asks <paramref name="next"/> for the next page of commits from a "Load more" button, and also when the end of
        /// the list scrolls into view when <paramref name="onScroll"/> is true. A page that comes back empty ends the list.
        /// </summary>
        public CommitList LoadMore(Func<Task<IEnumerable<CommitListEntry>>> next, bool onScroll = false)
        {
            _loadMore     = next;
            _loadOnScroll = onScroll;

            while (_footer.lastChild is object) _footer.removeChild(_footer.lastChild);

            if (next is null)
            {
                _footer.style.display = "none";
                return this;
            }

            _moreButton = Button("Load more".t()).OnClickSpinWhile(() => LoadNextAsync());
            _footer.appendChild(_moreButton.Render());
            _footer.style.display = "";

            if (onScroll)
            {
                if (_observer is null)
                {
                    _observer = new IntersectionObserver((observed, _) =>
                    {
                        foreach (var entry in observed)
                        {
                            if (entry.isIntersecting && !_loadingMore) _moreButton.Render().click();
                        }
                    });
                }

                _observer.observe(_footer);
            }

            return this;
        }

        /// <summary>Says there are no more commits: removes the "Load more" button.</summary>
        public CommitList NoMore()
        {
            if (_observer is object) _observer.unobserve(_footer);
            _loadMore             = null;
            _footer.style.display = "none";
            return this;
        }

        /// <inheritdoc />
        public HTMLElement Render() => _root;

        private async Task LoadNextAsync()
        {
            if (_loadMore is null || _loadingMore) return;
            _loadingMore = true;

            try
            {
                var page  = await _loadMore();
                var count = _entries.Count;
                Add(page);
                if (_entries.Count == count) NoMore();
            }
            finally
            {
                _loadingMore = false;
            }

            // Still in view after a short page: an observer only reports changes, so ask again once the rows are laid out
            if (_loadOnScroll && _loadMore is object)
            {
                _observer.unobserve(_footer);
                _observer.observe(_footer);
            }
        }

        private HTMLElement CreateRow(CommitListEntry entry)
        {
            var href = _href?.Invoke(entry);

            var title = A(Att("tss-commitlist-title", text: entry.Title.Length > 0 ? entry.Title : "(no message)".t()));
            title.tabIndex = -1;
            if (href is object) title.href = href;
            else title.setAttribute("role", "button");
            title.addEventListener("click", e => OnOpen(entry, title, (MouseEvent)e));
            _titles.Add(title);

            var titleLine = Div(Att("tss-commitlist-title-line"), title);

            HTMLElement body = null;

            if (entry.Body.Length > 0)
            {
                body = Pre(Att("tss-commitlist-body"));
                body.textContent   = entry.Body;
                body.style.display = "none";

                var toggle = Button(Att("tss-commitlist-toggle", type: "button", text: "…"));
                toggle.setAttribute("aria-expanded", "false");
                toggle.setAttribute("aria-label", "Show the full message".t());
                toggle.title = "Show the full message".t();

                toggle.onclick = _ =>
                {
                    var open = body.style.display == "none";
                    body.style.display = open ? "" : "none";
                    toggle.setAttribute("aria-expanded", open ? "true" : "false");
                };

                titleLine.appendChild(toggle);
            }

            if (entry.Refs is object)
            {
                foreach (var name in entry.Refs)
                {
                    if (!string.IsNullOrEmpty(name)) titleLine.appendChild(Span(Att("tss-commitlist-ref", text: name)));
                }
            }

            var avatar = Avatar(entry.AuthorAvatar, Initials(entry.Author)).Size(AvatarSize.XSmall).Render();
            avatar.classList.add("tss-commitlist-avatar");
            avatar.setAttribute("aria-hidden", "true");

            var authorHref = _authorHref?.Invoke(entry);
            var author     = authorHref is object ? (HTMLElement)A(Att("tss-commitlist-author", href: authorHref, text: entry.Author)) : Span(Att("tss-commitlist-author", text: entry.Author));

            var time = document.createElement("time");
            time.className   = "tss-commitlist-time";
            time.textContent = _timeFormatter is object ? _timeFormatter(entry.Time) : RelativeTime.Format(entry.Time, _now ?? DateTime.Now);
            time.setAttribute("datetime", RelativeTime.Iso(entry.Time));
            time.title = RelativeTime.Absolute(entry.Time);

            var meta = Div(Att("tss-commitlist-meta"), avatar, author, Span(Att("tss-commitlist-verb", text: "committed".t())), time);

            var main = Div(Att("tss-commitlist-main"), titleLine);
            if (body is object) main.appendChild(body);
            main.appendChild(meta);

            var side = Div(Att("tss-commitlist-side"));

            if (entry.IsVerified)
            {
                var verified = Badge("Verified".t()).Success().Outline().Render();
                verified.classList.add("tss-commitlist-verified");
                side.appendChild(verified);
            }

            if (entry.Checks != CommitCheckState.None) side.appendChild(ChecksIcon(entry));

            var sha = href is object ? (HTMLElement)A(Att("tss-commitlist-sha", href: href, text: entry.ShortSha)) : Span(Att("tss-commitlist-sha", text: entry.ShortSha));
            sha.title = entry.Sha;
            if (href is object) sha.addEventListener("click", e => OnOpen(entry, sha, (MouseEvent)e));

            var copy = IconButton(UIcons.Copy, "Copy the full commit id".t(), "tss-commitlist-copy");
            copy.onclick = _ => CopySha(entry, copy);

            side.appendChild(Div(Att("tss-commitlist-shagroup"), sha, copy));

            var browseHref = _browseHref?.Invoke(entry);

            if (browseHref is object || _onBrowse is object)
            {
                var label = "Browse the files at this commit".t();
                HTMLElement browse;

                if (browseHref is object)
                {
                    browse = A(Att("tss-commitlist-action tss-commitlist-browse", href: browseHref), I(UIcons.CodeSimple));
                    browse.setAttribute("aria-label", label);
                    Raw(browse).Tooltip(label);
                }
                else
                {
                    browse = IconButton(UIcons.CodeSimple, label, "tss-commitlist-browse");
                }

                if (_onBrowse is object) browse.addEventListener("click", _ => _onBrowse(entry));
                side.appendChild(browse);
            }

            var row = Div(Att("tss-commitlist-row", role: "listitem"), main, side);
            row.setAttribute("data-sha", entry.Sha);
            return row;
        }

        private static HTMLElement IconButton(UIcons icon, string label, string cls)
        {
            var button = Button(Att("tss-commitlist-action " + cls, type: "button"), I(icon));
            button.setAttribute("aria-label", label);
            Raw(button).Tooltip(label);
            return button;
        }

        private static HTMLElement ChecksIcon(CommitListEntry entry)
        {
            UIcons icon;
            string label;
            string cls;

            switch (entry.Checks)
            {
                case CommitCheckState.Pending: icon = UIcons.CircleSmall; label = "Checks are running".t(); cls = "tss-commitlist-checks-pending"; break;
                case CommitCheckState.Success: icon = UIcons.Check;       label = "All checks passed".t();  cls = "tss-commitlist-checks-success"; break;
                default:                       icon = UIcons.Cross;       label = "Some checks failed".t(); cls = "tss-commitlist-checks-failure"; break;
            }

            if (!string.IsNullOrEmpty(entry.ChecksText)) label = entry.ChecksText;

            var element = Span(Att("tss-commitlist-checks " + cls, role: "img"), I(icon));
            element.setAttribute("aria-label", label);
            Raw(element).Tooltip(label);
            return element;
        }

        private void CopySha(CommitListEntry entry, HTMLElement button)
        {
            Clipboard.Copy(entry.Sha, showMessage: false);
            button.classList.add("tss-commitlist-copied");

            var icon = button.querySelector("i") as HTMLElement;
            var was  = icon?.className;
            if (icon is object) icon.className = Tesserae.Icon.Transform(UIcons.Check, UIconsWeight.Regular);

            window.setTimeout(_ =>
            {
                button.classList.remove("tss-commitlist-copied");
                if (icon is object) icon.className = was;
            }, 1500);

            _onCopy?.Invoke(entry);
        }

        private void OnOpen(CommitListEntry entry, HTMLElement link, MouseEvent e)
        {
            SetActive(_titles.IndexOf(link));

            if (link.hasAttribute("href") && (e.ctrlKey || e.metaKey || e.shiftKey || e.button == 1)) return;
            _onOpen?.Invoke(entry);
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            var target = e.target as HTMLElement;
            if (target is null || !target.classList.contains("tss-commitlist-title")) return;

            var current = _titles.IndexOf(target);
            if (current < 0) return;

            switch (e.key)
            {
                case "ArrowDown": FocusTitle(current + 1);      break;
                case "ArrowUp":   FocusTitle(current - 1);      break;
                case "Home":      FocusTitle(0);                break;
                case "End":       FocusTitle(_titles.Count - 1); break;
                case "Enter":
                case " ":
                    if (target.hasAttribute("href")) return;
                    _onOpen?.Invoke(_entries[current]);
                    break;
                default: return;
            }

            e.preventDefault();
        }

        private void FocusTitle(int index)
        {
            if (_titles.Count == 0) return;
            if (index < 0) index = 0;
            if (index >= _titles.Count) index = _titles.Count - 1;

            SetActive(index);
            _titles[index].focus();
        }

        private void SetActive(int index)
        {
            if (index < 0) return;
            if (_active < _titles.Count) _titles[_active].tabIndex = -1;
            _active = index;
            UpdateTabStop();
        }

        private void UpdateTabStop()
        {
            if (_titles.Count == 0) return;
            if (_active >= _titles.Count) _active = 0;
            _titles[_active].tabIndex = 0;
        }

        private static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var parts = name.Trim().Split(' ');
            var first = parts[0].Substring(0, 1);
            return parts.Length > 1 && parts[parts.Length - 1].Length > 0 ? (first + parts[parts.Length - 1].Substring(0, 1)).ToUpper() : first.ToUpper();
        }
    }
}
