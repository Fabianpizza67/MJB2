using CityGame.Core;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>The own player's health bar in the bottom left corner, and the dark screen after collapsing. Follows UI size and high contrast.</summary>
    public sealed class HealthHud : MonoBehaviour, IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float Width = 230f;
        private const float Height = 24f;
        private const float FadeSeconds = 1.2f;

        private PlayerHealth health;
        private GUIStyle number;
        private GUIStyle title;
        private string text = string.Empty;
        private int shown = -1;
        private float dark;

        private void Awake()
        {
            useGUILayout = false;
            health = GetComponent<PlayerHealth>();
        }

        private void Update()
        {
            dark = Mathf.MoveTowards(dark, PlayerHealth.LocalCollapsed ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
        }

        private void OnGUI()
        {
            // Above every other window while the screen is dark.
            GUI.depth = dark > 0f ? -100 : 0;
            if (Event.current.type != EventType.Repaint || !health.IsSpawned || health.Max == 0)
            {
                return;
            }
            if (number == null)
            {
                number = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 52, fontStyle = FontStyle.Bold };
                number.normal.textColor = Color.white;
                title.normal.textColor = Color.white;
            }
            int packed = health.Max * 1000 + health.Current;
            if (packed != shown)
            {
                shown = packed;
                text = "Health " + health.Current;
            }
            Matrix4x4 matrix = GUI.matrix;
            Color colour = GUI.color;
            float scale = Screen.height / ReferenceHeight;
            if (dark > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, dark);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, dark);
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                GUI.Label(new Rect(0f, ReferenceHeight * 0.5f - 60f, Screen.width / scale, 120f), "You collapsed", title);
            }
            else
            {
                scale *= UiPrefs.Scale;
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                Rect bar = new Rect(16f, Screen.height / scale - Height - 16f, Width, Height);
                DrawBar(bar);
                if (health.ShownBreath >= 0f)
                {
                    DrawBreath(new Rect(bar.x, bar.y - 20f, bar.width, 14f), health.ShownBreath);
                }
            }
            GUI.matrix = matrix;
            GUI.color = colour;
        }

        /// <summary>The strength that is left for swimming: blue, and red when it is nearly gone.</summary>
        private static void DrawBreath(Rect bar, float part)
        {
            bool contrast = UiPrefs.HighContrast;
            GUI.color = contrast ? Color.white : UiTheme.Colours.panel;
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            Rect inside = new Rect(bar.x + 2f, bar.y + 2f, bar.width - 4f, bar.height - 4f);
            GUI.color = contrast ? Color.black : UiTheme.Colours.frame;
            GUI.DrawTexture(inside, Texture2D.whiteTexture);
            GUI.color = part > 0.25f ? new Color(0.25f, 0.55f, 0.85f) : UiPalette.Warm.bad;
            GUI.DrawTexture(new Rect(inside.x, inside.y, inside.width * part, inside.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawBar(Rect bar)
        {
            bool contrast = UiPrefs.HighContrast;
            float part = Mathf.Clamp01(health.Current / (float)health.Max);
            GUI.color = contrast ? Color.white : UiTheme.Colours.panel;
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            Rect inside = new Rect(bar.x + 3f, bar.y + 3f, bar.width - 6f, bar.height - 6f);
            GUI.color = contrast ? Color.black : UiTheme.Colours.frame;
            GUI.DrawTexture(inside, Texture2D.whiteTexture);
            GUI.color = part > 0.5f ? UiPalette.Warm.good : part > 0.25f ? UiPalette.Warm.warn : UiPalette.Warm.bad;
            GUI.DrawTexture(new Rect(inside.x, inside.y, inside.width * part, inside.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(bar, Core.GuiText.Of(text), number);
        }
    }
}
