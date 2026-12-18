using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Car controls window (from Settings): change the keys and controller buttons of the car actions, calibrate a steering wheel, see
    /// the raw values of any joystick or wheel, and set the force feedback strength. Key changes are saved as Input System overrides.
    /// </summary>
    public sealed partial class VehicleControlsWindow : MonoBehaviour
    {
        private const string KeyBindings = "vehicles.bindings";
        private const float Width = 720f;
        private const float Height = 820f;
        private const float ReferenceHeight = 1080f;
        private static readonly string[] Tabs = { "Keys and buttons", "Steering wheel", "Raw input" };

        private static VehicleControlsWindow instance;
        private static InputActionAsset controls;

        private int tab;
        private Vector2 scroll;
        private bool focus;
        private InputActionRebindingExtensions.RebindingOperation rebinding;
        private string rebindingLabel;

        public static bool IsOpen => instance != null && instance.enabled;

        /// <summary>Called once with the game's Input Actions: applies the saved key changes.</summary>
        public static void Init(InputActionAsset asset)
        {
            if (controls != null || asset == null)
            {
                return;
            }
            controls = asset;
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
            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = Mathf.Min(Height, Screen.height / scale - 16f);
            Rect rect = new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - height) * 0.5f, Width, height);
            GUILayout.BeginArea(rect, "Car controls", GUI.skin.window);
            int newTab = GUILayout.Toolbar(tab, Tabs);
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

        // ---------------------------------------------------------------- keys

        private void DrawBindings()
        {
            if (controls == null)
            {
                GUILayout.Label("The controls are not loaded yet.");
                return;
            }
            InputActionMap vehicle = controls.FindActionMap("Vehicle", true);
            InputActionMap phone = controls.FindActionMap("Phone", true);
            if (rebinding != null)
            {
                GUILayout.Box("Press the new key or button for " + rebindingLabel + "  (Esc cancels)");
            }
            DrawMap(vehicle, string.Empty);
            GUILayout.Space(8f);
            DrawMap(phone, "Phone: ");
            GUILayout.Space(8f);
            if (GUILayout.Button("Reset all car and phone keys and buttons"))
            {
                vehicle.RemoveAllBindingOverrides();
                phone.RemoveAllBindingOverrides();
                SaveBindings();
            }
        }

        private void DrawMap(InputActionMap map, string prefix)
        {
            foreach (InputAction action in map.actions)
            {
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    InputBinding b = action.bindings[i];
                    if (b.isComposite)
                    {
                        continue;
                    }
                    string label = prefix + Pretty(action.name) + (b.isPartOfComposite ? " (" + b.name + ")" : string.Empty);
                    string device = b.effectivePath.StartsWith("<Gamepad>") ? "Controller" : "Keyboard";
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(label, GUILayout.Width(250f));
                    GUILayout.Label(device, GUILayout.Width(90f));
                    GUILayout.Label(action.GetBindingDisplayString(i), GUILayout.Width(130f));
                    GUI.enabled = rebinding == null;
                    if (GUILayout.Button("Change", GUILayout.Width(80f)))
                    {
                        StartRebind(action, i, label);
                    }
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                }
            }
        }

        private static string Pretty(string name)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]))
                {
                    b.Append(' ').Append(char.ToLowerInvariant(name[i]));
                }
                else
                {
                    b.Append(name[i]);
                }
            }
            return b.ToString();
        }

        private void StartRebind(InputAction action, int index, string label)
        {
            bool wasEnabled = action.enabled;
            action.Disable();
            bool gamepad = action.bindings[index].effectivePath.StartsWith("<Gamepad>");
            rebindingLabel = label;
            rebinding = action.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath(gamepad ? "<Gamepad>" : "<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(op => FinishRebind(action, wasEnabled, true))
                .OnCancel(op => FinishRebind(action, wasEnabled, false))
                .Start();
        }

        private void FinishRebind(InputAction action, bool wasEnabled, bool changed)
        {
            rebinding?.Dispose();
            rebinding = null;
            if (wasEnabled)
            {
                action.Enable();
            }
            if (changed)
            {
                SaveBindings();
            }
        }

        private void CancelRebind()
        {
            if (rebinding != null)
            {
                rebinding.Cancel();
            }
        }

        private static void SaveBindings()
        {
            PlayerPrefs.SetString(KeyBindings, controls.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }
    }
}
