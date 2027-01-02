using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The Controls page (from Settings and from the car): every key, controller button and wheel button in the game, calibrate a steering
    /// wheel, see the raw values of any joystick or wheel, and set the force feedback strength. The list is in VehicleControlsWindow.Keys.cs.
    /// </summary>
    public sealed partial class VehicleControlsWindow : MonoBehaviour
    {
        private const string KeyBindings = "vehicles.bindings";
        private const float Width = 860f;
        private const float Height = 820f;
        private const float LeastHeight = 640f;
        private static readonly string[] Tabs = { "Keys and buttons", "Steering wheel", "Raw input", "Force feedback" };

        private static VehicleControlsWindow instance;
        private static InputActionAsset controls;

        private int tab;
        private Vector2 scroll;
        private bool focus;
        private InputActionRebindingExtensions.RebindingOperation rebinding;
        private string rebindingLabel;

        public static bool IsOpen => instance != null && instance.enabled;

        /// <summary>The game's Input Actions once the settings window has started (null before).</summary>
        public static InputActionAsset Controls => controls;

        /// <summary>Called once with the game's Input Actions: applies the saved key changes.</summary>
        public static void Init(InputActionAsset asset)
        {
            if (controls != null || asset == null)
            {
                return;
            }
            controls = asset;
            CityGame.Core.InputLabels.Use(asset);
            string json = PlayerPrefs.GetString(KeyBindings, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    controls.LoadBindingOverridesFromJson(json);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[Vehicles] Saved key changes could not be read and were ignored: " + e.Message);
                    PlayerPrefs.DeleteKey(KeyBindings);
                }
                InputLabels.Changed();
            }
            if (VehicleClientSettings.ControllerOnlyDrives)
            {
                ControllerScope.Apply(controls, true);
            }
        }

        public static void Open()
        {
            if (instance == null)
            {
                GameObject go = new GameObject("VehicleControlsWindow");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<VehicleControlsWindow>();
            }
            instance.enabled = true;
            instance.StopSetup();
            if (!instance.focus)
            {
                instance.focus = true;
                UiFocus.Open();
            }
        }

        /// <summary>Opens on the wheel tab and starts the setup for the wheel in use (the first time a new wheel is found).</summary>
        public static void OpenWheelSetup()
        {
            Open();
            instance.tab = 1;
            instance.StartSetup();
        }

        private void Close()
        {
            enabled = false;
        }

        private void Update()
        {
            SampleSetup();
            if (rebinding == null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        private void OnDisable()
        {
            CancelRebind();
            StopSetup();
            if (focus)
            {
                focus = false;
                UiFocus.Close();
            }
        }

        private void OnGUI()
        {
            UiTheme.Begin();
            float scale = UiTheme.Scale(Width, LeastHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = Mathf.Min(Height, Screen.height / scale - 16f);
            Rect rect = new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - height) * 0.5f, Width, height);
            GUILayout.BeginArea(rect, "Controls", GUI.skin.window);
            int newTab = GUILayout.Toolbar(tab, Tabs, UiTheme.Choice);
            if (newTab != tab)
            {
                CancelRebind();
                StopSetup();
                tab = newTab;
            }
            GUILayout.Space(6f);
            scroll = GUILayout.BeginScrollView(scroll);
            if (tab == 0)
            {
                DrawBindings();
            }
            else if (tab == 1)
            {
                DrawWheel();
            }
            else if (tab == ForceTab)
            {
                DrawForce();
            }
            else
            {
                DrawRaw();
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Close (Esc)"))
            {
                Close();
            }
            GUILayout.EndArea();
            GUI.matrix = previous;
        }
    }
}
