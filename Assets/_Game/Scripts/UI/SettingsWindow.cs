using CityGame.Core;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// Temporary settings window (ToggleSettings action, F10): quality preset, resolution scale, view distance, sound volumes and the car settings
    /// (handling level, mirrors, steering sensitivity, comfort, view, engine start, seatbelt sound). Leads to the Controls page.
    /// Changes apply immediately; PlayerPrefs are written to disk when the window closes.
    /// </summary>
    [RequireComponent(typeof(GraphicsSettings))]
    public class SettingsWindow : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float WindowWidth = 420f;
        private const float WindowHeight = 820f;
        private static readonly string[] DistanceLabels = { "150 m", "300 m", "600 m" };
        private static readonly string[] LevelLabels = { "1", "2", "3", "4", "5" };
        private static readonly string[] PartsLabels = { "Auto", "Off", "Low", "Full" };
        private static readonly string[] MirrorLabels = { "Auto (still on Low)", "Still", "Real" };

        [SerializeField] private InputActionAsset controls;

        private GraphicsSettings graphics;
        private InputAction toggleAction;
        private bool open;
        private Rect windowRect;
        private Vector2 scroll;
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
            Vehicles.VehicleControlsWindow.Init(controls);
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
            if (toggleAction != null && toggleAction.WasPressedThisFrame() && (open || !AdminPanel.Available) && !Vehicles.VehicleControlsWindow.IsOpen)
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

        /// <summary>Unity's automatic layout costs memory every frame, also while nothing is drawn: only on while this is open.</summary>
        private void LateUpdate()
        {
            useGUILayout = open;
        }

        private void OnGUI()
        {
            if (!open || !useGUILayout || Vehicles.VehicleControlsWindow.IsOpen)
            {
                return;
            }

            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            // Always centred, so it stays fully visible on 16:9, 21:9 and wider screens.
            float tall = Mathf.Min(WindowHeight, height - 16f);
            windowRect = new Rect((width - WindowWidth) * 0.5f, (height - tall) * 0.5f, WindowWidth, tall);
            GUI.Window(0, windowRect, DrawWindow, "Settings");
        }

        private void DrawWindow(int id)
        {
            GUILayout.Space(4f);
            scroll = GUILayout.BeginScrollView(scroll);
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

            DrawSound();
            DrawCarSettings();
            GUILayout.EndScrollView();

            if (GUILayout.Button("Controls: keys, controller and steering wheel..."))
            {
                Vehicles.VehicleControlsWindow.Open();
            }
            if (GUILayout.Button("Voice chat: microphone, volume and muted people..."))
            {
                SetOpen(false);
                CityGame.Voice.VoiceUi.ShowSettings();
            }
            if (GUILayout.Button("Force feedback: strength, tests and log..."))
            {
                Vehicles.VehicleControlsWindow.OpenForce();
            }
            GUILayout.Label(gpuLabel);
            if (GUILayout.Button("Close (F10)"))
            {
                SetOpen(false);
            }
        }

        private static void DrawSound()
        {
            GUILayout.Space(14f);
            Vehicles.VehicleClientSettings.MasterVolume = VolumeSlider("Sound: everything", Vehicles.VehicleClientSettings.MasterVolume);
            Vehicles.VehicleClientSettings.EngineSound = VolumeSlider("Cars: engines", Vehicles.VehicleClientSettings.EngineSound);
            Vehicles.VehicleClientSettings.RoadSound = VolumeSlider("Cars: tyres, road and wind", Vehicles.VehicleClientSettings.RoadSound);
            Vehicles.VehicleClientSettings.OtherCarSound = VolumeSlider("Cars: crashes, horns, doors and indicators", Vehicles.VehicleClientSettings.OtherCarSound);
        }

        private static float VolumeSlider(string label, float value)
        {
            GUILayout.Label(label + ": " + Mathf.RoundToInt(value * 100f) + " %");
            return GUILayout.HorizontalSlider(value, 0f, 1f);
        }

        private static readonly string[] GearLabels = { "Automatic", "Sequential", "Full manual" };
        private static readonly string[] GearNotes =
        {
            "Gears: the car shifts by itself (you choose P, R, N or D)", "Gears: you shift up and down, the clutch works by itself (not in electric cars)",
            "Gears: you shift and work the clutch; the engine can stall (not in electric cars)"
        };

        private static void DrawCarSettings()
        {
            GUILayout.Space(14f);
            int level = Vehicles.VehicleClientSettings.HandlingLevel;
            GUILayout.Label("Car handling: " + Vehicles.VehicleClientSettings.LevelName(level));
            int newLevel = GUILayout.Toolbar(level - 1, LevelLabels) + 1;
            if (newLevel != level)
            {
                Vehicles.VehicleClientSettings.HandlingLevel = newLevel;
                Vehicles.VehicleNet car = Vehicles.VehicleNet.LocalVehicle;
                if (car != null && car.IsLocalDriver)
                {
                    car.RequestHandling(newLevel);
                }
            }
            GUILayout.Label("1 is the easiest (most help), 5 is a raw simulation. The server can set a lowest allowed level.");

            GUILayout.Space(6f);
            int gears = (int)Vehicles.VehicleClientSettings.Gears;
            GUILayout.Label(GearNotes[gears]);
            int newGears = GUILayout.Toolbar(gears, GearLabels);
            if (newGears != gears)
            {
                Vehicles.VehicleClientSettings.Gears = (Vehicles.GearMode)newGears;
            }

            GUILayout.Space(6f);
            GUILayout.Label("Car mirrors");
            int mirrors = Vehicles.VehicleClientSettings.MirrorsChoice;
            int newMirrors = GUILayout.Toolbar(mirrors, MirrorLabels);
            if (newMirrors != mirrors)
            {
                Vehicles.VehicleClientSettings.MirrorsChoice = newMirrors;
            }

            GUILayout.Space(6f);
            GUILayout.Label("Car parts that come off (Auto: Low on Low, otherwise Full)");
            int parts = Vehicles.VehicleClientSettings.PartsChoice;
            int newParts = GUILayout.Toolbar(parts, PartsLabels);
            if (newParts != parts)
            {
                Vehicles.VehicleClientSettings.PartsChoice = newParts;
            }

            GUILayout.Space(6f);
            float steer = Vehicles.VehicleClientSettings.SteerSensitivity;
            GUILayout.Label("Steering sensitivity: " + Mathf.RoundToInt(steer * 100f) + " %");
            float newSteer = GUILayout.HorizontalSlider(steer, 0.5f, 1.5f);
            if (Mathf.Abs(newSteer - steer) > 0.005f)
            {
                Vehicles.VehicleClientSettings.SteerSensitivity = newSteer;
            }

            GUILayout.Space(6f);
            bool shake = Vehicles.VehicleClientSettings.ReduceShake;
            bool newShake = GUILayout.Toggle(shake, " Less camera movement in cars (comfort)");
            if (newShake != shake)
            {
                Vehicles.VehicleClientSettings.ReduceShake = newShake;
            }

            GUILayout.Space(6f);
            float fov = Vehicles.VehicleClientSettings.CabinFov;
            GUILayout.Label("View in cars: " + Mathf.RoundToInt(fov) + " degrees");
            float newFov = GUILayout.HorizontalSlider(fov, Vehicles.VehicleClientSettings.MinCabinFov, Vehicles.VehicleClientSettings.MaxCabinFov);
            if (Mathf.Abs(newFov - fov) > 0.25f)
            {
                Vehicles.VehicleClientSettings.CabinFov = newFov;
            }

            GUILayout.Space(6f);
            bool start = Vehicles.VehicleClientSettings.AutoStart;
            if (GUILayout.Toggle(start, " Start the engine automatically when I sit down") != start)
            {
                Vehicles.VehicleClientSettings.AutoStart = !start;
            }
            bool chime = Vehicles.VehicleClientSettings.BeltChime;
            if (GUILayout.Toggle(chime, " Seatbelt warning sound") != chime)
            {
                Vehicles.VehicleClientSettings.BeltChime = !chime;
            }
            bool readout = Vehicles.VehicleClientSettings.SpeedReadout;
            if (GUILayout.Toggle(readout, " Show speed and gear on the screen in cars") != readout)
            {
                Vehicles.VehicleClientSettings.SpeedReadout = !readout;
            }
        }
    }
}
