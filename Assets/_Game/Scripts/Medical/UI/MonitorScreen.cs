using System.Globalization;
using CityGame.Core;
using CityGame.Life;
using CityGame.UI;
using UnityEngine;

namespace CityGame.Medical.UI
{
    /// <summary>
    /// The screen beside a hospital bed: a line that runs with the heart, the numbers, and a beep with every beat. Only a picture of what the server said last.
    /// </summary>
    public static class MonitorScreen
    {
        private const float Height = 132f;
        private const float Seconds = 4f;
        private const int Points = 150;

        private static readonly Color Back = new Color(0.02f, 0.05f, 0.06f, 1f);
        private static readonly Color Heart = new Color(0.3f, 0.95f, 0.45f, 1f);
        private static readonly Color Air = new Color(0.35f, 0.8f, 1f, 1f);
        private static readonly Color Press = new Color(1f, 0.85f, 0.35f, 1f);
        private static readonly Color Alarm = new Color(1f, 0.25f, 0.2f, 1f);

        private static GUIStyle big;
        private static GUIStyle small;

        /// <summary>Where the heart is in its beat, 0 to 1. Goes on by itself, so a new number never makes the line jump.</summary>
        private static float beat;
        private static float lastTime;
        private static int count;
        private static readonly float[] line = new float[Points];
        private static float drawn;

        public static float HeightOf(MenuPage page)
        {
            return page.monitor != null && page.monitor.on ? Height : 0f;
        }

        public static void Draw(MenuPage page)
        {
            if (HeightOf(page) <= 0f)
            {
                return;
            }
            Rect r = GUILayoutUtility.GetRect(10f, Height - 8f, GUILayout.ExpandWidth(true));
            GUILayout.Space(8f);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (big == null)
            {
                big = new GUIStyle(LifeUiStyle()) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
                small = new GUIStyle(LifeUiStyle()) { fontSize = 13, alignment = TextAnchor.MiddleRight };
            }
            MonitorView v = page.monitor;
            Run(v);
            UiTheme.Fill(r, Back, 8f);
            bool blink = v.alarm && Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f;
            if (blink)
            {
                Fill(new Rect(r.x, r.y, r.width, 4f), Alarm);
            }
            float width = r.width - 176f;
            float middle = r.y + r.height * 0.55f;
            float step = width / Points;
            float before = middle - line[0] * 44f;
            Color ink = v.alarm ? Alarm : Heart;
            int head = (int)(drawn / Seconds * Points) % Points;
            for (int i = 0; i < Points; i++)
            {
                float y = middle - line[i] * 44f;
                // A gap runs along just before the new part of the line, like on the real ones.
                if ((i - head + Points) % Points > 6)
                {
                    Fill(new Rect(r.x + 10f + i * step, Mathf.Min(before, y), Mathf.Max(1.5f, step), Mathf.Abs(y - before) + 2f), ink);
                }
                before = y;
            }
            float x = r.xMax - 166f;
            Number(new Rect(x, r.y + 6f, 156f, 30f), v.rhythm >= 2 ? "---" : v.pulse.ToString(CultureInfo.InvariantCulture), "heart", v.alarm ? Alarm : Heart);
            Number(new Rect(x, r.y + 36f, 156f, 30f), v.high > 0 ? v.high + "/" + v.low : "---", "pressure", Press);
            Number(new Rect(x, r.y + 66f, 156f, 30f), v.rhythm >= 2 ? "---" : v.oxygen + "%", "oxygen", v.oxygen < 92 ? Alarm : Air);
            Color old = GUI.color;
            GUI.color = Color.white;
            GUI.Label(new Rect(x, r.y + 96f, 156f, 20f), v.heat.ToString("0.0", CultureInfo.InvariantCulture) + " degrees, " + v.breath + " breaths", small);
            GUI.color = old;
        }

        private static GUIStyle LifeUiStyle()
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.normal.textColor = Color.white;
            style.hover.textColor = Color.white;
            style.wordWrap = false;
            return style;
        }

        private static void Number(Rect r, string value, string name, Color colour)
        {
            Color old = GUI.color;
            GUI.color = colour;
            GUI.Label(r, value, big);
            GUI.Label(new Rect(r.x, r.y, 62f, r.height), name, small);
            GUI.color = old;
        }

        /// <summary>Moves the pen on with the time that went by.</summary>
        private static void Run(MonitorView v)
        {
            float now = Time.unscaledTime;
            float passed = now - lastTime;
            lastTime = now;
            if (passed > 1f || passed < 0f)
            {
                passed = 0f;
            }
            float tick = Seconds / Points;
            int from = (int)(drawn / tick);
            drawn += passed;
            int to = (int)(drawn / tick);
            for (int i = from; i < to; i++)
            {
                line[i % Points] = Pen(v, tick, i * tick);
            }
            if (drawn >= Seconds * 1000f)
            {
                drawn -= Seconds * 1000f;
            }
        }

        private static float Pen(MonitorView v, float tick, float time)
        {
            if (v.rhythm == 3)
            {
                return 0.015f * Mathf.Sin(time * 5f);
            }
            if (v.rhythm == 2)
            {
                return 0.32f * Mathf.Sin(time * 27f) * (0.6f + 0.4f * Mathf.Sin(time * 3.1f)) + 0.16f * Mathf.Sin(time * 41f + 1f);
            }
            float uneven = v.rhythm == 1 ? 1f + 0.45f * Mathf.Sin(count * 2.4f) : 1f;
            beat += tick * Mathf.Max(20, v.pulse) / 60f * uneven;
            if (beat >= 1f)
            {
                beat -= 1f;
                count++;
                LifeSounds.Play("beep", 0.12f);
            }
            float small = v.rhythm == 1 ? 0.03f * Mathf.Sin(time * 38f) : 0.1f * Bump(beat, 0.82f, 0.05f);
            return small + Bump(beat, 0.02f, 0.012f) - 0.22f * Bump(beat, 0.05f, 0.012f) + 0.2f * Bump(beat, 0.28f, 0.06f);
        }

        private static float Bump(float at, float middle, float wide)
        {
            float off = Mathf.Abs(at - middle);
            off = Mathf.Min(off, 1f - off) / wide;
            return Mathf.Exp(-off * off);
        }

        private static void Fill(Rect r, Color colour)
        {
            Color old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
