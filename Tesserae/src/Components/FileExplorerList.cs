using System;
using System.Collections.Generic;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// One row of a <see cref="FileExplorerList"/>: a folder or a file of a repository, with the last commit that touched
    /// it. Everything but the name is optional; set what the server knows and leave the rest.
    /// </summary>
    [Transpose.Name("tss.FileExplorerEntry")]
    public sealed class FileExplorerEntry
    {
        /// <summary>Creates an entry named <paramref name="name"/>: a folder when <paramref name="isFolder"/> is true, a file otherwise.</summary>
        public FileExplorerEntry(string name, bool isFolder = false)
        {
            Name     = name ?? "";
            IsFolder = isFolder;
        }

        /// <summary>The file or folder name, without its path.</summary>
        public string Name { get; set; }

        /// <summary>True for a folder (drawn first, with a folder icon).</summary>
        public bool IsFolder { get; set; }

        /// <summary>The message of the last commit that changed this entry; only its first line is shown.</summary>
        public string Message { get; set; }

        /// <summary>When that commit was made; shown relative to <see cref="FileExplorerList.Now(DateTime)"/>.</summary>
        public DateTime? Time { get; set; }

        /// <summary>The size in bytes, shown when the list has <see cref="FileExplorerList.ShowSize"/> on.</summary>
        public long? Size { get; set; }

        /// <summary>True for a submodule: drawn with its own icon, sorted with the folders.</summary>
        public bool IsSubmodule { get; set; }

        /// <summary>True for a symbolic link.</summary>
        public bool IsSymlink { get; set; }

        /// <summary>Where a symbolic link points, or the commit a submodule is pinned to; shown after the name.</summary>
        public string Target { get; set; }

        /// <summary>An icon that replaces the one the entry's kind would get.</summary>
        public UIcons? Icon { get; set; }

        /// <summary>Anything the application wants to find again in a callback (a path, a blob id).</summary>
        public object Data { get; set; }

        /// <summary>Sets the last commit that changed this entry.</summary>
        public FileExplorerEntry WithCommit(string message, DateTime? time)
        {
            Message = message;
            Time    = time;
            return this;
        }

        /// <summary>Sets the size in bytes.</summary>
        public FileExplorerEntry WithSize(long bytes)
        {
            Size = bytes;
            return this;
        }

        /// <summary>Marks the entry a submodule, pinned to <paramref name="commit"/> (shown after the name when given).</summary>
        public FileExplorerEntry Submodule(string commit = null)
        {
            IsSubmodule = true;
            Target      = commit;
            return this;
        }

        /// <summary>Marks the entry a symbolic link to <paramref name="target"/>.</summary>
        public FileExplorerEntry Symlink(string target = null)
        {
            IsSymlink = true;
            Target    = target;
            return this;
        }

        /// <summary>Replaces the icon the entry's kind would get.</summary>
        public FileExplorerEntry SetIcon(UIcons icon)
        {
            Icon = icon;
            return this;
        }

        /// <summary>Attaches application data, handed back in the callbacks.</summary>
        public FileExplorerEntry WithData(object data)
        {
            Data = data;
            return this;
        }

        /// <summary>The first line of <see cref="Message"/>.</summary>
        public string MessageTitle
        {
            get
            {
                if (string.IsNullOrEmpty(Message)) return "";
                var newLine = Message.IndexOf('\n');
                return (newLine < 0 ? Message : Message.Substring(0, newLine)).Trim();
            }
        }

        internal bool SortsAsFolder => IsFolder || IsSubmodule;
    }

    /// <summary>
    /// The listing of one folder of a repository, as a code host draws it: a row per folder and file, with an icon, the name,
    /// the message of the last commit that changed it and how long ago that was. Folders come first, names in natural
    /// order (<c>file2</c> before <c>file10</c>).
    /// <para>
    /// Rows are links when <see cref="Href"/> is given (so they open in a new tab when asked to) and otherwise call
    /// <see cref="OnOpen"/>; a click anywhere on the row opens it. The arrow keys, Home / End and Page Up / Down move between
    /// rows, typing a name jumps to it, Enter opens. Above the rows is a <see cref="Header"/> slot for the path or the latest
    /// commit; a README below the list is the application's to draw.
    /// </para>
    /// <para>
    /// Rows are plain elements drawn a page at a time as the list scrolls into view, so a folder of thousands of entries
    /// costs what is on screen. On a narrow container (under 560px) the commit message is hidden.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.FileExplorerList")]
    public sealed class FileExplorerList : IComponent
    {
        private const int PAGE_SIZE = 150;

        private readonly HTMLElement _root;
        private readonly HTMLElement _header;
        private readonly HTMLElement _rows;
        private readonly HTMLElement _more;
        private readonly HTMLElement _empty;

        private readonly List<Row>                _drawnOrder = new List<Row>();
        private readonly List<FileExplorerEntry>  _entries    = new List<FileExplorerEntry>();
        private          Row                      _parentRow;
        private          int                      _drawn;
        private          int                      _active;
        private          IntersectionObserver     _observer;

        private Action<FileExplorerEntry>       _onOpen;
        private Func<FileExplorerEntry, string> _href;
        private Func<FileExplorerEntry, string> _messageHref;
        private Func<DateTime, string>          _timeFormatter;
        private DateTime?                       _now;
        private bool                            _foldersFirst = true;
        private bool                            _showSize;
        private bool                            _loading;
        private string                          _selected;
        private string                          _parentHref;
        private Action                          _onParent;

        private string _typeAhead     = "";
        private double _typeAheadTime;

        /// <summary>Creates an empty list.</summary>
        public FileExplorerList()
        {
            _header = Div(Att("tss-filelist-header"));
            _rows   = Div(Att("tss-filelist-rows", role: "list"));
            _more   = Div(Att("tss-filelist-more"));
            _empty  = Div(Att("tss-filelist-empty", text: "This folder is empty".t()));
            _root   = Div(Att("tss-filelist"), _header, _rows, _empty);

            _header.style.display = "none";
            _empty.style.display  = "none";

            _rows.addEventListener("keydown", e => OnKeyDown((KeyboardEvent)e));
            _rows.addEventListener("click",   e => OnRowClick((MouseEvent)e));
        }

        /// <summary>The entries, in the order they are shown (the parent-folder row is not one of them).</summary>
        public IReadOnlyList<FileExplorerEntry> Items => _entries;

        /// <summary>Replaces the entries. They are sorted unless <see cref="KeepOrder"/> was called.</summary>
        public FileExplorerList Entries(IEnumerable<FileExplorerEntry> entries)
        {
            _entries.Clear();

            if (entries is object)
            {
                foreach (var entry in entries)
                {
                    if (entry is object) _entries.Add(entry);
                }
            }

            if (_foldersFirst) _entries.Sort(Compare);

            _loading = false;
            Redraw();
            return this;
        }

        /// <summary>Replaces the entries.</summary>
        public FileExplorerList Entries(params FileExplorerEntry[] entries) => Entries((IEnumerable<FileExplorerEntry>)entries);

        /// <summary>
        /// Draws an entry again after it changed (its last commit arrived, say), in place: the other rows, the scroll
        /// position and the focus stay as they are.
        /// </summary>
        public FileExplorerList Update(FileExplorerEntry entry)
        {
            var index = _entries.IndexOf(entry);
            if (index < 0) return this;

            var position = (_parentRow is object ? 1 : 0) + index;
            if (position >= _drawnOrder.Count) return this; // not drawn yet: it is drawn from the entry when it is reached

            var old = _drawnOrder[position];
            var row = CreateRow(entry, position);
            _drawnOrder[position] = row;
            _rows.replaceChild(row.Element, old.Element);
            if (_active == position) row.Name.tabIndex = 0;
            if (old.Name == document.activeElement) row.Name.focus();
            return this;
        }

        /// <summary>Puts a component above the rows: the path, a branch picker, the latest commit. Null removes it.</summary>
        public FileExplorerList Header(IComponent header)
        {
            ClearChildren(_header);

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

        /// <summary>Called when an entry is opened (clicked, or Enter). With <see cref="Href"/> the browser also follows the link.</summary>
        public FileExplorerList OnOpen(Action<FileExplorerEntry> onOpen)
        {
            _onOpen = onOpen;
            return this;
        }

        /// <summary>Makes every row a link to the address this returns (null leaves that row a plain button).</summary>
        public FileExplorerList Href(Func<FileExplorerEntry, string> href)
        {
            _href = href;
            Redraw();
            return this;
        }

        /// <summary>Makes the commit message a link (to the commit) to the address this returns.</summary>
        public FileExplorerList MessageHref(Func<FileExplorerEntry, string> href)
        {
            _messageHref = href;
            Redraw();
            return this;
        }

        /// <summary>Adds a ".." row first that links to the parent folder.</summary>
        public FileExplorerList ParentFolder(string href)
        {
            _parentHref = href;
            _onParent   = null;
            Redraw();
            return this;
        }

        /// <summary>Adds a ".." row first that calls <paramref name="onOpen"/>.</summary>
        public FileExplorerList ParentFolder(Action onOpen)
        {
            _parentHref = null;
            _onParent   = onOpen;
            Redraw();
            return this;
        }

        /// <summary>Removes the ".." row.</summary>
        public FileExplorerList NoParentFolder()
        {
            _parentHref = null;
            _onParent   = null;
            Redraw();
            return this;
        }

        /// <summary>Adds a column with each file's size.</summary>
        public FileExplorerList ShowSize(bool show = true)
        {
            _showSize = show;
            UpdateRootClass("tss-filelist-with-size", show);
            Redraw();
            return this;
        }

        /// <summary>Shows the entries in the order they were given, instead of folders first and by name.</summary>
        public FileExplorerList KeepOrder()
        {
            _foldersFirst = false;
            return this;
        }

        /// <summary>The clock the relative times are measured against. Defaults to the current time.</summary>
        public FileExplorerList Now(DateTime now)
        {
            _now = now;
            Redraw();
            return this;
        }

        /// <summary>Replaces "3 days ago" with the application's own wording.</summary>
        public FileExplorerList TimeFormatter(Func<DateTime, string> formatter)
        {
            _timeFormatter = formatter;
            Redraw();
            return this;
        }

        /// <summary>The text shown when there are no entries.</summary>
        public FileExplorerList EmptyMessage(string text)
        {
            _empty.textContent = text ?? "";
            return this;
        }

        /// <summary>What is shown when there are no entries, such as an <see cref="EmptyState"/> with an action.</summary>
        public FileExplorerList WithEmptyMessage(Func<IComponent> emptyMessageGenerator)
        {
            if (emptyMessageGenerator is null) throw new ArgumentNullException(nameof(emptyMessageGenerator));

            _empty.textContent = "";
            _empty.appendChild(emptyMessageGenerator().Render());
            return this;
        }

        /// <summary>Shows placeholder rows until <see cref="Entries(IEnumerable{FileExplorerEntry})"/> is called.</summary>
        public FileExplorerList Loading(int rows = 6)
        {
            _loading = true;
            _entries.Clear();
            Redraw();

            for (var i = 0; i < rows; i++)
            {
                _rows.appendChild(Div(Att("tss-filelist-row tss-filelist-placeholder"),
                    Span(Att("tss-filelist-bar tss-filelist-bar-icon")),
                    Span(Att("tss-filelist-bar tss-filelist-bar-name", styles: s => s.width = (40 + (i * 37) % 45) + "%")),
                    Span(Att("tss-filelist-bar tss-filelist-bar-message", styles: s => s.width = (50 + (i * 53) % 40) + "%")),
                    Span(Att("tss-filelist-bar tss-filelist-bar-time"))));
            }

            _rows.setAttribute("aria-busy", "true");
            _empty.style.display = "none";
            return this;
        }

        /// <summary>Marks the entry with this name as the current one (<c>aria-current</c>); null clears it.</summary>
        public FileExplorerList Select(string name)
        {
            _selected = name;

            foreach (var row in _drawnOrder)
            {
                var on = row.Entry is object && name is object && row.Entry.Name == name;
                if (on) row.Element.classList.add("tss-selected");
                else row.Element.classList.remove("tss-selected");
                if (on) row.Name.setAttribute("aria-current", "true");
                else row.Name.removeAttribute("aria-current");
            }

            return this;
        }

        /// <summary>Moves keyboard focus to the first row (or the selected one).</summary>
        public FileExplorerList Focus()
        {
            var index = 0;

            if (_selected is object)
            {
                var found = _entries.FindIndex(e => e.Name == _selected);
                if (found >= 0) index = found + (_parentRow is object ? 1 : 0);
            }

            FocusRow(index);
            return this;
        }

        /// <inheritdoc />
        public HTMLElement Render() => _root;

        private void UpdateRootClass(string cls, bool on)
        {
            if (on) _root.classList.add(cls);
            else _root.classList.remove(cls);
        }

        private void Redraw()
        {
            if (_observer is object && _more.parentElement == _rows) _observer.unobserve(_more);

            ClearChildren(_rows);
            _drawnOrder.Clear();
            _drawn     = 0;
            _active    = 0;
            _parentRow = null;
            _rows.removeAttribute("aria-busy");

            if (_loading) return;

            if (_parentHref is object || _onParent is object)
            {
                _parentRow = CreateRow(null, 0);
                _drawnOrder.Add(_parentRow);
                _rows.appendChild(_parentRow.Element);
            }

            _empty.style.display = _entries.Count == 0 ? "" : "none";

            DrawUpTo(PAGE_SIZE);
            UpdateTabStop();
        }

        /// <summary>Draws rows until <paramref name="count"/> entries are in the page.</summary>
        private void DrawUpTo(int count)
        {
            if (count > _entries.Count) count = _entries.Count;
            if (_drawn >= count) return;

            var batch  = document.createDocumentFragment();
            var offset = _parentRow is object ? 1 : 0;

            for (var i = _drawn; i < count; i++)
            {
                var row = CreateRow(_entries[i], i + offset);
                _drawnOrder.Add(row);
                batch.appendChild(row.Element);
            }

            _drawn = count;

            if (_more.parentElement == _rows) _rows.insertBefore(batch, _more);
            else _rows.appendChild(batch);

            UpdateMore();
        }

        private void UpdateMore()
        {
            if (_drawn >= _entries.Count)
            {
                if (_more.parentElement == _rows)
                {
                    _observer?.unobserve(_more);
                    _rows.removeChild(_more);
                }

                return;
            }

            if (_more.parentElement != _rows) _rows.appendChild(_more);

            if (_observer is null)
            {
                _observer = new IntersectionObserver((observed, _) =>
                {
                    var near = false;

                    foreach (var entry in observed)
                    {
                        if (entry.isIntersecting) near = true;
                    }

                    if (!near) return;

                    DrawUpTo(_drawn + PAGE_SIZE);

                    // An observer reports changes only, and the marker may still be on screen after a page: observing it
                    // afresh asks again once the new rows are laid out.
                    if (_more.parentElement == _rows)
                    {
                        _observer.unobserve(_more);
                        _observer.observe(_more);
                    }
                });
            }

            _observer.observe(_more);
        }

        private Row CreateRow(FileExplorerEntry entry, int position)
        {
            var isParent = entry is null;
            var row      = new Row { Entry = entry };

            var href = isParent ? _parentHref : _href?.Invoke(entry);
            var name = A(Att("tss-filelist-name"));
            name.tabIndex = -1;

            if (href is object) name.href = href;
            else name.setAttribute("role", "button");

            string    kindLabel;
            UIcons    icon;
            var       kindClass = "tss-filelist-file";

            if (isParent)
            {
                icon      = UIcons.FolderOpen;
                kindLabel = "Parent folder".t();
                kindClass = "tss-filelist-parent";
                name.appendChild(Span(Att("tss-filelist-label", text: "..")));
                name.setAttribute("aria-label", kindLabel);
            }
            else
            {
                if (entry.IsSubmodule)
                {
                    icon      = UIcons.Box;
                    kindLabel = "Submodule".t();
                    kindClass = "tss-filelist-submodule";
                }
                else if (entry.IsFolder)
                {
                    icon      = UIcons.Folder;
                    kindLabel = "Folder".t();
                    kindClass = "tss-filelist-folder";
                }
                else if (entry.IsSymlink)
                {
                    icon      = UIcons.Link;
                    kindLabel = "Symbolic link".t();
                    kindClass = "tss-filelist-symlink";
                }
                else
                {
                    icon      = UIcons.Document;
                    kindLabel = "File".t();
                }

                if (entry.Icon.HasValue) icon = entry.Icon.Value;

                name.appendChild(Span(Att("tss-filelist-label", text: entry.Name)));

                if (!string.IsNullOrEmpty(entry.Target) && (entry.IsSymlink || entry.IsSubmodule))
                {
                    var target = entry.IsSubmodule && entry.Target.Length > 7 ? entry.Target.Substring(0, 7) : entry.Target;
                    name.appendChild(Span(Att("tss-filelist-target", text: (entry.IsSubmodule ? " @ " : " → ") + target)));
                }

                name.title = entry.Name + (entry.IsFolder ? "" : " · " + kindLabel);
            }

            var iconElement = I(icon, cssClass: "tss-filelist-icon");
            iconElement.setAttribute("title", kindLabel);

            HTMLElement message;
            HTMLElement time;
            HTMLElement size = null;

            if (isParent)
            {
                message = Span(Att("tss-filelist-message"));
                time    = Span(Att("tss-filelist-time"));
            }
            else
            {
                var title       = entry.MessageTitle;
                var messageHref = string.IsNullOrEmpty(title) ? null : _messageHref?.Invoke(entry);

                if (messageHref is object)
                {
                    var link = A(Att("tss-filelist-message", href: messageHref, text: title));
                    link.tabIndex = -1;
                    message       = link;
                }
                else
                {
                    message = Span(Att("tss-filelist-message", text: title));
                }

                if (!string.IsNullOrEmpty(entry.Message)) message.title = entry.Message;

                time = document.createElement("time");
                time.className = "tss-filelist-time";

                if (entry.Time.HasValue)
                {
                    var when = entry.Time.Value;
                    time.textContent = _timeFormatter is object ? _timeFormatter(when) : RelativeTime.Format(when, _now ?? DateTime.Now);
                    time.setAttribute("datetime", RelativeTime.Iso(when));
                    time.title = RelativeTime.Absolute(when);
                }

                if (_showSize)
                {
                    size = Span(Att("tss-filelist-size", text: entry.SortsAsFolder || !entry.Size.HasValue ? "" : FormatSize(entry.Size.Value)));
                }
            }

            row.Name    = name;
            row.Element = Div(Att("tss-filelist-row " + kindClass, role: "listitem"), iconElement, name, message);
            if (size is object) row.Element.appendChild(size);
            row.Element.appendChild(time);
            row.Element.setAttribute("data-row", position.ToString());

            if (!isParent && _selected is object && entry.Name == _selected)
            {
                row.Element.classList.add("tss-selected");
                name.setAttribute("aria-current", "true");
            }

            name.addEventListener("click", e => OnNameClick(row, (MouseEvent)e));
            return row;
        }

        private void OnNameClick(Row row, MouseEvent e)
        {
            SetActive(IndexOf(row));

            // A modified click on a link opens it elsewhere: the page itself is not opening anything
            if (row.Name.hasAttribute("href") && (e.ctrlKey || e.metaKey || e.shiftKey || e.button == 1)) return;

            Open(row);
        }

        private void OnRowClick(MouseEvent e)
        {
            var target = e.target as HTMLElement;
            if (target is null) return;
            if (target.closest("a, button, input, select, textarea") is object) return;

            var rowElement = target.closest(".tss-filelist-row") as HTMLElement;
            if (rowElement is null) return;

            foreach (var row in _drawnOrder)
            {
                if (row.Element == rowElement)
                {
                    row.Name.click();
                    return;
                }
            }
        }

        private void Open(Row row)
        {
            if (row.Entry is null)
            {
                _onParent?.Invoke();
                return;
            }

            _onOpen?.Invoke(row.Entry);
        }

        private int IndexOf(Row row) => _drawnOrder.IndexOf(row);

        private int TotalRows => _entries.Count + (_parentRow is object ? 1 : 0);

        private void EnsureDrawn(int position)
        {
            var offset = _parentRow is object ? 1 : 0;
            if (position >= _drawnOrder.Count) DrawUpTo(position - offset + 1);
        }

        private void SetActive(int position)
        {
            if (position < 0) return;
            if (_active < _drawnOrder.Count) _drawnOrder[_active].Name.tabIndex = -1;
            _active = position;
            UpdateTabStop();
        }

        private void UpdateTabStop()
        {
            if (_drawnOrder.Count == 0) return;
            if (_active >= _drawnOrder.Count) _active = 0;
            _drawnOrder[_active].Name.tabIndex = 0;
        }

        private void FocusRow(int position)
        {
            var total = TotalRows;
            if (total == 0) return;
            if (position < 0) position = 0;
            if (position >= total) position = total - 1;

            EnsureDrawn(position);
            SetActive(position);

            var name = _drawnOrder[position].Name;
            name.focus();
            _drawnOrder[position].Element.scrollIntoView(new ScrollIntoViewOptions { block = ScrollLogicalPosition.nearest });
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            var target = e.target as HTMLElement;
            if (target is null || !target.classList.contains("tss-filelist-name")) return;

            var current = -1;

            for (var i = 0; i < _drawnOrder.Count; i++)
            {
                if (_drawnOrder[i].Name == target)
                {
                    current = i;
                    break;
                }
            }

            if (current < 0) return;

            switch (e.key)
            {
                case "ArrowDown": FocusRow(current + 1);  break;
                case "ArrowUp":   FocusRow(current - 1);  break;
                case "PageDown":  FocusRow(current + 10); break;
                case "PageUp":    FocusRow(current - 10); break;
                case "Home":      FocusRow(0);            break;
                case "End":       FocusRow(TotalRows - 1); break;
                case "Enter":
                case " ":
                    // A link opens on Enter by itself; a row without an address is a button, which needs the key handled
                    if (target.hasAttribute("href") && e.key == "Enter") return;
                    if (e.key == " " && target.hasAttribute("href")) return;
                    Open(_drawnOrder[current]);
                    break;
                default:
                    if (e.key is object && e.key.Length == 1 && !e.ctrlKey && !e.metaKey && !e.altKey)
                    {
                        TypeAhead(e.key, current);
                        e.preventDefault();
                    }

                    return;
            }

            e.preventDefault();
        }

        /// <summary>Jumps to the next entry whose name starts with what was typed in the last moment.</summary>
        private void TypeAhead(string key, int current)
        {
            var now = (double)Transpose.Core.es5.Date.now();
            _typeAhead     = now - _typeAheadTime > 700 ? key.ToLower() : _typeAhead + key.ToLower();
            _typeAheadTime = now;

            var offset = _parentRow is object ? 1 : 0;
            var repeat = _typeAhead.Length > 1 && _typeAhead.Replace(_typeAhead.Substring(0, 1), "") == "";
            var prefix = repeat ? _typeAhead.Substring(0, 1) : _typeAhead;
            var start  = repeat || _typeAhead.Length == 1 ? current - offset + 1 : current - offset;

            for (var n = 0; n < _entries.Count; n++)
            {
                var i = ((start + n) % _entries.Count + _entries.Count) % _entries.Count;

                if (_entries[i].Name.ToLower().StartsWith(prefix))
                {
                    FocusRow(i + offset);
                    return;
                }
            }
        }

        private static void ClearChildren(HTMLElement element)
        {
            while (element.lastChild is object) element.removeChild(element.lastChild);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            var units = new[] { "KB", "MB", "GB", "TB" };
            double value = bytes;
            var unit = -1;

            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            return (value < 10 ? Math.Round(value, 1) : Math.Round(value)) + " " + units[unit];
        }

        /// <summary>Folders (and submodules) first, then names in natural order, ignoring case.</summary>
        internal static int Compare(FileExplorerEntry a, FileExplorerEntry b)
        {
            if (a.SortsAsFolder != b.SortsAsFolder) return a.SortsAsFolder ? -1 : 1;
            return NaturalCompare(a.Name, b.Name);
        }

        internal static int NaturalCompare(string a, string b)
        {
            a = a ?? "";
            b = b ?? "";
            int i = 0, j = 0;

            while (i < a.Length && j < b.Length)
            {
                var ca = a[i];
                var cb = b[j];

                if (char.IsDigit(ca) && char.IsDigit(cb))
                {
                    var si = i;
                    var sj = j;
                    while (i < a.Length && a[i] == '0') i++;
                    while (j < b.Length && b[j] == '0') j++;
                    var ni = i;
                    var nj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;

                    var lengthA = i - ni;
                    var lengthB = j - nj;
                    if (lengthA != lengthB) return lengthA < lengthB ? -1 : 1;

                    var digits = Ordinal(a.Substring(ni, lengthA), b.Substring(nj, lengthB));
                    if (digits != 0) return digits;

                    var zeros = (ni - si) - (nj - sj);
                    if (zeros != 0) return zeros < 0 ? -1 : 1;
                    continue;
                }

                var la = char.ToLower(ca);
                var lb = char.ToLower(cb);
                if (la != lb) return la < lb ? -1 : 1;

                i++;
                j++;
            }

            if (a.Length - i != b.Length - j) return (a.Length - i) < (b.Length - j) ? -1 : 1;
            return Ordinal(a, b);
        }

        private static int Ordinal(string a, string b)
        {
            var length = Math.Min(a.Length, b.Length);

            for (var i = 0; i < length; i++)
            {
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            }

            return a.Length == b.Length ? 0 : a.Length < b.Length ? -1 : 1;
        }

        private sealed class Row
        {
            public FileExplorerEntry  Entry;
            public HTMLElement        Element;
            public HTMLAnchorElement  Name;
        }
    }
}
