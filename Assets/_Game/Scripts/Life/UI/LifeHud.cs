using CityGame.Core;
using CityGame.Health;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>
    /// The own player's pockets at the bottom, a small picture for hunger and thirst in the corner (no numbers), the bar while eating, and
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
            DrawNeed(new Rect(18f, height - 42f, 28f, 28f), "food", LifeClient.Needs.hunger);
            DrawNeed(new Rect(54f, height - 42f, 28f, 28f), "drop", LifeClient.Needs.thirst);
            if (!UiFocus.IsOpen && controls != null && controls.OnFoot && !Housing.UI.BuildMode.Active)
            {
                DrawPockets(width, height);
            }
            GUI.matrix = before;
        }

        /// <summary>Filled from below: how much is left. Orange when low, red and blinking when nearly nothing is left.</summary>
        private static void DrawNeed(Rect rect, string icon, int left)
        {
            int warn = LifeClient.Needs.warn;
            Color colour = left > warn ? UiTheme.Colours.text : left > warn / 2 ? UiTheme.Colours.accent : UiTheme.Colours.bad;
            if (left <= warn / 2 && Mathf.Repeat(Time.unscaledTime, 1f) > 0.7f)
            {
                colour.a = 0.35f;
            }
            UiTheme.Panel(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), 7f);
            Texture2D texture = Phones.UI.PhoneIcons.Get(icon);
            Color old = GUI.color;
            Color empty = UiTheme.Colours.text;
            empty.a = 0.22f;
            GUI.color = empty;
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
            UiTheme.Panel(new Rect(x - 6f, y - 6f, Pack.Pockets * (SlotSize + Gap) - Gap + 12f, SlotSize + 12f));
            int held = controls.HeldSlot;
            for (int i = 0; i < Pack.Pockets; i++)
            {
                LifeUi.ItemSlot(new Rect(x + i * (SlotSize + Gap), y, SlotSize, SlotSize), LifeClient.ItemAt(i), LifeClient.CountAt(i), LifeUi.Number(i + 1), i == held, false);
            }
            if (controls.UsePart >= 0f)
            {
                UiTheme.Bar(new Rect(width * 0.5f - 133f, y - 37f, 266f, 18f), controls.UsePart, UiTheme.Colours.good);
            }
        }
    }
}
