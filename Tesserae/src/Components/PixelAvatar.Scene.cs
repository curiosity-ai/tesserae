using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A <see cref="PixelAvatar"/> in costume for a <see cref="PixelAvatarOccasion"/>, on a colored
    /// field with everything else that goes with the day: the pumpkin and the bats, the present and
    /// the snow, the pie whose steam spells π. For a splash, an empty state or an announcement.
    ///
    /// The field is part of it, because the weather needs one - snow does not show on a white page -
    /// and it keeps the props inside a box of their own rather than over a neighbour. It is drawn on
    /// one canvas, only while on screen, and stands still under reduced motion. Clicking it startles
    /// the cat; the birthday candle goes out, and so does the pumpkin.
    /// </summary>
    [Transpose.Name("tss.PixelAvatarScene")]
    public sealed class PixelAvatarScene : IComponent
    {
        // The scene in sprite cells. The cat's box starts at column 5 and stands on row 14.
        private const int Columns  = 25;
        private const int Rows     = 17;
        private const int Floor    = 14;
        private const int CatLeft  = 5;
        private const int FrameMs  = 80;
        private const int LeapMs   = 3600;

        // The instant a scene that does not move is drawn at, picked so every one shows its best.
        private const double StillAt = 1700;

        private static readonly string[] Heart = { "r.r", "rrr", ".r." };
        private static readonly string[] Pi    = { "ppppp", ".p.p.", ".p.p.", ".p..p" };

        private readonly HTMLElement              _container;
        private readonly HTMLCanvasElement        _canvas;
        private readonly CanvasRenderingContext2D _context;
        private readonly PixelAvatar              _avatar;
        private readonly PixelAvatarOccasion      _occasion;
        private readonly Look                     _look;

        private IntersectionObserver _visibility;
        private int                  _pixelSize;
        private bool                 _mounted, _seen, _still;
        private double               _timer;
        private double               _clickedAt = -100000;
        private double               _leaptAt;

        /// <summary>
        /// Initializes a new instance of this class. The avatar is dressed for the occasion with
        /// <see cref="PixelAvatar.Costume"/> and sized to the scene.
        /// </summary>
        public PixelAvatarScene(PixelAvatar avatar, PixelAvatarOccasion occasion, int pixelSize = 8)
        {
            _avatar   = avatar ?? throw new ArgumentNullException(nameof(avatar));
            _occasion = occasion;
            _look     = LookOf(occasion);

            _canvas = new HTMLCanvasElement();
            _canvas.setAttribute("aria-hidden", "true");
            _context = _canvas.getContext("2d").As<CanvasRenderingContext2D>();

            // The pie's steam is the π and the laptop is the terminal, so the glyphs an avatar on
            // its own carries for those two would say it twice.
            _avatar.Costume(occasion).WithoutGlyphs().ReactToClicks(false);
            _avatar.Play(_look.Animation);

            _container = Div(Att("tss-pixelavatar-scene"), _canvas, _avatar.Render());
            _container.addEventListener("click", _ => Startle());

            PixelSize(pixelSize);
            DomObserver.WhenMounted(_container, OnMounted);
        }

        /// <summary>Gets the avatar in the scene.</summary>
        public PixelAvatar Avatar => _avatar;

        /// <summary>Gets the occasion the scene is set for.</summary>
        public PixelAvatarOccasion Occasion => _occasion;

        /// <summary>
        /// Sets the size, in CSS pixels, of a single sprite pixel. The scene is 25 of them wide and
        /// 17 high.
        /// </summary>
        public PixelAvatarScene PixelSize(int pixelSize)
        {
            _pixelSize = System.Math.Max(1, pixelSize);
            _avatar.PixelSize(_pixelSize);

            _container.style.width  = $"{Columns * _pixelSize}px";
            _container.style.height = $"{Rows    * _pixelSize}px";
            _container.style.setProperty("--tss-pxav-leap", $"{-3 * _pixelSize}px");

            var cat = _avatar.Render();
            cat.style.left = $"{CatLeft * _pixelSize}px";
            cat.style.top  = $"{(Floor - PixelAvatarSprites.FrameHeight) * _pixelSize}px";

            // The halo has to contrast with this field, not with the page's theme.
            _avatar.OutlineColor(_look.DarkField ? "rgba(255, 255, 255, 0.6)" : "rgba(20, 18, 24, 0.7)");

            Draw();
            return this;
        }

        /// <summary>Renders the component's root HTML element.</summary>
        public HTMLElement Render() => _container;

        private void OnMounted()
        {
            _mounted = true;
            _still   = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
            _leaptAt = Now();

            if (_still) _avatar.Pause();

            _visibility = new IntersectionObserver((entries, _) =>
            {
                _seen = entries[entries.Length - 1].isIntersecting;
                Loop();
            });
            _visibility.observe(_container);

            Draw();

            DomObserver.WhenRemoved(_container, () =>
            {
                _mounted = false;
                _visibility.disconnect();
                Loop();
                DomObserver.WhenMounted(_container, OnMounted);
            });
        }

        private void Loop()
        {
            window.clearTimeout(_timer);
            if (!_mounted || !_seen || _still) return;

            _timer = window.setTimeout(_ =>
            {
                Leap();
                Draw();
                Loop();
            }, FrameMs);
        }

        private void Startle()
        {
            if (_still) return;

            _clickedAt = Now();
            _avatar.Burst();
            _avatar.StartleNow();
        }

        // Two of the days have the cat jumping: at the lantern, and in low gravity on the Moon.
        private void Leap()
        {
            var now = Now();

            if (_occasion == PixelAvatarOccasion.AprilFools)
            {
                // The moonwalk: in from the left, out to the right, facing the way it came from.
                var x = (now * 0.0045) % (Columns + 12) - 11;
                _avatar.Render().style.left = $"{System.Math.Floor(x) * _pixelSize}px";
                return;
            }

            if (!_look.Leaps || now - _leaptAt < LeapMs || now - _clickedAt < 1500) return;

            _leaptAt = now;

            if (_occasion == PixelAvatarOccasion.MoonLanding)
            {
                _avatar.Speed(0.22);
                _container.classList.add("tss-pixelavatar-scene-leap");
                window.setTimeout(_ =>
                {
                    _avatar.Speed(1);
                    _container.classList.remove("tss-pixelavatar-scene-leap");
                }, 2050);
            }

            _avatar.Play(PixelAvatarAnimation.JumpUp);
        }

        private static double Now() => performance.now();

        // -- drawing ----------------------------------------------------------------------------

        private void Cell(double x, double y, string color, double size = 1)
        {
            _context.fillStyle = color;
            _context.fillRect(x * _pixelSize, y * _pixelSize, size * _pixelSize, size * _pixelSize);
        }

        // Half cells need an even backing store to stay square; two device pixels per CSS pixel do it.
        private void Draw()
        {
            const int scale = 2;

            var width  = (uint)(Columns * _pixelSize * scale);
            var height = (uint)(Rows    * _pixelSize * scale);

            if (_canvas.width != width || _canvas.height != height)
            {
                _canvas.width  = width;
                _canvas.height = height;
            }

            _context.setTransform(scale, 0, 0, scale, 0, 0);
            _context.fillStyle = _look.Field;
            _context.fillRect(0, 0, Columns * _pixelSize, Rows * _pixelSize);

            var t     = _still || !_mounted ? StillAt : Now();
            var since = Now() - _clickedAt;

            Weather(t);

            _context.fillStyle = _look.Ground;
            _context.fillRect(0, Floor * _pixelSize, Columns * _pixelSize, (Rows - Floor) * _pixelSize);

            Props(t, since);
        }

        // Noise that is the same on every run, so a scene can be compared with itself.
        private static double Noise(double n)
        {
            var x = System.Math.Sin(n * 127.1 + 311.7) * 43758.5453;
            return x - System.Math.Floor(x);
        }

        private static double Fraction(double x) => x - System.Math.Floor(x);

        private static double Floored(double x) => System.Math.Floor(x);

        private void Weather(double t)
        {
            switch (_occasion)
            {
                case PixelAvatarOccasion.NewYear:
                {
                    var colors = new[] { "#FF4FA0", "#FFC93C", "#38D0E8", "#FFFFFF" };

                    for (var i = 0; i < 4; i++)
                    {
                        var q = t / 1500 + i * 0.37;
                        var k = Floored(q);
                        var u = q - k;
                        var x = 3 + Floored(Noise(k * 7 + i) * (Columns - 6));
                        var y = 2 + Floored(Noise(k * 3 + i * 5) * 7);
                        var c = colors[(int)(k + i) % 4];

                        if (u < 0.3) { Cell(x, Floor - (Floor - y) * u / 0.3, c, 0.5); continue; }
                        if (u >= 0.9) continue;

                        var r = Floored((u - 0.3) * 7) + 1;

                        for (var a = 0; a < 8; a++)
                        {
                            var angle = a * System.Math.PI / 4;
                            Cell(x + System.Math.Round(System.Math.Cos(angle) * r), y + System.Math.Round(System.Math.Sin(angle) * r + (u > 0.7 ? 1 : 0)), c, u > 0.7 ? 0.5 : 1);
                        }
                    }
                    break;
                }
                case PixelAvatarOccasion.LunarNewYear:
                case PixelAvatarOccasion.CatDay:
                    for (var i = 0; i < 12; i++) Cell(Floored(Noise(i) * Columns), Fraction(t / 4200 + Noise(i + 20)) * Floor, "#FFC93C", 0.5);
                    break;

                case PixelAvatarOccasion.ValentinesDay:
                    for (var i = 0; i < 5; i++)
                    {
                        var x = 2 + Floored((i + 0.5) / 5 * (Columns - 4)) + System.Math.Round(System.Math.Sin(t / 600 + i));
                        var y = Floor - Floored(Fraction(t / 5200 + Noise(i + 3)) * (Floor + 4)) - 3;
                        Art(Heart, x, y, _ => i % 2 == 0 ? "#FFFFFF" : "#D81F45");
                    }
                    break;

                case PixelAvatarOccasion.MoonLanding:
                    for (var i = 0; i < 26; i++)
                    {
                        if (Noise(i + Floored(t / 900 + i)) > 0.15) Cell(Floored(Noise(i) * Columns), Floored(Noise(i + 90) * Floor), i % 4 == 0 ? "#FFFFFF" : "#8A93B8", 0.5);
                    }

                    for (var y = 0; y < 5; y++)
                    {
                        for (var x = 0; x < 5; x++)
                        {
                            if ((x - 2) * (x - 2) + (y - 2) * (y - 2) < 6) Cell(17 + x, 1 + y, (x + y * 2) % 5 < 2 ? "#3FAE6A" : "#3C8DF0");
                        }
                    }
                    break;

                case PixelAvatarOccasion.ProgrammersDay:
                {
                    var fade = new[] { "#D9FFE4", "#4FD67A", "#2FA457", "#217A40", "#18592F", "#113F22", "#0C2A17" };

                    for (var x = 0; x < Columns; x += 2)
                    {
                        var head = Floored((t * (0.004 + Noise(x + 50) * 0.006) + Noise(x + 9) * 40) % (Floor + 10));

                        for (var k = 0; k < fade.Length; k++)
                        {
                            var y = head - k;
                            if (y >= 0 && y < Floor && Noise(x * 31 + y) > 0.25) Cell(x, y, fade[k], 0.5);
                        }
                    }
                    break;
                }
                case PixelAvatarOccasion.Halloween:
                    for (var i = 0; i < 3; i++)
                    {
                        var x  = Floored((t * 0.004 + i * 13) % (Columns + 6)) - 3;
                        var y  = 1 + i * 3 + System.Math.Round(System.Math.Sin(t / 500 + i * 2));
                        var up = Floored(t / 160 + i) % 2 != 0;

                        for (var wing = -2; wing <= 2; wing++)
                        {
                            var reach = System.Math.Abs(wing);
                            Cell(x + wing, y + (reach == 0 ? 0 : reach == 1 ? (up ? -1 : 0) : (up ? 0 : 1)), "#3A1458");
                        }
                    }
                    break;

                case PixelAvatarOccasion.Advent:
                    Snow(t, 18, 1);
                    break;

                case PixelAvatarOccasion.Christmas:
                    Snow(t, 40, 0.5);
                    break;
            }
        }

        private void Snow(double t, int flakes, double largest)
        {
            for (var i = 0; i < flakes; i++)
            {
                var x = Floored(Noise(i + 5) * Columns) + System.Math.Round(System.Math.Sin(t / 900 + i));
                Cell(x, Floored(Fraction(t / (5000 + Noise(i) * 4000) + Noise(i + 70)) * Floor), "#FFFFFF", i % 3 == 0 ? largest : 0.5);
            }
        }

        private void Props(double t, double since)
        {
            foreach (var prop in _look.Props)
            {
                var sway = 0.0;

                // The lantern hangs from a string, so only what is below it swings.
                if (_occasion == PixelAvatarOccasion.LunarNewYear) sway = System.Math.Round(System.Math.Sin(t / 700) * (since < 1200 ? 1.6 : 0.8));

                for (var y = 0; y < prop.Rows.Length; y++)
                {
                    for (var x = 0; x < prop.Rows[y].Length; x++)
                    {
                        var letter = prop.Rows[y][x];
                        if (letter == '.') continue;

                        // L is the light inside the pumpkin: it flickers, and a click blows it out.
                        var color = letter == 'L'
                            ? (since < 900 ? "#3B1205" : Floored(t / 140) % 5 != 0 ? "#FFE45C" : "#FFB52E")
                            : _look.Colors[letter];

                        Cell(prop.X + x + (y > 1 ? sway : 0), prop.Y + y, color);
                    }
                }
            }

            switch (_occasion)
            {
                case PixelAvatarOccasion.PiDay:
                {
                    var up = Floored(t / 350) % 2;
                    Art(Pi, 17, 2 + up, _ => "#FFFFFF");
                    Cell(18 + up, 8, "#FFFFFF", 0.5);
                    Cell(21 - up, 8, "#FFFFFF", 0.5);
                    break;
                }
                case PixelAvatarOccasion.Diwali:
                    Flame(18, 10, t);
                    Flame(3,  10, t + 200);
                    break;

                case PixelAvatarOccasion.Birthday:
                    if (since > 1600)
                    {
                        Cell(19, 6, Floored(t / 130) % 3 != 0 ? "#FFC93C" : "#FF7A1A");
                        if (Floored(t / 170) % 2 != 0) Cell(19, 5, "#FFF1B8", 0.5);
                    }
                    break;

                case PixelAvatarOccasion.PirateDay:
                    if (Floored(t / 400) % 3 == 0) Cell(20, 8, "#FFF1B8", 0.5);
                    break;

                case PixelAvatarOccasion.MoonLanding:
                    for (var x = 0; x < Columns; x += 6)
                    {
                        for (var k = 0; k < 3; k++) Cell(x + k + Floored(Noise(x + 100) * 3), Floor + 1, "#858B99");
                    }
                    break;

                case PixelAvatarOccasion.Pride:
                    for (var y = 1; y < Floor; y++) Cell(16, y, "#6B7280");

                    for (var y = 0; y < PixelAvatarCostume.Rainbow.Length; y++)
                    {
                        for (var x = 0; x < 8; x++) Cell(17 + x, 2 + y + System.Math.Round(System.Math.Sin(t / 300 - x * 0.8) * 0.6), PixelAvatarCostume.Rainbow[y]);
                    }
                    break;
            }
        }

        private void Flame(double x, double y, double t)
        {
            var step = Floored(t / 130) % 3;
            Cell(x, y, "#FFB52E");
            Cell(x, y - 1, step > 0 ? "#FFC93C" : "#FFB52E");
            if (step > 0) Cell(x, y - 2, "#FFF1B8", step > 1 ? 0.5 : 1);
        }

        private void Art(string[] rows, double left, double top, Func<char, string> color)
        {
            for (var y = 0; y < rows.Length; y++)
            {
                for (var x = 0; x < rows[y].Length; x++)
                {
                    if (rows[y][x] != '.') Cell(left + x, top + y, color(rows[y][x]));
                }
            }
        }

        // -- what each day looks like -----------------------------------------------------------

        private sealed class Prop
        {
            internal readonly int      X, Y;
            internal readonly string[] Rows;

            internal Prop(int x, int y, params string[] rows)
            {
                X    = x;
                Y    = y;
                Rows = rows;
            }
        }

        private sealed class Look
        {
            internal string                   Field, Ground;
            internal bool                     DarkField;
            internal bool                     Leaps;
            internal PixelAvatarAnimation     Animation = PixelAvatarAnimation.SitIdle;
            internal Prop[]                   Props     = new Prop[0];
            internal Dictionary<char, string> Colors    = new Dictionary<char, string>();

            internal Look(string field, string ground, bool dark = false)
            {
                Field     = field;
                Ground    = ground;
                DarkField = dark;
            }
        }

        private static Look LookOf(PixelAvatarOccasion occasion)
        {
            switch (occasion)
            {
                case PixelAvatarOccasion.NewYear: return new Look("#1B1F4B", "#10132F", dark: true);

                case PixelAvatarOccasion.LunarNewYear: return new Look("#C8202F", "#8F1220", dark: true)
                {
                    Leaps  = true, Animation = PixelAvatarAnimation.Idle,
                    Props  = new[] { new Prop(16, 0, "...k...", "...k...", "..yyy..", ".rRrRr.", "rRrRrRr", "rRrRrRr", ".rRrRr.", "..yyy..", "...y...", "...y...") },
                    Colors = new Dictionary<char, string> { ['k'] = "#5E0B14", ['r'] = "#FF5A4A", ['R'] = "#F0382F", ['y'] = "#FFC93C" }
                };

                case PixelAvatarOccasion.ValentinesDay: return new Look("#FFB3CB", "#F27CA3");

                case PixelAvatarOccasion.PiDay: return new Look("#8FD3F0", "#4C9FC4")
                {
                    Animation = PixelAvatarAnimation.Idle,
                    Props     = new[] { new Prop(16, 10, ".tttttt.", "tTtTtTtT", "ssssssss", ".ssssss.") },
                    Colors    = new Dictionary<char, string> { ['t'] = "#F2B65A", ['T'] = "#C9352F", ['s'] = "#EDEFF2" }
                };

                case PixelAvatarOccasion.StPatricksDay: return new Look("#BFE8A8", "#5FB548")
                {
                    Props  = new[] { new Prop(17, 7, "..lll..", "..lMl..", "lllMlll", "llMMMll", "lll.lll", "...M...", "..M....") },
                    Colors = new Dictionary<char, string> { ['l'] = "#0E8A45", ['M'] = "#0A6B35" }
                };

                case PixelAvatarOccasion.AprilFools: return new Look("#FFD84D", "#111418") { Animation = PixelAvatarAnimation.Move };

                case PixelAvatarOccasion.Easter: return new Look("#CDB8F5", "#8FCB6B")
                {
                    Props  = new[] { new Prop(15, 9, ".aa.", "abab", "baba", "aaaa", ".aa."), new Prop(20, 9, ".dd.", "dddd", "eeee", "dddd", ".dd.") },
                    Colors = new Dictionary<char, string> { ['a'] = "#FF6F91", ['b'] = "#FFFFFF", ['d'] = "#38B6E8", ['e'] = "#FFC93C" }
                };

                case PixelAvatarOccasion.EarthDay: return new Look("#A9DDEB", "#6B4A2E") { Animation = PixelAvatarAnimation.AutoIdle };

                case PixelAvatarOccasion.Pride: return new Look("#F4F4F2", "#C5C9CE") { Animation = PixelAvatarAnimation.CrouchIdle };

                case PixelAvatarOccasion.MoonLanding: return new Look("#0B0E1A", "#A7ACB8", dark: true) { Leaps = true, Animation = PixelAvatarAnimation.Idle };

                case PixelAvatarOccasion.CatDay: return new Look("#7B3FE4", "#4F1FA8", dark: true)
                {
                    Props  = new[] { new Prop(16, 10, "..fff..f", ".fkffff.", "ffffffFf", ".FFFFF.F") },
                    Colors = new Dictionary<char, string> { ['f'] = "#8FD8F2", ['F'] = "#4FA9D1", ['k'] = "#15181E" }
                };

                case PixelAvatarOccasion.ProgrammersDay: return new Look("#07130C", "#0E2A19", dark: true) { Animation = PixelAvatarAnimation.Work };

                case PixelAvatarOccasion.PirateDay: return new Look("#3EC1C9", "#F0D08A")
                {
                    Props  = new[] { new Prop(16, 9, ".bbbbbb.", "bbbbbbbb", "ddyyyydd", "bbbyybbb", "bbbbbbbb") },
                    Colors = new Dictionary<char, string> { ['b'] = "#8A5A34", ['d'] = "#5A3820", ['y'] = "#FFC93C" }
                };

                case PixelAvatarOccasion.Halloween: return new Look("#FF8A1F", "#4A1F6E")
                {
                    Props  = new[] { new Prop(16, 8, "...s...", ".oOoOo.", "oLoOoLo", "oOoLoOo", "oLLLLLo", ".oOoOo.") },
                    Colors = new Dictionary<char, string> { ['s'] = "#2C6B2F", ['o'] = "#E85A0C", ['O'] = "#C7430A" }
                };

                case PixelAvatarOccasion.Diwali: return new Look("#5A1566", "#360A40", dark: true)
                {
                    Props  = new[] { new Prop(16, 11, "d...d", "ddddd", ".ddd."), new Prop(1, 11, "d...d", "ddddd", ".ddd.") },
                    Colors = new Dictionary<char, string> { ['d'] = "#C4622D" }
                };

                case PixelAvatarOccasion.Advent: return new Look("#2D5B8C", "#EAF2F7", dark: true) { Animation = PixelAvatarAnimation.Idle };

                case PixelAvatarOccasion.Christmas: return new Look("#0F6B4A", "#F4F8FA", dark: true)
                {
                    Props  = new[] { new Prop(16, 8, ".yy.yy.", "...y...", "gggyggg", "yyyyyyy", "gggyggg", "gggyggg") },
                    Colors = new Dictionary<char, string> { ['g'] = "#2F6BFF", ['y'] = "#FFC93C" }
                };

                case PixelAvatarOccasion.Birthday: return new Look("#38D0E8", "#1487A0")
                {
                    Props  = new[] { new Prop(16, 7, "...c...", "...c...", ".ppppp.", "pkpkpkp", "kkkkkkk", "ppppppp", "kkkkkkk") },
                    Colors = new Dictionary<char, string> { ['c'] = "#2F6BFF", ['p'] = "#FF6FA3", ['k'] = "#FFF1DC" }
                };

                default: return new Look("#C5C9CE", "#8A9099");
            }
        }
    }
}
