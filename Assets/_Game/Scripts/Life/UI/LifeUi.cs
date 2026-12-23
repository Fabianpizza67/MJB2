using CityGame.Core;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>What the windows of daily life share: rows, items in their own colour, texts that are only made once. The look itself is UiTheme.</summary>
    public static class LifeUi
    {
        public const float ReferenceHeight = 1080f;

        private static GUIStyle count;
        private static GUIStyle key;

        private static int themeVersion;

        public static GUIStyle Text { get; private set; }
        public static GUIStyle Small { get; private set; }
        public static GUIStyle Title { get; private set; }
        public static GUIStyle Button { get; private set; }
        public static GUIStyle ButtonFocus { get; private set; }

        /// <summary>The answer line.</summary>
        public static GUIStyle ButtonFocusText { get; private set; }

        public static void Prepare()
        {
            UiTheme.Begin();
            if (Text != null && themeVersion == UiTheme.Version)
            {
                return;
            }
            themeVersion = UiTheme.Version;
            UiPalette c = UiTheme.Colours;
            Text = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            Small = new GUIStyle(Text) { fontSize = 13 };
            Small.normal.textColor = c.faint;
            Title = new GUIStyle(Text) { fontSize = 21, fontStyle = FontStyle.Bold };
            Button = new GUIStyle(UiTheme.Choice) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 10, 4, 4), wordWrap = true };
            ButtonFocus = new GUIStyle(UiTheme.Focus) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 10, 4, 4), wordWrap = true };
            ButtonFocusText = new GUIStyle(Text);
            ButtonFocusText.normal.textColor = c.warn;
            count = new GUIStyle(Text) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight, wordWrap = false };
            key = new GUIStyle(Small) { alignment = TextAnchor.UpperLeft, wordWrap = false };
            colours = null;
        }

        public static void Fill(Rect rect, Color colour)
        {
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = before;
        }

        public static void Icon(Rect rect, string icon, Color colour)
        {
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, PhoneIcons.Get(icon), ScaleMode.ScaleToFit);
            GUI.color = before;
        }

        private static readonly string[] Numbers = new string[100];

        public static string Number(int n)
        {
            n = Mathf.Clamp(n, 0, 99);
            return Numbers[n] ?? (Numbers[n] = n.ToString());
        }

        /// <summary>The colour of an item, read from its text once.</summary>
        public static Color ColourOf(ItemDef def)
        {
            if (colours == null)
            {
                colours = new Color[Items.All.Length];
                for (int i = 0; i < colours.Length; i++)
                {
                    ColorUtility.TryParseHtmlString(Items.All[i].colour, out colours[i]);
                    colours[i] = OnCard(colours[i]);
                }
            }
            return colours[def.index];
        }

        private static Color[] colours;

        /// <summary>The colour of an item, dark enough (or light enough in high contrast) to be seen on a card.</summary>
        public static Color OnCard(Color colour)
        {
            Color card = UiTheme.Colours.card;
            Color towards = UiTheme.Colours.text;
            for (int i = 0; i < 8 && UiPalette.Ratio(colour, card) < 2.6f; i++)
            {
                colour = Color.Lerp(colour, towards, 0.16f);
            }
            colour.a = 1f;
            return colour;
        }

        public static void ItemSlot(Rect rect, ItemDef def, int number, string hint, bool chosen, bool over)
        {
            UiPalette c = UiTheme.Colours;
            UiTheme.Fill(rect, over ? c.over : c.card, 8f);
            UiTheme.Line(rect, chosen ? c.accent : c.line, chosen ? 3f : 1.5f, 8f);
            if (def != null)
            {
                float inset = rect.width * 0.14f;
                Icon(new Rect(rect.x + inset, rect.y + inset, rect.width - 2f * inset, rect.height - 2f * inset), def.icon, ColourOf(def));
                if (number > 1)
                {
                    GUI.Label(new Rect(rect.x, rect.y, rect.width - 5f, rect.height - 2f), Number(number), count);
                }
            }
            if (hint != null)
            {
                GUI.Label(new Rect(rect.x + 4f, rect.y + 1f, rect.width, 18f), hint, key);
            }
        }
    }
}
