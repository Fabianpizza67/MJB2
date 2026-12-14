using CityGame.Core;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// Temporary settings window (ToggleSettings action, F10): quality preset, resolution scale and view distance.
    /// Changes apply immediately; PlayerPrefs are written to disk when the window closes.
    /// </summary>
    [RequireComponent(typeof(GraphicsSettings))]
    public class SettingsWindow : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float WindowWidth = 420f;
        private const float WindowHeight = 300f;
        private static readonly string[] DistanceLabels = { "150 m", "300 m", "600 m" };

        [SerializeField] private InputActionAsset controls;

        private GraphicsSettings graphics;
        private InputAction toggleAction;
        private bool open;
        private Rect windowRect;
        private string gpuLabel;

        private static SettingsWindow instance;

        public static bool IsShown => instance != null && instance.open;

        /// <summary>Opens the window from another menu (login screen, pause menu).</summary>
        public static void Show()
        {
            if (instance != null)
            {
                instance.SetOpen(true);
            }
        }

        private void Awake()
        {
            instance = this;
            graphics = GetComponent<GraphicsSettings>();
            if (controls != null)
            {
                toggleAction = controls.FindAction("System/ToggleSettings", true);
            }
            gpuLabel = "GPU: " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsMemorySize + " MB)";
        }

        private void OnEnable()
        {
            if (toggleAction != null)
            {
                toggleAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (toggleAction != null)
            {
                toggleAction.Disable();
            }
            SetOpen(false);
        }

        private void Update()
        {
            if (toggleAction != null && toggleAction.WasPressedThisFrame() && (open || !AdminPanel.Available))
            {
                SetOpen(!open);
            }
        }

        private void SetOpen(bool value)
        {
            if (value == open)
            {
                return;
            }
            open = value;
            if (open)
            {
                UiFocus.Open();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                UiFocus.Close();
                PlayerPrefs.Save();
            }
        }

        private void OnGUI()
        {
            if (!open)
            {
                return;
            }

            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            // Always centred, so it stays fully visible on 16:9, 21:9 and wider screens.
            windowRect = new Rect((width - WindowWidth) * 0.5f, (height - WindowHeight) * 0.5f, WindowWidth, WindowHeight);
            GUI.Window(0, windowRect, DrawWindow, "Settings");
        }

        private void DrawWindow(int id)
        {
            GUILayout.Space(4f);
            GUILayout.Label("Quality preset");
            int presetIndex = (int)graphics.Preset;
            int newPreset = GUILayout.Toolbar(presetIndex, GraphicsSettings.PresetNames);
            if (newPreset != presetIndex)
            {
                graphics.SetPreset((GraphicsPreset)newPreset);
            }

            GUILayout.Space(8f);
            GUILayout.Label("Resolution scale: " + Mathf.RoundToInt(graphics.RenderScale * 100f) + " %");
            float newScale = GUILayout.HorizontalSlider(graphics.RenderScale, GraphicsSettings.MinRenderScale, GraphicsSettings.MaxRenderScale);
            if (!Mathf.Approximately(newScale, graphics.RenderScale))
            {
                graphics.SetRenderScale(newScale);
            }

            GUILayout.Space(12f);
            GUILayout.Label("View distance");
            int distance = graphics.ViewDistanceIndex;
            int newDistance = GUILayout.Toolbar(distance, DistanceLabels);
            if (newDistance != distance)
            {
                graphics.SetViewDistance(newDistance);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(gpuLabel);
            if (GUILayout.Button("Close (F10)"))
            {
                SetOpen(false);
            }
        }
    }
}
