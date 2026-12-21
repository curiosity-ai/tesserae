using System;
using System.Collections.Generic;
using Transpose;

namespace Tesserae
{
    /// <summary>
    /// The yearly occasions a <see cref="PixelAvatar"/> has a costume for. See
    /// <see cref="PixelAvatarOccasions"/> for when each one falls, and
    /// <see cref="PixelAvatar.Costume"/> for wearing one whatever the date.
    /// </summary>
    [Enum(Emit.StringName)]
    [Transpose.Name("tss.PixelAvatarOccasion")]
    public enum PixelAvatarOccasion
    {
        /// <summary>An ordinary day: no costume.</summary>
        [Name("None")]            None,
        /// <summary>31 December and 1 January: a striped party hat.</summary>
        [Name("NewYear")]         NewYear,
        /// <summary>The first three days of the lunar year: a gold collar.</summary>
        [Name("LunarNewYear")]    LunarNewYear,
        /// <summary>14 February: a big red bow.</summary>
        [Name("ValentinesDay")]   ValentinesDay,
        /// <summary>14 March: a π over its head.</summary>
        [Name("PiDay")]           PiDay,
        /// <summary>17 March: a buckled green hat.</summary>
        [Name("StPatricksDay")]   StPatricksDay,
        /// <summary>1 April: no costume, but it walks backwards.</summary>
        [Name("AprilFools")]      AprilFools,
        /// <summary>Good Friday to Easter Monday: bunny ears.</summary>
        [Name("Easter")]          Easter,
        /// <summary>22 April: a sprout that grows between its ears.</summary>
        [Name("EarthDay")]        EarthDay,
        /// <summary>28 June: a rainbow tail.</summary>
        [Name("Pride")]           Pride,
        /// <summary>20 July: a glass helmet.</summary>
        [Name("MoonLanding")]     MoonLanding,
        /// <summary>8 August, International Cat Day: a crown.</summary>
        [Name("CatDay")]          CatDay,
        /// <summary>The 256th day of the year: a terminal prompt over its head and a green laptop.</summary>
        [Name("ProgrammersDay")]  ProgrammersDay,
        /// <summary>19 September, Talk Like a Pirate Day: a tricorne and an eye patch.</summary>
        [Name("PirateDay")]       PirateDay,
        /// <summary>25 to 31 October: a witch's hat.</summary>
        [Name("Halloween")]       Halloween,
        /// <summary>Diwali and the day either side of it: a marigold garland.</summary>
        [Name("Diwali")]          Diwali,
        /// <summary>1 to 23 December: antlers and a red nose.</summary>
        [Name("Advent")]          Advent,
        /// <summary>24 to 26 December: a Santa hat.</summary>
        [Name("Christmas")]       Christmas,
        /// <summary>A date only the application knows - see <see cref="PixelAvatarOccasions.Birthday"/>: a party hat.</summary>
        [Name("Birthday")]        Birthday
    }

    /// <summary>
    /// Decides which <see cref="PixelAvatarOccasion"/> a date falls on, and whether the avatars of
    /// this application dress up for it on their own.
    ///
    /// They do not until <see cref="Enable"/> is called: a cat that turns up in a Santa hat because
    /// a package was upgraded is a surprise in somebody else's product. One call at startup turns it
    /// on for every avatar in the application, the ones already built included.
    /// </summary>
    [Transpose.Name("tss.PixelAvatarOccasions")]
    public static class PixelAvatarOccasions
    {
        // Neither follows the Gregorian calendar, so both are looked up. A year outside the tables
        // simply has no such occasion. Month * 100 + day.
        private static readonly Dictionary<int, int> LunarNewYears = new Dictionary<int, int>
        {
            { 2026, 217 }, { 2027, 206 }, { 2028, 126 }, { 2029, 213 }, { 2030, 203 }
        };

        private static readonly Dictionary<int, int> Diwalis = new Dictionary<int, int>
        {
            { 2026, 1108 }, { 2027, 1029 }, { 2028, 1017 }, { 2029, 1105 }, { 2030, 1026 }
        };

