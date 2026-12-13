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

        private GUIStyle promptStyle;
        private GUIStyle messageStyle;
        private GUIStyle panelStyle;
        private GUIStyle dotStyle;

        public override void OnNetworkSpawn()
        {
            if (!IsOwner)
            {
                enabled = false;
            }
        }

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner)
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
                GUI.Label(new Rect(width * 0.5f - 3f, height * 0.5f - 3f, 6f, 6f), GUIContent.none, dotStyle);
                PlayerInteractor interactor = PlayerInteractor.Local;
                string prompt = interactor != null && interactor.Target != null ? interactor.Target.Prompt : null;
                if (!string.IsNullOrEmpty(prompt))
                {
                    GUI.Label(new Rect(width * 0.5f - 300f, height * 0.5f + 24f, 600f, 60f), prompt, promptStyle);
                }
            }

            for (int i = 0; i < GameMessages.Capacity; i++)
            {
                string message = GameMessages.Get(i);
                if (message != null)
                {
                    GUI.Label(new Rect(width * 0.5f - 350f, 70f + i * 34f, 700f, 32f), message, messageStyle);
                }
            }

            GUILayout.BeginArea(new Rect(16f, 16f, PanelWidth, height - 32f));
            for (int i = 0; i < HudSources.All.Count; i++)
            {
                string text = HudSources.All[i].HudText;
                if (!string.IsNullOrEmpty(text))
                {
                    GUILayout.Label(text, panelStyle);
                    GUILayout.Space(6f);
                }
            }
            GUILayout.EndArea();

            GUI.matrix = previous;
        }

        private void CreateStyles()
        {
            if (promptStyle != null)
            {
                return;
            }
            promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 20, fontStyle = FontStyle.Bold, wordWrap = true };
            promptStyle.normal.textColor = Color.white;
            messageStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            messageStyle.normal.textColor = new Color(1f, 0.95f, 0.7f);
            panelStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 16, wordWrap = true, padding = new RectOffset(10, 10, 8, 8) };
            panelStyle.normal.textColor = Color.white;
            dotStyle = new GUIStyle(GUI.skin.box);
            dotStyle.normal.background = Texture2D.whiteTexture;
        }
    }
}
