using UnityEngine;

namespace CityGame.Core
{
    /// <summary>The colours of every menu, the phone and the map. Nothing else in the game chooses its own interface colours.</summary>
    public sealed class UiPalette
    {
        /// <summary>The orange of the admin app ("terracotta" in its colors.xml). Change both together.</summary>
        public const int Orange = 0xC4613F;

        /// <summary>Cream paper and terracotta: all menus, and the phone by day.</summary>
        public static readonly UiPalette Warm = new UiPalette
        {
            panel = Rgb(0xF6EFE2), card = Rgb(0xFFFAF0), over = Rgb(0xF3DFCB), line = Rgb(0xD9C7AB), text = Rgb(0x3B2F25), faint = Rgb(0x6B5949), frame = Rgb(0x3B2F25),
            accent = Rgb(Orange), accentOver = Rgb(0xB4532F), accentDown = Rgb(0x964322), onAccent = Color.white, focusLine = Rgb(0xE2A33B),
            good = Rgb(0x47764A), bad = Rgb(0xA5372A), warn = Rgb(0x93450F), mine = Rgb(0xF0D2BB), track = Rgb(0x8A7763), picture = Color.white
        };

        /// <summary>The same warmth on dark wood: the phone after sunset.</summary>
        public static readonly UiPalette WarmNight = new UiPalette
        {
            panel = Rgb(0x241C16), card = Rgb(0x372B22), over = Rgb(0x4A3A2E), line = Rgb(0x554436), text = Rgb(0xF3E7D5), faint = Rgb(0xC9B69F), frame = Rgb(0x120D09),
            accent = Rgb(Orange), accentOver = Rgb(0xB4532F), accentDown = Rgb(0x964322), onAccent = Color.white, focusLine = Rgb(0xE8B45A),
            good = Rgb(0x47764A), bad = Rgb(0xB04334), warn = Rgb(0xF0B070), mine = Rgb(0x5E3C29), track = Rgb(0x7A6857), picture = new Color(0.62f, 0.55f, 0.48f)
        };

        /// <summary>For the high contrast setting: black, white and yellow, as the phone always had.</summary>
        public static readonly UiPalette Contrast = new UiPalette
        {
            panel = Color.black, card = Rgb(0x1C1C1C), over = Rgb(0x3A3A3A), line = Color.white, text = Color.white, faint = Color.white, frame = Color.white,
            accent = Rgb(0xFFE000), accentOver = Rgb(0xFFF07A), accentDown = Rgb(0xD9BE00), onAccent = Color.black, focusLine = Color.white,
            good = Rgb(0x3BFF6B), bad = Rgb(0xFF6B6B), warn = Rgb(0xFFE000), mine = Rgb(0x00357A), track = Rgb(0x666666), picture = Color.white
        };

        /// <summary>Behind everything: windows, the phone's screen.</summary>
        public Color panel;

        /// <summary>On a panel: rows, fields, lists.</summary>
        public Color card;

        /// <summary>A card with the mouse on it.</summary>
        public Color over;

        public Color line;
        public Color text;
        public Color faint;

        /// <summary>The case of the phone, and what is behind a filled bar.</summary>
        public Color frame;

        public Color accent;
        public Color accentOver;
        public Color accentDown;
        public Color onAccent;

        /// <summary>The line around what the keyboard or controller has chosen.</summary>
        public Color focusLine;

        public Color good;
        public Color bad;
        public Color warn;

        /// <summary>The own messages in a chat.</summary>
        public Color mine;

        /// <summary>Switches that are off, empty bars.</summary>
        public Color track;

        /// <summary>Maps are multiplied with this, so they are not a bright spot at night.</summary>
        public Color picture;

        public static Color Rgb(int value)
        {
            return new Color(((value >> 16) & 255) / 255f, ((value >> 8) & 255) / 255f, (value & 255) / 255f);
        }

        /// <summary>How well two colours can be told apart, 1 to 21 (WCAG). 4.5 is enough for normal text.</summary>
        public static float Ratio(Color a, Color b)
        {
            float x = Light(a);
            float y = Light(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        private static float Light(Color c)
        {
            Color l = c.linear;
            return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b;
        }
    }
}
