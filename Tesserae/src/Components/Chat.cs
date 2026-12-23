using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A chat transcript surface that lays out a sequence of messages with sender attribution, avatars and
    /// timestamps. It keeps streamed replies in view while the reader is at the live edge, stops following
    /// the moment the reader scrolls away, and offers a scroll-to-latest button to re-engage.
    /// </summary>
    [Transpose.Name("tss.ChatArea")]
    public class ChatArea : IComponent, IItemsHost<IComponentWithID>
    {
        /// <summary>
        /// Where the transcript settles when it is first populated (or re-populated after <see cref="Clear"/>).
        /// </summary>
        public enum StartPosition
        {
            /// <summary>Start at the top of the transcript.</summary>
            Start,
            /// <summary>Start at the bottom (the most recent message). This is the default.</summary>
            End,
            /// <summary>Start at the last anchored turn (e.g. the reader's most recent message), with a peek of the prior content above it.</summary>
            LastAnchor
        }

        private const int BOTTOM_THRESHOLD = 32;

        private readonly HTMLElement _outerElement;
        private readonly HTMLElement _scrollContainer;
        private readonly HTMLElement _contentElement;
        private readonly HTMLElement _scrollButton;
        private readonly ObservableList<IComponentWithID> _messages;
        private readonly KeyedObservableStack _stack;

        private bool _followOutput = true;
        private bool _hasPositioned = false;
        private double _positionTimer = 0;
        private string _bubbleBackground = null;

        private StartPosition _defaultScrollPosition = StartPosition.End;
        private int _previousItemPeek = 64;

        private ChatMessage _pendingAnchor = null;
        private ChatMessage _reservedMessage = null;

        /// <summary>
        /// Raised when scrolled occurs.
        /// </summary>
        public event ComponentEventHandler<ChatArea, Event> Scrolled;
        /// <summary>
        /// Raised when received focus occurs.
        /// </summary>
        public event ComponentEventHandler<ChatArea, Event> ReceivedFocus;
        /// <summary>
        /// Raised when lost focus occurs.
        /// </summary>
        public event ComponentEventHandler<ChatArea, Event> LostFocus;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ChatArea()
        {
            _messages = new ObservableList<IComponentWithID>();

            _stack = new KeyedObservableStack(_messages, Stack.Orientation.Vertical, debounce: false).S();

            _contentElement = _stack.Render();
            _contentElement.setAttribute("role", "log");
            _contentElement.setAttribute("aria-relevant", "additions");

            _scrollContainer = Div(Att("tss-chatarea"), _contentElement);
            _scrollContainer.setAttribute("role", "region");
            _scrollContainer.setAttribute("aria-label", "Messages");
            _scrollContainer.tabIndex = 0;

            _scrollButton = BuildScrollButton();

            _outerElement = Div(Att("tss-chatarea-wrapper"), _scrollContainer, _scrollButton);

            _scrollContainer.addEventListener("scroll", (e) =>
            {
                // Follow the live edge only while the reader is at (or within a few px of) the bottom.
                var distanceFromBottom = _scrollContainer.scrollHeight - _scrollContainer.scrollTop - _scrollContainer.clientHeight;
                _followOutput = distanceFromBottom <= BOTTOM_THRESHOLD;

                UpdateScrollButton();
                Scrolled?.Invoke(this, e);
            });

            // A message can grow after it lands (a block that draws itself when it is mounted, an image that
            // loads). Until the start position is locked, place it again, so the transcript does not open part
            // way up because it was measured a frame too early. The stack is sized to the viewport and does not
            // grow itself, so its items are watched, each from the moment the stack receives it.
            var growth = new ResizeObserver((entries, obs) =>
            {
                if (_hasPositioned || _messages.Value.Count == 0) return;
                ApplyStartPosition();
                ArmPositionLock();
            });
            new MutationObserver((records, obs) =>
            {
                foreach (var record in records)
                {
                    foreach (var node in record.addedNodes)
                    {
                        if (Transpose.Script.Write<bool>("{0}.nodeType === 1", node)) growth.observe(node.As<HTMLElement>());
                    }
                    foreach (var node in record.removedNodes)
                    {
                        if (Transpose.Script.Write<bool>("{0}.nodeType === 1", node)) growth.unobserve(node.As<HTMLElement>());
                    }
                }
            }).observe(_contentElement, new MutationObserverInit { childList = true });

            DelegatedEvents.On(_scrollContainer, "focusin", (e) => ReceivedFocus?.Invoke(this, e));
            DelegatedEvents.On(_scrollContainer, "focusout", (e) => LostFocus?.Invoke(this, e));
        }

        private HTMLElement BuildScrollButton()
        {
            var button = Button(UIcons.ArrowDown).OnClick(() => ScrollToEnd(smooth: true));
            var el = button.Render();

            el.classList.add("tss-chatarea-scrollbtn");
            el.setAttribute("aria-label", "Scroll to latest");
            el.setAttribute("inert", ""); // Hidden until the reader scrolls away; then a stop like any other button

            return el;
        }

        /// <summary>
        /// Registers a callback invoked when the scroll event fires.
        /// </summary>
        public ChatArea OnScroll(ComponentEventHandler<ChatArea, Event> onScroll)
        {
            Scrolled += onScroll;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the focus event fires.
        /// </summary>
        public ChatArea OnFocus(ComponentEventHandler<ChatArea, Event> onFocus)
        {
            ReceivedFocus += onFocus;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the blur event fires.
        /// </summary>
        public ChatArea OnBlur(ComponentEventHandler<ChatArea, Event> onBlur)
        {
            LostFocus += onBlur;
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public ChatArea Background(string color)
        {
            _bubbleBackground = color;
            foreach (var msg in _messages.Value)
            {
                if (msg is ChatMessage chatMsg)
                {
                    chatMsg.Background(color);
                }
            }
            return this;
        }

        /// <summary>
        /// Sets where the transcript settles when it is first populated (or re-populated after <see cref="Clear"/>).
        /// </summary>
        public ChatArea DefaultScrollPosition(StartPosition position)
        {
            _defaultScrollPosition = position;
            return this;
        }

        /// <summary>
        /// Sets how many pixels of the previous turn stay visible above an anchored message when a new turn begins.
        /// </summary>
        public ChatArea PreviousItemPeek(int pixels)
        {
            _previousItemPeek = pixels < 0 ? 0 : pixels;
            return this;
        }

        /// <summary>
        /// Toggles the <c>aria-busy</c> state on the transcript; set it while a turn is streaming so screen readers
        /// can defer announcements until the reply completes.
        /// </summary>
        public ChatArea Busy(bool isBusy)
        {
            if (isBusy)
            {
                _contentElement.setAttribute("aria-busy", "true");
            }
            else
            {
                _contentElement.removeAttribute("aria-busy");
            }
            return this;
        }

        /// <summary>
        /// Adds the given item to the component.
        /// </summary>
        public ChatArea Add(ChatMessage message)
        {
            // Measured before this message's DOM lands, so a reader sitting within the threshold
            // re-engages following instead of needing to nudge the scrollbar or hit the button.
            ReengageFollowIfNearBottom();

            if (_bubbleBackground != null && message.BubbleBackground == null)
            {
                message.Background(_bubbleBackground);
            }
            message.SetParent(this);

            if (message.IsAnchor)
            {
                // A new turn boundary: collapse the previous turn's reserved space and re-engage following.
                ReleaseReservation();
                _pendingAnchor = message;
                _followOutput = true;
            }

            _messages.Add(message);

            // Delay slightly to let the DOM update before measuring / scrolling.
            _positionTimer = window.setTimeout((_) => OnMessageAdded(message), 10);

            return this;
        }

        /// <summary>
        /// Adds a <see cref="ChatTimeDivider"/> to the end of the transcript, between the message before it and the next
        /// one. It is not a turn: it never anchors the scroll or releases a reserved turn.
        /// </summary>
        public ChatArea Add(ChatTimeDivider divider)
        {
            ReengageFollowIfNearBottom();

            _messages.Add(divider);

            return this;
        }

        /// <summary>
        /// Inserts a batch of older messages at the top of the transcript while preserving the reader's current
        /// scroll position (so loading history above the fold does not move what they are reading).
        /// </summary>
        public ChatArea PrependRange(IEnumerable<ChatMessage> older)
        {
            var beforeHeight = _scrollContainer.scrollHeight;
            var beforeTop = _scrollContainer.scrollTop;

            int index = 0;
            foreach (var message in older)
            {
                if (_bubbleBackground != null && message.BubbleBackground == null)
                {
                    message.Background(_bubbleBackground);
                }
                message.SetParent(this);
                _messages.Insert(index, message);
                index++;
            }

            window.setTimeout((_) =>
            {
                var afterHeight = _scrollContainer.scrollHeight;
                _scrollContainer.scrollTop = beforeTop + (afterHeight - beforeHeight);
                UpdateScrollButton();
            }, 10);

            return this;
        }

        /// <summary>
        /// Runs a repopulation (typically <see cref="Clear"/> followed by a batch of <see cref="Add"/> calls) while
        /// preserving the reader's scroll position: if they were at the live edge it stays pinned to the bottom,
        /// otherwise their current position is restored so re-rendering the transcript does not yank them around.
        /// </summary>
        public ChatArea RebuildPreservingScroll(Action populate)
        {
            var wasAtBottom = IsAtBottom;
            var previousTop = _scrollContainer.scrollTop;

            populate();

            // The batch's own positioning must not fight the restore below.
            _hasPositioned = true;
            _followOutput  = wasAtBottom;

            window.setTimeout((_) =>
            {
                _scrollContainer.scrollTop = wasAtBottom ? _scrollContainer.scrollHeight : previousTop;
                UpdateScrollButton();
            }, 20);

            return this;
        }

        /// <summary>
        /// Makes the transcript exactly <paramref name="items"/>, in that order. Items already shown keep their
        /// element (they are matched by <see cref="IComponentWithID.Identifier"/>). New items at the end are added
        /// as <see cref="Add(ChatMessage)"/> adds them, so the transcript follows a streamed reply; new items at the
        /// start are added as <see cref="PrependRange"/> adds them, so the reader does not move; any other change
        /// is a <see cref="RebuildPreservingScroll"/>. <c>chat.ForEach(messages, key, render)</c> calls it on every
        /// change of a list.
        /// </summary>
        public void ReplaceItems(IReadOnlyList<IComponentWithID> items)
        {
            var next = new List<IComponentWithID>();
            var ids  = new HashSet<string>();
            foreach (var item in items ?? Array.Empty<IComponentWithID>())
            {
                if (item != null && ids.Add(item.Identifier)) next.Add(item);
            }

            var current = _messages.Value;

            if (StartsWith(next, current, 0))
            {
                for (var i = current.Count; i < next.Count; i++) AddItem(next[i]);
                return;
            }

            var head = next.Count - current.Count;
            if (current.Count > 0 && head > 0 && StartsWith(next, current, head))
            {
                var beforeHeight = _scrollContainer.scrollHeight;
                var beforeTop    = _scrollContainer.scrollTop;

                for (var i = 0; i < head; i++)
                {
                    PrepareItem(next[i]);
                    _messages.Insert(i, next[i]);
                }

                window.setTimeout((_) =>
                {
                    _scrollContainer.scrollTop = beforeTop + (_scrollContainer.scrollHeight - beforeHeight);
                    UpdateScrollButton();
                }, 10);
                return;
            }

            RebuildPreservingScroll(() =>
            {
                foreach (var item in next) PrepareItem(item);
                _messages.ReplaceAll(next);
                _pendingAnchor   = null;
                _reservedMessage = null;
            });
        }

        // Whether `list` holds every item of `part`, in order, from `offset` on.
        private static bool StartsWith(IReadOnlyList<IComponentWithID> list, IReadOnlyList<IComponentWithID> part, int offset)
        {
            if (offset + part.Count > list.Count) return false;
            for (var i = 0; i < part.Count; i++)
            {
                if (!ReferenceEquals(list[offset + i], part[i])) return false;
            }
            return true;
        }

        private void AddItem(IComponentWithID item)
        {
            switch (item)
            {
                case ChatMessage message:     Add(message); break;
                case ChatTimeDivider divider: Add(divider); break;
                default:
                    ReengageFollowIfNearBottom();
                    _messages.Add(item);
                    break;
            }
        }

        private void PrepareItem(IComponentWithID item)
        {
            if (item is ChatMessage message)
            {
                if (_bubbleBackground != null && message.BubbleBackground == null) message.Background(_bubbleBackground);
                message.SetParent(this);
            }
        }

        /// <summary>
        /// Clears the component's current state.
        /// </summary>
        public ChatArea Clear()
        {
            _messages.Clear();
            _pendingAnchor = null;
            _reservedMessage = null;
            _hasPositioned = false;
            _followOutput = true;
            return this;
        }

        /// <summary>
        /// Gets whether the transcript is currently scrolled to (or within a few pixels of) the bottom.
        /// </summary>
        public bool IsAtBottom
        {
            get
            {
                var distanceFromBottom = _scrollContainer.scrollHeight - _scrollContainer.scrollTop - _scrollContainer.clientHeight;
                return distanceFromBottom <= BOTTOM_THRESHOLD;
            }
        }

        /// <summary>
        /// Gets whether the transcript is currently following streamed output (auto-scrolling to the live edge).
        /// </summary>
        public bool IsFollowingOutput => _followOutput;

        /// <summary>
        /// Scrolls to the bottom of the transcript and re-engages following of streamed output.
        /// </summary>
        public ChatArea ScrollToEnd(bool smooth = false)
        {
            _followOutput = true;

            if (smooth && _messages.Value.Count > 0)
            {
                var last = _messages.Value[_messages.Value.Count - 1].Render();
                if (last != null)
                {
                    last.scrollIntoView(new ScrollIntoViewOptions() { behavior = ScrollBehavior.smooth, block = ScrollLogicalPosition.end });
                }
            }
            else
            {
                _scrollContainer.scrollTop = _scrollContainer.scrollHeight;
            }

            UpdateScrollButton();
            return this;
        }

        /// <summary>
        /// Scrolls to the top of the transcript.
        /// </summary>
        public ChatArea ScrollToStart(bool smooth = false)
        {
            _followOutput = false;

            if (smooth && _messages.Value.Count > 0)
            {
                var first = _messages.Value[0].Render();
                if (first != null)
                {
                    first.scrollIntoView(new ScrollIntoViewOptions() { behavior = ScrollBehavior.smooth, block = ScrollLogicalPosition.start });
                }
            }
            else
            {
                _scrollContainer.scrollTop = 0;
            }

            UpdateScrollButton();
            return this;
        }

        /// <summary>
        /// Scrolls the message with the given identifier into view. Returns false if no such message is mounted.
        /// </summary>
        public bool ScrollToMessage(string identifier, bool smooth = true)
        {
            foreach (var msg in _messages.Value)
            {
                if (msg.Identifier == identifier)
                {
                    var el = msg.Render();
                    if (el == null) return false;

                    _followOutput = false;
                    var options = new ScrollIntoViewOptions() { block = ScrollLogicalPosition.start };
                    if (smooth) { options.behavior = ScrollBehavior.smooth; } else { options.behavior = ScrollBehavior.instant; }
                    el.scrollIntoView(options);
                    UpdateScrollButton();
                    return true;
                }
            }
            return false;
        }

        internal void EnsureVisible(ChatMessage message)
        {
            if (!_followOutput) return;

            _scrollContainer.scrollTop = _scrollContainer.scrollHeight;
            UpdateScrollButton();
        }

        // Measured against the DOM as it stands right now, i.e. before whatever change is about to grow
        // it (a new message landing, or a streamed content swap). Re-engages following when the reader is
        // within BOTTOM_THRESHOLD of the live edge, so they don't have to touch the scrollbar or the button.
        internal void ReengageFollowIfNearBottom()
        {
            if (_followOutput) return;

            var distanceFromBottom = _scrollContainer.scrollHeight - _scrollContainer.scrollTop - _scrollContainer.clientHeight;
            if (distanceFromBottom <= BOTTOM_THRESHOLD)
            {
                _followOutput = true;
            }
        }

        private void OnMessageAdded(ChatMessage message)
        {
            if (!message.IsAnchor && _pendingAnchor != null)
            {
                ReserveFor(_pendingAnchor, message);
                _pendingAnchor = null;
            }

            if (!_hasPositioned)
            {
                ApplyStartPosition();
                ArmPositionLock();
            }
            else if (_followOutput)
            {
                _scrollContainer.scrollTop = _scrollContainer.scrollHeight;
            }

            UpdateScrollButton();
        }

        // Reserve enough vertical space on the answer bubble that scrolling to the bottom lands the anchor (the
        // turn's opening message) near the top with a small peek above it, letting the reply grow into the screen.
        private void ReserveFor(ChatMessage anchor, ChatMessage answer)
        {
            var viewport = _scrollContainer.clientHeight;
            if (viewport <= 0) return;

            var reserve = viewport - anchor.MeasuredHeight - _previousItemPeek;
            if (reserve < 0) reserve = 0;

            answer.ReserveMinHeight(reserve);
            _reservedMessage = answer;
        }

        private void ReleaseReservation()
        {
            if (_reservedMessage != null)
            {
                _reservedMessage.ReserveMinHeight(0);
                _reservedMessage = null;
            }
        }

        private void ApplyStartPosition()
        {
            switch (_defaultScrollPosition)
            {
                case StartPosition.Start:
                    _scrollContainer.scrollTop = 0;
                    break;
                case StartPosition.LastAnchor:
                    var anchor = FindLastAnchor();
                    if (anchor != null)
                    {
                        var target = OffsetWithin(anchor.Render()) - _previousItemPeek;
                        _scrollContainer.scrollTop = target < 0 ? 0 : target;
                    }
                    else
                    {
                        _scrollContainer.scrollTop = _scrollContainer.scrollHeight;
                    }
                    break;
                default:
                    _scrollContainer.scrollTop = _scrollContainer.scrollHeight;
                    break;
            }
        }

        private ChatMessage FindLastAnchor()
        {
            for (int i = _messages.Value.Count - 1; i >= 0; i--)
            {
                if (_messages.Value[i] is ChatMessage chatMsg && chatMsg.IsAnchor)
                {
                    return chatMsg;
                }
            }
            return null;
        }

        private double OffsetWithin(HTMLElement el)
        {
            return ((DOMRect)el.getBoundingClientRect()).top - ((DOMRect)_scrollContainer.getBoundingClientRect()).top + _scrollContainer.scrollTop;
        }

        // Keep re-applying the start position for the whole initial batch, then lock it in shortly after the last add.
        private void ArmPositionLock()
        {
            if (_positionTimer != 0)
            {
                window.clearTimeout(_positionTimer);
            }
            _positionTimer = window.setTimeout((_) =>
            {
                _hasPositioned = true;
                _positionTimer = 0;
            }, 150);
        }

        private void UpdateScrollButton()
        {
            if (IsAtBottom)
            {
                _scrollButton.classList.remove("tss-visible");
                _scrollButton.setAttribute("inert", "");
            }
            else
            {
                _scrollButton.classList.add("tss-visible");
                _scrollButton.removeAttribute("inert");
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            return _outerElement;
        }
    }

    /// <summary>
    /// One bubble in a <see cref="ChatArea"/>: content (wrapped in a <see cref="DeltaComponent"/>, so it
    /// can be replaced repeatedly while a reply streams), an optional avatar, and an optional commands
    /// slot beside it. Passing a remove handler to <see cref="OnRemove(Action{ChatMessage})"/> adds a
    /// round (x) button hanging just off the bubble's outer top corner, for a message the reader can take
    /// back — a queued message that hasn't been sent yet, a notice they can clear.
    /// </summary>
    [Transpose.Name("tss.ChatMessage")]
    public class ChatMessage : IComponentWithID, IComponent
    {
        private HTMLElement _innerElement;
        private HTMLElement _bubbleContainer;
        private HTMLElement _contentContainer;
        private HTMLElement _referencesContainer;

        private DeltaComponent _deltaComponent;
        private IComponent _currentContent;
        private ChatArea _parent;
        private HTMLButtonElement _removeButton;

        private event Action<ChatMessage> RemoveRequested;

        /// <summary>
        /// Gets or sets the identifier.
        /// </summary>
        public string Identifier { get; private set; }
        /// <summary>
        /// Gets or sets the content hash.
        /// </summary>
        public string ContentHash { get; private set; }

        /// <summary>
        /// Gets or sets the bubble background.
        /// </summary>
        public string BubbleBackground { get; private set; }

        /// <summary>
        /// Gets whether this message is a turn boundary that the transcript should settle near the top when a new turn begins.
        /// </summary>
        public bool IsAnchor { get; private set; }

        /// <summary>
        /// Gets whether the bubble carries a remove (x) button.
        /// </summary>
        public bool IsRemovable => _removeButton != null;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ChatMessage(IComponent content, IComponent avatar = null, IComponent commands = null)
        {
            Identifier = Guid.NewGuid().ToString();
            ContentHash = Guid.NewGuid().ToString();

            _currentContent = content;
            _deltaComponent = DeltaComponent(content);

            _contentContainer = Div(Att("tss-chatmessage-content"), _deltaComponent.Render());
            _referencesContainer = Div(Att("tss-chatmessage-references"));
            _referencesContainer.style.display = "none";

            _bubbleContainer = Div(Att("tss-chatmessage-bubble"), _contentContainer, _referencesContainer);

            _innerElement = Div(Att("tss-chatmessage-container tss-chat-left"));

            if (avatar != null)
            {
                _innerElement.appendChild(Div(Att("tss-chatmessage-avatar"), avatar.Render()));
            }

            _innerElement.appendChild(_bubbleContainer);

            if (commands != null)
            {
                _innerElement.appendChild(Div(Att("tss-chatmessage-commands"), commands.Render()));
            }
        }

        /// <summary>
        /// Initializes a new instance of this class with a pixel-art cat as the avatar. The cat is
        /// wrapped in a <see cref="PixelAvatarBadge"/>, so it renders as a round avatar with a
        /// background derived from its coat rather than as a loose sprite.
        /// </summary>
        public ChatMessage(IComponent content, PixelAvatar avatar, IComponent commands = null)
            : this(content, new PixelAvatarBadge(avatar), commands)
        {
        }

        /// <summary>
        /// Initializes a new instance of this class with a pixel-art cat of the given design as the
        /// avatar.
        /// </summary>
        public ChatMessage(IComponent content, byte key, PixelAvatarDesign design, IComponent commands = null)
            : this(content, new PixelAvatarBadge(key, design), commands)
        {
        }

        /// <summary>
        /// Fades new text in as the content is replaced, for a reply that streams in. Off by default.
        /// </summary>
        public ChatMessage Animated()
        {
            _deltaComponent.Animated();
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the user clicks the bubble's remove button, and adds that
        /// button to the bubble if it isn't there yet. The message does not remove itself — the handler
        /// owns whatever list the message came from, so it can drop it there and rebuild the transcript.
        /// </summary>
        public ChatMessage OnRemove(Action<ChatMessage> onRemove)
        {
            RemoveRequested += onRemove;
            EnsureRemoveButton();

            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the user clicks the bubble's remove button, and adds that
        /// button to the bubble if it isn't there yet.
        /// </summary>
        public ChatMessage OnRemove(Action onRemove) => OnRemove(_ => onRemove?.Invoke());

        /// <summary>
        /// Configures whether the bubble shows a remove (x) button. Turning it off keeps any handler
        /// registered with <see cref="OnRemove(Action{ChatMessage})"/>, so turning it back on restores
        /// the same behaviour.
        /// </summary>
        public ChatMessage Removable(bool value = true)
        {
            if (value)
            {
                EnsureRemoveButton();
            }
            else if (_removeButton != null)
            {
                _innerElement.classList.remove("tss-chatmessage-removable");
                _bubbleContainer.removeChild(_removeButton);
                _removeButton = null;
            }

            return this;
        }

        /// <summary>
        /// Removes the x button from the bubble. The same as <c>Removable(false)</c>.
        /// </summary>
        public ChatMessage NoRemove() => Removable(false);

        private void EnsureRemoveButton()
        {
            if (_removeButton != null) return;

            _removeButton = Button(Att("tss-chatmessage-remove", type: "button", ariaLabel: "Remove"), I(UIcons.CrossSmall));

            _removeButton.addEventListener("click", ev =>
            {
                // The bubble itself can be clickable (a queued message tapped to bring it back into the
                // composer), so removing it must not read as opening it.
                StopEvent(ev);
                RemoveRequested?.Invoke(this);
            });

            // A gesture recogniser (.OnTapped) reads pointer events, which a stopped click does not cover:
            // without this, removing the message would also register as a tap on the bubble. The press is
            // only kept from bubbling - the button's own click still fires.
            _removeButton.addEventListener("pointerdown", ev => ev.stopImmediatePropagation());

            _bubbleContainer.appendChild(_removeButton);
            _innerElement.classList.add("tss-chatmessage-removable");
        }
        internal void SetParent(ChatArea parent)
        {
            _parent = parent;
        }

        internal double MeasuredHeight => _innerElement.offsetHeight;

        internal void ReserveMinHeight(double pixels)
        {
            _innerElement.style.minHeight = pixels > 0 ? pixels + "px" : "";
        }

        /// <summary>
        /// Marks this message as a turn boundary. When it is added, the transcript treats it as the start of a new
        /// turn: it re-engages following and settles the message near the top of the viewport (with a peek of the
        /// previous turn above), so the reply that follows grows into the screen below it.
        /// </summary>
        public ChatMessage ScrollAnchor()
        {
            IsAnchor = true;
            _innerElement.setAttribute("tss-chat-anchor", "true");
            return this;
        }

        /// <summary>
        /// Puts the bubble on the left, the side for the other party's messages.
        /// </summary>
        public ChatMessage LeftAligned()
        {
            _innerElement.SwapClasses(new[] { "tss-chat-right" }, "tss-chat-left");
            return this;
        }

        /// <summary>
        /// Puts the bubble on the right with a tinted background, the side for the user's own messages.
        /// </summary>
        public ChatMessage RightAligned()
        {
            _innerElement.SwapClasses(new[] { "tss-chat-left" }, "tss-chat-right");
            return this;
        }

        /// <summary>
        /// Stretches the component to the full width of its parent.
        /// </summary>
        public ChatMessage FullWidth()
        {
            _innerElement.SwapClasses(new[] { "tss-chat-maxwidth" }, "tss-chat-fullwidth");
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS max-width of the component.
        /// </summary>
        public ChatMessage MaxWidth()
        {
            _innerElement.SwapClasses(new[] { "tss-chat-fullwidth" }, "tss-chat-maxwidth");
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public ChatMessage Background(string color)
        {
            BubbleBackground = color;
            _bubbleContainer.style.background = color;
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given references.
        /// </summary>
        public ChatMessage WithReferences(IEnumerable<IComponent> references)
        {
            // Attaching references (typically once, after the reply text has finished streaming) grows
            // the bubble just like a ReplaceContent swap does, so it gets the same follow treatment:
            // measure before the resize, then keep pinned to the bottom if we're following.
            _parent?.ReengageFollowIfNearBottom();

            _referencesContainer.innerHTML = "";
            bool hasRef = false;
            foreach (var r in references)
            {
                _referencesContainer.appendChild(r.Render());
                hasRef = true;
            }
            _referencesContainer.style.display = hasRef ? "flex" : "none";

            _parent?.EnsureVisible(this);
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given references.
        /// </summary>
        public ChatMessage WithReferences(IComponent reference)
        {
            return WithReferences(new[] { reference });
        }

        /// <summary>
        /// Replaces the content in the component.
        /// </summary>
        public ChatMessage ReplaceContent(IComponent newContent)
        {
            // Measured before the swap grows the bubble, so a reader within the threshold re-engages
            // following even if they had scrolled away earlier in the stream.
            _parent?.ReengageFollowIfNearBottom();

            ContentHash = Guid.NewGuid().ToString();
            _currentContent = newContent;
            _deltaComponent.ReplaceContent(newContent);
            return this;
        }

        /// <summary>
        /// Scrolls the chat to its end after this message has grown. Does nothing while the reader has scrolled up, or before the
        /// message is in a chat.
        /// </summary>
        public void KeepVisible()
        {
            if (_parent != null)
            {
                _parent.EnsureVisible(this);
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            return _innerElement;
        }
    }
}
