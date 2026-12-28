using CityGame.Core;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// Temporary settings window (ToggleSettings action, F10): three tabs: graphics (quality preset, resolution scale, view distance), sound (SettingsWindow.Sound.cs) and cars
    /// (handling level, mirrors, steering sensitivity, comfort, view, engine start, seatbelt sound). Leads to the Controls page.
    /// Changes apply immediately; PlayerPrefs are written to disk when the window closes.
    /// </summary>
    [RequireComponent(typeof(GraphicsSettings))]
    public partial class SettingsWindow : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const float LeastHeight = 560f;
        private const float WindowWidth = 460f;
        private const float WindowHeight = 820f;
        private static readonly string[] DistanceLabels = { "150 m", "300 m", "600 m", "900 m" };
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

        private static readonly string[] TabNames = { "Graphics", "Sound", "Cars" };
        private const float SizeStep = 0.05f;
        private int tab;
        private int shownSize = -1;
        private string sizeText;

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

            UiTheme.Begin();
            float scale = UiTheme.Scale(WindowWidth, LeastHeight);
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
            int newTab = GUILayout.Toolbar(tab, TabNames, UiTheme.Choice);
            if (newTab != tab)
            {
                tab = newTab;
                scroll = Vector2.zero;
            }
            GUILayout.Space(6f);
            scroll = GUILayout.BeginScrollView(scroll);
            switch (tab)
            {
                case 1:
                    DrawSound();
                    break;
                case 2:
                    DrawCarSettings();
                    break;
                default:
                    DrawGraphics();
                    break;
            }
            GUILayout.EndScrollView();
            DrawButtons();
        }

        private void DrawGraphics()
        {
            GUILayout.Label("Quality preset");
            int presetIndex = (int)graphics.Preset;
            int newPreset = GUILayout.Toolbar(presetIndex, GraphicsSettings.PresetNames, UiTheme.Choice);
            if (newPreset != presetIndex)
            {
                graphics.SetPreset((GraphicsPreset)newPreset);
            }
            bool auto = GUILayout.Toggle(graphics.Auto, " Let the game choose (Ultra only when it measures 120 FPS or more)");
            if (auto != graphics.Auto)
            {
                if (auto)
                {
                    graphics.SetAuto();
                }
                else
                {
                    graphics.SetPreset(graphics.Preset);
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label("Resolution scale: " + Mathf.RoundToInt(graphics.RenderScale * 100f) + " %");
            float newScale = GUILayout.HorizontalSlider(graphics.RenderScale, GraphicsSettings.MinRenderScale, GraphicsSettings.MaxRenderScale);
            if (!Mathf.Approximately(newScale, graphics.RenderScale))
            {
                graphics.SetRenderScale(newScale);
            }
            if (graphics.Preset == GraphicsPreset.Low)
            {
                bool lower = GUILayout.Toggle(AutoResolution.On, " Lower it by itself when the game is slow (now " + Mathf.RoundToInt(AutoResolution.Scale * 100f) + " %)");
                if (lower != AutoResolution.On)
                {
                    AutoResolution.On = lower;
                }
            }

            GUILayout.Space(12f);
            GUILayout.Label("View distance");
            int distance = graphics.ViewDistanceIndex;
            int newDistance = GUILayout.Toolbar(distance, DistanceLabels, UiTheme.Choice);
            if (newDistance != distance)
            {
                graphics.SetViewDistance(newDistance);
            }

            GUILayout.Space(12f);
            GUILayout.Label("Frame rate");
            int limit = FrameRateLimit.Choice;
            int newLimit = GUILayout.Toolbar(limit, FrameRateLimit.Labels, UiTheme.Choice);
            if (newLimit != limit)
            {
                FrameRateLimit.Choice = newLimit;
            }

            GUILayout.Space(8f);
            bool blur = GUILayout.Toggle(MotionBlurSetting.On, graphics.Preset >= GraphicsPreset.High ? " Motion blur" : " Motion blur (only on High and Ultra)");
            if (blur != MotionBlurSetting.On)
            {
                MotionBlurSetting.On = blur;
            }

            GUILayout.Space(12f);
            DrawMenuSize();
        }

        /// <summary>Buttons and not a slider: the window itself changes size, so a slider would run away from the mouse.</summary>
        private void DrawMenuSize()
        {
            int percent = Mathf.RoundToInt(UiPrefs.Scale * 100f);
            if (percent != shownSize)
            {
                shownSize = percent;
                sizeText = "Size of menus and phone: " + percent + " %";
            }
            GUILayout.Label(sizeText);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Smaller"))
            {
                UiPrefs.Scale -= SizeStep;
            }
            if (GUILayout.Button("Larger"))
            {
                UiPrefs.Scale += SizeStep;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            bool contrast = UiPrefs.HighContrast;
            if (GUILayout.Toggle(contrast, "High contrast (black, white and yellow)") != contrast)
            {
                UiPrefs.HighContrast = !contrast;
            }
        }

        private void DrawButtons()
        {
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

        private static readonly string[] GearLabels = { "Automatic", "Sequential", "Full manual" };
        private static readonly string[] GearNotes =
        {
            "Gears: the car shifts by itself (you choose P, R, N or D)", "Gears: you shift up and down, the clutch works by itself (not in electric cars)",
            "Gears: you shift and work the clutch; the engine can stall (not in electric cars)"
        };

        private static void DrawCarSettings()
        {
            int level = Vehicles.VehicleClientSettings.HandlingLevel;
            GUILayout.Label("Car handling: " + Vehicles.VehicleClientSettings.LevelName(level));
            int newLevel = GUILayout.Toolbar(level - 1, LevelLabels, UiTheme.Choice) + 1;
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
            int newGears = GUILayout.Toolbar(gears, GearLabels, UiTheme.Choice);
            if (newGears != gears)
            {
                Vehicles.VehicleClientSettings.Gears = (Vehicles.GearMode)newGears;
            }

            GUILayout.Space(6f);
            GUILayout.Label("Car mirrors");
            int mirrors = Vehicles.VehicleClientSettings.MirrorsChoice;
            int newMirrors = GUILayout.Toolbar(mirrors, MirrorLabels, UiTheme.Choice);
            if (newMirrors != mirrors)
            {
                Vehicles.VehicleClientSettings.MirrorsChoice = newMirrors;
            }

            GUILayout.Space(6f);
            GUILayout.Label("Car parts that come off (Auto: Low on Low, otherwise Full)");
            int parts = Vehicles.VehicleClientSettings.PartsChoice;
            int newParts = GUILayout.Toolbar(parts, PartsLabels, UiTheme.Choice);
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
            bool calm = Medical.UI.Senses.Reduce;
            bool newCalm = GUILayout.Toggle(calm, " Less visual effects when hurt, sick or on drugs (comfort; nothing in the game flashes)");
            if (newCalm != calm)
            {
                Medical.UI.Senses.Reduce = newCalm;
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
            bool warm = Vehicles.Screens.CarScreenPrefs.Warm;
            if (GUILayout.Toggle(warm, " Car screens in the warm style of the menus") != warm)
            {
                Vehicles.Screens.CarScreenPrefs.Warm = !warm;
            }
            bool readout = Vehicles.VehicleClientSettings.SpeedReadout;
            if (GUILayout.Toggle(readout, " Show speed and gear on the screen in cars") != readout)
            {
                Vehicles.VehicleClientSettings.SpeedReadout = !readout;
            }
        }
    }
}
