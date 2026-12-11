using System;
using System.Collections.Generic;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>How a <see cref="LogViewer"/> line is tinted: errors and warnings stand out, debug lines step back.</summary>
    [Transpose.Name("tss.LogSeverity")]
    public enum LogSeverity
    {
        /// <summary>No tint.</summary>
        None,
        /// <summary>Drawn in the secondary colour.</summary>
        Debug,
        /// <summary>No tint; kept apart from <see cref="None"/> for the application's own use.</summary>
        Info,
        /// <summary>Tinted with the warning colour.</summary>
        Warning,
        /// <summary>Tinted with the danger colour.</summary>
        Error
    }

    /// <summary>
    /// A console for watching output arrive: a CI log, an agent run, a worker job, a sandbox command. Lines are appended,
    /// never redrawn: <see cref="Append(string)"/> takes whole lines, <see cref="AppendText"/> takes chunks as a stream
    /// delivers them and continues a partial last line, and the page is updated once per animation frame however many
    /// lines arrived in it.
    /// <para>
    /// Only the lines on screen are in the page, so a log of hundreds of thousands of lines scrolls like a short one;
    /// <see cref="MaxLines"/> keeps the last N and says how many were dropped. The view follows the tail until the reader
    /// scrolls up, and a button brings it back with the count of lines that arrived meanwhile.
    /// </para>
    /// <para>
    /// ANSI SGR escapes (16 and 256 colours, true colour, bold, dim, italic, underline, inverse, strike-through) are drawn
    /// with theme colours; every other escape and control character is removed. Text is only ever set as text.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.LogViewer")]
    public sealed class LogViewer : IComponent
    {
        private const int    OVERSCAN         = 40;
        private const double PAD              = 4;
        private const double MAX_SCROLL_PX    = 10_000_000;
        private const int    TAB_SIZE         = 8;
        private const int    AUTO_WRAP_WIDTH  = 600;
        private const int    MAX_MATCHES      = 100_000;
        private const int    ANNOUNCE_MS      = 1500;

        private readonly HTMLElement      _root;
        private readonly HTMLElement      _toolbar;
        private readonly HTMLElement      _header;
        private readonly HTMLElement      _viewport;
        private readonly HTMLElement      _sizer;
        private readonly HTMLElement      _block;
        private readonly HTMLElement      _marker;
        private readonly HTMLElement      _probe;
        private readonly HTMLElement      _probeLn;
        private readonly HTMLElement      _probeTs;
        private readonly HTMLElement      _probeText;
        private readonly HTMLElement      _empty;
        private readonly HTMLElement      _jump;
        private readonly HTMLElement      _jumpText;
        private readonly HTMLElement      _announcer;
        private readonly HTMLInputElement _findInput;
        private readonly HTMLElement      _findCount;
        private readonly HTMLElement      _findPrev;
        private readonly HTMLElement      _findNext;
        private readonly HTMLElement      _wrapButton;

        // The lines: _lines[_head] is the first one kept; _cum[p] is the number of visual rows before physical line p.
        private readonly List<Line>   _lines = new List<Line>();
        private readonly List<double> _cum   = new List<double>();
        private          int          _head;
        private          double       _cumEnd;
        private          double       _dropped;
        private          int          _maxLength;
        private          Line         _partial;
        private          string       _partialRaw;
        private          Style        _partialStyle;
        private          Style        _style = Style.Default;

        // What is drawn: the elements of lines [_renderedFirst, _renderedFirst + _rendered.Count), by absolute number.
        private readonly List<HTMLElement> _rendered        = new List<HTMLElement>();
        private readonly List<int>         _renderedVersion = new List<int>();
        private          double            _renderedFirst;
        private          bool              _fullRedraw;
        private          double            _frame;
        private          bool              _measureDirty = true;

        private double _lineHeight = 20;
        private double _charWidth  = 8;
        private double _textLeft   = 0;
        private double _padRight   = 12;
        private int    _cols       = 80;
        private double _width;
        private int    _digits = 1;
        private int    _tsChars;

        private double _ratio = 1;
        private bool   _overflowing;
        private double _virtualTop;
        private double _droppedRowsPending;
        private int    _scrollTarget = -1;
        private bool   _scrollAlignTop;
        private bool   _findStateDirty;

        private bool   _following = true;
        private double _unseen;
        private double _lastScrollTop;

        private int?                          _maxLines;
        private bool                          _lineNumbers;
        private bool                          _timestamps;
        private Func<DateTime, string>        _timestampFormat;
        private Func<string, LogSeverity>     _severity;
        private bool?                         _wrapSetting;
        private bool                          _wrap;
        private Action<int>                   _onLineSelected;
        private Action<bool>                  _onFollowChanged;
        private string                        _downloadName = "log.txt";

        private double _selFrom   = -1;
        private double _selTo     = -1;
        private double _selAnchor = -1;

        private readonly List<double> _matchLines  = new List<double>();
        private readonly List<int>    _matchCounts = new List<int>();
        private          string       _query       = "";
        private          double       _matchTotal;
        private          int          _currentMatchEntry = -1;
        private          int          _currentMatchIndex;
        private          double       _findTimer;

        private int    _announcePending;
        private string _announceLast;
        private double _announceTimer;

        private ObservableList<string>                              _bound;
        private int                                                 _boundSeen;
        private ObservableEvent.ValueChanged<IReadOnlyList<string>> _boundHandler;

        /// <summary>Creates an empty log, with its toolbar (find, wrap, copy, download).</summary>
        public LogViewer()
        {
            _header     = Div(Att("tss-logviewer-header"));
            _findInput  = TextBox(Att("tss-logviewer-find", type: "search", placeholder: "Find".t(), ariaLabel: "Find in the log".t()));
            _findCount  = Span(Att("tss-logviewer-find-count"));
            _findPrev   = ToolButton(UIcons.AngleUp,           "Previous match".t(),  "tss-logviewer-find-prev");
            _findNext   = ToolButton(UIcons.AngleDown,         "Next match".t(),      "tss-logviewer-find-next");
            _wrapButton = ToolButton(UIcons.ArrowTurnDownLeft, "Wrap long lines".t(), "tss-logviewer-wrap");
            var copy     = ToolButton(UIcons.Copy,     "Copy".t(),     "tss-logviewer-copy");
            var download = ToolButton(UIcons.Download, "Download".t(), "tss-logviewer-download");

            var find = Div(Att("tss-logviewer-findbox"), I(UIcons.Search, cssClass: "tss-logviewer-find-icon"), _findInput, _findCount, _findPrev, _findNext);
            _toolbar = Div(Att("tss-logviewer-toolbar"), _header, find, _wrapButton, copy, download);

            _probeLn   = Span(Att("tss-logviewer-ln"));
            _probeTs   = Span(Att("tss-logviewer-ts"));
            _probeText = Span(Att("tss-logviewer-text", text: "0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000"));
            _probe     = Div(Att("tss-logviewer-line tss-logviewer-probe"), _probeLn, _probeTs, _probeText);
            _probe.setAttribute("aria-hidden", "true");

            _marker = Div(Att("tss-logviewer-dropped"));
            _block  = Div(Att("tss-logviewer-block"));
            _sizer  = Div(Att("tss-logviewer-sizer"), _probe, _marker, _block);
            _empty  = Div(Att("tss-logviewer-empty", text: "No output yet".t()));

            _viewport = Div(Att("tss-logviewer-viewport", role: "log", ariaLabel: "Log".t()), _sizer, _empty);
            _viewport.setAttribute("aria-live", "off");
            _viewport.tabIndex = 0;

            _jumpText = Span(Att("tss-logviewer-jump-text", text: "Jump to latest".t()));
            _jump     = Button(Att("tss-logviewer-jump", type: "button"), I(UIcons.ArrowDown), _jumpText);

            _announcer = Div(Att("tss-logviewer-announcer"));
            _announcer.setAttribute("aria-live", "polite");
            _announcer.setAttribute("aria-atomic", "true");

            _root = Div(Att("tss-logviewer"), _toolbar, Div(Att("tss-logviewer-body"), _viewport, _jump), _announcer);
            _marker.style.display = "none";
            _jump.style.display   = "none";

            _viewport.addEventListener("scroll",  _ => OnScroll());
            _viewport.addEventListener("click",   e => OnViewportClick((MouseEvent)e));
            _viewport.addEventListener("copy",    e => OnCopy((ClipboardEvent)e));
            _root.addEventListener("keydown",     e => OnKeyDown((KeyboardEvent)e));
            _jump.addEventListener("click",       _ => ScrollToEnd());

            _findInput.addEventListener("input",   _ => ScheduleFind());
            _findInput.addEventListener("keydown", e => OnFindKeyDown((KeyboardEvent)e));
            _findPrev.addEventListener("click",    _ => FindPrevious());
            _findNext.addEventListener("click",    _ => FindNext());
            _wrapButton.addEventListener("click",  _ => Wrap(!_wrap));
            copy.addEventListener("click",         _ => CopyLines());
            download.addEventListener("click",     _ => Download());

            // The probe is a line of a hundred characters: its size changes exactly when the font or the line height does
            // (a theme switch, a zoom), and the viewport's when the space for lines does.
            var resize = new ResizeObserver((entries, obs) =>
            {
                _measureDirty = true;
                Schedule();
            });

            resize.observe(_viewport);
            resize.observe(_probe);

            UpdateFindState();
            UpdateWrapButton();
            UpdateEmpty();
        }

        /// <summary>The number of lines kept (the partial last line included).</summary>
        public int LineCount => _lines.Count - _head;

        /// <summary>The number of lines dropped from the start because of <see cref="MaxLines"/>.</summary>
        public double DroppedLineCount => _dropped;

        /// <summary>True while the view sticks to the newest line.</summary>
        public bool IsFollowing => _following;

        /// <summary>The number of the first line kept (1 until lines are dropped).</summary>
        public double FirstLineNumber => _dropped + 1;

        /// <summary>The number of the last line (0 when empty).</summary>
        public double LastLineNumber => _dropped + LineCount;

        /// <summary>The text of line <paramref name="number"/> (1-based, counted from the very first line appended), without escapes, or null when it is not kept.</summary>
        public string GetLine(double number)
        {
            var index = (int)(number - 1 - _dropped);
            if (index < 0 || index >= LineCount) return null;
            return _lines[_head + index].Text;
        }

        /// <summary>Every line kept, without escapes, one per line.</summary>
        public string Text => JoinLines(_dropped + 1, LastLineNumber);

        /// <inheritdoc />
        public HTMLElement Render() => _root;

        #region Content

        /// <summary>Appends one line. A partial line left by <see cref="AppendText"/> is ended first. Newlines inside <paramref name="line"/> start new lines.</summary>
        public LogViewer Append(string line) => AppendWithTime(line, null);

        /// <summary>Appends one line stamped with <paramref name="time"/> (shown when <see cref="Timestamps"/> is on).</summary>
        public LogViewer Append(string line, DateTime time) => AppendWithTime(line, time);

        /// <summary>Appends several lines.</summary>
        public LogViewer Append(IEnumerable<string> lines)
        {
            if (lines is null) return this;
            EndPartial();
            foreach (var line in lines) AddLines(line ?? "", null);
            Changed();
            return this;
        }

        /// <summary>
        /// Appends a chunk as a stream delivers it: text up to each newline ends the current line, and text after the last
        /// one stays as a partial line that the next chunk continues. A carriage return starts the line over, as a progress
        /// bar expects.
        /// </summary>
        public LogViewer AppendText(string chunk)
        {
            if (string.IsNullOrEmpty(chunk)) return this;

            var start = 0;

            while (start <= chunk.Length)
            {
                var newline = chunk.IndexOf('\n', start);
                var piece   = newline < 0 ? chunk.Substring(start) : chunk.Substring(start, newline - start);

                if (_partial is object)
                {
                    _partialRaw += piece;
                    var reparsed = Parse(_partialRaw, _partialStyle, out var endStyle);
                    _style = endStyle;
                    Replace(_partial, reparsed);
                }
                else if (piece.Length > 0 || newline >= 0)
                {
                    _partialStyle = _style;
                    _partialRaw   = piece;
                    _partial      = AddParsed(_partialRaw, null);
                }

                if (newline < 0) break;

                EndPartial();
                start = newline + 1;
                if (start == chunk.Length) break;
            }

            Changed();
            return this;
        }

        /// <summary>Removes every line and starts following again.</summary>
        public LogViewer Clear()
        {
            _lines.Clear();
            _cum.Clear();
            _head       = 0;
            _cumEnd     = 0;
            _dropped    = 0;
            _maxLength  = 0;
            _partial    = null;
            _partialRaw = null;
            _style      = Style.Default;
            _unseen     = 0;
            _selFrom    = _selTo = _selAnchor = -1;
            _matchLines.Clear();
            _matchCounts.Clear();
            _matchTotal         = 0;
            _currentMatchEntry  = -1;
            _droppedRowsPending = 0;
            _scrollTarget       = -1;
            SetFollowing(true);
            UpdateFindState();
            ClearRendered();
            Changed();
            return this;
        }

        /// <summary>
        /// Shows the lines of <paramref name="lines"/> and appends what is added to it. The list is read as append-only:
        /// when it gets shorter the log is cleared and drawn from it again. Replaces an earlier binding.
        /// </summary>
        public LogViewer Bind(ObservableList<string> lines)
        {
            Unbind();
            Clear();

            _bound        = lines;
            _boundSeen    = 0;
            _boundHandler = list =>
            {
                if (list.Count < _boundSeen)
                {
                    Clear();
                    _boundSeen = 0;
                }

                if (list.Count == _boundSeen) return;

                EndPartial();
                for (var i = _boundSeen; i < list.Count; i++) AddLines(list[i] ?? "", null);
                _boundSeen = list.Count;
                Changed();
            };

            lines?.Observe(_boundHandler);
            return this;
        }

        /// <summary>Stops reading the list given to <see cref="Bind"/>; the lines stay.</summary>
        public LogViewer Unbind()
        {
            if (_bound is object && _boundHandler is object) _bound.StopObserving(_boundHandler);
            _bound        = null;
            _boundHandler = null;
            return this;
        }

        private LogViewer AppendWithTime(string line, DateTime? time)
        {
            EndPartial();
            AddLines(line ?? "", time);
            Changed();
            return this;
        }

        private void AddLines(string text, DateTime? time)
        {
            if (text.IndexOf('\n') < 0)
            {
                AddParsed(text, time);
                return;
            }

            foreach (var part in text.Split('\n')) AddParsed(part, time);
        }

        private Line AddParsed(string raw, DateTime? time)
        {
            var line = Parse(raw, _style, out var endStyle);
            _style = endStyle;

            if (time.HasValue) line.Time = time;
            else if (_timestamps) line.Time = DateTime.Now;

            if (_severity is object) line.Severity = _severity(line.Text);

            line.Rows = RowsOf(line);
            _cum.Add(_cumEnd);
            _cumEnd += line.Rows;
            _lines.Add(line);

            if (line.Text.Length > _maxLength) _maxLength = line.Text.Length;

            if (!_following) _unseen++;
            _announcePending++;
            _announceLast = line.Text;

            SearchLine(_dropped + LineCount - 1, line);
            Trim();
            return line;
        }

        /// <summary>Gives the partial line new content (a chunk continued it), keeping its place.</summary>
        private void Replace(Line line, Line parsed)
        {
            line.Text  = parsed.Text;
            line.Spans = parsed.Spans;
            line.Version++;

            if (_severity is object) line.Severity = _severity(line.Text);
            if (line.Text.Length > _maxLength) _maxLength = line.Text.Length;

            var rows = RowsOf(line);
            _cumEnd += rows - line.Rows;
            line.Rows = rows;

            var number = _dropped + LineCount - 1;
            UnsearchLast(number);
            SearchLine(number, line);
            _announceLast = line.Text;
        }

        private void EndPartial()
        {
            _partial    = null;
            _partialRaw = null;
        }

        private void Trim()
        {
            if (!_maxLines.HasValue) return;

            var excess = LineCount - _maxLines.Value;
            if (excess <= 0) return;

            if (_partial is object && LineCount - excess <= 0) excess = LineCount - 1;
            if (excess <= 0) return;

            var rowsBefore = _cum[_head];
            _head    += excess;
            _dropped += excess;

            var droppedRows = (_head < _lines.Count ? _cum[_head] : _cumEnd) - rowsBefore;
            _droppedRowsPending += droppedRows;

            var gone = 0;

            while (gone < _matchLines.Count && _matchLines[gone] <= _dropped)
            {
                _matchTotal -= _matchCounts[gone];
                gone++;
            }

            if (gone > 0)
            {
                _matchLines.RemoveRange(0, gone);
                _matchCounts.RemoveRange(0, gone);
                _currentMatchEntry = _currentMatchEntry >= gone ? _currentMatchEntry - gone : -1;
                _findStateDirty    = true;
            }

            if (_selTo >= 0 && _selTo <= _dropped) _selFrom = _selTo = _selAnchor = -1;
            else if (_selFrom >= 0 && _selFrom <= _dropped) _selFrom = _dropped + 1;

            // Compact the storage once the dropped part is the larger half, so the cost is spread over many appends.
            if (_head > 4096 && _head > LineCount)
            {
                var offset = _cum[_head];
                _lines.RemoveRange(0, _head);
                _cum.RemoveRange(0, _head);
                for (var i = 0; i < _cum.Count; i++) _cum[i] -= offset;
                _cumEnd -= offset;
                _head = 0;
            }
        }

        #endregion

        #region Options

        /// <summary>Keeps only the last <paramref name="lines"/> lines; earlier ones are dropped and counted above the first one kept. Null keeps everything.</summary>
        public LogViewer MaxLines(int? lines)
        {
            _maxLines = lines.HasValue && lines.Value > 0 ? lines : null;
            Trim();
            Changed();
            return this;
        }

        /// <summary>Shows the line numbers in a gutter. A click on one selects the line (shift-click a range) and calls <see cref="OnLineSelected"/>.</summary>
        public LogViewer LineNumbers(bool show = true)
        {
            _lineNumbers = show;
            UpdateRootClass("tss-logviewer-with-numbers", show);
            Relayout();
            return this;
        }

        /// <summary>Shows each line's time before it: the time given to <see cref="Append(string, DateTime)"/>, or when the line arrived.</summary>
        public LogViewer Timestamps(bool show = true)
        {
            _timestamps = show;
            UpdateRootClass("tss-logviewer-with-timestamps", show);
            Relayout();
            return this;
        }

        /// <summary>Formats the timestamps (default <c>HH:mm:ss.fff</c>). Keep the result the same width for every time.</summary>
        public LogViewer TimestampFormat(Func<DateTime, string> format)
        {
            _timestampFormat = format;
            Relayout();
            return this;
        }

        /// <summary>
        /// Decides each line's tint from its text (escapes removed), as it is appended. <see cref="DetectSeverity"/> is a
        /// ready-made one that looks for the usual words.
        /// </summary>
        public LogViewer Severity(Func<string, LogSeverity> severity)
        {
            _severity = severity;
            for (var i = _head; i < _lines.Count; i++) _lines[i].Severity = severity is object ? severity(_lines[i].Text) : LogSeverity.None;
            Redraw();
            return this;
        }

        /// <summary>Wraps long lines (true) or scrolls them sideways (false). Without a call, lines wrap when the log is narrower than 600px.</summary>
        public LogViewer Wrap(bool wrap = true)
        {
            _wrapSetting = wrap;
            ApplyWrap();
            return this;
        }

        /// <summary>Goes back to wrapping by width: wrapped under 600px, sideways scrolling above.</summary>
        public LogViewer AutoWrap()
        {
            _wrapSetting = null;
            ApplyWrap();
            return this;
        }

        /// <summary>Hides the toolbar (find, wrap, copy, download). The keyboard shortcuts and the methods still work.</summary>
        public LogViewer NoToolbar()
        {
            _toolbar.style.display = "none";
            return this;
        }

        /// <summary>Puts <paramref name="header"/> at the start of the toolbar: a title, a status, a run's controls.</summary>
        public LogViewer Header(IComponent header)
        {
            ClearChildren(_header);
            if (header is object) _header.appendChild(header.Render());
            return this;
        }

        /// <summary>The file name the Download action saves as (default <c>log.txt</c>).</summary>
        public LogViewer DownloadName(string fileName)
        {
            _downloadName = string.IsNullOrWhiteSpace(fileName) ? "log.txt" : fileName;
            return this;
        }

        /// <summary>The text shown while there are no lines (default "No output yet").</summary>
        public LogViewer EmptyText(string text)
        {
            _empty.textContent = text ?? "";
            return this;
        }

        /// <summary>Called with the line number when a line is selected by its number.</summary>
        public LogViewer OnLineSelected(Action<int> onSelected)
        {
            _onLineSelected = onSelected;
            return this;
        }

        /// <summary>Called when the view starts (true) or stops (false) following the newest line.</summary>
        public LogViewer OnFollowChanged(Action<bool> onChanged)
        {
            _onFollowChanged = onChanged;
            return this;
        }

        /// <summary>
        /// A severity callback for the common shapes: <c>error</c>, <c>fatal</c>, <c>exception</c>, <c>failed</c> and
        /// <c>ERR</c> are errors, <c>warn</c> is a warning, <c>debug</c> and <c>trace</c> are debug; case ignored.
        /// </summary>
        public static LogSeverity DetectSeverity(string line)
        {
            if (string.IsNullOrEmpty(line)) return LogSeverity.None;
            var lower = line.ToLower();
            if (lower.Contains("error") || lower.Contains("fatal") || lower.Contains("exception") || lower.Contains("failed") || line.Contains("ERR")) return LogSeverity.Error;
            if (lower.Contains("warn")) return LogSeverity.Warning;
            if (lower.Contains("debug") || lower.Contains("trace")) return LogSeverity.Debug;
            return LogSeverity.None;
        }

        #endregion

        #region Navigation

        /// <summary>Scrolls to the newest line and follows the tail again.</summary>
        public LogViewer ScrollToEnd()
        {
            _scrollTarget = -1;
            SetFollowing(true);
            Schedule();
            return this;
        }

        /// <summary>Scrolls line <paramref name="number"/> into the middle of the view, and stops following.</summary>
        public LogViewer ScrollToLine(double number)
        {
            var index = (int)(number - 1 - _dropped);
            if (index < 0 || index >= LineCount) return this;

            SetFollowing(false);
            _scrollTarget = index;
            Schedule();
            return this;
        }

        /// <summary>Selects line <paramref name="number"/> (or the lines up to <paramref name="toNumber"/>) and scrolls it into view.</summary>
        public LogViewer HighlightLine(double number, double? toNumber = null)
        {
            _selFrom   = number;
            _selTo     = toNumber ?? number;
            _selAnchor = number;
            if (_selTo < _selFrom) { var t = _selFrom; _selFrom = _selTo; _selTo = t; }
            Redraw();
            return ScrollToLine(number);
        }

        /// <summary>Removes the line selection.</summary>
        public LogViewer ClearHighlight()
        {
            _selFrom = _selTo = _selAnchor = -1;
            Redraw();
            return this;
        }

        #endregion

        #region Find

        /// <summary>Finds <paramref name="query"/> (case ignored), highlights every match and moves to the first one after the view.</summary>
        public LogViewer Find(string query)
        {
            if (_findInput.value != (query ?? "")) _findInput.value = query ?? "";
            RunFind(query ?? "");
            return this;
        }

        /// <summary>Moves to the next match, wrapping around.</summary>
        public LogViewer FindNext()
        {
            if (_matchLines.Count == 0) return this;

            if (_currentMatchEntry < 0)
            {
                _currentMatchEntry = FirstMatchEntryFrom(FirstVisibleNumber());
                _currentMatchIndex = 0;
            }
            else if (_currentMatchIndex + 1 < _matchCounts[_currentMatchEntry])
            {
                _currentMatchIndex++;
            }
            else
            {
                _currentMatchEntry = (_currentMatchEntry + 1) % _matchLines.Count;
                _currentMatchIndex = 0;
            }

            ShowCurrentMatch();
            return this;
        }

        /// <summary>Moves to the previous match, wrapping around.</summary>
        public LogViewer FindPrevious()
        {
            if (_matchLines.Count == 0) return this;

            if (_currentMatchEntry < 0)
            {
                _currentMatchEntry = FirstMatchEntryFrom(FirstVisibleNumber()) - 1;
                if (_currentMatchEntry < 0) _currentMatchEntry = _matchLines.Count - 1;
                _currentMatchIndex = _matchCounts[_currentMatchEntry] - 1;
            }
            else if (_currentMatchIndex > 0)
            {
                _currentMatchIndex--;
            }
            else
            {
                _currentMatchEntry = (_currentMatchEntry - 1 + _matchLines.Count) % _matchLines.Count;
                _currentMatchIndex = _matchCounts[_currentMatchEntry] - 1;
            }

            ShowCurrentMatch();
            return this;
        }

        /// <summary>The number of matches of the current query.</summary>
        public double MatchCount => _matchTotal;

        private void ScheduleFind()
        {
            window.clearTimeout(_findTimer);
            _findTimer = window.setTimeout(_ => RunFind(_findInput.value), 120);
        }

        private void RunFind(string query)
        {
            window.clearTimeout(_findTimer);
            _query = (query ?? "").ToLower();
            _matchLines.Clear();
            _matchCounts.Clear();
            _matchTotal        = 0;
            _currentMatchEntry = -1;
            _currentMatchIndex = 0;

            if (_query.Length > 0)
            {
                for (var i = 0; i < LineCount; i++) SearchLine(_dropped + i, _lines[_head + i]);
            }

            Redraw();

            if (_matchLines.Count > 0) FindNext();
            else UpdateFindState();
        }

        /// <summary>Records the matches of line at absolute index <paramref name="index"/> (0-based).</summary>
        private void SearchLine(double index, Line line)
        {
            if (_query.Length == 0 || _matchTotal >= MAX_MATCHES) return;

            var count = CountMatches(line.Text);
            if (count == 0) return;

            _matchLines.Add(index + 1);
            _matchCounts.Add(count);
            _matchTotal += count;
            _findStateDirty = true;
        }

        /// <summary>Forgets the matches recorded for the last line, which is about to be searched again.</summary>
        private void UnsearchLast(double index)
        {
            var last = _matchLines.Count - 1;
            if (last < 0 || _matchLines[last] != index + 1) return;

            _matchTotal -= _matchCounts[last];
            _matchLines.RemoveAt(last);
            _matchCounts.RemoveAt(last);
            if (_currentMatchEntry == last) _currentMatchEntry = -1;
            _findStateDirty = true;
        }

        private int CountMatches(string text)
        {
            if (text.Length < _query.Length) return 0;
            var lower = text.ToLower();
            var count = 0;
            var at    = lower.IndexOf(_query, StringComparison.Ordinal);

            while (at >= 0)
            {
                count++;
                at = lower.IndexOf(_query, at + _query.Length, StringComparison.Ordinal);
            }

            return count;
        }

        private int FirstMatchEntryFrom(double number)
        {
            // Binary search: the first entry whose line is at or after the given one.
            int lo = 0, hi = _matchLines.Count;

            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (_matchLines[mid] < number) lo = mid + 1;
                else hi = mid;
            }

            return lo >= _matchLines.Count ? 0 : lo;
        }

        private void ShowCurrentMatch()
        {
            UpdateFindState();
            Redraw();

            var number = _matchLines[_currentMatchEntry];
            var index  = (int)(number - 1 - _dropped);
            if (index < 0) return;

            if (!IsLineInView(index))
            {
                SetFollowing(false);
                _scrollTarget = index;
            }

            Schedule();
        }

        private void UpdateFindState()
        {
            _findStateDirty = false;
            var has = _query.Length > 0;

            UpdateRootClass("tss-logviewer-finding", has);

            if (!has)
            {
                _findCount.textContent = "";
            }
            else if (_matchTotal == 0)
            {
                _findCount.textContent = "No matches".t();
            }
            else
            {
                var ordinal = 0d;

                if (_currentMatchEntry >= 0)
                {
                    for (var i = 0; i < _currentMatchEntry; i++) ordinal += _matchCounts[i];
                    ordinal += _currentMatchIndex + 1;
                }

                var total = (_matchTotal >= MAX_MATCHES ? MAX_MATCHES.ToString("N0") + "+" : _matchTotal.ToString("N0"));
                _findCount.textContent = ordinal > 0 ? ordinal.ToString("N0") + "/" + total : total;
            }

            SetDisabled(_findPrev, _matchTotal == 0);
            SetDisabled(_findNext, _matchTotal == 0);
        }

        private void OnFindKeyDown(KeyboardEvent e)
        {
            switch (e.key)
            {
                case "Enter":
                    RunPendingFind();
                    if (e.shiftKey) FindPrevious();
                    else FindNext();
                    break;
                case "Escape":
                    if (_findInput.value.Length == 0) { _viewport.focus(); break; }
                    Find("");
                    break;
                default: return;
            }

            e.preventDefault();
            e.stopPropagation();
        }

        private void RunPendingFind()
        {
            if (_findInput.value.ToLower() != _query) RunFind(_findInput.value);
        }

        #endregion

        #region Copy and download

        /// <summary>Copies the selected lines, or every line when none is selected, to the clipboard.</summary>
        public LogViewer CopyLines()
        {
            var text = _selFrom >= 0 ? JoinLines(_selFrom, _selTo) : Text;
            Clipboard.Copy(text, showMessage: false);
            Flash(_root.querySelector(".tss-logviewer-copy") as HTMLElement);
            return this;
        }

        /// <summary>Saves every line kept as a text file named <see cref="DownloadName"/>.</summary>
        public LogViewer Download()
        {
            var text = Text;
            var name = _downloadName;
            Transpose.Script.Write(@"(function () {
                var url = URL.createObjectURL(new Blob([{0}], { type: 'text/plain;charset=utf-8' }));
                var link = document.createElement('a');
                link.href = url;
                link.download = {1};
                document.body.appendChild(link);
                link.click();
                document.body.removeChild(link);
                window.setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
            })();", text, name);
            return this;
        }

        private string JoinLines(double from, double to)
        {
            var first = Math.Max(0, (int)(from - 1 - _dropped));
            var last  = Math.Min(LineCount - 1, (int)(to - 1 - _dropped));
            if (last < first) return "";

            var parts = new string[last - first + 1];
            for (var i = first; i <= last; i++) parts[i - first] = _lines[_head + i].Text;
            return string.Join("\n", parts);
        }

        /// <summary>
        /// A native selection only reaches the lines in the page, and the gutters must not come along: the copied text is
        /// rebuilt from the lines themselves, from the selection's first character to its last.
        /// </summary>
        private void OnCopy(ClipboardEvent e)
        {
            var selection = window.getSelection();
            string text   = null;

            if (selection is object && !selection.isCollapsed && selection.rangeCount > 0)
            {
                var range = selection.getRangeAt(0);

                if (TryPoint(range.startContainer, range.startOffset, out var startNumber, out var startOffset) &&
                    TryPoint(range.endContainer,   range.endOffset,   out var endNumber,   out var endOffset))
                {
                    if (startNumber == endNumber)
                    {
                        var line = GetLine(startNumber) ?? "";
                        text = line.Substring(Math.Min(startOffset, line.Length), Math.Max(0, Math.Min(endOffset, line.Length) - Math.Min(startOffset, line.Length)));
                    }
                    else
                    {
                        var first = GetLine(startNumber) ?? "";
                        var last  = GetLine(endNumber) ?? "";
                        var parts = new List<string> { first.Substring(Math.Min(startOffset, first.Length)) };
                        if (endNumber - startNumber > 1) parts.Add(JoinLines(startNumber + 1, endNumber - 1));
                        parts.Add(last.Substring(0, Math.Min(endOffset, last.Length)));
                        text = string.Join("\n", parts);
                    }
                }
            }
            else if (_selFrom >= 0)
            {
                text = JoinLines(_selFrom, _selTo);
            }

            if (text is null || e.clipboardData is null) return;

            e.clipboardData.setData("text/plain", text);
            e.preventDefault();
        }

        /// <summary>Turns a DOM point into a line number and a character offset in that line's text.</summary>
        private bool TryPoint(Node container, uint offset, out double number, out int textOffset)
        {
            number     = 0;
            textOffset = 0;

            var element = container as HTMLElement ?? container.parentElement;
            var lineEl  = element?.closest(".tss-logviewer-line") as HTMLElement;
            if (lineEl is null || !lineEl.hasAttribute("data-line")) return false;

            number = double.Parse(lineEl.getAttribute("data-line"));
            var textEl = lineEl.querySelector(".tss-logviewer-text") as HTMLElement;
            if (textEl is null) return true;

            if (!textEl.contains(container))
            {
                // The point is in a gutter (before the text) or past it.
                textOffset = ((int)textEl.compareDocumentPosition(container) & 2) != 0 ? 0 : (GetLine(number) ?? "").Length;
                return true;
            }

            var before = document.createRange();
            before.setStart(textEl, 0);
            before.setEnd(container, offset);
            textOffset = before.toString().Length;
            return true;
        }

        #endregion

        #region Events

        private void OnScroll()
        {
            // Only the reader scrolls up: everything this class scrolls while following goes down, and a jump up
            // (Home, a line, a match) stops following before it scrolls.
            var top      = _viewport.scrollTop;
            var atBottom = _viewport.scrollHeight - top - _viewport.clientHeight <= Math.Max(2, _lineHeight / 2);

            if (atBottom && _scrollTarget < 0) SetFollowing(true);
            else if (top < _lastScrollTop - 1) SetFollowing(false);

            _lastScrollTop = top;
            Schedule();
        }

        private void OnViewportClick(MouseEvent e)
        {
            var target = e.target as HTMLElement;
            if (target is null || !target.classList.contains("tss-logviewer-ln")) return;

            var lineEl = target.closest(".tss-logviewer-line") as HTMLElement;
            if (lineEl is null || !lineEl.hasAttribute("data-line")) return;

            var number = double.Parse(lineEl.getAttribute("data-line"));

            if (e.shiftKey && _selAnchor >= 0)
            {
                _selFrom = Math.Min(_selAnchor, number);
                _selTo   = Math.Max(_selAnchor, number);
            }
            else
            {
                _selFrom = _selTo = _selAnchor = number;
            }

            window.getSelection()?.removeAllRanges();
            Redraw();
            _onLineSelected?.Invoke((int)number);
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            var mod = e.ctrlKey || e.metaKey;

            if (mod && (e.key == "f" || e.key == "F") && _toolbar.style.display != "none")
            {
                _findInput.focus();
                _findInput.@select();
                e.preventDefault();
                return;
            }

            if (e.target != _viewport) return;

            if (mod && (e.key == "a" || e.key == "A"))
            {
                if (LineCount == 0) return;
                _selFrom   = _dropped + 1;
                _selTo     = LastLineNumber;
                _selAnchor = _selFrom;
                window.getSelection()?.removeAllRanges();
                Redraw();
                e.preventDefault();
                return;
            }

            switch (e.key)
            {
                case "End":
                    ScrollToEnd();
                    break;
                case "Home":
                    SetFollowing(false);
                    _scrollTarget = 0;
                    _scrollAlignTop = true;
                    Schedule();
                    break;
                case "Escape":
                    if (_selFrom < 0) return;
                    ClearHighlight();
                    break;
                default: return;
            }

            e.preventDefault();
        }

        #endregion

        #region Drawing

        private void Changed()
        {
            if (_findStateDirty) UpdateFindState();
            UpdateEmpty();
            Schedule();
        }

        private void Schedule()
        {
            if (_frame != 0) return;
            _frame = window.requestAnimationFrame(_ =>
            {
                _frame = 0;
                Draw();
            });
        }

        private void Redraw()
        {
            _fullRedraw = true;
            Schedule();
        }

        private void Relayout()
        {
            _measureDirty = true;
            Redraw();
        }

        private void UpdateEmpty()
        {
            _empty.style.display = LineCount == 0 ? "" : "none";
        }

        private void ApplyWrap()
        {
            var wrap = _wrapSetting.HasValue ? _wrapSetting.Value : _width > 0 && _width < AUTO_WRAP_WIDTH;
            if (wrap == _wrap && !_measureDirty) return;

            _wrap = wrap;
            UpdateRootClass("tss-logviewer-wrapped", wrap);
            UpdateWrapButton();
            Relayout();
        }

        private void UpdateWrapButton()
        {
            _wrapButton.setAttribute("aria-pressed", _wrap ? "true" : "false");
        }

        private void Measure()
        {
            _measureDirty = false;

            var width = _viewport.clientWidth;
            if (width <= 0) return;

            var highest = Math.Max(1, _dropped + LineCount);
            _digits = Math.Max(2, Num(highest).Length);
            _root.style.setProperty("--tss-logviewer-digits", _digits.ToString());

            var sample = FormatTime(new DateTime(2000, 12, 31, 23, 59, 59, 999));
            _tsChars = sample.Length;
            _root.style.setProperty("--tss-logviewer-ts-chars", _tsChars.ToString());

            _probeLn.textContent = new string('0', _digits);
            _probeTs.textContent = sample;

            var lineHeight = _probe.offsetHeight;
            var charWidth  = _probeText.getBoundingClientRect().As<DOMRect>().width / 100;

            if (lineHeight > 0) _lineHeight = lineHeight;
            if (charWidth > 0) _charWidth = charWidth;

            _textLeft = _probeText.offsetLeft;
            _padRight = ParsePx(window.getComputedStyle(_probe).paddingRight);

            _width = width;

            if (!_wrapSetting.HasValue)
            {
                var wrap = width < AUTO_WRAP_WIDTH;

                if (wrap != _wrap)
                {
                    _wrap = wrap;
                    UpdateRootClass("tss-logviewer-wrapped", wrap);
                    UpdateWrapButton();
                    _fullRedraw = true;
                }
            }

            var cols = Math.Max(10, (int)Math.Floor((width - _textLeft - _padRight) / _charWidth));

            _cols = cols;
            RecountRows();
            _fullRedraw = true;
        }

        private void RecountRows()
        {
            var total = 0d;

            for (var p = _head; p < _lines.Count; p++)
            {
                var line = _lines[p];
                line.Rows = RowsOf(line);
                _cum[p]   = total;
                total    += line.Rows;
            }

            _cumEnd = total;
        }

        private int RowsOf(Line line)
        {
            if (!_wrap || line.Text.Length <= _cols) return 1;
            return (int)Math.Ceiling(line.Text.Length / (double)_cols);
        }

        /// <summary>Visual rows above live line <paramref name="index"/> (the dropped marker included).</summary>
        private double RowsBefore(int index)
        {
            var marker = _dropped > 0 ? 1 : 0;
            if (index >= LineCount) return marker + _cumEnd - Base();
            return marker + _cum[_head + index] - Base();
        }

        private double Base() => _head < _lines.Count ? _cum[_head] : _cumEnd;

        private double TotalRows() => (_dropped > 0 ? 1 : 0) + _cumEnd - Base();

        /// <summary>The live line at visual row <paramref name="row"/>.</summary>
        private int LineAtRow(double row)
        {
            var marker = _dropped > 0 ? 1 : 0;
            var target = row - marker + Base();
            int lo = _head, hi = _lines.Count - 1;
            if (hi < lo) return 0;

            if (!_wrap) return Math.Max(0, Math.Min(LineCount - 1, (int)Math.Floor(row - marker)));

            while (lo < hi)
            {
                var mid = (lo + hi + 1) / 2;
                if (_cum[mid] <= target) lo = mid;
                else hi = mid - 1;
            }

            return Math.Max(0, lo - _head);
        }

        private void Draw()
        {
            if (!_measureDirty && Math.Max(2, Num(_dropped + LineCount).Length) != _digits) _measureDirty = true;
            if (_measureDirty) Measure();
            if (_width <= 0) return;

            var clientH  = _viewport.clientHeight;
            var contentH = TotalRows() * _lineHeight + PAD * 2;
            var sizerH   = Math.Min(contentH, MAX_SCROLL_PX);

            _sizer.style.height = Px(sizerH);
            _sizer.style.width  = _wrap ? "" : Px(Math.Max(0, _textLeft + _maxLength * _charWidth + _padRight));

            _ratio = sizerH > clientH && contentH > sizerH ? (contentH - clientH) / (sizerH - clientH) : 1;
            _overflowing = contentH > clientH + 1;

            // Lines dropped above the view move what the reader looks at up: move the scroll position with them.
            if (_droppedRowsPending > 0 && !_following && _scrollTarget < 0)
            {
                var shift = _droppedRowsPending * _lineHeight / _ratio;
                SetScrollTop(Math.Max(0, _viewport.scrollTop - shift));
            }

            _droppedRowsPending = 0;

            // A jump asked for since the last frame wins over following: a scroll event still in flight from following
            // the tail may have turned following back on after the jump turned it off.
            if (_scrollTarget >= 0)
            {
                SetFollowing(false);
                var top = PAD + RowsBefore(_scrollTarget) * _lineHeight;
                var y   = _scrollAlignTop ? top - PAD : top - clientH / 2 + _lineHeight / 2;
                SetScrollTop(Math.Max(0, y / _ratio));
                _scrollTarget   = -1;
                _scrollAlignTop = false;
            }
            else if (_following)
            {
                if (_viewport.scrollTop < sizerH - clientH - 0.5) SetScrollTop(sizerH);
            }

            var scrollTop = _viewport.scrollTop;
            _virtualTop   = scrollTop * _ratio;

            UpdateMarker(scrollTop);

            if (LineCount == 0)
            {
                ClearRendered();
                UpdateJump();
                Announce();
                return;
            }

            var firstRow = Math.Max(0, Math.Floor((_virtualTop - PAD) / _lineHeight));
            var lastRow  = Math.Ceiling((_virtualTop + clientH - PAD) / _lineHeight);

            var first = Math.Max(0, LineAtRow(firstRow) - OVERSCAN);
            var last  = Math.Min(LineCount - 1, LineAtRow(lastRow) + OVERSCAN);

            DrawRange(first, last);

            var blockTop = PAD + RowsBefore(first) * _lineHeight - _virtualTop + scrollTop;
            _block.style.transform = "translateY(" + Px(blockTop) + ")";

            UpdateJump();
            Announce();
        }

        private void SetScrollTop(double top)
        {
            if (Math.Abs(_viewport.scrollTop - top) < 0.5) return;
            _viewport.scrollTop = top;
        }

        private void UpdateMarker(double scrollTop)
        {
            if (_dropped <= 0)
            {
                _marker.style.display = "none";
                return;
            }

            _marker.style.display = "";
            _marker.textContent   = _dropped == 1 ? "1 earlier line dropped".t() : "{0} earlier lines dropped".t().Replace("{0}", _dropped.ToString("N0"));
            _marker.style.transform = "translateY(" + Px(PAD - _virtualTop + scrollTop) + ")";
        }

        private bool IsLineInView(int index)
        {
            var top    = PAD + RowsBefore(index) * _lineHeight;
            var bottom = top + _lines[_head + index].Rows * _lineHeight;
            var viewTop = _viewport.scrollTop * _ratio;
            return top >= viewTop && bottom <= viewTop + _viewport.clientHeight;
        }

        private double FirstVisibleNumber()
        {
            if (LineCount == 0) return 1;
            var row = Math.Max(0, Math.Floor((_viewport.scrollTop * _ratio - PAD) / _lineHeight));
            return _dropped + 1 + LineAtRow(row);
        }

        /// <summary>Makes the drawn lines exactly [first, last] (live indices): keeps the overlap, adds and removes at the ends.</summary>
        private void DrawRange(int first, int last)
        {
            var firstNumber = _dropped + first;
            var lastNumber  = _dropped + last;

            if (_fullRedraw)
            {
                _fullRedraw = false;
                ClearRendered();
            }

            var renderedLast = _renderedFirst + _rendered.Count - 1;

            if (_rendered.Count > 0 && (firstNumber > renderedLast || lastNumber < _renderedFirst))
            {
                ClearRendered();
            }

            if (_rendered.Count == 0)
            {
                var all = document.createDocumentFragment();

                for (var n = firstNumber; n <= lastNumber; n++)
                {
                    var line = LineByNumber(n);
                    var el   = CreateLine(line, n + 1);
                    _rendered.Add(el);
                    _renderedVersion.Add(line.Version);
                    all.appendChild(el);
                }

                _renderedFirst = firstNumber;
                _block.appendChild(all);
                return;
            }

            // Drop from the front and the back.
            while (_rendered.Count > 0 && _renderedFirst < firstNumber)
            {
                _block.removeChild(_rendered[0]);
                _rendered.RemoveAt(0);
                _renderedVersion.RemoveAt(0);
                _renderedFirst++;
            }

            while (_rendered.Count > 0 && _renderedFirst + _rendered.Count - 1 > lastNumber)
            {
                var at = _rendered.Count - 1;
                _block.removeChild(_rendered[at]);
                _rendered.RemoveAt(at);
                _renderedVersion.RemoveAt(at);
            }

            // Lines whose content changed (the partial last line) are replaced in place.
            for (var i = 0; i < _rendered.Count; i++)
            {
                var number = _renderedFirst + i;
                var line   = LineByNumber(number);
                if (line.Version == _renderedVersion[i]) continue;

                var el = CreateLine(line, number + 1);
                _block.replaceChild(el, _rendered[i]);
                _rendered[i]        = el;
                _renderedVersion[i] = line.Version;
            }

            // Add before and after.
            if (firstNumber < _renderedFirst)
            {
                var before = document.createDocumentFragment();
                var added  = new List<HTMLElement>();
                var versions = new List<int>();

                for (var n = firstNumber; n < _renderedFirst; n++)
                {
                    var line = LineByNumber(n);
                    var el   = CreateLine(line, n + 1);
                    added.Add(el);
                    versions.Add(line.Version);
                    before.appendChild(el);
                }

                _block.insertBefore(before, _block.firstChild);
                _rendered.InsertRange(0, added);
                _renderedVersion.InsertRange(0, versions);
                _renderedFirst = firstNumber;
            }

            var end = _renderedFirst + _rendered.Count;

            if (end <= lastNumber)
            {
                var after = document.createDocumentFragment();

                for (var n = end; n <= lastNumber; n++)
                {
                    var line = LineByNumber(n);
                    var el   = CreateLine(line, n + 1);
                    _rendered.Add(el);
                    _renderedVersion.Add(line.Version);
                    after.appendChild(el);
                }

                _block.appendChild(after);
            }
        }

        private Line LineByNumber(double zeroBasedAbsolute) => _lines[_head + (int)(zeroBasedAbsolute - _dropped)];

        private void ClearRendered()
        {
            ClearChildren(_block);
            _rendered.Clear();
            _renderedVersion.Clear();
        }

        private HTMLElement CreateLine(Line line, double number)
        {
            var el = document.createElement("div");
            var cls = "tss-logviewer-line";

            switch (line.Severity)
            {
                case LogSeverity.Error:   cls += " tss-logviewer-error";   break;
                case LogSeverity.Warning: cls += " tss-logviewer-warning"; break;
                case LogSeverity.Debug:   cls += " tss-logviewer-debug";   break;
            }

            if (_selFrom >= 0 && number >= _selFrom && number <= _selTo) cls += " tss-selected";

            el.className = cls;
            el.setAttribute("data-line", Num(number));

            if (_lineNumbers)
            {
                var ln = document.createElement("span");
                ln.className   = "tss-logviewer-ln";
                ln.textContent = Num(number);
                el.appendChild(ln);
            }

            if (_timestamps)
            {
                var ts = document.createElement("span");
                ts.className   = "tss-logviewer-ts";
                ts.textContent = line.Time.HasValue ? FormatTime(line.Time.Value) : "";
                el.appendChild(ts);
            }

            var text = document.createElement("span");
            text.className = "tss-logviewer-text";
            FillText(text, line, number);
            el.appendChild(text);
            return el;
        }

        /// <summary>Writes the line's text into <paramref name="target"/> as text nodes and styled spans, with the find matches marked.</summary>
        private void FillText(HTMLElement target, Line line, double number)
        {
            var text = line.Text;

            List<int> marks = null;
            var current = -1;

            if (_query.Length > 0 && text.Length >= _query.Length)
            {
                var lower = text.ToLower();
                var at    = lower.IndexOf(_query, StringComparison.Ordinal);

                if (at >= 0)
                {
                    marks = new List<int>();
                    var isCurrentLine = _currentMatchEntry >= 0 && _currentMatchEntry < _matchLines.Count && _matchLines[_currentMatchEntry] == number;
                    var k = 0;

                    while (at >= 0)
                    {
                        if (isCurrentLine && k == _currentMatchIndex) current = marks.Count;
                        marks.Add(at);
                        k++;
                        at = lower.IndexOf(_query, at + _query.Length, StringComparison.Ordinal);
                    }
                }
            }

            if (line.Spans is null && marks is null)
            {
                target.textContent = text;
                return;
            }

            // Cut the text at every span and match edge, and draw each piece with what covers it.
            var cuts = new List<int> { 0, text.Length };

            if (line.Spans is object)
            {
                foreach (var span in line.Spans)
                {
                    cuts.Add(span.Start);
                    cuts.Add(span.End);
                }
            }

            if (marks is object)
            {
                foreach (var m in marks)
                {
                    cuts.Add(m);
                    cuts.Add(Math.Min(text.Length, m + _query.Length));
                }
            }

            cuts.Sort();

            var spanIndex = 0;
            var markIndex = 0;
            HTMLElement markEl = null;
            var markEl_index = -1;

            for (var c = 0; c < cuts.Count - 1; c++)
            {
                var from = cuts[c];
                var to   = cuts[c + 1];
                if (to <= from) continue;

                Segment segment = null;

                if (line.Spans is object)
                {
                    while (spanIndex < line.Spans.Length && line.Spans[spanIndex].End <= from) spanIndex++;
                    if (spanIndex < line.Spans.Length && line.Spans[spanIndex].Start <= from) segment = line.Spans[spanIndex];
                }

                var inMark = -1;

                if (marks is object)
                {
                    while (markIndex < marks.Count && marks[markIndex] + _query.Length <= from) markIndex++;
                    if (markIndex < marks.Count && marks[markIndex] <= from) inMark = markIndex;
                }

                Node piece = document.createTextNode(text.Substring(from, to - from));

                if (segment is object)
                {
                    var styled = document.createElement("span");
                    if (segment.Class is object) styled.className = segment.Class;
                    if (segment.Css is object) styled.setAttribute("style", segment.Css);
                    styled.appendChild(piece);
                    piece = styled;
                }

                if (inMark >= 0)
                {
                    if (markEl is null || markEl_index != inMark)
                    {
                        markEl       = document.createElement("mark");
                        markEl.className = inMark == current ? "tss-logviewer-match tss-logviewer-match-current" : "tss-logviewer-match";
                        markEl_index = inMark;
                        target.appendChild(markEl);
                    }

                    markEl.appendChild(piece);
                }
                else
                {
                    markEl = null;
                    target.appendChild(piece);
                }
            }
        }

        private string FormatTime(DateTime time) => _timestampFormat is object ? _timestampFormat(time) : time.ToString("HH:mm:ss.fff");

        private void SetFollowing(bool following)
        {
            if (following) _unseen = 0;
            if (_following == following) return;

            _following = following;
            UpdateRootClass("tss-logviewer-following", following);
            UpdateJump();
            _onFollowChanged?.Invoke(following);
        }

        private void UpdateJump()
        {
            var show = !_following && LineCount > 0 && _overflowing;
            _jump.style.display = show ? "" : "none";
            if (!show) return;

            _jumpText.textContent = _unseen <= 0 ? "Jump to latest".t()
                : _unseen == 1 ? "1 new line".t()
                : "{0} new lines".t().Replace("{0}", _unseen.ToString("N0"));
        }

        /// <summary>
        /// Says what arrived to a screen reader, at most once every 1.5s and only while following: the newest line when a
        /// few arrived, the count otherwise. The lines themselves are not live, so scrolling them in and out says nothing.
        /// </summary>
        private void Announce()
        {
            if (_announcePending == 0 || _announceTimer != 0) return;

            if (!_following)
            {
                _announcePending = 0;
                return;
            }

            _announceTimer = window.setTimeout(_ =>
            {
                _announceTimer = 0;
                if (_announcePending == 0 || !_following) { _announcePending = 0; return; }

                var last = _announceLast ?? "";
                if (last.Length > 200) last = last.Substring(0, 200);
                _announcer.textContent = _announcePending <= 3 ? last : "{0} new lines".t().Replace("{0}", _announcePending.ToString("N0")) + ": " + last;
                _announcePending = 0;
            }, ANNOUNCE_MS);
        }

        #endregion

        #region Helpers

        private void UpdateRootClass(string cls, bool on)
        {
            if (on) _root.classList.add(cls);
            else _root.classList.remove(cls);
        }

        private static HTMLElement ToolButton(UIcons icon, string label, string cls)
        {
            var button = Button(Att("tss-logviewer-tool " + cls, type: "button"), I(icon));
            button.setAttribute("aria-label", label);
            Raw(button).Tooltip(label);
            return button;
        }

        private static void SetDisabled(HTMLElement button, bool disabled)
        {
            if (disabled) button.setAttribute("disabled", "");
            else button.removeAttribute("disabled");
        }

        private static void Flash(HTMLElement button)
        {
            if (button is null) return;

            var icon = button.querySelector("i") as HTMLElement;
            var was  = icon?.className;
            if (icon is object) icon.className = Tesserae.Icon.Transform(UIcons.Check, UIconsWeight.Regular);
            button.classList.add("tss-logviewer-done");

            window.setTimeout(_ =>
            {
                button.classList.remove("tss-logviewer-done");
                if (icon is object) icon.className = was;
            }, 1200);
        }

        /// <summary>A pixel length with every digit kept: a scroll offset of millions must not be rounded to six figures.</summary>
        private static string Px(double value) => Transpose.Script.Write<string>("(Math.round({0} * 100) / 100) + 'px'", value);

        /// <summary>A whole number as digits, never in exponent form.</summary>
        private static string Num(double value) => Transpose.Script.Write<string>("String(Math.round({0}))", value);

        private static double ParsePx(string value)
        {
            if (string.IsNullOrEmpty(value)) return 0;
            return double.TryParse(value.Replace("px", ""), out var px) ? px : 0;
        }

        #endregion

        #region ANSI

        /// <summary>One line: its text with every escape removed, and the styled stretches of it.</summary>
        private sealed class Line
        {
            public string      Text;
            public Segment[]   Spans;
            public DateTime?   Time;
            public LogSeverity Severity;
            public int         Rows = 1;
            public int         Version;
        }

        private sealed class Segment
        {
            public int    Start;
            public int    End;
            public string Class;
            public string Css;
        }

        /// <summary>The graphic rendition in force: colours (-1 default, 0-255 palette, 0x1000000 | rgb true colour) and flags.</summary>
        private sealed class Style
        {
            public static readonly Style Default = new Style(-1, -1, 0);

            public const int BOLD      = 1;
            public const int DIM       = 2;
            public const int ITALIC    = 4;
            public const int UNDERLINE = 8;
            public const int INVERSE   = 16;
            public const int STRIKE    = 32;

            public readonly int Fg;
            public readonly int Bg;
            public readonly int Flags;

            private string _class;
            private string _css;
            private bool   _built;

            public Style(int fg, int bg, int flags)
            {
                Fg    = fg;
                Bg    = bg;
                Flags = flags;
            }

            public bool IsDefault => Fg < 0 && Bg < 0 && Flags == 0;

            public string Class { get { Build(); return _class; } }
            public string Css   { get { Build(); return _css; } }

            private void Build()
            {
                if (_built) return;
                _built = true;

                var fg = Fg;
                var bg = Bg;

                if ((Flags & INVERSE) != 0)
                {
                    var t = fg;
                    fg = bg;
                    bg = t;
                }

                var cls = "";
                var css = "";

                if ((Flags & INVERSE) != 0 && fg < 0) cls += " tss-ansi-fg-inverse";
                if ((Flags & INVERSE) != 0 && bg < 0) cls += " tss-ansi-bg-inverse";

                if (fg >= 0 && fg < 16) cls += " tss-ansi-fg-" + fg;
                else if (fg >= 16) css += "color:" + ToCss(fg) + ";";

                if (bg >= 0 && bg < 16) cls += " tss-ansi-bg-" + bg;
                else if (bg >= 16) css += "background-color:" + ToCss(bg) + ";";

                if ((Flags & BOLD) != 0)      cls += " tss-ansi-bold";
                if ((Flags & DIM) != 0)       cls += " tss-ansi-dim";
                if ((Flags & ITALIC) != 0)    cls += " tss-ansi-italic";
                if ((Flags & UNDERLINE) != 0) cls += " tss-ansi-underline";
                if ((Flags & STRIKE) != 0)    cls += " tss-ansi-strike";

                _class = cls.Length > 0 ? cls.Substring(1) : null;
                _css   = css.Length > 0 ? css : null;
            }

            private static string ToCss(int color)
            {
                if (color >= 0x1000000)
                {
                    var rgb = color & 0xFFFFFF;
                    return "rgb(" + ((rgb >> 16) & 255) + "," + ((rgb >> 8) & 255) + "," + (rgb & 255) + ")";
                }

                if (color < 232)
                {
                    var c = color - 16;
                    var r = c / 36;
                    var g = (c / 6) % 6;
                    var b = c % 6;
                    return "rgb(" + Level(r) + "," + Level(g) + "," + Level(b) + ")";
                }

                var grey = 8 + (color - 232) * 10;
                return "rgb(" + grey + "," + grey + "," + grey + ")";
            }

            private static int Level(int v) => v == 0 ? 0 : 55 + v * 40;
        }

        /// <summary>
        /// Removes every escape sequence and control character from <paramref name="raw"/>, applying the SGR ones from
        /// <paramref name="style"/> on; tabs become spaces and a carriage return starts the line over.
        /// </summary>
        private static Line Parse(string raw, Style style, out Style endStyle)
        {
            var line = new Line();

            if (raw.IndexOf('\u001b') < 0 && raw.IndexOf('\t') < 0 && raw.IndexOf('\r') < 0 && !HasControl(raw))
            {
                line.Text = raw;
                if (!style.IsDefault && raw.Length > 0) line.Spans = new[] { new Segment { Start = 0, End = raw.Length, Class = style.Class, Css = style.Css } };
                endStyle = style;
                return line;
            }

            var text     = new System.Text.StringBuilder();
            var spans    = new List<Segment>();
            var runStart = 0;
            var current  = style;
            var i        = 0;
            var n        = raw.Length;

            void Close()
            {
                if (text.Length > runStart && !current.IsDefault)
                {
                    spans.Add(new Segment { Start = runStart, End = text.Length, Class = current.Class, Css = current.Css });
                }

                runStart = text.Length;
            }

            while (i < n)
            {
                var ch = raw[i];

                if (ch == '\u001b')
                {
                    if (i + 1 >= n) break;
                    var next = raw[i + 1];

                    if (next == '[')
                    {
                        var j = i + 2;
                        while (j < n && raw[j] >= 0x30 && raw[j] <= 0x3F) j++;
                        while (j < n && raw[j] >= 0x20 && raw[j] <= 0x2F) j++;
                        if (j >= n) break;

                        if (raw[j] == 'm')
                        {
                            var parameters = raw.Substring(i + 2, j - i - 2);

                            if (parameters.Length == 0 || (parameters[0] >= '0' && parameters[0] <= '9') || parameters[0] == ';')
                            {
                                var applied = ApplySgr(current, parameters);

                                if (applied != current)
                                {
                                    Close();
                                    current = applied;
                                }
                            }
                        }

                        i = j + 1;
                        continue;
                    }

                    if (next == ']' || next == 'P' || next == 'X' || next == '^' || next == '_')
                    {
                        // A string sequence: ends at BEL or ESC \.
                        var j = i + 2;

                        while (j < n && raw[j] != '\u0007' && !(raw[j] == '\u001b' && j + 1 < n && raw[j + 1] == '\\')) j++;
                        if (j >= n) break;

                        i = raw[j] == '\u0007' ? j + 1 : j + 2;
                        continue;
                    }

                    if (next == '(' || next == ')' || next == '*' || next == '+' || next == '-' || next == '.' || next == '/' || next == '#' || next == '%')
                    {
                        i += 3;
                        continue;
                    }

                    i += 2;
                    continue;
                }

                if (ch == '\r')
                {
                    if (i + 1 < n)
                    {
                        // The line starts over: what follows replaces what came before.
                        text.Clear();
                        spans.Clear();
                        runStart = 0;
                    }

                    i++;
                    continue;
                }

                if (ch == '\t')
                {
                    var spaces = TAB_SIZE - text.Length % TAB_SIZE;
                    text.Append(' ', spaces);
                    i++;
                    continue;
                }

                if (ch < 0x20 || ch == 0x7F || (ch >= 0x80 && ch < 0xA0))
                {
                    i++;
                    continue;
                }

                // Copy a run of ordinary characters at once.
                var k = i + 1;
                while (k < n && raw[k] >= 0x20 && raw[k] != 0x7F && raw[k] != '\u001b' && !(raw[k] >= 0x80 && raw[k] < 0xA0)) k++;
                text.Append(raw, i, k - i);
                i = k;
            }

            Close();

            line.Text  = text.ToString();
            line.Spans = spans.Count > 0 ? spans.ToArray() : null;
            endStyle   = current;
            return line;
        }

        private static bool HasControl(string raw)
        {
            for (var i = 0; i < raw.Length; i++)
            {
                var ch = raw[i];
                if (ch < 0x20 || ch == 0x7F || (ch >= 0x80 && ch < 0xA0)) return true;
            }

            return false;
        }

        private static Style ApplySgr(Style style, string parameters)
        {
            var fg    = style.Fg;
            var bg    = style.Bg;
            var flags = style.Flags;

            var codes = parameters.Length == 0 ? new[] { "0" } : parameters.Split(';');

            for (var c = 0; c < codes.Length; c++)
            {
                var part = codes[c];
                var colon = part.IndexOf(':');
                var code = ParseInt(colon >= 0 ? part.Substring(0, colon) : part);

                if (code == 0) { fg = -1; bg = -1; flags = 0; }
                else if (code == 1) flags |= Style.BOLD;
                else if (code == 2) flags |= Style.DIM;
                else if (code == 3) flags |= Style.ITALIC;
                else if (code == 4) flags |= Style.UNDERLINE;
                else if (code == 7) flags |= Style.INVERSE;
                else if (code == 9) flags |= Style.STRIKE;
                else if (code == 21 || code == 22) flags &= ~(Style.BOLD | Style.DIM);
                else if (code == 23) flags &= ~Style.ITALIC;
                else if (code == 24) flags &= ~Style.UNDERLINE;
                else if (code == 27) flags &= ~Style.INVERSE;
                else if (code == 29) flags &= ~Style.STRIKE;
                else if (code >= 30 && code <= 37) fg = code - 30;
                else if (code == 39) fg = -1;
                else if (code >= 40 && code <= 47) bg = code - 40;
                else if (code == 49) bg = -1;
                else if (code >= 90 && code <= 97) fg = code - 90 + 8;
                else if (code >= 100 && code <= 107) bg = code - 100 + 8;
                else if (code == 38 || code == 48)
                {
                    int color;
                    string[] args;
                    int at;

                    // Both "38;5;n" and "38:5:n" (and "38:2::r:g:b") are in use.
                    if (colon >= 0)
                    {
                        args = part.Split(':');
                        at   = 1;
                    }
                    else
                    {
                        args = codes;
                        at   = c + 1;
                    }

                    if (!TryExtendedColor(args, ref at, colon >= 0, out color)) break;
                    if (colon < 0) c = at - 1;

                    if (code == 38) fg = color;
                    else bg = color;
                }
            }

            if (fg == style.Fg && bg == style.Bg && flags == style.Flags) return style;
            return Interned(fg, bg, flags);
        }

        private static bool TryExtendedColor(string[] args, ref int at, bool colonForm, out int color)
        {
            color = -1;
            if (at >= args.Length) return false;

            var kind = ParseInt(args[at]);

            if (kind == 5)
            {
                if (at + 1 >= args.Length) return false;
                color = Math.Max(0, Math.Min(255, ParseInt(args[at + 1])));
                at += 2;
                return true;
            }

            if (kind == 2)
            {
                // The colon form may carry a colour-space id before r, g, b.
                var start = at + 1;
                if (colonForm && args.Length - start >= 4) start++;
                if (start + 2 >= args.Length) return false;

                var r = Clamp(ParseInt(args[start]));
                var g = Clamp(ParseInt(args[start + 1]));
                var b = Clamp(ParseInt(args[start + 2]));
                color = 0x1000000 | (r << 16) | (g << 8) | b;
                at = start + 3;
                return true;
            }

            return false;
        }

        private static int Clamp(int v) => v < 0 ? 0 : v > 255 ? 255 : v;

        private static int ParseInt(string s) => int.TryParse(s, out var v) ? v : 0;

        private static readonly Dictionary<string, Style> _interned = new Dictionary<string, Style>();

        private static Style Interned(int fg, int bg, int flags)
        {
            if (fg < 0 && bg < 0 && flags == 0) return Style.Default;

            var key = fg + "|" + bg + "|" + flags;
            if (_interned.TryGetValue(key, out var style)) return style;

            if (_interned.Count > 4096) _interned.Clear();
            style = new Style(fg, bg, flags);
            _interned[key] = style;
            return style;
        }

        #endregion
    }
}