        private static HashSet<PixelAvatarOccasion> _enabled;
        private static int                          _birthday;

        /// <summary>Gets whether avatars dress up on their own.</summary>
        public static bool IsEnabled => _enabled != null;

        /// <summary>
        /// Gets the occasion avatars are dressing up for today, by the clock and time zone of the
        /// person looking at the page. <see cref="PixelAvatarOccasion.None"/> on an ordinary day,
        /// and always until <see cref="Enable"/> is called.
        /// </summary>
        public static PixelAvatarOccasion Current => IsEnabled ? Find(DateTime.Today, _enabled) : PixelAvatarOccasion.None;

        /// <summary>Every occasion with a costume, in the order of the year, the birthday last.</summary>
        public static PixelAvatarOccasion[] All => new[]
        {
            PixelAvatarOccasion.NewYear,
            PixelAvatarOccasion.LunarNewYear,
            PixelAvatarOccasion.ValentinesDay,
            PixelAvatarOccasion.PiDay,
            PixelAvatarOccasion.StPatricksDay,
            PixelAvatarOccasion.AprilFools,
            PixelAvatarOccasion.Easter,
            PixelAvatarOccasion.EarthDay,
            PixelAvatarOccasion.Pride,
            PixelAvatarOccasion.MoonLanding,
            PixelAvatarOccasion.CatDay,
            PixelAvatarOccasion.ProgrammersDay,
            PixelAvatarOccasion.PirateDay,
            PixelAvatarOccasion.Halloween,
            PixelAvatarOccasion.Diwali,
            PixelAvatarOccasion.Advent,
            PixelAvatarOccasion.Christmas,
            PixelAvatarOccasion.Birthday
        };

        /// <summary>
        /// Lets every avatar in the application dress up when one of these occasions comes round.
        /// With no arguments that is all of them. An avatar given a costume of its own with
        /// <see cref="PixelAvatar.Costume"/> keeps that one, and
        /// <c>Costume(PixelAvatarOccasion.None)</c> keeps one avatar out of it.
        /// </summary>
        public static void Enable(params PixelAvatarOccasion[] occasions)
        {
            _enabled = new HashSet<PixelAvatarOccasion>();

            foreach (var occasion in occasions == null || occasions.Length == 0 ? All : occasions)
            {
                _enabled.Add(occasion);
            }
        }

        /// <summary>Puts the costumes away again. Avatars change back the next time they move.</summary>
        public static void Disable() => _enabled = null;

        /// <summary>
        /// Sets the day <see cref="PixelAvatarOccasion.Birthday"/> falls on - the user's, the
        /// product's or the company's. There is none until this is called.
        /// </summary>
        public static void Birthday(int month, int day) => _birthday = month * 100 + day;

        /// <summary>
        /// Returns the occasion a date falls on, whether or not avatars dress up for it. Where two
        /// overlap the shorter one wins, so Diwali is not lost inside Halloween week.
        /// </summary>
        public static PixelAvatarOccasion On(DateTime date) => Find(date.Date, null);

        private static PixelAvatarOccasion Find(DateTime date, HashSet<PixelAvatarOccasion> among)
        {
            var best     = PixelAvatarOccasion.None;
            var bestDays = int.MaxValue;

            foreach (var occasion in All)
            {
                if (among != null && !among.Contains(occasion)) continue;
                if (!TryGetWindow(occasion, date.Year, out var from, out var days)) continue;

                var into = (int)System.Math.Round((date - from).TotalDays);
                var hit  = into >= 0 && into < days;

                // The one that spans two years: its other day is the last of this one.
                if (occasion == PixelAvatarOccasion.NewYear && date.Month == 12 && date.Day == 31) hit = true;

                // A birthday is somebody's own day, so it beats a public one of the same length.
                if (!hit || days > bestDays || (days == bestDays && occasion != PixelAvatarOccasion.Birthday)) continue;

                best     = occasion;
                bestDays = days;
            }

            return best;
        }

