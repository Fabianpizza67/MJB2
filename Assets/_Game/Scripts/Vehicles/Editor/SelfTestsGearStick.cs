using CityGame.Core.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// The H-shifter without hardware: a pretend USB shifter goes through the real actions, the real prediction and the real server rules.
    /// Wherever the stick goes, with the clutch up or down, the car must end up in the same gear. Keys, the controller and a loose button on
    /// the wheel only pick reverse. Runs as a part of the wheel tests, which set the real devices aside first.
    /// </summary>
    public static class SelfTestsGearStick
    {
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";
        private const string EditModeInput = "RUN_PLAYER_UPDATES_IN_EDIT_MODE";
        /// <summary>A fast computer: several frames fit into one command to the server.</summary>
        private const float FrameSeconds = 0.006f;
        /// <summary>The button of the shifter for reverse; 1 to 7 are the gears.</summary>
        private const int R = 8;

        private static InputActionAsset controls;
        private static GearInput input;
        private static VehiclePredictor car;
        private static VehicleAuthority server;
        private static VehicleTuning tuning;
        private static GearMode mode;

        public static void Run()
        {
            InputSystem.settings.SetInternalFeatureFlag(EditModeInput, true);
            controls = Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath));
            try
            {
                controls.RemoveAllBindingOverrides();
                using (TestShifterDevice shifter = new TestShifterDevice("Test Shifter", 0x1234, 0x0008))
                {
                    BindGears(shifter);
                    Bind("GearReverse", "Wheel", shifter.Path(R));
                    Simple(shifter);
                    Clutch(shifter);
                    Rolling(shifter);
                    Unseen(shifter);
                    KeysAndController(shifter);
                    WheelBeside(shifter);
                }
                Rim();
            }
            finally
            {
                input?.Enable(false);
                input = null;
                Object.DestroyImmediate(controls);
                InputSystem.settings.SetInternalFeatureFlag(EditModeInput, false);
            }
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "shifter: " + what);
        }

        private static void Bind(string action, string group, string path)
        {
            controls.FindActionMap("Vehicle", true).FindAction(action, true).ApplyBindingOverride(path, group);
        }

        private static void BindGears(TestShifterDevice shifter)
        {
            for (int i = 1; i <= GearInput.ShifterGears; i++)
            {
                Bind("Gear" + i, "Wheel", shifter.Path(i));
            }
        }

        /// <summary>A driver gets in: a car in N unless told otherwise, the engine running.</summary>
        private static void GetIn(GearMode how, Vector2 velocity = default, GearSelector selector = GearSelector.Neutral, sbyte gear = 0)
        {
            mode = how;
            VehicleConfig config = VehicleConfigStore.Current;
            tuning = VehicleConfigStore.Tuning(config.ModelIndex("lindro_sedan"), 3);
            VehicleState start = new VehicleState(Vector3.zero, 0f) { selector = selector, gear = gear, velocity = velocity, byHand = how != GearMode.Automatic, rpm = tuning.idleRpm };
            car = new VehiclePredictor(new VehicleSimulator(tuning, new FlatVehicleWorld()), start, 0);
            server = new VehicleAuthority(new VehicleSimulator(tuning, new FlatVehicleWorld()), start);
            input?.Enable(false);
            input = new GearInput(controls);
            input.Enable(true);
            Drive(3, 0f);
        }

        /// <summary>Some frames as the driver's computer runs them; the server gets every command.</summary>
        private static void Drive(int frames, float clutch, float brake = 0f)
        {
            for (int i = 0; i < frames; i++)
            {
                InputSystem.Update();
                DrivingInput now = new DrivingInput { mode = mode, clutch = clutch, brake = brake, shift = input.Read(mode, false) };
                if (now.shift == GearShift.None)
                {
                    now.shift = input.Again(car.Current, tuning, mode, clutch, out _);
                }
                uint before = car.Newest;
                car.Advance(FrameSeconds, now);
                for (uint c = before + 1; c <= car.Newest; c++)
                {
                    server.Elapse(0.02f, true);
                    server.Handle(car.Get(c));
                }
            }
        }

        private static void Put(TestShifterDevice shifter, int button, float clutch = 0f)
        {
            shifter.Hold(button);
            Drive(6, clutch);
        }

        /// <summary>The gear on the driver's computer and on the server.</summary>
        private static bool In(int gear)
        {
            GearSelector lever = gear < 0 ? GearSelector.Reverse : gear > 0 ? GearSelector.Drive : GearSelector.Neutral;
            return car.Current.gear == gear && car.Current.selector == lever && server.State.gear == gear && server.State.selector == lever && server.Refused == 0;
        }

        private static void Simple(TestShifterDevice shifter)
        {
            GetIn(GearMode.Sequential);
            Put(shifter, 1);
            bool first = In(1);
            Put(shifter, 0);
            Check(first && In(0), "first gear, and taken out it is neutral");
            Put(shifter, R);
            bool reverse = In(-1);
            Drive(60, 0f);
            Check(reverse && In(-1), "reverse stays in as long as the stick is there");
            Put(shifter, 0);
            Check(In(0), "taken out of reverse it is neutral");
            Put(shifter, R);
            Put(shifter, 1);
            Check(In(1), "straight from reverse to first");
            Put(shifter, 0);
            GetIn(GearMode.Automatic);
            Put(shifter, R);
            reverse = In(-1);
            Put(shifter, 0);
            Check(reverse && In(0), "with the automatic too: reverse, and taken out neutral");
        }

        private static void Clutch(TestShifterDevice shifter)
        {
            GetIn(GearMode.Manual);
            Put(shifter, R, 1f);
            bool inGear = In(-1);
            Put(shifter, 0, 1f);
            Check(inGear && In(0), "manual: into and out of reverse with the clutch down");
            Put(shifter, R, 1f);
            Put(shifter, 0, 0f);
            Check(In(0), "manual: out of reverse with the clutch up is neutral");
            Put(shifter, R, 0f);
            bool refused = In(0);
            Drive(6, 1f);
            Check(refused && In(-1), "manual: reverse without the clutch is refused, and goes in once the clutch is pressed");
            Put(shifter, 1, 0f);
            refused = In(0);
            Drive(6, 1f);
            Check(refused && In(1), "manual: from reverse to first in one go without the clutch does not stay in reverse, and first goes in with the clutch");
            Put(shifter, R, 0f);
            Put(shifter, 0, 0f);
            Drive(6, 1f);
            Check(In(0), "manual: a refused reverse is forgotten when the stick is taken out");
            // Too fast for the eye: out of reverse and into second between two frames of the same command.
            Put(shifter, R, 1f);
            shifter.Hold(0);
            Drive(1, 0f);
            shifter.Hold(2);
            Drive(6, 0f);
            Check(In(0), "manual: a quick move without the clutch leaves reverse");
            Put(shifter, 0);
        }

        private static void Rolling(TestShifterDevice shifter)
        {
            GetIn(GearMode.Manual, new Vector2(0f, 8f));
            Put(shifter, R, 1f);
            bool refused = In(0) && car.Current.ForwardSpeed > 4f;
            Drive(600, 1f, 1f);
            Check(refused && In(-1), "reverse is refused while rolling forward, and goes in once the car is slow and the clutch is down");
            Put(shifter, 0);
        }

        private static void Unseen(TestShifterDevice shifter)
        {
            GetIn(GearMode.Sequential);
            Put(shifter, R);
            // A window is open: the car does not look at the stick.
            shifter.Hold(1);
            InputSystem.Update();
            InputSystem.Update();
            Drive(6, 0f);
            Check(In(1), "a stick that moved while a window was open is noticed afterwards");
            Put(shifter, R);
            GetIn(GearMode.Sequential, default, GearSelector.Reverse, -1);
            bool still = In(-1);
            Put(shifter, 0);
            Check(still && In(0), "getting in with the stick still in reverse: taken out it is neutral");
            Put(shifter, R);
            GetIn(GearMode.Sequential);
            Check(In(0), "getting in never shifts by itself");
            Put(shifter, 0);
        }

        private static void KeysAndController(TestShifterDevice shifter)
        {
            Keyboard keys = InputSystem.AddDevice<Keyboard>("Shifter test keyboard");
            Gamepad pad = InputSystem.AddDevice<Gamepad>("Shifter test controller");
            try
            {
                Bind("GearReverse", "Gamepad", pad.dpad.down.path);
                foreach (GearMode how in new[] { GearMode.Automatic, GearMode.Sequential, GearMode.Manual })
                {
                    float clutch = how == GearMode.Manual ? 1f : 0f;
                    GetIn(how);
                    Press(keys, Key.R, clutch);
                    Check(In(-1), how + ": the reverse key picks reverse and letting go changes nothing");
                    Press(keys, Key.N, clutch);
                    InputSystem.QueueStateEvent(pad, new GamepadState(GamepadButton.DpadDown));
                    Drive(6, clutch);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    Drive(6, clutch);
                    Check(In(-1), how + ": the controller button for reverse does the same");
                }
                GetIn(GearMode.Manual);
                Press(keys, Key.R, 0f);
                Drive(6, 1f);
                Check(In(0), "manual: a refused reverse key is not repeated later");
                GetIn(GearMode.Sequential);
                Put(shifter, R);
                Press(keys, Key.N, 0f);
                Drive(20, 0f);
                Check(In(0), "a key overrules the stick, the car does not jump back");
                Put(shifter, 0);
                Put(shifter, R);
                Check(In(-1), "moving the stick again takes over from the key");
                Put(shifter, 0);
            }
            finally
            {
                InputSystem.RemoveDevice(keys);
                InputSystem.RemoveDevice(pad);
            }
        }

        private static void Press(Keyboard keys, Key key, float clutch)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            Drive(6, clutch);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            Drive(6, clutch);
        }

        /// <summary>
        /// A wheel and a shifter that each have their own cable. The game stores the first button as "of any joystick", so the first button of
        /// the wheel would be first gear as well.
        /// </summary>
        private static void WheelBeside(TestShifterDevice shifter)
        {
            using (TestShifterDevice wheel = new TestShifterDevice("Test Wheel", 0x044F, 0xB696))
            {
                Bind("Gear1", "Wheel", "<Joystick>/trigger");
                wheel.Hold(0);
                GetIn(GearMode.Sequential);
                Put(shifter, 1);
                bool first = VehicleWheelInput.Instance.Device == wheel.Device && In(1);
                Put(shifter, 3);
                bool third = In(3);
                Put(wheel, 1);
                bool held = In(3);
                Put(wheel, 0);
                Check(first && third && held && In(3), "the first button of the wheel does not take the car out of the gear of the shifter");
                Put(shifter, R);
                Put(wheel, 1);
                bool reverse = In(-1);
                Put(shifter, 0);
                Check(reverse && In(0), "with that button held, taken out of reverse it is neutral and not first");
                Put(wheel, 0);
                Bind("Gear1", "Wheel", shifter.Path(1));
            }
        }

        /// <summary>Buttons on the wheel itself: loose ones pick, but a shifter that is plugged into the wheel is a stick.</summary>
        private static void Rim()
        {
            controls.RemoveAllBindingOverrides();
            using (TestShifterDevice wheel = new TestShifterDevice("Test Wheel", 0x044F, 0xB677))
            {
                Bind("GearReverse", "Wheel", wheel.Path(R));
                wheel.Hold(0);
                InputSystem.Update();
                GetIn(GearMode.Automatic);
                Put(wheel, R);
                Put(wheel, 0);
                Check(VehicleWheelInput.Instance.Device == wheel.Device && In(-1), "a loose reverse button on the wheel only picks reverse");
                BindGears(wheel);
                GetIn(GearMode.Sequential);
                Put(wheel, R);
                bool reverse = In(-1);
                Put(wheel, 0);
                Check(reverse && In(0), "a shifter plugged into the wheel: taken out of reverse it is neutral");
            }
        }
    }
}
