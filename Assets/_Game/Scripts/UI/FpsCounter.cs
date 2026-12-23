using System.Text;
using CityGame.Core;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// FPS counter in the top-right corner, toggled with the ToggleFps action (F3).
    /// On a server it also shows the ping, the server's tick rate and how late the own player starts walking.
    /// Averages over half a second and only builds its text then, so it does not allocate every frame.
    /// Development builds only: F9 simulates a bad network, F4 a speed cheat (only for trying out the server).
    /// </summary>
    public class FpsCounter : MonoBehaviour, IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float SampleSeconds = 0.5f;

        [SerializeField] private InputActionAsset controls;

        private InputAction toggleAction;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private const float CheatFactor = 3f;
        private InputAction badNetworkAction;
        private InputAction speedHackAction;
#endif
        private bool visible;
        private int frames;
        private float elapsed;
        private readonly StringBuilder builder = new StringBuilder(160);
        private string text = "-- FPS";
        private int lines = 1;
        private int themeVersion;
        private GUIStyle style;

        private void Awake()
        {
            useGUILayout = false;
            if (controls != null)
            {
                toggleAction = controls.FindAction("System/ToggleFps", true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                badNetworkAction = controls.FindAction("System/DebugBadNetwork", true);
                speedHackAction = controls.FindAction("System/DebugSpeedHack", true);
#endif
            }
        }

        private void OnEnable()
        {
            if (toggleAction != null)
            {
                toggleAction.Enable();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                badNetworkAction.Enable();
                speedHackAction.Enable();
#endif
            }
        }

        private void OnDisable()
        {
            if (toggleAction != null)
            {
                toggleAction.Disable();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                badNetworkAction.Disable();
                speedHackAction.Disable();
#endif
            }
        }

        private void Update()
        {
            if (toggleAction != null && toggleAction.WasPressedThisFrame())
            {
                visible = !visible;
                frames = 0;
                elapsed = 0f;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            UpdateDebugKeys();
#endif
            if (!visible)
            {
                return;
            }

            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= SampleSeconds)
            {
                float fps = frames / elapsed;
                BuildText(fps);
                frames = 0;
                elapsed = 0f;
            }
        }

        private void BuildText(float fps)
        {
            builder.Clear();
            builder.Append(Mathf.RoundToInt(fps)).Append(" FPS  ").Append((1000f / fps).ToString("0.0")).Append(" ms");
            lines = 1;
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsConnectedClient && !network.IsServer)
            {
                MoveDelayMeter delay = MoveDelayMeter.Local;
                builder.Append("\nPing ").Append(PlayerController.Ping).Append(" ms");
                builder.Append("\nServer ").Append(network.NetworkTickSystem.TickRate).Append(" ticks/s, ")
                    .Append(PlayerController.ServerFrameRate).Append(" fps");
                builder.Append("\nWalk delay ").Append(Mathf.RoundToInt(delay.Milliseconds)).Append(" ms (").Append(delay.Frames).Append(" frames)");
                lines += 3;
                if (PlayerController.LocalPredictor != null)
                {
                    builder.Append("\nCorrections ").Append(PlayerController.LocalPredictor.Corrections);
                    lines++;
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (BadNetwork.PingMs > 0 || BadNetwork.LossPercent > 0)
                {
                    builder.Append("\nSimulated +").Append(BadNetwork.PingMs).Append(" ms, ").Append(BadNetwork.LossPercent).Append("% loss");
                    lines++;
                }
                if (PlayerController.TestClockCheat > 1f)
                {
                    builder.Append("\nSpeed cheat on");
                    lines++;
                }
#endif
            }
            text = builder.ToString();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void UpdateDebugKeys()
        {
            if (speedHackAction != null && speedHackAction.WasPressedThisFrame())
            {
                PlayerController.TestClockCheat = PlayerController.TestClockCheat > 1f ? 1f : CheatFactor;
                GameMessages.Show(PlayerController.TestClockCheat > 1f ? "Speed cheat on: the server should keep pulling you back" : "Speed cheat off");
            }
            if (badNetworkAction != null && badNetworkAction.WasPressedThisFrame() && BadNetwork.Next())
            {
                GameMessages.Show("Simulated network: +" + BadNetwork.PingMs + " ms ping, " + BadNetwork.LossPercent + "% loss");
            }
        }
#endif

        private void OnGUI()
        {
            if (!visible)
            {
                return;
            }
            UiTheme.Begin();
            if (style == null || themeVersion != UiTheme.Version)
            {
                themeVersion = UiTheme.Version;
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            }

            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            // Anchored to the top-right corner of the actual screen width (works on ultrawide).
            float width = Screen.width / scale;
            float boxWidth = lines > 1 ? 230f : 160f;
            GUI.Box(new Rect(width - boxWidth - 10f, 10f, boxWidth, 8f + 18f * lines), text, style);
        }
    }
}