        private static bool TryGetWindow(PixelAvatarOccasion occasion, int year, out DateTime from, out int days)
        {
            days = 1;
            from = default(DateTime);

            switch (occasion)
            {
                case PixelAvatarOccasion.NewYear:        from = new DateTime(year, 1, 1);   return true;
                case PixelAvatarOccasion.ValentinesDay:  from = new DateTime(year, 2, 14);  return true;
                case PixelAvatarOccasion.PiDay:          from = new DateTime(year, 3, 14);  return true;
                case PixelAvatarOccasion.StPatricksDay:  from = new DateTime(year, 3, 17);  return true;
                case PixelAvatarOccasion.AprilFools:     from = new DateTime(year, 4, 1);   return true;
                case PixelAvatarOccasion.EarthDay:       from = new DateTime(year, 4, 22);  return true;
                case PixelAvatarOccasion.Pride:          from = new DateTime(year, 6, 28);  return true;
                case PixelAvatarOccasion.MoonLanding:    from = new DateTime(year, 7, 20);  return true;
                case PixelAvatarOccasion.CatDay:         from = new DateTime(year, 8, 8);   return true;
                case PixelAvatarOccasion.PirateDay:      from = new DateTime(year, 9, 19);  return true;
                case PixelAvatarOccasion.Halloween:      from = new DateTime(year, 10, 25); days = 7;  return true;
                case PixelAvatarOccasion.Advent:         from = new DateTime(year, 12, 1);  days = 23; return true;
                case PixelAvatarOccasion.Christmas:      from = new DateTime(year, 12, 24); days = 3;  return true;
                case PixelAvatarOccasion.ProgrammersDay: from = new DateTime(year, 1, 1).AddDays(255); return true;
                case PixelAvatarOccasion.Easter:         from = EasterSunday(year).AddDays(-2); days = 4; return true;

                case PixelAvatarOccasion.LunarNewYear:
                    if (!LunarNewYears.TryGetValue(year, out var lunar)) return false;
                    from = new DateTime(year, lunar / 100, lunar % 100);
                    days = 3;
                    return true;

                case PixelAvatarOccasion.Diwali:
                    if (!Diwalis.TryGetValue(year, out var diwali)) return false;
                    // Regional calendars put it up to a day apart.
                    from = new DateTime(year, diwali / 100, diwali % 100).AddDays(-1);
                    days = 3;
                    return true;

                case PixelAvatarOccasion.Birthday:
                    if (_birthday == 0) return false;
                    // Someone born on a leap day has theirs on 1 March the other three years.
                    from = new DateTime(year, _birthday / 100, 1).AddDays(_birthday % 100 - 1);
                    return true;

                default: return false;
            }
        }

        // The anonymous Gregorian computus.
        private static DateTime EasterSunday(int year)
        {
            var a = year % 19;
            var b = year / 100;
            var c = year % 100;
            var d = b / 4;
            var e = b % 4;
            var g = (b - (b + 8) / 25 + 1) / 3;
            var h = (19 * a + b - d - g + 15) % 30;
            var l = (32 + 2 * e + 2 * (c / 4) - h - c % 4) % 7;
            var m = (a + 11 * h + 22 * l) / 451;
            var n = h + l - 7 * m + 114;

            return new DateTime(year, n / 31, n % 31 + 1);
        }
    }

    /// <summary>
    /// What a <see cref="PixelAvatar"/> puts on for an occasion: cells drawn over the sprite, placed
    /// from the ear tips, which every frame reports - so a hat follows the head through every pose
    /// without any artwork of its own.
    /// </summary>
    [Transpose.Name("tss.PixelAvatarCostume")]
    internal sealed class PixelAvatarCostume
    {
        /// <summary>The six stripes of the rainbow tail, tip first.</summary>
        internal static readonly string[] Rainbow = { "#E40303", "#FF8C00", "#FFED00", "#008026", "#24408E", "#732982" };

        private static Dictionary<PixelAvatarOccasion, PixelAvatarCostume> _costumes;

