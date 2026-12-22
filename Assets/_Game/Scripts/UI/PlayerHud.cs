using System.Collections.Generic;
using CityGame.Core;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.UI
{
    /// <summary>
    /// The local player's HUD (temporary IMGUI): crosshair dot, the interaction prompt under it,
    /// short messages at the top and the info panel (wallet, shop) in the top-left corner.
    /// Draws only cached strings; scales with screen height so it works on any aspect ratio.
    /// </summary>
    public class PlayerHud : NetworkBehaviour
    {
        private const float ReferenceHeight = 1080f;
        private const float PanelWidth = 340f;
        private const float BarWidth = 260f;

        private const float Margin = 16f;
        private const float BlockSpace = 10f;

        private sealed class Block
        {
            public GUIContent content;
            public float height;
        }

        private readonly List<Block> blocks = new List<Block>(8);
        private GUIStyle promptStyle;
        private GUIStyle messageStyle;
        private GUIStyle panelStyle;

        public override void OnNetworkSpawn()
        {
            useGUILayout = false;
            if (!IsOwner)
            {
                enabled = false;
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !IsSpawned || !IsOwner)
            {
                return;
            }
            CreateStyles();

            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = ReferenceHeight;

            if (!UiFocus.IsOpen)
            {
                GUI.DrawTexture(new Rect(width * 0.5f - 3f, height * 0.5f - 3f, 6f, 6f), Texture2D.whiteTexture);
                PlayerInteractor interactor = PlayerInteractor.Local;
                string prompt = interactor != null && interactor.Target != null ? interactor.Target.Prompt : null;
                if (!string.IsNullOrEmpty(prompt))
                {
                    GUI.Label(new Rect(width * 0.5f - 300f, height * 0.5f + 24f, 600f, 60f), GuiText.Of(prompt), promptStyle);
                    DrawProgress(interactor.Target.Progress, width * 0.5f, height * 0.5f + 60f);
                }
            }

            float messageY = 70f;
            for (int i = 0; i < GameMessages.Capacity; i++)
            {
                string message = GameMessages.Get(i);
                if (message != null)
                {
                    // Long messages take a second line.
                    GUIContent text = GuiText.Of(message);
                    float tall = Mathf.Max(32f, messageStyle.CalcHeight(text, 700f));
                    GUI.Label(new Rect(width * 0.5f - 350f, messageY, 700f, tall), text, messageStyle);
                    messageY += tall + 2f;
                }
            }

            DrawPanel();
            GUI.matrix = previous;
        }

        /// <summary>The blocks in the corner, under each other. A height is only worked out again when its text changed.</summary>
        private void DrawPanel()
        {
            float y = Margin;
            for (int i = 0; i < HudSources.All.Count; i++)
            {
                string text = HudSources.All[i].HudText;
                if (string.IsNullOrEmpty(text))
                {
                    continue;
                }
                while (blocks.Count <= i)
                {
                    blocks.Add(new Block { content = new GUIContent() });
                }
                Block block = blocks[i];
                if (!ReferenceEquals(block.content.text, text))
                {
                    block.content.text = text;
                    block.height = panelStyle.CalcHeight(block.content, PanelWidth);
                }
                GUI.Label(new Rect(Margin, y, PanelWidth, block.height), block.content, panelStyle);
                y += block.height + BlockSpace;
            }
        }

        private void DrawProgress(float progress, float centre, float y)
        {
            if (progress < 0f)
            {
                return;
            }
            Color before = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(centre - BarWidth * 0.5f - 3f, y - 3f, BarWidth + 6f, 18f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.75f, 0.2f);
            GUI.DrawTexture(new Rect(centre - BarWidth * 0.5f, y, BarWidth * Mathf.Clamp01(progress), 12f), Texture2D.whiteTexture);
            GUI.color = before;
        }

        private void CreateStyles()
        {
            if (promptStyle != null)
            {
                return;
            }
            promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 20, fontStyle = FontStyle.Bold, wordWrap = true };
            promptStyle.normal.textColor = Color.white;
            messageStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 18, wordWrap = true };
            messageStyle.normal.textColor = new Color(1f, 0.95f, 0.7f);
            panelStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 16, wordWrap = true, padding = new RectOffset(10, 10, 8, 8) };
            panelStyle.normal.textColor = Color.white;
        }
    }
}
