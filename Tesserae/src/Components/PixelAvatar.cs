using System;
using Transpose.Core;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// An animated pixel-art avatar. The artwork is stored as a grid of palette indices (see
    /// <see cref="PixelAvatarSprites"/>) and every pixel is rendered as an absolutely positioned
    /// square div, so the avatar scales crisply to any size and can be recolored by swapping its
    /// <see cref="PixelAvatarPalette"/>.
    ///
    /// Use <see cref="AttachTo"/> to perch the avatar on another component, for example on top of
    /// a button.
    /// </summary>
    [Transpose.Name("tss.pav")]
    public sealed class PixelAvatar : ComponentBase<PixelAvatar, HTMLElement>
    {
        /// <summary>The default size, in CSS pixels, of a single sprite pixel.</summary>
        public const int DefaultPixelSize = 4;

        /// <summary>The default length, in milliseconds, of a <see cref="Turn"/>.</summary>
        public const int DefaultTurnDurationMs = 320;

        /// <summary>
        /// How long an auto-idling avatar rests before falling asleep, in milliseconds. Jittered on
        /// use, so the cat does not nod off on a stopwatch.
        /// </summary>
        public const int DefaultSleepAfterMs = 16000;

        /// <summary>
        /// How long after a click a second one still counts as a double click, in milliseconds.
        /// See <see cref="ReactToClicks"/>.
        /// </summary>
        public const int DoubleClickWindowMs = 400;

        // How far the viewer sits from the sprite, as a multiple of its rendered width. Low enough
        // that the near edge visibly swings toward you mid-turn, high enough that the sprite does
        // not distort at rest.
        private const int PerspectiveFactor = 4;

        // The prop indices above the coat palette. A prop - the laptop the cat works on - is not
        // part of a coat: a palette describes a cat, and every one of the sixteen designs would
        // otherwise have to invent a laptop color for itself. They are painted from three
        // variables of their own, defaulted by the stylesheet and overridable with PropColors.
        // Declared first because static initializers run in order and BuildColorVariables reads it.
        private static readonly string[] PropVariables = { "--tss-pxav-prop", "--tss-pxav-prop-lit", "--tss-pxav-prop-shadow" };

        // Pixels reference their color through a CSS custom property rather than carrying the
        // literal color, so switching design only rewrites eleven variables on the root instead of
        // repainting the whole grid - and consumers can override a single index from CSS.
        private static readonly string[] ColorVariables = BuildColorVariables();

        // What AutoIdle drifts between. Sit and Crouch are the entry animations; their own
        // hand-overs land on SitIdle and CrouchIdle, which rest in turn.
        private static readonly PixelAvatarAnimation[] RestingPoses =
        {
            PixelAvatarAnimation.Idle,
            PixelAvatarAnimation.Sit,
            PixelAvatarAnimation.Crouch
        };

        // Waking is a little performance rather than a snap back to resting: the cat stretches,
        // then startles at whoever woke it, and only then goes back to drifting.
        private static readonly PixelAvatarAnimation[] WakeSequence =
        {
            PixelAvatarAnimation.Stretch,
            PixelAvatarAnimation.Startle
        };

        // The two click reactions. They are sequences of one rather than a plain Play so that the
        // avatar hands back to whatever it was doing once the reaction is over - an auto-idling cat
        // goes on drifting instead of being left standing in whatever the reaction chained into.
        private static readonly PixelAvatarAnimation[] PokeSequence    = { PixelAvatarAnimation.Interact };
        private static readonly PixelAvatarAnimation[] StartleSequence = { PixelAvatarAnimation.Startle };

        // The accent is not a palette index - it is an extra half-size pixel laid over each ear
        // tip, so a design can carry a spot of color the shared artwork has no cell for.
        private const double AccentScale = 0.5;

        private readonly HTMLElement   _canvas;
        private readonly HTMLElement   _accentLeft;
        private readonly HTMLElement   _accentRight;
        private readonly HTMLElement   _wear;
        private readonly HTMLElement[] _cells;
        private readonly string[]      _painted;
        private readonly int           _width;
        private readonly int           _height;

        private Action                       _pixelSizeChanged;
        private Action<PixelAvatarAnimation> _animationStarted;
        private Action<PixelAvatarAnimation> _animationFinished;
        private PixelAvatarPalette           _palette;
        private PixelAvatarDesign            _design;
        private PixelSpriteAnimation         _animation;
        private PixelAvatarFacing            _facing;
        private int                          _pixelSize;
        private int                          _frame;
        private double                       _speed;
        private double                       _timer;
        private bool                         _paused;
        private bool                         _isMounted;
        private bool                         _autoIdle;
        private int                          _restMinMs;
        private int                          _restMaxMs;
        private int                          _sleepAfterMs = DefaultSleepAfterMs;
        private int                          _restedMs;
        private int                          _sleepBudgetMs;
        private int                          _lastHoldMs;
        private PixelAvatarAnimation[]       _sequence;
        private int                          _sequenceIndex;
        private bool                         _reactsToClicks = true;
        private bool                         _hasClickHandler;
        private double                       _clickTimer;
        private PixelAvatarCostume           _costume;
        private PixelAvatarOccasion          _occasion;
        private bool                         _ownCostume;
        private bool                         _withoutGlyphs;
        private int                          _grown = -1;
        private Action                       _costumeChanged;

        private event Action<PixelAvatar, PixelAvatarAnimation> AnimationFinished;
        private event Action<PixelAvatar, PixelAvatarAnimation> AnimationStarted;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        /// <param name="key">
        /// The key the sprite artwork is scrambled with. The library ships the sheet obfuscated
        /// and does not carry the key, so the application supplies it here; the first avatar
        /// constructed is what decodes the artwork for all of them.
        /// </param>
        public PixelAvatar(byte key, PixelAvatarDesign design = PixelAvatarDesign.Black, PixelAvatarAnimation animation = PixelAvatarAnimation.Idle)
        {
            PixelAvatarSprites.Load(key);

            _width     = PixelAvatarSprites.FrameWidth;
            _height    = PixelAvatarSprites.FrameHeight;
            _cells     = new HTMLElement[_width * _height];
            _painted   = new string[_cells.Length];
            _pixelSize = DefaultPixelSize;
            _speed     = 1;
            _facing        = PixelAvatarFacing.Right;
            _autoIdle      = animation == PixelAvatarAnimation.AutoIdle;
            _sleepBudgetMs = PixelAvatarRandom.Jittered(_sleepAfterMs);
            _animation = PixelAvatarSprites.Get(animation);

            _canvas      = Div(Att("tss-pixelavatar-canvas"));
            _accentLeft  = Div(Att("tss-pixelavatar-accent"));
            _accentRight = Div(Att("tss-pixelavatar-accent"));
            _wear        = Div(Att("tss-pixelavatar-wear"));
            InnerElement = Div(Att("tss-pixelavatar", role: "img"), _canvas);

            for (var i = 0; i < _cells.Length; i++)
            {
                var cell = Div(Att("tss-pixelavatar-pixel"));
                _cells[i]   = cell;
                _painted[i] = string.Empty;
                _canvas.appendChild(cell);
            }

            // After the pixels, so the accent paints over the ear tip rather than under it.
            _canvas.appendChild(_accentLeft);
            _canvas.appendChild(_accentRight);
            _canvas.appendChild(_wear);

            ApplyPixelSize();
            SetDesign(design);
            SyncOccasion();
            RenderFrame();
            UpdateAriaLabel();

            AttachClick();

            // Registered after AttachClick so an application's own handler runs first. It only ever
            // does something when there is no such handler - see ReactToClicks.
            InnerElement.addEventListener("click", _ => ReactToClick());

            TrackMounting();
        }

        /// <summary>Gets the design currently used by the component.</summary>
        public PixelAvatarDesign DesignValue => _design;

        /// <summary>Gets the palette currently used by the component.</summary>
        public PixelAvatarPalette Palette => _palette;

        /// <summary>
        /// Gets the animation currently playing. While auto-idling this is whichever resting pose
        /// is showing, not <see cref="PixelAvatarAnimation.AutoIdle"/>.
        /// </summary>
        public PixelAvatarAnimation CurrentAnimation => _animation.Animation;

        /// <summary>
        /// Gets whether the avatar is drifting between resting poses on its own, which
        /// <see cref="PixelAvatarAnimation.AutoIdle"/> turns on and any other
        /// <see cref="Play"/> turns off.
        /// </summary>
        public bool IsAutoIdling => _autoIdle;

        /// <summary>
        /// Gets whether the avatar is asleep, which for an auto-idling one happens on its own after
        /// <see cref="SleepAfter"/> of resting.
        /// </summary>
        public bool IsAsleep => _animation.Animation == PixelAvatarAnimation.Sleep
                             || _animation.Animation == PixelAvatarAnimation.SleepIdle;

        /// <summary>
        /// Overrides how long the resting poses hold their first frame before playing their cycle,
        /// in milliseconds. The actual hold is picked uniformly from the range every time. Pass
        /// zero for both to go back to each animation's own timing.
        /// </summary>
        public PixelAvatar RestDelay(int minMs, int maxMs)
        {
            _restMinMs = minMs < 0 ? 0 : minMs;
            _restMaxMs = maxMs < _restMinMs ? _restMinMs : maxMs;
            SyncTimer();
            return this;
        }

        /// <summary>
        /// Sets how long an auto-idling avatar rests before falling asleep, in milliseconds. The
        /// value is jittered on use. Pass zero to keep it awake indefinitely. Only
        /// <see cref="PixelAvatarAnimation.AutoIdle"/> sleeps on its own; playing an animation
        /// directly never does.
        /// </summary>
        public PixelAvatar SleepAfter(int milliseconds)
        {
            _sleepAfterMs  = milliseconds < 0 ? 0 : milliseconds;
            _sleepBudgetMs = PixelAvatarRandom.Jittered(_sleepAfterMs);
            _restedMs      = 0;
            return this;
        }

        /// <summary>
        /// Restarts the countdown to <see cref="SleepAfter"/> and, if the avatar is currently
        /// asleep, wakes it with a stretch and a startle before handing it back to whatever it was
        /// doing - which for an auto-idling avatar means drifting between resting poses again.
        /// </summary>
        public PixelAvatar Wake()
        {
            _restedMs      = 0;
            _sleepBudgetMs = PixelAvatarRandom.Jittered(_sleepAfterMs);

            if (!IsAsleep) return this;

            return PlaySequence(WakeSequence);
        }

        /// <summary>
        /// Sets whether the avatar reacts to being clicked on its own: a click plays
        /// <see cref="PixelAvatarAnimation.Interact"/>, a second one inside
        /// <see cref="DoubleClickWindowMs"/> plays <see cref="PixelAvatarAnimation.Startle"/>
        /// instead, and either one on a sleeping cat wakes it with <see cref="Wake"/>. The reaction
        /// hands the avatar back to what it was doing, so an auto-idling cat goes on drifting
        /// between resting poses afterwards.
        ///
        /// It is on by default and turns itself off as soon as the avatar has a click of its own to
        /// do: registering an <see cref="OnClick"/> handler or wrapping the cat in a button with
        /// <see cref="AsButton"/> hands the click to the application. Call this to get the reaction
        /// back on top of that, or to turn it off entirely. A paused avatar never reacts, which is
        /// what keeps a <see cref="PixelAvatarBadge"/> still.
        /// </summary>
        public PixelAvatar ReactToClicks(bool value = true)
        {
            _reactsToClicks = value;

            if (!value) ClearClickTimer();
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the avatar is clicked. Doing so turns off the built-in
        /// click reaction described in <see cref="ReactToClicks"/>, since the click now belongs to
        /// the application.
        /// </summary>
        public override PixelAvatar OnClick(ComponentEventHandler<PixelAvatar, MouseEvent> onClick, bool clearPrevious = true)
        {
            if (onClick != null) _hasClickHandler = true;
            else if (clearPrevious) _hasClickHandler = false;

            return base.OnClick(onClick, clearPrevious);
        }

        /// <summary>Gets the index of the frame currently shown.</summary>
        public int CurrentFrame => _frame;

        /// <summary>
        /// Gets the rendered width of the avatar, in CSS pixels: the cat's ten columns. The frame's
        /// spare column is drawn behind him, outside this box.
        /// </summary>
        public int RenderedWidth => (_width - PixelAvatarSprites.SpareColumns) * _pixelSize;

        /// <summary>Gets the rendered height of the avatar, in CSS pixels.</summary>
        public int RenderedHeight => _height * _pixelSize;

        /// <summary>Gets or sets the size, in CSS pixels, of a single sprite pixel.</summary>
        public int PixelSizeValue
        {
            get => _pixelSize;
            set => PixelSize(value);
        }

        /// <summary>Gets or sets the direction the avatar faces.</summary>
        public PixelAvatarFacing FacingValue
        {
            get => _facing;
            set => Facing(value);
        }

        /// <summary>Gets or sets whether playback is paused.</summary>
        public bool IsPaused
        {
            get => _paused;
            set
            {
                _paused = value;
                SyncTimer();
            }
        }

        /// <summary>
        /// Sets the design (and therefore the palette) of the component.
        /// </summary>
        public PixelAvatar SetDesign(PixelAvatarDesign design)
        {
            _design = design;
            return SetPalette(PixelAvatarPalettes.Get(design));
        }

        /// <summary>
        /// Sets a custom palette, whose colors map to palette indices 1..N of the sprite data.
        /// </summary>
        public PixelAvatar SetPalette(PixelAvatarPalette palette)
        {
            if (palette == null) return this;

            _palette = palette;

            // Only the coat: the prop variables above it are not a palette's to write.
            for (byte index = 1; index <= PixelAvatarSprites.PaletteSize; index++)
            {
                InnerElement.style.setProperty(VariableName(index), _palette.CssAt(index));
            }

            RenderAccent();
            return this;
        }

        /// <summary>
        /// Sets a custom palette built from the artwork's three shading levels, the way the
        /// single-hue built-in designs are built.
        /// </summary>
        public PixelAvatar SetShades(Color highlight, Color baseColor, Color shadow, Color background = null, string name = "Custom")
        {
            return SetPalette(PixelAvatarPalette.FromShades(name, background, highlight, baseColor, shadow));
        }

        /// <summary>
        /// Recolors a single palette index. This only rewrites that index's CSS variable, so it is
        /// cheap enough to drive from a color picker's input event.
        /// </summary>
        public PixelAvatar SetColor(byte index, Color color)
        {
            if (index == 0 || index > PixelAvatarSprites.PaletteSize || color == null) return this;

            _palette = _palette.WithColor(index, color);
            InnerElement.style.setProperty(VariableName(index), color.ToHex());
            return this;
        }

        /// <summary>
        /// Recolors the props the cat handles - the laptop in
        /// <see cref="PixelAvatarAnimation.Work"/> - on this avatar. Props are deliberately outside
        /// the coat palette, so they keep one set of colors across all sixteen designs; the
        /// stylesheet gives them a slate default and this overrides it. Pass null for a shade to
        /// leave that one alone.
        /// </summary>
        /// <param name="body">The prop's body - the laptop's shell and keyboard.</param>
        /// <param name="lit">Its lit face - the screen.</param>
        /// <param name="shadow">Its shaded face - the screen as it dims between keystrokes.</param>
        public PixelAvatar PropColors(Color body, Color lit = null, Color shadow = null)
        {
            SetPropColor(PixelAvatarSprites.PropBodyIndex, body);
            SetPropColor(PixelAvatarSprites.PropLitIndex, lit);
            SetPropColor(PixelAvatarSprites.PropShadowIndex, shadow);
            return this;
        }

        private void SetPropColor(byte index, Color color)
        {
            if (color == null) return;
            InnerElement.style.setProperty(VariableName(index), color.ToHex());
        }

        /// <summary>
        /// Gets the occasion the avatar is dressed for right now, or
        /// <see cref="PixelAvatarOccasion.None"/>.
        /// </summary>
        public PixelAvatarOccasion CostumeValue => _occasion;

        /// <summary>
        /// Dresses the avatar for an occasion whatever the date, or with
        /// <see cref="PixelAvatarOccasion.None"/> keeps it out of costume even on the day. An avatar
        /// this is never called on follows <see cref="PixelAvatarOccasions"/>, which does nothing
        /// until the application enables it.
        ///
        /// A costume is worn over the coat, whose colors it leaves alone. Hats stand above the
        /// avatar's box and do not change its size; one attached to another component gets the room
        /// reserved for it. For the props and the weather that go with an occasion, put the avatar
        /// in a <see cref="PixelAvatarScene"/>.
        /// </summary>
        public PixelAvatar Costume(PixelAvatarOccasion occasion)
        {
            _ownCostume = true;
            Wear(occasion);
            return this;
        }

        // Follows the calendar unless the application has picked a costume itself. Called whenever a
        // new animation starts, so an avatar on a page left open overnight changes by itself.
        private void SyncOccasion()
        {
            if (!_ownCostume) Wear(PixelAvatarOccasions.Current);
        }

        private void Wear(PixelAvatarOccasion occasion)
        {
            if (occasion == _occasion) return;

            _occasion = occasion;
            _costume  = PixelAvatarCostume.Get(occasion);
            _grown    = _costumeChanged != null && _costume != null ? _costume.Hats.Length - 2 : -1;

            for (var i = 0; i < PropVariables.Length; i++)
            {
                if (_costume != null && _costume.Prop != null) InnerElement.style.setProperty(CostumeProp(i), _costume.Prop[i]);
                else InnerElement.style.removeProperty(CostumeProp(i));
            }

            GrowHat();
            SyncMirror();
            RenderFrame();
            _pixelSizeChanged?.Invoke();
            _costumeChanged?.Invoke();
        }

        // Lays the hat out once, relative to the left ear tip; from there on it is one element that
        // moves with the ears. A hat of several stages (the sprout) grows a stage each time the cat
        // starts something new, and then stays grown.
        private void GrowHat()
        {
            var stages = _costume == null || (_withoutGlyphs && _costume.Hovers) ? 0 : _costume.Hats.Length;
            var stage  = _grown + 1 < stages ? _grown + 1 : stages - 1;

            if (stage == _grown && stage >= 0) return;

            _grown = stage;
            ClearChildren(_wear);

            if (stage >= 0)
            {
                var rows = _costume.Hats[stage];

                for (var y = 0; y < rows.Length; y++)
                {
                    for (var x = 0; x < rows[y].Length; x++)
                    {
                        if (rows[y][x] != '.') AddWear(x - _costume.HatX, y - _costume.HatY, PixelAvatarCostume.ColorOf(rows[y][x]));
                    }
                }

                if (_costume.Glass)
                {
                    for (var y = -1; y < 3; y++)
                    {
                        for (var x = 0; x < 4; x++) AddWear(x, y, "glass");
                    }
                }
            }

            if (_costume != null && _costume.RedNose) AddWear(PixelAvatarSprites.EarSpacing + 1, 2, "red").classList.add("tss-pixelavatar-nose");
        }

        private HTMLElement AddWear(int x, int y, string color)
        {
            var cell = Div(Att("tss-pixelavatar-pixel"));
            cell.style.left            = $"{x * _pixelSize}px";
            cell.style.top             = $"{y * _pixelSize}px";
            cell.style.width           = $"{_pixelSize}px";
            cell.style.height          = $"{_pixelSize}px";
            cell.style.backgroundColor = PixelAvatarCostume.Css(color);
            _wear.appendChild(cell);
            return cell;
        }

        // Whether the hat paints over the ear tips, which hides the accent a design puts there.
        private bool HatCoversEars()
        {
            if (_costume == null || _grown < 0 || _costume.Hats.Length == 0) return false;

            var rows = _costume.Hats[_grown];
            return _costume.HatY < rows.Length && rows[_costume.HatY][_costume.HatX] != '.';
        }

        // The rows a hat stands above the avatar's box while it rests, so that whatever makes room
        // for the avatar can make room for the hat.
        internal int HatRows
        {
            get
            {
                if (_costume == null || _costume.Hats.Length == 0 || (_withoutGlyphs && _costume.Hovers)) return 0;

                var ears = PixelAvatarSprites.Get(PixelAvatarAnimation.SitIdle).Frames[0].EarY;
                return System.Math.Max(0, _costume.RowsAboveEars - ears);
            }
        }

        /// <summary>The hat's box in sprite cells around the ears of the given frame: left, top, right, bottom. Null without one.</summary>
        internal int[] HatBounds(PixelSprite sprite)
        {
            if (_grown < 0 || _costume == null || _costume.Hats.Length == 0) return null;

            var rows  = _costume.Hats[_costume.Hats.Length - 1];
            var left  = int.MaxValue;
            var right = int.MinValue;

            foreach (var row in rows)
            {
                for (var x = 0; x < row.Length; x++)
                {
                    if (row[x] == '.') continue;
                    if (x < left) left = x;
                    if (x + 1 > right) right = x + 1;
                }
            }

            var dx = sprite.EarLeftX - _costume.HatX;
            var dy = sprite.EarY     - _costume.HatY;
            return new[] { left + dx, dy, right + dx, rows.Length + dy };
        }

        // For a host that already says what a glyph over the head would.
        internal PixelAvatar WithoutGlyphs()
        {
            _withoutGlyphs = true;
            _grown         = -1;
            GrowHat();
            RenderFrame();
            return this;
        }

        // The click reaction, for a host that takes the click itself.
        internal void StartleNow() => PlaySequence(StartleSequence);

        // A badge is too small for a glyph floating over the cat, and holds one still frame, so it
        // takes the hat fully grown and has to lay itself out again when the costume changes.
        internal void TrackCostume(Action onCostumeChanged)
        {
            _costumeChanged = onCostumeChanged;
            _withoutGlyphs  = true;
            _grown          = _costume == null ? -1 : _costume.Hats.Length - 2;
            GrowHat();
            onCostumeChanged();
        }

        /// <summary>
        /// Sets the size, in CSS pixels, of a single sprite pixel. The rendered avatar ends up
        /// ten times <c>pixelSize</c> wide (the cat's own columns; the frame's spare column, where
        /// the tail can flick back, is drawn outside that box).
        /// </summary>
        public PixelAvatar PixelSize(int pixelSize)
        {
            if (pixelSize < 1) pixelSize = 1;
            if (pixelSize == _pixelSize) return this;

            _pixelSize = pixelSize;
            ApplyPixelSize();
            _grown--;
            GrowHat();
            RenderAccent();
            _pixelSizeChanged?.Invoke();
            return this;
        }

        /// <summary>
        /// Sets the direction the avatar faces, mirroring the artwork when facing left. The change
        /// is instant; use <see cref="Turn"/> to animate it.
        /// </summary>
        public PixelAvatar Facing(PixelAvatarFacing facing)
        {
            _canvas.classList.remove("tss-pixelavatar-turning");
            _facing = facing;
            SyncMirror();
            return this;
        }

        // On 1 April he walks backwards: facing one way, going the other.
        private void SyncMirror()
        {
            var backwards = _costume != null && _costume.Moonwalks && _animation.Animation == PixelAvatarAnimation.Move;
            _canvas.UpdateClassIf((_facing == PixelAvatarFacing.Left) != backwards, "tss-pixelavatar-mirrored");
        }

        /// <summary>
        /// Changes the direction the avatar faces by pivoting it about its vertical axis, so it
        /// reads as the sprite turning around rather than its pixels swapping sides. Facing the
        /// direction it already faces does nothing.
        /// </summary>
        public PixelAvatar Turn(PixelAvatarFacing facing, int durationMs = DefaultTurnDurationMs)
        {
            if (facing == _facing) return this;

            _facing = facing;

            InnerElement.style.setProperty("--tss-pxav-turn", $"{durationMs}ms");
            _canvas.classList.add("tss-pixelavatar-turning");
            SyncMirror();

            return this;
        }

        /// <summary>
        /// Pivots the avatar to face the other way. See <see cref="Turn"/>.
        /// </summary>
        public PixelAvatar TurnAround(int durationMs = DefaultTurnDurationMs)
        {
            return Turn(_facing == PixelAvatarFacing.Right ? PixelAvatarFacing.Left : PixelAvatarFacing.Right, durationMs);
        }

        /// <summary>
        /// Sets whether the sprite is drawn with a hairline halo in the theme's contrasting color.
        /// It is on by default because several palettes are pure white and several are near-black,
        /// so without it those designs disappear against one theme or the other. Turn it off when
        /// the avatar sits on a background you control and you want the artwork's colors untouched.
        /// </summary>
        public PixelAvatar Outline(bool value = true)
        {
            InnerElement.UpdateClassIf(!value, "tss-pixelavatar-flat");
            return this;
        }

        /// <summary>
        /// Overrides the color of the halo drawn by <see cref="Outline"/>, which defaults to a
        /// translucent black in light mode and a translucent white in dark mode.
        /// </summary>
        public PixelAvatar OutlineColor(string color)
        {
            InnerElement.style.setProperty("--tss-pxav-outline", color);
            return this;
        }

        /// <summary>
        /// Multiplies the playback speed of every animation. Values above 1 play faster.
        /// </summary>
        public PixelAvatar Speed(double speed)
        {
            _speed = speed <= 0 ? 1 : speed;
            SyncTimer();
            return this;
        }

        /// <summary>
        /// Plays an animation from its first frame. Animations that do not loop hand over to a
        /// follow-up animation when they finish (see <see cref="PixelSpriteAnimation.Next"/>).
        /// </summary>
        public PixelAvatar Play(PixelAvatarAnimation animation)
        {
            // Only an explicit Play decides whether the avatar is auto-idling; the hand-overs
            // below go through PlayCore so a drift between resting poses does not cancel it.
            _autoIdle = animation == PixelAvatarAnimation.AutoIdle;
            _sequence = null;

            if (_autoIdle)
            {
                _restedMs      = 0;
                _sleepBudgetMs = PixelAvatarRandom.Jittered(_sleepAfterMs);
            }

            return PlayCore(animation);
        }

        // Plays a scripted run of animations in place of the usual hand-over chain. Tick hands the
        // avatar back to whatever it was doing when the last step finishes, which is what lets a
        // wake-up or a click reaction happen without cancelling auto-idling.
        private PixelAvatar PlaySequence(PixelAvatarAnimation[] sequence)
        {
            _sequence      = sequence;
            _sequenceIndex = 1;
            return PlayCore(sequence[0]);
        }

        // A cat that ignores you is furniture. One click and it looks up; click again while it is
        // still looking and you have startled it.
        private void ReactToClick()
        {
            if (!_reactsToClicks || _hasClickHandler || _paused) return;

            var wasAsleep = IsAsleep;

            Burst();

            // Pushes the sleep countdown back either way, and when the cat was actually out this
            // plays the wake-up performance - which already ends in a startle, so there is no
            // reaction to add on top of it.
            Wake();

            if (wasAsleep)
            {
                ClearClickTimer();
                return;
            }

            if (_clickTimer != 0)
            {
                ClearClickTimer();
                PlaySequence(StartleSequence);
                return;
            }

            // The reaction plays on the first click rather than waiting out the double-click window,
            // so the cat answers immediately; a second click within the window simply overrides it.
            _clickTimer = window.setTimeout(_ => _clickTimer = 0, DoubleClickWindowMs);
            PlaySequence(PokeSequence);
        }

        // A costumed cat scatters a few pixels in its costume's colors when it is poked. They are
        // taken away on a clock rather than on animationend, which never comes in a theme that has
        // turned animation off.
        internal void Burst()
        {
            if (_costume == null || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;

            const int count  = 14;
            var       sprite = _animation.Frames[_frame];
            var       burst  = Div(Att("tss-pixelavatar-burst"));
            var       size   = $"{System.Math.Max(1, _pixelSize / 2)}px";

            for (var i = 0; i < count; i++)
            {
                var angle = i * 2 * System.Math.PI / count;
                var reach = (5 + i % 3 * 2) * _pixelSize;
                var spark = Div(Att("tss-pixelavatar-spark"));

                spark.style.width           = size;
                spark.style.height          = size;
                spark.style.backgroundColor = PixelAvatarCostume.Css(_costume.Burst[i % _costume.Burst.Length]);
                spark.style.setProperty("--tss-pxav-dx", $"{(int)(System.Math.Cos(angle) * reach)}px");
                spark.style.setProperty("--tss-pxav-dy", $"{(int)(System.Math.Sin(angle) * reach)}px");
                burst.appendChild(spark);
            }

            var ear = _facing == PixelAvatarFacing.Left ? _width - sprite.EarRightX : sprite.EarRightX - PixelAvatarSprites.SpareColumns;

            burst.style.left = $"{ear * _pixelSize}px";
            burst.style.top  = $"{sprite.EarY * _pixelSize}px";
            InnerElement.appendChild(burst);
            window.setTimeout(_ => burst.remove(), 900);
        }

        private void ClearClickTimer()
        {
            if (_clickTimer == 0) return;

            window.clearTimeout(_clickTimer);
            _clickTimer = 0;
        }

        private PixelAvatar PlayCore(PixelAvatarAnimation animation)
        {
            _animation = PixelAvatarSprites.Get(animation);
            _frame     = 0;
            _paused    = false;

            SyncOccasion();
            GrowHat();
            SyncMirror();
            RenderFrame();
            UpdateAriaLabel();
            SyncTimer();

            // The internal hook first, and separately from the public event: OnAnimationStarted
            // clears previous handlers by default, so an app wiring up its own would otherwise
            // silently unsubscribe whatever behaviour is driving this avatar.
            // Both get the resolved pose rather than what was asked for, so a Play(AutoIdle) reports
            // the resting animation that actually started.
            _animationStarted?.Invoke(_animation.Animation);
            AnimationStarted?.Invoke(this, _animation.Animation);
            return this;
        }

        /// <summary>
        /// Pauses playback on the current frame.
        /// </summary>
        public PixelAvatar Pause()
        {
            IsPaused = true;
            return this;
        }

        /// <summary>
        /// Resumes playback from the current frame.
        /// </summary>
        public PixelAvatar Resume()
        {
            IsPaused = false;
            return this;
        }

        /// <summary>
        /// Shows a specific frame of the current animation without changing playback state.
        /// </summary>
        public PixelAvatar GoToFrame(int frame)
        {
            var count = _animation.Frames.Length;
            _frame = count == 0 ? 0 : ((frame % count) + count) % count;
            RenderFrame();
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when a non-looping animation reaches its last frame, just
        /// before its follow-up animation takes over. Calling <see cref="Play"/> from the callback
        /// suppresses that hand-over.
        /// </summary>
        public PixelAvatar OnAnimationFinished(Action<PixelAvatar, PixelAvatarAnimation> onAnimationFinished, bool clearPrevious = true)
        {
            if (clearPrevious) AnimationFinished = null;
            AnimationFinished += onAnimationFinished;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked whenever a new animation starts playing.
        /// </summary>
        public PixelAvatar OnAnimationStarted(Action<PixelAvatar, PixelAvatarAnimation> onAnimationStarted, bool clearPrevious = true)
        {
            if (clearPrevious) AnimationStarted = null;
            AnimationStarted += onAnimationStarted;
            return this;
        }

        /// <summary>
        /// Wraps <paramref name="target"/> so that this avatar is anchored to one of its edges. The
        /// returned component renders the target as usual, with the avatar perched next to it.
        ///
        /// A <see cref="Modal"/> target is not wrapped - see
        /// <see cref="PixelAvatarAttachment.IsAdopted"/>.
        /// </summary>
        public PixelAvatarAttachment AttachTo(IComponent target, PixelAvatarAnchor anchor = PixelAvatarAnchor.TopLeft)
        {
            return new PixelAvatarAttachment(target, this, anchor);
        }

        /// <summary>
        /// Wraps the avatar in a <see cref="Button"/> that has no background, border, padding or
        /// minimum size, so it hugs the avatar exactly instead of the button's usual chrome. The
        /// avatar becomes the button's content via <see cref="Button.ReplaceContent"/> - the cat
        /// itself is the clickable surface - and the button's size tracks <see cref="RenderedWidth"/>
        /// / <see cref="RenderedHeight"/>, so it stays a perfect fit if <see cref="PixelSize"/> later
        /// changes.
        ///
        /// This claims the same pixel-size tracking slot <see cref="AttachTo"/> uses, so an avatar
        /// already attached to another component should not also be turned into a button.
        ///
        /// The button owns the click from here on, so the built-in click reaction is turned off -
        /// see <see cref="ReactToClicks"/>, which turns it back on if you want the cat to answer as
        /// well as act.
        /// </summary>
        public Button AsButton()
        {
            ReactToClicks(false);

            var button = UI.Button()
               .ReplaceContent(this)
               .NoBackground()
               .NoBorder()
               .NoPadding()
               .NoMinSize()
               .NoMargin();

            TrackPixelSize(() => button.Width(RenderedWidth.px()).Height(RenderedHeight.px()));

            return button;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;

        // Lets a PixelAvatarAttachment keep the room it reserves in sync with the avatar's size.
        // Only one attachment can own an avatar, so a single callback is enough.
        internal void TrackPixelSize(Action onPixelSizeChanged)
        {
            _pixelSizeChanged = onPixelSizeChanged;
            onPixelSizeChanged();
        }

        // Lets a PixelAvatarCompanion follow the animation without competing with the public
        // OnAnimationStarted event, which apps are free to take over.
        internal void TrackAnimation(Action<PixelAvatarAnimation> onAnimationStarted, Action<PixelAvatarAnimation> onAnimationFinished = null)
        {
            _animationStarted  = onAnimationStarted;
            _animationFinished = onAnimationFinished;
        }

        private void ApplyPixelSize()
        {
            var size = $"{_pixelSize}px";

            InnerElement.style.width  = $"{RenderedWidth}px";
            InnerElement.style.height = $"{RenderedHeight}px";
            InnerElement.style.setProperty("--tss-pxav-perspective", $"{RenderedWidth * PerspectiveFactor}px");

            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    var style = _cells[y * _width + x].style;
                    // The spare column sits left of the box, and mirrored it lands right of it:
                    // behind the cat either way.
                    style.left   = $"{(x - PixelAvatarSprites.SpareColumns) * _pixelSize}px";
                    style.top    = $"{y * _pixelSize}px";
                    style.width  = size;
                    style.height = size;
                }
            }
        }

        private void RenderFrame()
        {
            if (_animation.Frames.Length == 0) return;

            var sprite = _animation.Frames[_frame];
            var tail   = _costume != null && _costume.RainbowTail ? TailLength(sprite) : 0;
            var along  = 0;

            for (var i = 0; i < _cells.Length; i++)
            {
                var index = sprite.Pixels[i];
                var color = index == 0 ? string.Empty : ColorVariables[index];

                if (index != 0 && _costume != null)
                {
                    if (tail > 0 && IsTail(sprite, i))
                    {
                        color = PixelAvatarCostume.Rainbow[tail == 1 ? 0 : (int)System.Math.Round(along * 5.0 / (tail - 1))];
                        along++;
                    }
                    else if (_costume.Collar != null && sprite.HasEars && i / _width == sprite.EarY + 3)
                    {
                        var link = i % _width - sprite.EarLeftX + 1;
                        if (link >= 0 && link < _costume.Collar.Length) color = PixelAvatarCostume.Css(_costume.Collar[link]);
                    }
                }

                // Most cells keep their color between frames, so skipping the unchanged ones keeps
                // a running avatar down to a handful of style writes per frame.
                if (_painted[i] == color) continue;

                _painted[i] = color;
                _cells[i].style.backgroundColor = color;
            }

            RenderAccent();
        }

        // Index 1 draws two things only: the tail, and the left ear tip.
        private bool IsTail(PixelSprite sprite, int cell)
        {
            return sprite.Pixels[cell] == 1 && !(cell / _width == sprite.EarY && cell % _width == sprite.EarLeftX);
        }

        private int TailLength(PixelSprite sprite)
        {
            var length = 0;

            for (var i = 0; i < sprite.Pixels.Length; i++)
            {
                if (IsTail(sprite, i)) length++;
            }

            return length;
        }

        // The ear tips move from frame to frame, so the two accent squares are repositioned with
        // every repaint rather than placed once.
        private void RenderAccent()
        {
            RenderWear();

            var accent = _palette == null || HatCoversEars() ? null : _palette.Accent;

            if (accent == null || _animation.Frames.Length == 0)
            {
                _accentLeft.style.display  = "none";
                _accentRight.style.display = "none";
                return;
            }

            var sprite = _animation.Frames[_frame];

            if (!sprite.HasEars)
            {
                _accentLeft.style.display  = "none";
                _accentRight.style.display = "none";
                return;
            }

            var size = _pixelSize * AccentScale;
            var hex  = accent.ToHex();

            PlaceAccent(_accentLeft,  sprite.EarLeftX,  sprite.EarY, size, hex);
            PlaceAccent(_accentRight, sprite.EarRightX, sprite.EarY, size, hex);
        }

        private void RenderWear()
        {
            var sprite = _animation.Frames.Length == 0 ? null : _animation.Frames[_frame];

            if (_costume == null || sprite == null || !sprite.HasEars)
            {
                _wear.style.display = "none";
                return;
            }

            _wear.style.display = "block";
            _wear.style.left    = $"{(sprite.EarLeftX - PixelAvatarSprites.SpareColumns) * _pixelSize}px";
            _wear.style.top     = $"{sprite.EarY * _pixelSize}px";
        }

        private void PlaceAccent(HTMLElement element, int x, int y, double size, string color)
        {
            element.style.display         = "block";
            element.style.left            = $"{(x - PixelAvatarSprites.SpareColumns) * _pixelSize}px";
            element.style.top             = $"{y * _pixelSize}px";
            element.style.width           = $"{size}px";
            element.style.height          = $"{size}px";
            element.style.backgroundColor = color;
        }

        private void Tick()
        {
            var frames = _animation.Frames.Length;
            if (frames == 0) return;

            if (_frame + 1 < frames)
            {
                _frame++;
                RenderFrame();
                ScheduleFrame();
                return;
            }

            if (_animation.Loops)
            {
                // A resting animation has just finished one cycle. Auto-idling is the only thing
                // that gets to move the cat somewhere else at this point.
                if (_autoIdle && _animation.Rests)
                {
                    _restedMs += _lastHoldMs + _animation.DurationMs;

                    if (_sleepAfterMs > 0 && _restedMs >= _sleepBudgetMs)
                    {
                        PlayCore(PixelAvatarAnimation.Sleep);
                        return;
                    }

                    if (DriftToRestingPose()) return;
                }

                _frame = 0;
                RenderFrame();
                ScheduleFrame();
                return;
            }

            var finished = _animation;

            // Internal first, for the same reason as _animationStarted: OnAnimationFinished clears
            // previous handlers by default. Either handler may call Play, and the guard below then
            // suppresses the built-in hand-over.
            _animationFinished?.Invoke(finished.Animation);
            AnimationFinished?.Invoke(this, finished.Animation);

            // A handler is allowed to pick the next animation itself, in which case we leave it be.
            if (_animation != finished) return;

            // A scripted run (waking up) chains its own steps in place of the animation's usual
            // follow-up, then hands back to whatever the avatar was doing before it started.
            if (_sequence != null)
            {
                if (_sequenceIndex < _sequence.Length)
                {
                    var step = _sequence[_sequenceIndex];
                    _sequenceIndex++;
                    PlayCore(step);
                    return;
                }

                _sequence = null;
                PlayCore(_autoIdle ? PixelAvatarAnimation.AutoIdle : finished.Next);
                return;
            }

            if (finished.Next == finished.Animation)
            {
                _frame = 0;
                RenderFrame();
                ScheduleFrame();
                return;
            }

            PlayCore(finished.Next);
        }

        // Picks the next resting pose. Returns false when the pick is the pose already showing, so
        // the caller simply replays it rather than restarting the animation from scratch.
        private bool DriftToRestingPose()
        {
            var pick = RestingPoses[PixelAvatarRandom.Next(RestingPoses.Length)];

            if (pick == PixelAvatarAnimation.Idle   && _animation.Animation == PixelAvatarAnimation.Idle)       return false;
            if (pick == PixelAvatarAnimation.Sit    && _animation.Animation == PixelAvatarAnimation.SitIdle)    return false;
            if (pick == PixelAvatarAnimation.Crouch && _animation.Animation == PixelAvatarAnimation.CrouchIdle) return false;

            PlayCore(pick);
            return true;
        }

        private void SyncTimer()
        {
            StopTimer();
            ScheduleFrame();
        }

        // Frames are chained with timeouts rather than driven by one interval, because how long a
        // frame is held is not constant: a resting animation holds its first frame for a random
        // spell so the cat looks still rather than fidgety.
        private void ScheduleFrame()
        {
            StopTimer();

            if (_paused || !_isMounted || _animation.Frames.Length < 2) return;

            var hold = _animation.FrameDurationMs;

            if (_animation.Rests && _frame == 0)
            {
                hold = _restMaxMs > 0
                    ? PixelAvatarRandom.Between(_restMinMs, _restMaxMs)
                    : PixelAvatarRandom.Between(_animation.RestMinMs, _animation.RestMaxMs);

                _lastHoldMs = hold;
            }

            var delay = (int)System.Math.Round(hold / _speed);
            if (delay < 16) delay = 16;

            _timer = window.setTimeout(_ => Tick(), delay);
        }

        private void StopTimer()
        {
            if (_timer == 0) return;

            window.clearTimeout(_timer);
            _timer = 0;
        }

        // DomObserver's callbacks are one-shot, so each removal re-arms the mount tracking. This
        // keeps the interval alive only while the avatar is actually on screen.
        private void TrackMounting()
        {
            DomObserver.WhenMounted(InnerElement, () =>
            {
                _isMounted = true;
                SyncTimer();

                DomObserver.WhenRemoved(InnerElement, () =>
                {
                    _isMounted = false;
                    StopTimer();
                    TrackMounting();
                });
            });
        }

        private void UpdateAriaLabel()
        {
            AriaLabel = $"{_palette.Name} pixel avatar, {_animation.Animation}";
        }

        private static string VariableName(byte index)
        {
            if (index > PixelAvatarSprites.PaletteSize) return PropVariables[index - PixelAvatarSprites.PaletteSize - 1];
            return $"--tss-pxav-{index}";
        }

        private static string CostumeProp(int prop) => PropVariables[prop].Replace("--tss-pxav-", "--tss-pxav-wear-");

        private static string[] BuildColorVariables()
        {
            var variables = new string[PixelAvatarSprites.HighestIndex + 1];
            variables[0] = string.Empty;

            for (byte index = 1; index < variables.Length; index++)
            {
                // A costume's laptop is laid over the avatar's own colors for it rather than written
                // to them, so whatever PropColors set is still there when the costume comes off.
                variables[index] = index > PixelAvatarSprites.PaletteSize
                    ? $"var({CostumeProp(index - PixelAvatarSprites.PropBodyIndex)}, var({VariableName(index)}))"
                    : $"var({VariableName(index)})";
            }

            return variables;
        }
    }

    /// <summary>
    /// A component that renders another component with a <see cref="PixelAvatar"/> anchored to one
    /// of its edges. Created through <see cref="PixelAvatar.AttachTo"/> or
    /// <see cref="PixelAvatarExtensions.WithPixelAvatar"/>.
    ///
    /// By default the wrapper reserves room for the avatar on the anchored side, so the avatar
    /// stays inside the wrapper's box and cannot be clipped by a scrolling ancestor. Call
    /// <see cref="Overlap"/> to hang it outside the box instead, leaving the target's own footprint
    /// untouched.
    ///
    /// A <see cref="Modal"/> is the one target that is not wrapped: see <see cref="IsAdopted"/>.
    /// </summary>
    [Transpose.Name("tss.PixelAvatarAttachment")]
    public sealed class PixelAvatarAttachment : IComponent, ISpecialCaseStyling
    {
        // Room left between the avatar and the target when anchored to a side rather than an edge.
        private const int SideGap = 4;

        private readonly HTMLElement       _host;
        private          PixelAvatarAnchor _anchor;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public PixelAvatarAttachment(IComponent target, PixelAvatar avatar, PixelAvatarAnchor anchor = PixelAvatarAnchor.TopLeft)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (avatar == null) throw new ArgumentNullException(nameof(avatar));

            Target  = target;
            Avatar  = avatar;
            _anchor = anchor;

            // A modal is not laid out by whoever builds it - it centers itself inside its own
            // full-screen container and is put on screen by Show() - so a wrapper around it would
            // simply be dropped. It lends its own box instead, and the avatar hangs off the outside
            // of it, perched on the dialog rather than sitting in a band inside it. That is overlap
            // mode, so a modal turns it on for itself; Overlap(false) moves the cat inside.
            var modal = target as Modal;

            IsAdopted = modal != null;

            if (IsAdopted)
            {
                _host = target.Render();
                _host.classList.add("tss-pixelavatar-adopted");
                _host.classList.add($"{anchor}");
                _host.appendChild(avatar.Render());
                Overlap();

                // So ShowEmbedded can pull the cat back inside: embedded in someone else's layout,
                // there is no room above the modal to hang off.
                modal._pixelAvatar = this;
            }
            else
            {
                _host = Div(Att($"tss-pixelavatar-host {anchor}"), target.Render(), avatar.Render());
            }

            avatar.TrackPixelSize(UpdateReservedSpace);

            // An avatar perched on a top edge with room to walk along gets a life of its own. An
            // OmniBox additionally gives the companion something to react to - typing, and a caret
            // to pad over to - which a modal does not, so that cat only roams.
            var omniBox = Target as OmniBox;

            if ((omniBox != null || IsAdopted) && IsTopAnchor(anchor))
            {
                Companion = new PixelAvatarCompanion(omniBox, avatar, _host, anchor);
            }
        }

        /// <summary>Gets the avatar anchored to the target.</summary>
        public PixelAvatar Avatar { get; }

        /// <summary>Gets the component the avatar is anchored to.</summary>
        public IComponent Target { get; }

        /// <summary>
        /// Gets whether the target lends its own box to the avatar instead of being wrapped, which
        /// is what a <see cref="Modal"/> target does. An adopted target is still the component the
        /// application goes on using - <see cref="Modal.Show"/> and the rest all still apply - and
        /// this attachment's <see cref="Render"/> returns the target's own element. Adopted targets
        /// start in <see cref="Overlap"/> mode so the avatar sits outside the dialog.
        /// </summary>
        public bool IsAdopted { get; }

        /// <summary>
        /// Gets the behaviour driving the avatar, or null when there is none. Set when the anchor is
        /// one of the <c>Top*</c> ones and the target is either an <see cref="OmniBox"/> or a
        /// <see cref="Modal"/>.
        /// </summary>
        public PixelAvatarCompanion Companion { get; }

        /// <summary>Gets the element sizing helpers should style, which is the wrapper itself so the
        /// avatar stays anchored to the target's edges.</summary>
        public HTMLElement StylingContainer => _host;

        /// <summary>Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.</summary>
        public bool PropagateStylesToWrapper => true;

        /// <summary>
        /// Moves the avatar to a different edge of the target.
        /// </summary>
        public PixelAvatarAttachment Anchor(PixelAvatarAnchor anchor)
        {
            _host.classList.remove($"{_anchor}");
            _anchor = anchor;
            _host.classList.add($"{anchor}");
            UpdateReservedSpace();
            return this;
        }

        /// <summary>
        /// Lets the avatar hang outside the wrapper's box instead of reserving room for it, so the
        /// target keeps exactly the footprint it would have on its own. Beware that an avatar in
        /// overlap mode is clipped by any ancestor that scrolls or hides its overflow.
        ///
        /// An adopted <see cref="Modal"/> starts in overlap mode, so the cat perches on the outside
        /// of the dialog; <c>Overlap(false)</c> moves it into a reserved band inside instead.
        /// </summary>
        public PixelAvatarAttachment Overlap(bool value = true)
        {
            _host.UpdateClassIf(value, "tss-pixelavatar-overlap");
            return this;
        }

        /// <summary>
        /// Nudges the avatar away from its anchor by a number of CSS pixels, with positive values
        /// moving it right and down.
        /// </summary>
        public PixelAvatarAttachment Offset(int x, int y)
        {
            _host.style.setProperty("--tss-pxav-dx", $"{x}px");
            _host.style.setProperty("--tss-pxav-dy", $"{y}px");
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _host;

        private static bool IsTopAnchor(PixelAvatarAnchor anchor)
        {
            return anchor == PixelAvatarAnchor.TopLeft
                || anchor == PixelAvatarAnchor.TopCenter
                || anchor == PixelAvatarAnchor.TopRight;
        }

        private void UpdateReservedSpace()
        {
            var isSideAnchor = _anchor == PixelAvatarAnchor.LeftCenter || _anchor == PixelAvatarAnchor.RightCenter;
            var headroom     = isSideAnchor ? 0 : Avatar.HatRows * Avatar.PixelSizeValue;
            var reserved     = isSideAnchor ? Avatar.RenderedWidth + SideGap : Avatar.RenderedHeight + headroom;

            // Room for a hat goes above the avatar: it still stands on the target.
            _host.style.setProperty("--tss-pxav-headroom", $"{headroom}px");
            _host.style.setProperty("--tss-pxav-reserve", $"{reserved}px");
        }
    }

    /// <summary>
    /// Fluent helpers for attaching a <see cref="PixelAvatar"/> to any component.
    /// </summary>
    public static class PixelAvatarExtensions
    {
        /// <summary>
        /// Wraps the component so that <paramref name="avatar"/> is perched on one of its edges.
        /// </summary>
        public static PixelAvatarAttachment WithPixelAvatar(this IComponent component, PixelAvatar avatar, PixelAvatarAnchor anchor = PixelAvatarAnchor.TopLeft)
        {
            return new PixelAvatarAttachment(component, avatar, anchor);
        }

        /// <summary>
        /// Wraps the component so that a new avatar with the given design is perched on one of its
        /// edges. The avatar is available through <see cref="PixelAvatarAttachment.Avatar"/>. See
        /// <see cref="PixelAvatar(byte, PixelAvatarDesign, PixelAvatarAnimation)"/> for the key.
        /// </summary>
        public static PixelAvatarAttachment WithPixelAvatar(this IComponent component, byte key, PixelAvatarDesign design, PixelAvatarAnchor anchor = PixelAvatarAnchor.TopLeft)
        {
            return new PixelAvatarAttachment(component, new PixelAvatar(key, design), anchor);
        }

        /// <summary>
        /// Perches an avatar on one of the modal's own edges. A modal lends its box to the avatar
        /// rather than being wrapped, so the modal itself is returned and the caller goes on using
        /// it as usual. Reach the attachment - and its companion - through
        /// <see cref="PixelAvatar.AttachTo"/> when you need to tune it.
        /// </summary>
        public static Modal WithPixelAvatar(this Modal modal, PixelAvatar avatar, PixelAvatarAnchor anchor = PixelAvatarAnchor.TopLeft)
        {
            avatar.AttachTo(modal, anchor);
            return modal;
        }

        /// <summary>
        /// Perches a new avatar with the given design on one of the modal's own edges. See
        /// <see cref="PixelAvatar(byte, PixelAvatarDesign, PixelAvatarAnimation)"/> for the key.
        /// </summary>
        public static Modal WithPixelAvatar(this Modal modal, byte key, PixelAvatarDesign design, PixelAvatarAnchor anchor = PixelAvatarAnchor.TopLeft)
        {
            return modal.WithPixelAvatar(new PixelAvatar(key, design), anchor);
        }
    }
}