        // The hat, one string per row and one letter per cell. More than one grid is a hat that
        // grows. (HatX, HatY) is the grid cell that lands on the left ear tip.
        internal string[][] Hats = new string[0][];
        internal int        HatX;
        internal int        HatY;
        internal bool       Glass;       // the hat is a helmet: tint what is inside it
        internal bool       Hovers;      // the hat is a glyph over the head, not something worn
        internal string[]   Collar;      // back, middle, front - painted only where the cat has a pixel
        internal bool       RainbowTail;
        internal bool       RedNose;
        internal bool       Moonwalks;
        internal string[]   Prop;        // laptop body, lit, shadow
        internal string[]   Burst = { "white" };

        internal static PixelAvatarCostume Get(PixelAvatarOccasion occasion)
        {
            if (occasion == PixelAvatarOccasion.None) return null;
            if (_costumes == null) _costumes = Build();
            return _costumes[occasion];
        }

        /// <summary>How many rows the hat stands above the ear tips, fully grown.</summary>
        internal int RowsAboveEars => HatY;

        /// <summary>
        /// The CSS color of a costume color. Each is a custom property with a fallback, so a theme
        /// can restyle every costume at once and an application can restyle one avatar's.
        /// </summary>
        internal static string Css(string name) => $"var(--tss-pxav-wear-{name}, {Hex(name)})";

        /// <summary>The name of the color a letter of a hat stands for.</summary>
        internal static string ColorOf(char letter)
        {
            switch (letter)
            {
                case 'r': return "red";
                case 'R': return "crimson";
                case 'w': return "white";
                case 'y': return "gold";
                case 'k': return "black";
                case 'g': return "green";
                case 'l': return "leaf";
                case 's': return "stem";
                case 'm': return "magenta";
                case 'c': return "cyan";
                case 'p': return "purple";
                case 'v': return "violet";
                case 'i': return "pink";
                case 'o': return "orange";
                case 'n': return "antler";
                case 'a': return "lime";
                case 'e': return "ice";
                case 't': return "terminal";
                default:  return "white";
            }
        }

        private static string Hex(string name)
        {
            switch (name)
            {
                case "red":      return "#E5283C";
                case "crimson":  return "#A50F2B";
                case "gold":     return "#FFC93C";
                case "amber":    return "#E08A12";
                case "black":    return "#15181E";
                case "green":    return "#0E8A45";
                case "leaf":     return "#49B84F";
                case "stem":     return "#2E8B3D";
                case "magenta":  return "#FF4FA0";
                case "cyan":     return "#38D0E8";
                case "purple":   return "#5B2A9A";
                case "violet":   return "#7B3FE4";
                case "pink":     return "#FF8FB8";
                case "orange":   return "#FF7A1A";
                case "antler":   return "#D9A066";
                case "lime":     return "#B6F03C";
                case "ice":      return "#E8F4FF";
                case "terminal": return "#7CF29B";
                case "glass":    return "rgba(160, 215, 255, 0.28)";
                default:         return "#FFFFFF";
            }
        }

        private static string[][] One(params string[] rows) => new[] { rows };

