using CityGame.Core;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical.UI
{
    /// <summary>The scan of a doctor: a body from the front with every hurt part in yellow, orange or red.</summary>
    public static class BodyScan
    {
        public const float Height = 236f;

        private static readonly Color Back = new Color(0.05f, 0.1f, 0.13f, 1f);
        private static readonly Color Lines = new Color(0.2f, 0.5f, 0.55f, 0.35f);
        private static readonly Color Fine = new Color(0.36f, 0.72f, 0.75f, 1f);
        private static readonly Color[] Hurt = { Fine, new Color(0.95f, 0.85f, 0.35f, 1f), new Color(0.96f, 0.58f, 0.2f, 1f), new Color(0.92f, 0.24f, 0.2f, 1f) };

        public static float HeightOf(MenuPage page)
        {
            return page.scan != null && page.scan.Length == BodyState.Parts ? Height : 0f;
        }

        public static void Draw(MenuPage page)
        {
            if (HeightOf(page) <= 0f)
            {
                return;
            }
            Rect r = GUILayoutUtility.GetRect(10f, Height - 10f, GUILayout.ExpandWidth(true));
            GUILayout.Space(10f);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            UiTheme.Fill(r, Back, 8f);
            for (float x = r.x + 20f; x < r.xMax - 4f; x += 20f)
            {
                UiTheme.Fill(new Rect(x, r.y + 4f, 1f, r.height - 8f), Lines);
            }
            for (float y = r.y + 20f; y < r.yMax - 4f; y += 20f)
            {
                UiTheme.Fill(new Rect(r.x + 4f, y, r.width - 8f, 1f), Lines);
            }
            float c = r.center.x;
            float t = r.y + 10f;
            // The body looks at the doctor: its left is on the right of the picture.
            Part(page, BodyPart.Head, new Rect(c - 16f, t, 32f, 38f), 16f);
            UiTheme.Fill(new Rect(c - 6f, t + 36f, 12f, 10f), ColourOf(page, BodyPart.Head));
            Part(page, BodyPart.Chest, new Rect(c - 26f, t + 45f, 52f, 72f), 12f);
            for (int side = -1; side <= 1; side += 2)
            {
                BodyPart arm = side > 0 ? BodyPart.LeftArm : BodyPart.RightArm;
                BodyPart leg = side > 0 ? BodyPart.LeftLeg : BodyPart.RightLeg;
                float x = c + side * 37f;
                Part(page, arm, new Rect(x - 8f, t + 47f, 16f, 42f), 8f);
                Part(page, arm, new Rect(x + side * 3f - 7f, t + 86f, 14f, 44f), 7f);
                x = c + side * 14f;
                Part(page, leg, new Rect(x - 11f, t + 114f, 22f, 50f), 9f);
                Part(page, leg, new Rect(x - 9f, t + 160f, 18f, 50f), 8f);
            }
        }

        private static Color ColourOf(MenuPage page, BodyPart part)
        {
            return Hurt[Mathf.Clamp(page.scan[(int)part], 0, 3)];
        }

        private static void Part(MenuPage page, BodyPart part, Rect rect, float radius)
        {
            UiTheme.Fill(rect, ColourOf(page, part), radius);
        }
    }
}
