using UnityEngine;

namespace CityGame.Core
{
    /// <summary>
    /// The one look of all menus: cream panels, rounded corners and terracotta buttons (colours in UiPalette). Every OnGUI starts with
    /// <see cref="Begin"/>; after that GUI.skin and the styles made from it are the warm ones. Styles that a window keeps must be made again when
    /// <see cref="Version"/> changes (high contrast on or off).
    /// </summary>
    public static class UiTheme
    {
        public const float ReferenceHeight = 1080f;

        /// <summary>Menus never get smaller than this on a small laptop, so 14 point text stays readable.</summary>
        public const float LeastScale = 0.85f;

        private const float ScreenMargin = 16f;

        private static GUISkin skin;
        private static bool madeContrast;

        /// <summary>Goes up when the styles were made again.</summary>
        public static int Version { get; private set; }

        public static UiPalette Colours => UiPrefs.HighContrast ? UiPalette.Contrast : UiPalette.Warm;

        /// <summary>A button that is one of a choice, or a row to pick: a card, terracotta when it is the chosen one.</summary>
        public static GUIStyle Choice { get; private set; }

        /// <summary>The button the keyboard or controller is on.</summary>
        public static GUIStyle Focus { get; private set; }

        /// <summary>The first lines of every OnGUI that draws a menu.</summary>
        public static void Begin()
        {
            if (skin == null || madeContrast != UiPrefs.HighContrast)
            {
                Make();
            }
            GUI.skin = skin;
            SetCursor(Colours);
        }

        /// <summary>The blinking line and the selection in text fields.</summary>
        public static void SetCursor(UiPalette colours)
        {
            GUI.skin.settings.cursorColor = colours.text;
            Color selected = colours.accent;
            selected.a = 0.45f;
            GUI.skin.settings.selectionColor = selected;
        }

        /// <summary>
        /// How big one unit of a menu is, in pixels: follows the height of the screen and the size setting, and a menu of this size (in units) always
        /// fits. Only the height counts, so menus are the same on 16:9 and ultrawide.
        /// </summary>
        public static float Scale(float width, float height)
        {
            return ScaleFor(Screen.width, Screen.height, UiPrefs.Scale, width, height);
        }

        public static float ScaleFor(float screenWidth, float screenHeight, float size, float width, float height)
        {
            float scale = Mathf.Max(LeastScale, screenHeight / ReferenceHeight) * size;
            return Mathf.Min(scale, (screenWidth - ScreenMargin) / width, (screenHeight - ScreenMargin) / height);
        }

