using CityGame.Core;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Which look a screen has. The colours of the warm ones and of high contrast are in UiPalette, shared with all menus.</summary>
    public enum PhoneLook
    {
        /// <summary>The blue-grey the car screens have.</summary>
        Classic = 0,
        Warm = 1,

        /// <summary>The phone after sunset.</summary>
        WarmNight = 2,
        Contrast = 3
    }

    /// <summary>Colours and text styles of the phone and the car screens. Every look is made once.</summary>
    public sealed class PhoneTheme
    {
        public readonly PhoneLook look;
        public readonly bool contrast;
        public readonly Color body;

        /// <summary>Text on the case, and on the bar at the top of a car screen.</summary>
        public readonly Color onBody;
        public readonly Color page;
        public readonly Color card;
        public readonly Color line;
        public readonly Color text;
        public readonly Color faint;
        public readonly Color accent;
        public readonly Color onAccent;
        public readonly Color good;
        public readonly Color bad;
        public readonly Color mine;

        /// <summary>On top of what the mouse is on, and stronger while it is pressed.</summary>
        public readonly Color over;
        public readonly Color pressed;

        /// <summary>The line around what a controller has chosen.</summary>
        public readonly Color chosen;

        /// <summary>A switch that is off.</summary>
        public readonly Color off;

        /// <summary>Behind the keys of the on-screen keyboard.</summary>
        public readonly Color keys;
        public readonly Color note;
        public readonly Color onNote;

        /// <summary>Maps are multiplied with this.</summary>
        public readonly Color picture;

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

        /// <summary>The sun has to be this many degrees past the horizon before the phone changes, so it never flickers around sunset.</summary>
        private const float SunMargin = 0.4f;

        private static readonly PhoneTheme[] Made = new PhoneTheme[4];
        private static bool night;

        /// <summary>The look of the phone now: warm by day, dark and warm after sunset, or high contrast. Only ask for it inside OnGUI (it uses the GUI font).</summary>
        public static PhoneTheme Current => Of(UiPrefs.HighContrast ? PhoneLook.Contrast : Night ? PhoneLook.WarmNight : PhoneLook.Warm);

        /// <summary>The look of the car screens: their own, unless the player chose the warm style in the settings.</summary>
        public static PhoneTheme OfCar(bool warm, bool dials)
        {
            return UiPrefs.HighContrast ? Of(PhoneLook.Contrast) : !warm ? Of(PhoneLook.Classic) : dials ? Of(PhoneLook.WarmNight) : Current;
        }

        /// <summary>After sunset and before sunrise, by the sun of the game.</summary>
        public static bool Night
        {
            get
            {
                World.DayNightCycle day = World.DayNightCycle.Instance;
                night = day != null && NightAt(day.SunElevation, night);
                return night;
            }
        }

        public static bool NightAt(float sunElevation, bool wasNight)
        {
            return sunElevation < (wasNight ? SunMargin : -SunMargin);
        }

        public static PhoneTheme Of(PhoneLook look)
        {
            PhoneTheme theme = Made[(int)look];
            if (theme == null)
            {
                theme = new PhoneTheme(look);
                Made[(int)look] = theme;
            }
            return theme;
        }

        private PhoneTheme(PhoneLook which)
        {
            look = which;
            contrast = which == PhoneLook.Contrast;
            if (which == PhoneLook.Classic)
            {
                body = Rgb(0x0B0D10);
                page = Rgb(0x171B21);
                card = Rgb(0x272D36);
                line = Color.clear;
                text = Rgb(0xF1F3F5);
                faint = Rgb(0xA9B3BE);
                accent = Rgb(0x3F8AE0);
                onAccent = Color.white;
                good = Rgb(0x37A85A);
                bad = Rgb(0xD0473F);
                mine = Rgb(0x2B5C94);
                off = new Color(0.4f, 0.43f, 0.47f);
                keys = new Color(0.05f, 0.06f, 0.08f, 1f);
                chosen = Color.white;
                picture = Color.white;
            }
            else
            {
                UiPalette c = contrast ? UiPalette.Contrast : which == PhoneLook.WarmNight ? UiPalette.WarmNight : UiPalette.Warm;
                body = c.frame;
                page = c.panel;
                card = c.card;
                line = c.line;
                text = c.text;
                faint = c.faint;
                accent = c.accent;
                onAccent = c.onAccent;
                good = c.good;
                bad = c.bad;
                mine = c.mine;
                off = contrast ? new Color(0.4f, 0.43f, 0.47f) : c.track;
                keys = contrast ? Color.black : c.over;
                chosen = contrast ? c.accent : c.focusLine;
                picture = c.picture;
            }
            bool light = which == PhoneLook.Warm;
            over = light ? new Color(0.23f, 0.18f, 0.15f, 0.07f) : new Color(1f, 1f, 1f, 0.07f);
            pressed = light ? new Color(0.23f, 0.18f, 0.15f, 0.16f) : new Color(1f, 1f, 1f, 0.16f);
            onBody = contrast ? Color.black : light ? Rgb(0xFFFAF0) : text;
            note = contrast ? Color.white : light ? Rgb(0x3B2F25) : new Color(0.07f, 0.05f, 0.04f, 0.96f);
            onNote = contrast ? Color.black : Rgb(0xFFFAF0);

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
            return UiPalette.Rgb(value);
        }
    }
}
