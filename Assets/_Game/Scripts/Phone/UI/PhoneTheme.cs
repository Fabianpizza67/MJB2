using CityGame.Core;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Colours and text styles of the phone, in two versions: normal and high contrast. Made once, and again when that changes.</summary>
    public sealed class PhoneTheme
    {
        public readonly bool contrast;
        public readonly Color body;
        public readonly Color page;
        public readonly Color card;
        public readonly Color text;
        public readonly Color faint;
        public readonly Color accent;
        public readonly Color onAccent;
        public readonly Color good;
        public readonly Color bad;
        public readonly Color mine;

        public readonly GUIStyle label;
        public readonly GUIStyle wrap;
        public readonly GUIStyle wrapMiddle;
        public readonly GUIStyle small;
        public readonly GUIStyle smallRight;
        public readonly GUIStyle centre;
        public readonly GUIStyle smallCentre;
        public readonly GUIStyle title;
        public readonly GUIStyle titleCentre;
        public readonly GUIStyle big;
        public readonly GUIStyle field;
        public readonly GUIStyle area;

        private static PhoneTheme current;

        /// <summary>Only ask for it inside OnGUI (it uses the GUI font).</summary>
        public static PhoneTheme Current
        {
            get
            {
                if (current == null || current.contrast != UiPrefs.HighContrast)
                {
                    current = new PhoneTheme(UiPrefs.HighContrast);
                }
                return current;
            }
        }

        private PhoneTheme(bool highContrast)
        {
            contrast = highContrast;
            body = contrast ? Color.white : Rgb(0x0B0D10);
            page = contrast ? Color.black : Rgb(0x171B21);
            card = contrast ? Rgb(0x1C1C1C) : Rgb(0x272D36);
            text = contrast ? Color.white : Rgb(0xF1F3F5);
            faint = contrast ? Color.white : Rgb(0xA9B3BE);
            accent = contrast ? Rgb(0xFFE000) : Rgb(0x3F8AE0);
            onAccent = contrast ? Color.black : Color.white;
            good = contrast ? Rgb(0x3BFF6B) : Rgb(0x37A85A);
            bad = contrast ? Rgb(0xFF6B6B) : Rgb(0xD0473F);
            mine = contrast ? Rgb(0x00357A) : Rgb(0x2B5C94);

            label = Style(15, TextAnchor.MiddleLeft, FontStyle.Normal, text, false);
            wrap = Style(15, TextAnchor.UpperLeft, FontStyle.Normal, text, true);
            wrapMiddle = Style(15, TextAnchor.MiddleLeft, FontStyle.Normal, text, true);
            small = Style(12, TextAnchor.MiddleLeft, FontStyle.Normal, faint, false);
            smallRight = Style(12, TextAnchor.MiddleRight, FontStyle.Normal, faint, false);
            centre = Style(15, TextAnchor.MiddleCenter, FontStyle.Normal, text, true);
            smallCentre = Style(12, TextAnchor.MiddleCenter, FontStyle.Normal, faint, true);
            title = Style(18, TextAnchor.MiddleLeft, FontStyle.Bold, text, false);
            titleCentre = Style(18, TextAnchor.MiddleCenter, FontStyle.Bold, text, false);
            big = Style(28, TextAnchor.MiddleCenter, FontStyle.Normal, text, false);
            field = Style(15, TextAnchor.MiddleLeft, FontStyle.Normal, text, false);
            field.padding = new RectOffset(10, 10, 4, 4);
            area = Style(15, TextAnchor.UpperLeft, FontStyle.Normal, text, true);
            area.padding = new RectOffset(10, 10, 8, 8);
        }

        private static GUIStyle Style(int size, TextAnchor anchor, FontStyle font, Color colour, bool wordWrap)
        {
            // Rich text stays off everywhere: other players' texts are shown exactly as typed.
            GUIStyle style = new GUIStyle
            {
                font = GUI.skin.font, fontSize = size, alignment = anchor, fontStyle = font, wordWrap = wordWrap, richText = false, clipping = TextClipping.Clip
            };
            style.normal.textColor = colour;
            style.focused.textColor = colour;
            style.hover.textColor = colour;
            style.active.textColor = colour;
            return style;
        }

        public static Color Rgb(int value)
        {
            return new Color(((value >> 16) & 255) / 255f, ((value >> 8) & 255) / 255f, (value & 255) / 255f);
        }
    }
}
