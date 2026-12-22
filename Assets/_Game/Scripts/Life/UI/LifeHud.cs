using CityGame.Core;
using CityGame.Health;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>
    /// The own player's pockets at the bottom, a small picture for hunger and thirst next to the health bar (no numbers), the bar while eating, and
    /// the lines about the job. Draws only kept texts.
    /// </summary>
    public sealed class LifeHud : MonoBehaviour, IVisualOnly, IHudSource
    {
        private const float SlotSize = 54f;
        private const float Gap = 6f;

        private LifeControls controls;

        public string HudText => Voice.VoiceClient.RadioOn ? "Police radio: talking" : string.IsNullOrEmpty(LifeClient.Task.text) ? null : LifeClient.Task.text;

        private void Awake()
        {
            useGUILayout = false;
            controls = GetComponent<LifeControls>();
        }

        private void OnEnable()
        {
            HudSources.Register(this);
        }

        private void OnDisable()
        {
            HudSources.Unregister(this);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || PlayerHealth.LocalCollapsed || PlayerLife.Local == null || InventoryWindow.IsOpen)
            {
                return;
            }
            LifeUi.Prepare();
            Matrix4x4 before = GUI.matrix;
            float scale = Screen.height / LifeUi.ReferenceHeight * UiPrefs.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            DrawNeed(new Rect(256f, height - 42f, 28f, 28f), "food", LifeClient.Needs.hunger);
            DrawNeed(new Rect(290f, height - 42f, 28f, 28f), "drop", LifeClient.Needs.thirst);
            if (!UiFocus.IsOpen && controls != null && controls.OnFoot)
            {
                DrawPockets(width, height);
            }
            GUI.matrix = before;
        }

        /// <summary>Filled from below: how much is left. Orange when low, red and blinking when nearly nothing is left.</summary>
        private static void DrawNeed(Rect rect, string icon, int left)
        {
            int warn = LifeClient.Needs.warn;
            Color colour = left > warn ? new Color(0.92f, 0.94f, 0.95f) : left > warn / 2 ? new Color(1f, 0.66f, 0.2f) : new Color(1f, 0.32f, 0.26f);
            if (left <= warn / 2 && Mathf.Repeat(Time.unscaledTime, 1f) > 0.7f)
            {
                colour.a = 0.35f;
            }
            LifeUi.Fill(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), new Color(0f, 0f, 0f, 0.55f));
            Texture2D texture = Phones.UI.PhoneIcons.Get(icon);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(rect, texture);
            GUI.color = colour;
            float part = Mathf.Clamp01(left / 100f);
            GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y + rect.height * (1f - part), rect.width, rect.height * part), texture, new Rect(0f, 0f, 1f, part));
            GUI.color = old;
        }

        private void DrawPockets(float width, float height)
        {
            float x = (width - Pack.Pockets * SlotSize - (Pack.Pockets - 1) * Gap) * 0.5f;
            float y = height - SlotSize - 14f;
            LifeUi.Fill(new Rect(x - 6f, y - 6f, Pack.Pockets * (SlotSize + Gap) - Gap + 12f, SlotSize + 12f), new Color(0f, 0f, 0f, 0.4f));
            int held = controls.HeldSlot;
            for (int i = 0; i < Pack.Pockets; i++)
            {
                LifeUi.ItemSlot(new Rect(x + i * (SlotSize + Gap), y, SlotSize, SlotSize), LifeClient.ItemAt(i), LifeClient.CountAt(i), LifeUi.Number(i + 1), i == held, false);
            }
            if (controls.UsePart >= 0f)
            {
                Rect bar = new Rect(width * 0.5f - 130f, y - 34f, 260f, 12f);
                LifeUi.Fill(new Rect(bar.x - 3f, bar.y - 3f, bar.width + 6f, bar.height + 6f), new Color(0f, 0f, 0f, 0.6f));
                LifeUi.Fill(new Rect(bar.x, bar.y, bar.width * controls.UsePart, bar.height), new Color(0.45f, 0.78f, 0.5f));
            }
        }
    }
}
