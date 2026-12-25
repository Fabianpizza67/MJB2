using CityGame.UI;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>The wires under a steering wheel: loose ends on the left, numbered contacts on the right, and how much time is left. Only a picture; the server judges.</summary>
    public static class WireBoard
    {
        private const float RowHeight = 40f;
        private const float Wide = 150f;

        private static readonly Color Panel = new Color(0.13f, 0.14f, 0.16f, 1f);
        private static readonly Color Metal = new Color(0.72f, 0.70f, 0.62f, 1f);
        private static readonly Color Time0 = new Color(0.35f, 0.72f, 0.40f, 1f);
        private static readonly Color Time1 = new Color(0.90f, 0.30f, 0.22f, 1f);

        private static GUIStyle label;
        private static float until;
        private static float whole;

        public static float HeightOf(MenuPage page)
        {
            return page.wires == null || page.wires.left.Length == 0 ? 0f : page.wires.left.Length * RowHeight + 34f;
        }

        public static void Came(MenuPage page)
        {
            if (HeightOf(page) > 0f)
            {
                until = Time.unscaledTime + page.wires.seconds;
                whole = page.wires.at == 0 || page.wires.seconds > whole ? Mathf.Max(whole, page.wires.seconds) : whole;
            }
            else
            {
                whole = 0f;
            }
        }

        public static void Draw(MenuPage page)
        {
            float tall = HeightOf(page);
            if (tall <= 0f)
            {
                return;
            }
            Rect r = GUILayoutUtility.GetRect(10f, tall - 8f, GUILayout.ExpandWidth(true));
            GUILayout.Space(8f);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (label == null || label.font != LifeUi.Text.font)
            {
                // Light letters: the board stays dark in every theme.
                label = new GUIStyle(LifeUi.Text) { fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleLeft };
                label.normal.textColor = label.hover.textColor = new Color(0.94f, 0.94f, 0.90f);
            }
            LifeUi.Fill(r, Panel);
            float part = whole > 0f ? Mathf.Clamp01((until - Time.unscaledTime) / whole) : 0f;
            LifeUi.Fill(new Rect(r.x + 10f, r.y + 8f, (r.width - 20f) * part, 6f), Color.Lerp(Time1, Time0, part));
            WireView w = page.wires;
            float top = r.y + 22f;
            for (int i = 0; i < w.left.Length; i++)
            {
                bool now = i == w.at;
                // The one to join now hangs out further and moves a little.
                float reach = Wide + (now ? 26f + Mathf.Sin(Time.unscaledTime * 6f) * 5f : 0f);
                Cable(new Rect(r.x + 10f, top + i * RowHeight + 12f, reach, 16f), w.left[i], i >= w.at);
                GUI.Label(new Rect(r.x + 18f + reach, top + i * RowHeight + 8f, 60f, 24f), i < w.at ? "joined" : WireBook.Short(w.left[i]), label);
            }
            for (int i = 0; i < w.right.Length; i++)
            {
                Rect end = new Rect(r.xMax - 10f - Wide, top + i * RowHeight + 12f, Wide, 16f);
                Cable(end, w.right[i], !Joined(w, w.right[i]));
                LifeUi.Fill(new Rect(end.x - 12f, end.y - 4f, 14f, 24f), Metal);
                GUI.Label(new Rect(end.x - 82f, end.y - 4f, 66f, 24f), (i + 1) + "   " + WireBook.Short(w.right[i]), label);
            }
        }

        private static bool Joined(WireView w, int wire)
        {
            for (int i = 0; i < w.at && i < w.left.Length; i++)
            {
                if (w.left[i] == wire)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Cable(Rect r, int wire, bool loose)
        {
            Color a = WireBook.Colour(wire);
            Color b = WireBook.StripeColour(wire);
            a.a = b.a = loose ? 1f : 0.25f;
            LifeUi.Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), new Color(0.45f, 0.46f, 0.48f, a.a));
            LifeUi.Fill(r, a);
            LifeUi.Fill(new Rect(r.x, r.y + r.height * 0.36f, r.width, r.height * 0.28f), b);
        }
    }
}
