using CityGame.Core;
using CityGame.Life;
using CityGame.Medical.UI;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>
    /// How the own player is doing, without a number or a bar: a red glow that comes up at the edges of the screen, a short list of injuries in the bottom left
    /// corner, and breath while swimming or running. Also the dark screen after collapsing.
    /// </summary>
    public sealed class HealthHud : MonoBehaviour, IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float Width = 230f;
        private const float FadeSeconds = 1.2f;

        /// <summary>From this part of the health on the edges get red.</summary>
        private const float GlowFrom = 0.75f;
        private const int MostLines = 5;

        private PlayerHealth health;
        private GUIStyle title;
        private GUIStyle line;
        private float dark;
        private float glow;
        private float hit;
        private int before = -1;

        /// <summary>For the pictures of the editor: draws as if the health were this part (0 to 1); negative = off.</summary>
        public static float Preview { get; set; } = -1f;

        private void Awake()
        {
            useGUILayout = false;
            health = GetComponent<PlayerHealth>();
        }

        private void Update()
        {
            dark = Mathf.MoveTowards(dark, PlayerHealth.LocalCollapsed && !DownScreen.Down ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            if (Preview < 0f && (health == null || !health.IsSpawned || health.Max == 0))
            {
                return;
            }
            float part = Preview >= 0f ? Preview : Mathf.Clamp01(health.Current / (float)health.Max);
            if (Preview < 0f)
            {
                if (before > health.Current && before - health.Current >= 3)
                {
                    // Feeling the hit: up at once and slowly away, never faster than about once in a second.
                    hit = Mathf.Max(hit, Mathf.Clamp(0.25f + (before - health.Current) * 0.012f, 0f, 0.7f));
                }
                before = health.Current;
            }
            hit = Mathf.MoveTowards(hit, 0f, Time.unscaledDeltaTime * 0.45f);
            glow = Mathf.MoveTowards(glow, GlowOf(part), Preview >= 0f ? 1f : Time.unscaledDeltaTime * 0.7f);
        }

        /// <summary>How strong the red edge is, 0 to 1, for a part of the health.</summary>
        public static float GlowOf(float part)
        {
            float k = Mathf.Clamp01((GlowFrom - part) / GlowFrom);
            return Mathf.Pow(k, 1.25f);
        }

        public static void PaintGlow(float strength)
        {
            SoftShapes.Fill(SoftShapes.Frame, new Color(0.72f, 0.03f, 0.03f, strength * 0.95f));
        }

        private void OnGUI()
        {
            // Above every other window while the screen is dark.
            GUI.depth = dark > 0f ? -100 : 30;
            if (Event.current.type != EventType.Repaint || Preview < 0f && (!health.IsSpawned || health.Max == 0))
            {
                return;
            }
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 52, fontStyle = FontStyle.Bold };
                line = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 15 };
                title.normal.textColor = Color.white;
            }
            Matrix4x4 matrix = GUI.matrix;
            Color colour = GUI.color;
            float scale = Screen.height / ReferenceHeight;
            float red = Mathf.Max(glow * (Senses.Reduce ? 0.8f : 0.86f + 0.1f * Mathf.Sin(Time.unscaledTime * 1.7f)), hit);
            PaintGlow(red);
            if (dark > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, dark);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, dark);
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                GUI.Label(new Rect(0f, ReferenceHeight * 0.5f - 60f, Screen.width / scale, 120f), "You collapsed", title);
            }
            else if (!DownScreen.Down)
            {
                scale *= UiPrefs.Scale;
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                Corner(Screen.height / scale);
            }
            GUI.matrix = matrix;
            GUI.color = colour;
        }

        /// <summary>Above the pictures for hunger and thirst: breath when it matters, and what hurts.</summary>
        private void Corner(float height)
        {
            BodyView body = LifeClient.Body;
            float y = height - 58f;
            float breath = health != null && health.IsSpawned ? health.ShownBreath : -1f;
            if (breath >= 0f)
            {
                DrawBreath(new Rect(16f, y - 14f, Width, 14f), breath, true);
                y -= 20f;
            }
            else if (body.breath < 10)
            {
                DrawBreath(new Rect(16f, y - 10f, Width, 10f), body.breath * 0.1f, false);
                y -= 16f;
            }
            int lines = Mathf.Min(MostLines, body.lines.Length);
            if (lines == 0)
            {
                return;
            }
            float tall = lines * 22f + 12f;
            Rect place = new Rect(14f, y - tall - 2f, 330f, tall);
            UiTheme.Panel(place, 8f);
            line.normal.textColor = body.bleeds ? UiTheme.Colours.bad : UiTheme.Colours.text;
            for (int i = 0; i < lines; i++)
            {
                GUI.Label(new Rect(place.x + 12f, place.y + 6f + i * 22f, place.width - 18f, 22f), GuiText.Of(body.lines[i]), line);
            }
        }

        /// <summary>The strength that is left: blue in the water, light on land, and red when it is nearly gone.</summary>
        private static void DrawBreath(Rect bar, float part, bool water)
        {
            bool contrast = UiPrefs.HighContrast;
            GUI.color = contrast ? Color.white : UiTheme.Colours.panel;
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            Rect inside = new Rect(bar.x + 2f, bar.y + 2f, bar.width - 4f, bar.height - 4f);
            GUI.color = contrast ? Color.black : UiTheme.Colours.frame;
            GUI.DrawTexture(inside, Texture2D.whiteTexture);
            GUI.color = part <= 0.25f ? UiPalette.Warm.bad : water ? new Color(0.25f, 0.55f, 0.85f) : UiPalette.Warm.good;
            GUI.DrawTexture(new Rect(inside.x, inside.y, inside.width * part, inside.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