        private static Dictionary<PixelAvatarOccasion, PixelAvatarCostume> Build() => new Dictionary<PixelAvatarOccasion, PixelAvatarCostume>
        {
            [PixelAvatarOccasion.NewYear] = new PixelAvatarCostume
            {
                Hats = One("...y...",
                           "...m...",
                           "..mcm..",
                           "..cyc.."), HatX = 2, HatY = 3,
                Burst = new[] { "gold", "magenta", "cyan" }
            },
            [PixelAvatarOccasion.LunarNewYear] = new PixelAvatarCostume
            {
                Collar = new[] { "gold", "amber", "gold" },
                Burst  = new[] { "red", "gold" }
            },
            [PixelAvatarOccasion.ValentinesDay] = new PixelAvatarCostume
            {
                Hats = One("rr.rr",
                           "rrRrr",
                           "rr.rr"), HatX = 1, HatY = 2,
                Burst = new[] { "red", "pink" }
            },
            [PixelAvatarOccasion.PiDay] = new PixelAvatarCostume
            {
                Hats = One("wwwww",
                           ".w.w.",
                           ".w.w.",
                           "....."), HatX = 1, HatY = 4, Hovers = true
            },
            [PixelAvatarOccasion.StPatricksDay] = new PixelAvatarCostume
            {
                Hats = One("..ggg..",
                           "..ggg..",
                           "..kyk..",
                           ".ggggg."), HatX = 2, HatY = 3,
                Burst = new[] { "green", "gold" }
            },
            [PixelAvatarOccasion.AprilFools] = new PixelAvatarCostume { Moonwalks = true },
            [PixelAvatarOccasion.Easter] = new PixelAvatarCostume
            {
                Hats = One(".w.ww",
                           ".i.i.",
                           ".i.i.",
                           ".w.w."), HatX = 1, HatY = 3,
                Burst = new[] { "pink", "cyan", "gold" }
            },
            [PixelAvatarOccasion.EarthDay] = new PixelAvatarCostume
            {
                Hats = new[]
                {
                    new[] { ".....", ".....", ".....", "..s.." },
                    new[] { ".....", ".....", ".ll..", "..s.." },
                    new[] { ".....", ".ll..", "..sll", "..s.." },
                    new[] { ".....", "ll.ll", ".lsl.", "..s.." },
                    new[] { "ll.ll", ".lsl.", "..s..", "..s.." }
                }, HatX = 1, HatY = 3,
                Burst = new[] { "leaf", "stem" }
            },
            [PixelAvatarOccasion.Pride] = new PixelAvatarCostume
            {
                RainbowTail = true,
                Burst       = new[] { "red", "orange", "gold", "green", "violet" }
            },
            [PixelAvatarOccasion.MoonLanding] = new PixelAvatarCostume
            {
                Hats = One(".eeee.",
                           "e....e",
                           "e....e",
                           "e....e",
                           "e....e",
                           ".oooo."), HatX = 1, HatY = 2, Glass = true,
                Burst = new[] { "ice" }
            },
            [PixelAvatarOccasion.CatDay] = new PixelAvatarCostume
            {
                Hats = One("y.y.y",
                           "yyyyy",
                           "yrycy"), HatX = 1, HatY = 2,
                Burst = new[] { "gold" }
            },
            [PixelAvatarOccasion.ProgrammersDay] = new PixelAvatarCostume
            {
                Hats = One("t....",
                           ".t...",
                           "t.ttt",
                           "....."), HatX = 1, HatY = 4, Hovers = true,
                Prop  = new[] { "#2F6B45", "#7CF29B", "#1E7A3E" },
                Burst = new[] { "terminal" }
            },
            [PixelAvatarOccasion.PirateDay] = new PixelAvatarCostume
            {
                Hats = One("...kk..",
                           "..kwkk.",
                           "ykkkkky",
                           ".......",
                           "...kk.."), HatX = 2, HatY = 2,
                Burst = new[] { "gold" }
            },
            [PixelAvatarOccasion.Halloween] = new PixelAvatarCostume
            {
                Hats = One(".p.....",
                           ".pp....",
                           "..pp...",
                           "..ppp..",
                           "..aaa..",
                           "ppppppp"), HatX = 2, HatY = 5,
                Burst = new[] { "orange", "purple", "lime" }
            },
            [PixelAvatarOccasion.Diwali] = new PixelAvatarCostume
            {
                Collar = new[] { "orange", "gold", "orange" },
                Burst  = new[] { "gold", "orange" }
            },
            [PixelAvatarOccasion.Advent] = new PixelAvatarCostume
            {
                Hats = One("n.n.n.n",
                           ".nn.nn.",
                           "..n.n.."), HatX = 2, HatY = 3, RedNose = true
            },
            [PixelAvatarOccasion.Christmas] = new PixelAvatarCostume
            {
                Hats = One("..rrr..",
                           ".rrrrr.",
                           "w.rrrr.",
                           ".wwwww."), HatX = 2, HatY = 3,
                Burst = new[] { "white", "red" }
            },
            [PixelAvatarOccasion.Birthday] = new PixelAvatarCostume
            {
                Hats = One("...y...",
                           "...v...",
                           "..vwv..",
                           "..wvw.."), HatX = 2, HatY = 3,
                Burst = new[] { "gold", "violet", "pink" }
            }
        };
    }
}
