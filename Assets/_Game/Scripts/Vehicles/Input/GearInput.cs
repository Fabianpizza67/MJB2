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
        /// <summary>A key lets the clutch up slowly, like a foot would, so driving off with the keyboard is possible.</summary>
        private const float ClutchKeyUp = 1.7f;

        private static readonly string[] LeverNames = { "GearPark", "GearReverse", "GearNeutral", "GearDrive", "ShiftUp", "ShiftDown" };
        private static readonly GearShift[] LeverShifts = { GearShift.Park, GearShift.Reverse, GearShift.Neutral, GearShift.Drive, GearShift.Up, GearShift.Down };

        private readonly InputActionMap map;
        private readonly InputAction[] lever = new InputAction[6];
        private readonly InputAction[] gears = new InputAction[ShifterGears];
        private readonly InputAction clutch;
        private InputDevice paddlesOf;
        private int paddlesFor = -1;
        private ButtonControl paddleUp;
        private ButtonControl paddleDown;
        private int shifterGear;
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
        }

        public void Enable(bool on)
        {
            shifterGear = 0;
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
            for (int i = 0; i < lever.Length; i++)
            {
                if (lever[i].WasPressedThisFrame() && !(padInUse && lever[i].activeControl != null && lever[i].activeControl.device is Gamepad))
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
            return mode == GearMode.Automatic ? GearShift.None : Shifter();
        }

        /// <summary>An H-shifter holds a button down while it is in a gear, and letting go is neutral. A key on the keyboard only picks the gear.</summary>
        private GearShift Shifter()
        {
            for (int i = 0; i < gears.Length; i++)
            {
                if (gears[i].WasPressedThisFrame())
                {
                    InputControl by = gears[i].activeControl;
                    shifterGear = by != null && !(by.device is Keyboard) ? i + 1 : 0;
                    return (GearShift)((int)GearShift.Gear1 + i);
                }
            }
            if (shifterGear > 0 && !gears[shifterGear - 1].IsPressed())
            {
                shifterGear = 0;
                return GearShift.Neutral;
            }
            return GearShift.None;
        }

        /// <summary>0 released .. 1 pressed.</summary>
        public float Clutch(float deltaTime)
        {
            float target = clutch.IsPressed() ? 1f : 0f;
            clutchKey = Mathf.MoveTowards(clutchKey, target, (target > clutchKey ? ClutchKeyDown : ClutchKeyUp) * deltaTime);
            return Mathf.Max(clutchKey, ClutchPedal.Read());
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
