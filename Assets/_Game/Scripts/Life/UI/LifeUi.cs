using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>The shared look of the small windows: a dark panel, an item in its own colour, texts that are only made once.</summary>
    public static class LifeUi
    {
        public const float ReferenceHeight = 1080f;

        private static GUIStyle count;
        private static GUIStyle key;

        public static readonly Color Panel = new Color(0.07f, 0.08f, 0.1f, 0.93f);
        public static readonly Color Slot = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color SlotOver = new Color(1f, 1f, 1f, 0.18f);
        public static readonly Color Chosen = new Color(1f, 0.78f, 0.3f, 0.95f);

        public static GUIStyle Text { get; private set; }
        public static GUIStyle Small { get; private set; }
        public static GUIStyle Title { get; private set; }
        public static GUIStyle Button { get; private set; }
        public static GUIStyle ButtonFocus { get; private set; }

        /// <summary>The answer line.</summary>
        public static GUIStyle ButtonFocusText { get; private set; }

        public static void Prepare()
        {
            if (Text != null)
            {
                return;
            }
            Text = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            Text.normal.textColor = new Color(0.94f, 0.95f, 0.96f);
            Small = new GUIStyle(Text) { fontSize = 13 };
            Small.normal.textColor = new Color(0.74f, 0.77f, 0.8f);
            Title = new GUIStyle(Text) { fontSize = 21, fontStyle = FontStyle.Bold };
            Button = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 10, 4, 4), wordWrap = true };
            ButtonFocus = new GUIStyle(Button);
            ButtonFocus.normal.textColor = new Color(1f, 0.85f, 0.45f);
            ButtonFocusText = new GUIStyle(Text);
            ButtonFocusText.normal.textColor = new Color(1f, 0.85f, 0.45f);
            count = new GUIStyle(Text) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight, wordWrap = false };
            count.normal.textColor = Color.white;
            key = new GUIStyle(Small) { alignment = TextAnchor.UpperLeft, wordWrap = false };
        }

        public static void Fill(Rect rect, Color colour)
        {
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = before;
        }

        public static void Frame(Rect r, float w, Color colour)
        {
            Fill(new Rect(r.x, r.y, r.width, w), colour);
            Fill(new Rect(r.x, r.yMax - w, r.width, w), colour);
            Fill(new Rect(r.x, r.y + w, w, r.height - 2f * w), colour);
            Fill(new Rect(r.xMax - w, r.y + w, w, r.height - 2f * w), colour);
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
                    colours[i] = Color.Lerp(colours[i], Color.white, 0.18f);
                }
            }
            return colours[def.index];
        }

        private static Color[] colours;

        public static void ItemSlot(Rect rect, ItemDef def, int number, string hint, bool chosen, bool over)
        {
            Fill(rect, over ? SlotOver : Slot);
            if (chosen)
            {
                Frame(rect, 2f, Chosen);
            }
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
