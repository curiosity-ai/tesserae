using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    public partial class Diagram
    {
        /// <summary>
        /// Measures a <see cref="Card"/>'s texts without building it: a card's size is computed so a diagram of thousands
        /// lays out before any of them is on screen. The fonts are read once from a hidden card styled by the active theme,
        /// and again when the body's classes (the theme, dark mode) change.
        /// </summary>
        internal static class CardMetrics
        {
            internal enum Part { Title, Subtitle, Badge, Marker, Text, Detail }

            private static readonly Dictionary<Part, string> _fonts           = new Dictionary<Part, string>();
            private static          double                   _badgeTracking;
            private static          string                   _themeKey;
            private static          CanvasRenderingContext2D _ctx;

            /// <summary>The width <paramref name="text"/> takes as <paramref name="part"/> of a card, in CSS pixels.</summary>
            internal static double Width(Part part, string text)
            {
                if (string.IsNullOrEmpty(text)) return 0;

                Refresh();

                _ctx.font = _fonts[part];

                if (part == Part.Badge) return _ctx.measureText(text.ToUpperInvariant()).width + _badgeTracking * text.Length;

                return _ctx.measureText(text).width;
            }

            private static void Refresh()
            {
                var key = document.body.className;

                if (_ctx is object && key == _themeKey) return;

                _themeKey = key;
                _ctx      = document.createElement("canvas").As<HTMLCanvasElement>().getContext("2d").As<CanvasRenderingContext2D>();

                var title    = Div(Att("tss-diagram-card-title", text: "x"));
                var subtitle = Div(Att("tss-diagram-card-subtitle", text: "x"));
                var badge    = Span(Att("tss-diagram-card-badge", text: "x"));
                var marker   = Span(Att("tss-diagram-card-marker", text: "x"));
                var text     = Span(Att("tss-diagram-card-text", text: "x"));
                var detail   = Span(Att("tss-diagram-card-detail", text: "x"));
                var probe    = Div(Att("tss-diagram-shape tss-diagram-card"),
                                   Div(Att("tss-diagram-card-header"), Div(Att("tss-diagram-card-titles"), title, subtitle), badge),
                                   Div(Att("tss-diagram-card-rows"), Div(Att("tss-diagram-card-row"), marker, text, detail)));

                probe.style.position   = "absolute";
                probe.style.visibility = "hidden";
                probe.style.left       = "-10000px";
                probe.style.top        = "0";

                document.body.appendChild(probe);

                _fonts[Part.Title]    = FontOf(title);
                _fonts[Part.Subtitle] = FontOf(subtitle);
                _fonts[Part.Badge]    = FontOf(badge);
                _fonts[Part.Marker]   = FontOf(marker);
                _fonts[Part.Text]     = FontOf(text);
                _fonts[Part.Detail]   = FontOf(detail);

                _badgeTracking = double.TryParse(window.getComputedStyle(badge).letterSpacing.Replace("px", ""), out var tracking) ? tracking : 0;

                document.body.removeChild(probe);
            }

            private static string FontOf(HTMLElement element)
            {
                var style = window.getComputedStyle(element);

                return style.fontStyle + " " + style.fontWeight + " " + style.fontSize + " " + style.fontFamily;
            }
        }
    }
}
