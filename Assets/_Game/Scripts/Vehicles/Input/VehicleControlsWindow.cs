using System.Collections.Generic;
using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Car controls window (from Settings): change the keys and controller buttons of the car actions, calibrate a steering wheel, see
    /// the raw values of any joystick or wheel, and set the force feedback strength. Key changes are saved as Input System overrides.
    /// </summary>
    public sealed class VehicleControlsWindow : MonoBehaviour
    {
        private const string KeyBindings = "vehicles.bindings";
        private const float Width = 640f;
        private const float Height = 640f;
        private const float ReferenceHeight = 1080f;
        private static readonly string[] Tabs = { "Keys and buttons", "Steering wheel", "Raw input" };
        private static readonly string[] CalibrationSteps =
        {
            "Let go of the wheel and the pedals, then press Next.",
            "Turn the wheel fully to the left and hold it there, then press Next.",
            "Turn the wheel fully to the right and hold it there, then press Next.",
            "Press the throttle pedal all the way down, then press Next (or Skip).",
            "Press the brake pedal all the way down, then press Next (or Skip)."
        };

        private static VehicleControlsWindow instance;
        private static InputActionAsset controls;

        private readonly List<InputDevice> devices = new List<InputDevice>();
        private readonly List<AxisControl> axes = new List<AxisControl>();
        private int tab;
        private int deviceIndex;
        private Vector2 scroll;
        private InputActionRebindingExtensions.RebindingOperation rebinding;
        private string rebindingLabel;
        private int step = -1;
        private float[] rest;
        private WheelCalibration draft;
        private int steerIndex = -1;
        private int throttleIndex = -1;
        private string calibrationMessage = string.Empty;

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
            instance.step = -1;
            VehicleWheelInput.Candidates(instance.devices);
        }

        private void Close()
        {
            CancelRebind();
            step = -1;
            enabled = false;
        }

        private void Update()
        {
            if (rebinding == null && step < 0 && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        private void OnDisable()
        {
            CancelRebind();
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
                step = -1;
                tab = newTab;
                VehicleWheelInput.Candidates(devices);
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
            InputActionMap map = controls.FindActionMap("Vehicle", true);
            if (rebinding != null)
            {
                GUILayout.Box("Press the new key or button for " + rebindingLabel + "  (Esc cancels)");
            }
            foreach (InputAction action in map.actions)
            {
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    InputBinding b = action.bindings[i];
                    if (b.isComposite)
                    {
                        continue;
                    }
                    string label = Pretty(action.name) + (b.isPartOfComposite ? " (" + b.name + ")" : string.Empty);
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
            GUILayout.Space(8f);
            if (GUILayout.Button("Reset all car keys and buttons"))
            {
                map.RemoveAllBindingOverrides();
                SaveBindings();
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

        // ---------------------------------------------------------------- wheel

        private InputDevice DrawDevicePicker()
        {
            if (devices.Count == 0)
            {
                GUILayout.Label("No joystick or steering wheel found. Plug it in (and install its driver), then press Look again.");
                if (GUILayout.Button("Look again"))
                {
                    VehicleWheelInput.Candidates(devices);
                }
                return null;
            }
            deviceIndex = Mathf.Clamp(deviceIndex, 0, devices.Count - 1);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < devices.Count; i++)
            {
                string name = VehicleWheelInput.KeyOf(devices[i]) + (VehicleWheelInput.LooksLikeWheel(devices[i]) ? " (wheel)" : string.Empty);
                if (GUILayout.Toggle(deviceIndex == i, name, GUI.skin.button))
                {
                    if (deviceIndex != i)
                    {
                        step = -1;
                    }
                    deviceIndex = i;
                }
            }
            GUILayout.EndHorizontal();
            return devices[deviceIndex];
        }

        private void DrawWheel()
        {
            InputDevice d = DrawDevicePicker();
            if (d == null)
            {
                return;
            }
            VehicleWheelInput wheel = VehicleWheelInput.Instance;
            WheelCalibration saved = WheelCalibration.Load(VehicleWheelInput.KeyOf(d));
            GUILayout.Label(saved != null ? "This device is calibrated and in use." : "This device is not calibrated yet.");
            if (step < 0)
            {
                if (GUILayout.Button(saved != null ? "Calibrate again" : "Calibrate"))
                {
                    step = 0;
                    draft = new WheelCalibration();
                    calibrationMessage = string.Empty;
                }
                if (saved != null && GUILayout.Button("Stop using this device"))
                {
                    wheel.Forget(d);
                }
            }
            else
            {
                DrawCalibrationStep(d, wheel);
            }
            if (!string.IsNullOrEmpty(calibrationMessage))
            {
                GUILayout.Label(calibrationMessage);
            }
            if (wheel.Device == d && wheel.TryRead(out float throttle, out float brake, out float steer))
            {
                GUILayout.Space(8f);
                GUILayout.Label("Steering " + Mathf.RoundToInt(steer * 100f) + " %   Throttle " + Mathf.RoundToInt(throttle * 100f) + " %   Brake "
                    + Mathf.RoundToInt(brake * 100f) + " %");
            }
            GUILayout.Space(10f);
            float strength = VehicleForceFeedback.Strength;
            GUILayout.Label("Force feedback and controller rumble: " + Mathf.RoundToInt(strength * 100f) + " %");
            float newStrength = GUILayout.HorizontalSlider(strength, 0f, 1f);
            if (Mathf.Abs(newStrength - strength) > 0.005f)
            {
                VehicleForceFeedback.Strength = newStrength;
            }
            GUILayout.Label(VehicleForceFeedback.Backend.Available
                ? "Force feedback is sent to the wheel."
                : "Wheel force feedback is not supported yet; controllers rumble. The forces are shown on the Raw input tab.");
        }

        private void DrawCalibrationStep(InputDevice d, VehicleWheelInput wheel)
        {
            GUILayout.Box("Step " + (step + 1) + " of " + CalibrationSteps.Length + ": " + CalibrationSteps[step]);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Next"))
            {
                Capture(d, wheel);
            }
            if (step >= 3 && GUILayout.Button("Skip"))
            {
                step++;
                FinishIfDone(d, wheel);
            }
            if (GUILayout.Button("Cancel"))
            {
                step = -1;
                calibrationMessage = "Calibration cancelled.";
            }
            GUILayout.EndHorizontal();
        }

        private void Capture(InputDevice d, VehicleWheelInput wheel)
        {
            VehicleWheelInput.Axes(d, axes);
            if (step == 0)
            {
                rest = new float[axes.Count];
                for (int i = 0; i < axes.Count; i++)
                {
                    rest[i] = axes[i].ReadValue();
                }
                step = 1;
                return;
            }
            int moved = MostMoved(step == 2 ? -1 : steerIndex, step == 2 ? -1 : throttleIndex, step == 2);
            if (moved < 0)
            {
                calibrationMessage = "Nothing moved enough. Try again (hold it at the end).";
                return;
            }
            AxisControl axis = axes[moved];
            float value = axis.ReadValue();
            switch (step)
            {
                case 1:
                    steerIndex = moved;
                    draft.steerPath = axis.path.Substring(d.path.Length + 1);
                    draft.steerCentre = rest[moved];
                    draft.steerLeft = value;
                    break;
                case 2:
                    value = axes[steerIndex].ReadValue();
                    if ((value - draft.steerCentre) * (draft.steerLeft - draft.steerCentre) >= 0f || Mathf.Abs(value - draft.steerCentre) < 0.2f)
                    {
                        calibrationMessage = "That is the same direction as left. Turn fully right.";
                        return;
                    }
                    draft.steerRight = value;
                    break;
                case 3:
                    throttleIndex = moved;
                    draft.throttlePath = axis.path.Substring(d.path.Length + 1);
                    draft.throttleRest = rest[moved];
                    draft.throttleFull = value;
                    break;
                case 4:
                    draft.brakePath = axis.path.Substring(d.path.Length + 1);
                    draft.brakeRest = rest[moved];
                    draft.brakeFull = value;
                    break;
            }
            calibrationMessage = string.Empty;
            step++;
            FinishIfDone(d, wheel);
        }

        /// <summary>The axis that moved most from rest, leaving out the ones already used. Step 2 only checks the steering axis.</summary>
        private int MostMoved(int skipA, int skipB, bool steerOnly)
        {
            if (steerOnly)
            {
                return steerIndex;
            }
            int best = -1;
            float bestChange = 0.2f;
            for (int i = 0; i < axes.Count && i < rest.Length; i++)
            {
                if (i == skipA || i == skipB)
                {
                    continue;
                }
                float change = Mathf.Abs(axes[i].ReadValue() - rest[i]);
                if (change > bestChange)
                {
                    bestChange = change;
                    best = i;
                }
            }
            return best;
        }

        private void FinishIfDone(InputDevice d, VehicleWheelInput wheel)
        {
            if (step < CalibrationSteps.Length)
            {
                return;
            }
            wheel.Use(d, draft);
            step = -1;
            calibrationMessage = "Saved. The wheel now steers" + (string.IsNullOrEmpty(draft.throttlePath) ? string.Empty : ", accelerates")
                + (string.IsNullOrEmpty(draft.brakePath) ? "." : " and brakes.");
        }

        // ---------------------------------------------------------------- raw view

        private void DrawRaw()
        {
            InputDevice d = DrawDevicePicker();
            if (d != null)
            {
                VehicleWheelInput.Axes(d, axes);
                GUILayout.Label(d.layout + "   " + d.description.manufacturer + " " + d.description.product);
                for (int i = 0; i < axes.Count; i++)
                {
                    float v = axes[i].ReadValue();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(axes[i].path.Substring(d.path.Length + 1), GUILayout.Width(220f));
                    GUILayout.Label(v.ToString("0.000"), GUILayout.Width(70f));
                    GUILayout.HorizontalSlider(Mathf.InverseLerp(-1f, 1f, v), 0f, 1f);
                    GUILayout.EndHorizontal();
                }
                System.Text.StringBuilder pressed = new System.Text.StringBuilder();
                for (int i = 0; i < d.allControls.Count; i++)
                {
                    if (d.allControls[i] is ButtonControl button && button.isPressed && !button.synthetic)
                    {
                        pressed.Append(button.name).Append(' ');
                    }
                }
                GUILayout.Label("Pressed: " + (pressed.Length > 0 ? pressed.ToString() : "-"));
            }
            GUILayout.Space(10f);
            GUILayout.Label("Forces now (own car): spring " + VehicleForceFeedback.LastSpring.ToString("0.00") + ", push "
                + VehicleForceFeedback.LastConstant.ToString("0.00") + ", rumble " + VehicleForceFeedback.LastRumble.ToString("0.00"));
        }
    }
}
