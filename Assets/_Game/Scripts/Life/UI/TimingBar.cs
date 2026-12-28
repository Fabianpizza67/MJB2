using CityGame.UI;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>
    /// The bar of a cooking step: a needle that runs from left to right, with a green and a yellow part around the best moment. Only a picture: the server judges
    /// by its own clock.
    /// </summary>
    public static class TimingBar
    {
        public const float Height = 52f;

        private static readonly Color Back = new Color(0.16f, 0.17f, 0.19f, 1f);
        private static readonly Color Good = new Color(0.86f, 0.68f, 0.22f, 1f);
        private static readonly Color Best = new Color(0.3f, 0.68f, 0.33f, 1f);
        private static readonly Color Needle = new Color(1f, 1f, 1f, 1f);
        private static readonly Color Late = new Color(0.9f, 0.25f, 0.2f, 1f);

        private static int shown;
        private static float since;

        public static void Came(MenuPage page)
        {
            if (page.bar > 0f && page.barId != shown)
            {
                shown = page.barId;
                since = Time.unscaledTime;
            }
        }

        /// <summary>The needle is at the end and nobody pressed.</summary>
        public static bool Over(MenuPage page)
        {
            return page.bar > 0f && Time.unscaledTime - since >= page.bar;
        }

        public static void Draw(MenuPage page)
        {
            if (page.bar <= 0f)
            {
                return;
            }
            Rect r = GUILayoutUtility.GetRect(10f, Height - 12f, GUILayout.ExpandWidth(true));
            GUILayout.Space(12f);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            Fill(r, Back);
            Around(r, page.barAt, page.barGood / page.bar, Good);
            Around(r, page.barAt, page.barBest / page.bar, Best);
            float at = Mathf.Clamp01((Time.unscaledTime - since) / page.bar);
            Fill(new Rect(r.x + Mathf.Clamp(at * r.width - 2f, 0f, r.width - 4f), r.y - 3f, 4f, r.height + 6f), at < 1f ? Needle : Late);
        }

        private static void Around(Rect r, float middle, float half, Color colour)
        {
            float from = Mathf.Clamp01(middle - half);
            Fill(new Rect(r.x + from * r.width, r.y, (Mathf.Clamp01(middle + half) - from) * r.width, r.height), colour);
        }

        private static void Fill(Rect r, Color colour)
        {
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = before;
        }
    }
}
