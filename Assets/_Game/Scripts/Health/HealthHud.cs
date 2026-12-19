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
                DrawBar(new Rect(16f, Screen.height / scale - Height - 16f, Width, Height));
            }
            GUI.matrix = matrix;
            GUI.color = colour;
        }

        private void DrawBar(Rect bar)
        {
            bool contrast = UiPrefs.HighContrast;
            float part = Mathf.Clamp01(health.Current / (float)health.Max);
            GUI.color = contrast ? Color.white : new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            Rect inside = new Rect(bar.x + 3f, bar.y + 3f, bar.width - 6f, bar.height - 6f);
            GUI.color = contrast ? Color.black : new Color(0.18f, 0.18f, 0.2f, 0.9f);
            GUI.DrawTexture(inside, Texture2D.whiteTexture);
            GUI.color = part > 0.5f ? new Color(0.16f, 0.55f, 0.27f) : part > 0.25f ? new Color(0.72f, 0.42f, 0.05f) : new Color(0.75f, 0.14f, 0.12f);
            GUI.DrawTexture(new Rect(inside.x, inside.y, inside.width * part, inside.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(bar, Core.GuiText.Of(text), number);
        }
    }
}
