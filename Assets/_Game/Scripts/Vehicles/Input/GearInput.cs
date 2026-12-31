using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Reads the gear lever and the clutch: keys, controller, wheel buttons, the paddles of a known wheel and an H-shifter. Every action can be
    /// bound to something else; the paddles of a known wheel work until its button is used for another action.
    /// </summary>
    public sealed class GearInput
    {
        public const int ShifterGears = 7;
        private const float ClutchKeyDown = 9f;
        /// <summary>A key lets the clutch up like a foot would: quickly to where it bites and slowly through there, or the engine would always die.</summary>
        private const float ClutchKeyUp = 4f;
        private const float ClutchKeyBite = 0.55f;
        private const float BitesFrom = 0.85f;
        private const float BitesTo = 0.15f;

        private static readonly string[] LeverNames = { "GearPark", "GearReverse", "GearNeutral", "GearDrive", "ShiftUp", "ShiftDown" };
        private const int ReverseLever = 1;
        private static readonly GearShift[] LeverShifts = { GearShift.Park, GearShift.Reverse, GearShift.Neutral, GearShift.Drive, GearShift.Up, GearShift.Down };

        private readonly InputActionMap map;
        private readonly InputAction[] lever = new InputAction[6];
        private readonly InputAction[] gears = new InputAction[ShifterGears];
        private readonly InputAction clutch;
        private InputDevice paddlesOf;
        private int paddlesFor = -1;
        private ButtonControl paddleUp;
        private ButtonControl paddleDown;
        private readonly GearStick stick;
        private float clutchKey;

        public GearInput(InputActionAsset controls)
        {
            map = controls.FindActionMap("Vehicle", true);
            for (int i = 0; i < lever.Length; i++)
            {
                lever[i] = map.FindAction(LeverNames[i], true);
            }
            for (int i = 0; i < gears.Length; i++)
            {
                gears[i] = map.FindAction("Gear" + (i + 1), true);
            }
            clutch = map.FindAction("Clutch", true);
            stick = new GearStick(lever[ReverseLever], gears);
        }

        public void Enable(bool on)
        {
            stick.Forget();
            clutchKey = 0f;
            for (int i = 0; i < lever.Length; i++)
            {
                Switch(lever[i], on);
            }
            for (int i = 0; i < gears.Length; i++)
            {
                Switch(gears[i], on);
            }
            Switch(clutch, on);
        }

        private static void Switch(InputAction action, bool on)
        {
            if (on)
            {
                action.Enable();
            }
            else
            {
                action.Disable();
            }
        }

        /// <summary>What the driver asks this frame. <paramref name="padInUse"/>: the phone has the controller, so its buttons do not shift.</summary>
        public GearShift Read(GearMode mode, bool padInUse)
        {
            GearShift picked = Picked(mode, padInUse);
            if (picked != GearShift.None)
            {
                stick.Overrule();
                return picked;
            }
            return stick.Read(mode);
        }

        /// <summary>For the frames in which <see cref="Read"/> asks nothing: brings the car to where the H-shifter is, once that can be done.</summary>
        public GearShift Again(in VehicleState car, VehicleTuning tuning, GearMode mode, float clutchNow, out GearAnswer waiting)
        {
            return stick.Again(car, tuning, mode, clutchNow, out waiting);
        }

        /// <summary>Keys, buttons and paddles: a press picks, letting go does nothing.</summary>
        private GearShift Picked(GearMode mode, bool padInUse)
        {
            for (int i = 0; i < lever.Length; i++)
            {
                if (!lever[i].WasPressedThisFrame())
                {
                    continue;
                }
                InputControl by = lever[i].activeControl;
                if (!(padInUse && by != null && by.device is Gamepad) && !(i == ReverseLever && stick.HoldsReverse(by)))
                {
                    return LeverShifts[i];
                }
            }
            FindPaddles();
            if (paddleUp != null && paddleUp.wasPressedThisFrame)
            {
                return GearShift.Up;
            }
            if (paddleDown != null && paddleDown.wasPressedThisFrame)
            {
                return GearShift.Down;
            }
            for (int i = 0; i < gears.Length && mode != GearMode.Automatic; i++)
            {
                if (gears[i].WasPressedThisFrame() && (gears[i].activeControl == null || gears[i].activeControl.device is Keyboard))
                {
                    return (GearShift)((int)GearShift.Gear1 + i);
                }
            }
            return GearShift.None;
        }

        /// <summary>0 released .. 1 pressed. <paramref name="drivingOff"/>: the wheels still turn slower than the engine idles.</summary>
        public float Clutch(float deltaTime, bool drivingOff)
        {
            clutchKey = KeyPedal(clutchKey, clutch.IsPressed(), drivingOff, deltaTime);
            return Mathf.Max(clutchKey, ClutchPedal.Read());
        }

        /// <summary>Where the pedal of a key is after this frame.</summary>
        public static float KeyPedal(float now, bool pressed, bool drivingOff, float deltaTime)
        {
            if (pressed)
            {
                return Mathf.MoveTowards(now, 1f, ClutchKeyDown * deltaTime);
            }
            if (!drivingOff || now <= BitesTo)
            {
                return Mathf.MoveTowards(now, 0f, ClutchKeyUp * deltaTime);
            }
            return now > BitesFrom ? Mathf.MoveTowards(now, BitesFrom - 0.001f, ClutchKeyUp * deltaTime) : Mathf.MoveTowards(now, 0f, ClutchKeyBite * deltaTime);
        }

        /// <summary>Looked up again when another wheel comes into use or a key was changed.</summary>
        private void FindPaddles()
        {
            InputDevice wheel = VehicleWheelInput.Instance.Device;
            if (wheel == paddlesOf && paddlesFor == InputLabels.Version)
            {
                return;
            }
            paddlesOf = wheel;
            paddlesFor = InputLabels.Version;
            paddleUp = null;
            paddleDown = null;
            if (wheel != null && WheelProfiles.ReadIds(wheel, out int vendor, out _) && WheelPaddles.For(vendor, out int up, out int down))
            {
                paddleUp = Free(WheelPaddles.Button(wheel, up), lever[4]);
                paddleDown = Free(WheelPaddles.Button(wheel, down), lever[5]);
            }
        }

        /// <summary>Null when the player uses this button for something, or chose another wheel button for the same thing.</summary>
        private ButtonControl Free(ButtonControl button, InputAction own)
        {
            if (button == null)
            {
                return null;
            }
            foreach (InputBinding b in map.bindings)
            {
                if (b.groups == null || !b.groups.Contains("Wheel") || string.IsNullOrEmpty(b.effectivePath))
                {
                    continue;
                }
                if (b.action == own.name || InputControlPath.Matches(b.effectivePath, button))
                {
                    return null;
                }
            }
            return button;
        }
    }

    /// <summary>Which buttons the shift paddles of a make are. Typical numbers, UNVERIFIED on real hardware; they can be set in Controls.</summary>
    public static class WheelPaddles
    {
        /// <summary>The numbers (from 1) of the right and the left paddle. False when nothing is known about the make.</summary>
        public static bool For(int vendor, out int up, out int down)
        {
            up = vendor == WheelProfiles.Logitech ? 5 : 2;
            down = vendor == WheelProfiles.Logitech ? 6 : 1;
            return vendor == WheelProfiles.Logitech || vendor == WheelProfiles.Thrustmaster;
        }

        /// <summary>Unity calls the first button of a joystick "trigger".</summary>
        public static ButtonControl Button(InputDevice wheel, int number)
        {
            return wheel.TryGetChildControl<ButtonControl>("button" + number) ?? (number == 1 ? wheel.TryGetChildControl<ButtonControl>("trigger") : null);
        }
    }
}
