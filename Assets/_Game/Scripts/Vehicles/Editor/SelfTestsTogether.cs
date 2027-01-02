using CityGame.Core.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// A keyboard and a controller at the same moment, with pretended devices: half a trigger stays half while the key under it is down too, other
    /// keys still work, and the controller buttons that used to do two things on foot do one.
    /// </summary>
    public static class SelfTestsTogether
    {
        private const string EditModeInput = "RUN_PLAYER_UPDATES_IN_EDIT_MODE";
        private static InputActionAsset controls;
        private static Keyboard keys;
        private static Gamepad pad;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "together: " + what);
        }

        public static void Run()
        {
            InputSystem.settings.SetInternalFeatureFlag(EditModeInput, true);
            controls = Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Settings/Controls.inputactions"));
            keys = InputSystem.AddDevice<Keyboard>("Together keyboard");
            pad = InputSystem.AddDevice<Gamepad>("Together controller");
            try
            {
                controls.Enable();
                Pedals();
                Steering();
                Others();
                OnFoot();
                OnlyDrives();
            }
            finally
            {
                ControllerScope.Apply(null, false);
                InputSystem.RemoveDevice(pad);
                InputSystem.RemoveDevice(keys);
                Object.DestroyImmediate(controls);
                InputSystem.settings.SetInternalFeatureFlag(EditModeInput, false);
            }
        }

        private static void Send(GamepadState state, params Key[] down)
        {
            InputSystem.QueueStateEvent(pad, state);
            InputSystem.QueueStateEvent(keys, new KeyboardState(down));
            InputSystem.Update();
        }

        private static float Value(string action, out bool isKey, bool noPads = false)
        {
            return AxisReader.Read(controls.FindAction("Vehicle/" + action, true), null, noPads, out isKey);
        }

        private static bool Pressed(string action)
        {
            return controls.FindAction(action, true).WasPressedThisFrame();
        }

        private static void Pedals()
        {
            Send(new GamepadState(), Key.W);
            float key = Value("Throttle", out bool isKey);
            Check(key == 1f && isKey, "a key alone is a full pedal, with the ramp of a key");
            Send(new GamepadState { rightTrigger = 0.4f });
            float trigger = Value("Throttle", out isKey);
            Check(Mathf.Abs(trigger - 0.4f) < 0.01f && !isKey, "a trigger alone is as far as it is pressed: " + trigger);
            Send(new GamepadState { rightTrigger = 0.4f }, Key.W);
            trigger = Value("Throttle", out isKey);
            Check(Mathf.Abs(trigger - 0.4f) < 0.01f && !isKey, "the same key as key and as trigger (an analog keyboard) stays as far as it is pressed: " + trigger);
            Send(new GamepadState { rightTrigger = 0.7f }, Key.S);
            float brake = Value("Brake", out bool brakeKey);
            Check(brake == 1f && brakeKey && Mathf.Abs(Value("Throttle", out isKey) - 0.7f) < 0.01f && !isKey, "throttle on the controller and the brake on the keyboard, both at once");
            Check(Value("Throttle", out _, true) == 0f && Value("Brake", out _, true) == 1f, "with a wheel that ignores controllers the keys still work");
            Send(new GamepadState());
            Check(Value("Throttle", out _) == 0f && Value("Brake", out _) == 0f, "and everything let go is nothing");
        }

        private static void Steering()
        {
            Send(new GamepadState(), Key.A);
            bool left = Value("Steer", out bool isKey) == -1f && isKey;
            Send(new GamepadState(), Key.RightArrow);
            Check(left && Value("Steer", out _) == 1f, "A is left and the right arrow right");
            Send(new GamepadState(), Key.A, Key.D);
            Check(Value("Steer", out _) == 0f, "left and right together is straight on");
            Send(new GamepadState { leftStick = new Vector2(-0.5f, 0f) }, Key.A);
            float half = Value("Steer", out isKey);
            Check(half < -0.2f && half > -0.8f && !isKey, "half a stick stays half while the key is down too: " + half);
            InputDevice wheel = pad;
            Check(AxisReader.Read(controls.FindAction("Vehicle/Steer", true), wheel, false, out isKey) == -1f && isKey, "the device of the steering wheel is not read twice");
            Send(new GamepadState());
        }

        private static void Others()
        {
            Send(new GamepadState { rightTrigger = 0.6f, leftStick = new Vector2(0.4f, 0f) }, Key.Q);
            Check(Pressed("Vehicle/IndicatorLeft") && Value("Throttle", out _) > 0.5f, "a key for the indicator works while the controller drives");
            Send(new GamepadState { rightTrigger = 0.6f, leftStick = new Vector2(0.4f, 0f) }, Key.Q, Key.Space);
            Check(Pressed("Vehicle/Handbrake") && !Pressed("Vehicle/IndicatorLeft"), "and the handbrake, once per press");
            Send(new GamepadState { rightTrigger = 0.6f }.WithButton(GamepadButton.RightShoulder), Key.T);
            Check(Pressed("Vehicle/ShiftUp") && controls.FindAction("Vehicle/Clutch", true).IsPressed(), "the clutch on a key and the gear on the controller go together");
            Send(new GamepadState());
        }

        private static void OnFoot()
        {
            InputAction lockAction = controls.FindAction("Vehicle/Lock", true);
            InputAction punch = controls.FindAction("Player/Punch", true);
            Send(new GamepadState().WithButton(GamepadButton.RightShoulder));
            Check(Pressed("Player/Punch") && !VehicleLocalControls.Locks(lockAction, punch), "the right shoulder button hits on foot and locks no car");
            Check(VehicleLocalControls.Locks(lockAction, null) && !VehicleLocalControls.Locks(lockAction, controls.FindAction("Vehicle/ShiftUp", true)), "a passenger locks with it, and the driver shifts");
            Send(new GamepadState(), Key.K);
            Check(VehicleLocalControls.Locks(lockAction, punch), "the lock key of the keyboard still works on foot");
            Send(new GamepadState().WithButton(GamepadButton.RightStick));
            Check(Pressed("Phone/OpenPhone") && !controls.FindAction("Player/Block", true).IsPressed(), "pressing the right stick opens the phone and does not block");
            Send(new GamepadState().WithButton(GamepadButton.LeftShoulder));
            Check(controls.FindAction("Player/Block", true).IsPressed() && !Pressed("Phone/OpenPhone"), "the left shoulder button blocks");
            Send(new GamepadState { leftTrigger = 1f });
            Check(Pressed("Player/HomeKeys"), "the left trigger is for keys: doors, and the car next to you");
            Send(new GamepadState());
        }

        private static void OnlyDrives()
        {
            ControllerScope.Apply(controls, true);
            Send(new GamepadState { rightTrigger = 1f, leftTrigger = 0.5f });
            Check(!Pressed("Player/Inventory") && !Pressed("Player/HomeKeys") && Value("Throttle", out _) == 1f && Mathf.Abs(Value("Brake", out _) - 0.5f) < 0.01f, "the controller only drives: the triggers open nothing on foot");
            Send(new GamepadState(), Key.Tab);
            Check(Pressed("Player/Inventory"), "and the keyboard does everything");
            ControllerScope.Apply(controls, false);
            Send(new GamepadState());
            Send(new GamepadState { rightTrigger = 1f });
            Check(Pressed("Player/Inventory"), "switched off, the controller works on foot again");
            Send(new GamepadState());
        }
    }
}