        public static void Fill(Rect rect, Color colour, float radius = 0f)
        {
            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, 0f, radius);
            }
        }

        public static void Line(Rect rect, Color colour, float width, float radius)
        {
            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, width, radius);
            }
        }

        /// <summary>A cream panel with a thin edge, for what is not a window: hints, the health bar, the pockets.</summary>
        public static void Panel(Rect rect, float radius = 12f)
        {
            Fill(rect, Colours.panel, radius);
            Line(rect, Colours.line, 1.5f, radius);
        }

        /// <summary>A bar that shows a part, 0 to 1.</summary>
        public static void Bar(Rect rect, float part, Color colour)
        {
            Fill(rect, Colours.track, 5f);
            if (part > 0f)
            {
                Fill(new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * Mathf.Clamp01(part), rect.height - 4f), colour, 3f);
            }
        }

        private static void Make()
        {
            UiThemeTextures.Release();
            if (skin != null)
            {
                Object.Destroy(skin);
            }
            madeContrast = UiPrefs.HighContrast;
            UiPalette c = Colours;
            // Begin runs at the start of OnGUI, where GUI.skin is still Unity's own.
            skin = Object.Instantiate(GUI.skin);
            skin.name = "CityWarm";
            skin.hideFlags = HideFlags.HideAndDontSave;

            skin.label.fontSize = 14;
            skin.label.normal.textColor = c.text;

            Frame(skin.window, UiThemeTextures.Rounded(14, c.panel, c.line, 2f), 16);
            skin.window.onNormal = skin.window.normal;
            Text(skin.window, c.text);
            skin.window.fontSize = 18;
            skin.window.fontStyle = FontStyle.Bold;
            skin.window.alignment = TextAnchor.UpperCenter;
            skin.window.padding = new RectOffset(16, 16, 40, 14);
            skin.window.contentOffset = new Vector2(0f, -30f);
            skin.window.overflow = new RectOffset(0, 0, 0, 0);

            Frame(skin.box, UiThemeTextures.Rounded(10, c.card, c.line, 1.5f), 12);
            Text(skin.box, c.text);
            skin.box.fontSize = 14;
            skin.box.padding = new RectOffset(8, 8, 6, 6);

            Texture2D rest = UiThemeTextures.Rounded(9, c.accent, c.accent, 0f);
            Texture2D over = UiThemeTextures.Rounded(9, c.accentOver, c.accentOver, 0f);
            Texture2D down = UiThemeTextures.Rounded(9, c.accentDown, c.accentDown, 0f);
            Buttons(skin.button, rest, over, down, c.onAccent, down, c.onAccent);
            Choice = new GUIStyle(skin.button) { name = "choice" };
            Buttons(Choice, UiThemeTextures.Rounded(9, c.card, c.line, 1.5f), UiThemeTextures.Rounded(9, c.over, c.line, 1.5f), UiThemeTextures.Rounded(9, c.over, c.accent, 1.5f), c.text, rest, c.onAccent);
            Focus = new GUIStyle(skin.button) { name = "focus", fontStyle = FontStyle.Bold };
            Texture2D focus = UiThemeTextures.Rounded(9, c.accentDown, c.focusLine, 3f);
            Buttons(Focus, focus, focus, focus, c.onAccent, focus, c.onAccent);

            Fields(skin.textField, c);
            Fields(skin.textArea, c);
            skin.textArea.wordWrap = true;

            Ticks(skin.toggle, c);
            Sliders(c);
            Version++;
        }

        private static void Frame(GUIStyle style, Texture2D back, int edge)
        {
            style.normal.background = back;
#if UNITY_EDITOR
            // Only the editor has sharper pictures for its own look; a built game does not know this property.
            style.normal.scaledBackgrounds = new Texture2D[0];
#endif
            style.border = new RectOffset(edge, edge, edge, edge);
        }

        private static void Text(GUIStyle style, Color colour)
        {
            foreach (GUIStyleState state in new[] { style.normal, style.hover, style.active, style.focused, style.onNormal, style.onHover, style.onActive, style.onFocused })
            {
                state.textColor = colour;
            }
        }

        private static void State(GUIStyleState state, Texture2D back, Color text)
        {
            state.background = back;
#if UNITY_EDITOR
            // Only the editor has sharper pictures for its own look; a built game does not know this property.
            state.scaledBackgrounds = new Texture2D[0];
#endif
            state.textColor = text;
        }

        private static void Buttons(GUIStyle style, Texture2D rest, Texture2D over, Texture2D down, Color text, Texture2D on, Color onText)
        {
            State(style.normal, rest, text);
            State(style.focused, rest, text);
            State(style.hover, over, text);
            State(style.active, down, text);
            State(style.onNormal, on, onText);
            State(style.onHover, on, onText);
            State(style.onActive, on, onText);
            State(style.onFocused, on, onText);
            style.border = new RectOffset(11, 11, 11, 11);
            style.padding = new RectOffset(10, 10, 5, 5);
            style.overflow = new RectOffset(0, 0, 0, 0);
            style.fontSize = 14;
            style.alignment = TextAnchor.MiddleCenter;
        }

        private static void Fields(GUIStyle style, UiPalette c)
        {
            Texture2D rest = UiThemeTextures.Rounded(7, c.card, c.track, 1.5f);
            Texture2D typing = UiThemeTextures.Rounded(7, c.card, c.accent, 2.5f);
            State(style.normal, rest, c.text);
            State(style.hover, rest, c.text);
            State(style.active, typing, c.text);
            State(style.focused, typing, c.text);
            State(style.onNormal, typing, c.text);
            State(style.onHover, typing, c.text);
            State(style.onFocused, typing, c.text);
            style.border = new RectOffset(9, 9, 9, 9);
            style.padding = new RectOffset(8, 8, 5, 5);
            style.overflow = new RectOffset(0, 0, 0, 0);
            style.fontSize = 15;
        }

        private static void Ticks(GUIStyle style, UiPalette c)
        {
            Texture2D off = UiThemeTextures.Tick(c.card, c.track, Color.clear);
            Texture2D offOver = UiThemeTextures.Tick(c.over, c.accent, Color.clear);
            Texture2D on = UiThemeTextures.Tick(c.accent, c.accent, c.onAccent);
            State(style.normal, off, c.text);
            State(style.focused, off, c.text);
            State(style.hover, offOver, c.text);
            State(style.active, offOver, c.text);
            State(style.onNormal, on, c.text);
            State(style.onFocused, on, c.text);
            State(style.onHover, on, c.text);
            State(style.onActive, on, c.text);
            // The box stays in the corner; only the empty part to the right and below it stretches.
            style.border = new RectOffset(UiThemeTextures.TickSize, 0, UiThemeTextures.TickSize, 0);
            style.padding = new RectOffset(UiThemeTextures.TickSize + 4, 4, 2, 2);
            style.overflow = new RectOffset(0, 0, 0, 0);
            style.contentOffset = Vector2.zero;
            style.fontSize = 14;
        }

        private static void Sliders(UiPalette c)
        {
            const int thick = 20;
            const int bar = 12;
            Texture2D knob = UiThemeTextures.Disc(thick, c.accent, c.onAccent);
            Texture2D knobOver = UiThemeTextures.Disc(thick, c.accentOver, c.onAccent);
            GUIStyle line = skin.horizontalSlider;
            line.normal.background = UiThemeTextures.Groove(thick, 6, c.track);
            line.border = new RectOffset(6, 6, 0, 0);
            line.padding = new RectOffset(0, 0, 0, 0);
            line.overflow = new RectOffset(0, 0, 0, 0);
            line.fixedHeight = thick;
            GUIStyle thumb = skin.horizontalSliderThumb;
            State(thumb.normal, knob, c.text);
            State(thumb.hover, knobOver, c.text);
            State(thumb.active, knobOver, c.text);
            State(thumb.focused, knob, c.text);
            thumb.border = new RectOffset(0, 0, 0, 0);
            thumb.padding = new RectOffset(0, 0, 0, 0);
            thumb.overflow = new RectOffset(0, 0, 0, 0);
            thumb.fixedWidth = thick;
            thumb.fixedHeight = thick;

            Texture2D track = UiThemeTextures.Rounded(5, c.over, c.over, 0f);
            Texture2D grip = UiThemeTextures.Rounded(5, c.track, c.track, 0f);
            foreach (GUIStyle style in new[] { skin.verticalScrollbar, skin.horizontalScrollbar })
            {
                style.normal.background = track;
                style.border = new RectOffset(6, 6, 6, 6);
                style.overflow = new RectOffset(0, 0, 0, 0);
                style.padding = new RectOffset(0, 0, 0, 0);
            }
            foreach (GUIStyle style in new[] { skin.verticalScrollbarThumb, skin.horizontalScrollbarThumb })
            {
                State(style.normal, grip, c.text);
                style.border = new RectOffset(6, 6, 6, 6);
                style.overflow = new RectOffset(0, 0, 0, 0);
            }
            skin.verticalScrollbar.fixedWidth = bar;
            skin.verticalScrollbarThumb.fixedWidth = bar;
            skin.horizontalScrollbar.fixedHeight = bar;
            skin.horizontalScrollbarThumb.fixedHeight = bar;
        }
    }
}
