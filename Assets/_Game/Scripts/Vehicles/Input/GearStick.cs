using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// An H-shifter. It holds a button down as long as the stick is in a gear, and nothing in the middle, so the game can always see where the
    /// stick is: moving it shifts, taking it out of any gear (reverse too) is neutral. A shift that was refused, for example without the clutch,
    /// is asked again as soon as it can be done, so the stick and the car do not stay in different gears. Keys never count as a stick.
    /// </summary>
    public sealed class GearStick
    {
        private const int None = 0;
        private const int ReverseSlot = -1;
        /// <summary>The clutch must be this much further down before a refused gear is tried again, so it never flickers on the edge.</summary>
        private const float ClutchMargin = 0.03f;

        private readonly InputAction reverse;
        private readonly InputAction[] gears;
        /// <summary>Where the stick was the last time: -1 reverse, 0 in the middle, 1 and up the gears.</summary>
        private int slot;
        /// <summary>The stick was the last thing the driver shifted with. After a key or a paddle the car no longer has to follow it.</summary>
        private bool leads;
        private bool seen;
        private GearMode seenMode;

        public GearStick(InputAction reverse, InputAction[] gears)
        {
            this.reverse = reverse;
            this.gears = gears;
        }

        /// <summary>A new drive: wherever the stick is now is where it starts, only moving it shifts.</summary>
        public void Forget()
        {
            slot = None;
            leads = false;
            seen = false;
        }

        /// <summary>The driver shifted with something else (a key, a paddle).</summary>
        public void Overrule()
        {
            leads = false;
        }

        /// <summary>The shift that belongs to moving the stick, once per move. The automatic only knows its reverse.</summary>
        public GearShift Read(GearMode mode)
        {
            int now = Slot(mode);
            if (!seen || seenMode != mode)
            {
                seen = true;
                seenMode = mode;
                slot = now;
                leads = false;
                return GearShift.None;
            }
            if (now == slot)
            {
                return GearShift.None;
            }
            slot = now;
            leads = true;
            return Wanted();
        }

        /// <summary>
        /// What still has to happen for the car to be where the stick is. <paramref name="waiting"/>: why the gear of the stick is not possible yet.
        /// </summary>
        public GearShift Again(in VehicleState car, VehicleTuning tuning, GearMode mode, float clutch, out GearAnswer waiting)
        {
            waiting = GearAnswer.Fine;
            if (!leads)
            {
                return GearShift.None;
            }
            GearShift wanted = Wanted();
            VehicleState tried = car;
            waiting = GearRules.Apply(ref tried, tuning, wanted, mode, Mathf.Max(0f, clutch - ClutchMargin), car.ForwardSpeed * 3.6f);
            if (waiting == GearAnswer.Fine)
            {
                bool moves = tried.gear != car.gear || tried.selector != car.selector;
                // In the middle P is as good as N: the car stands in P until the driver chooses something.
                return moves && !(slot == None && car.gear == 0) ? wanted : GearShift.None;
            }
            // The stick left the old gear, so the car does too, even when the new gear is refused.
            return car.gear != 0 ? GearShift.Neutral : GearShift.None;
        }

        /// <summary>Reverse was pressed on something that stays pressed: <see cref="Read"/> takes care of it.</summary>
        public bool HoldsReverse(InputControl control)
        {
            if (control == null || control.device is Keyboard || control.device is Gamepad || control.device is Pointer)
            {
                return false;
            }
            // A loose button on the rim of the wheel only picks reverse. A shifter that is plugged into the wheel has the other gears there too.
            return control.device != VehicleWheelInput.Instance.Device || GearsOn(control.device) > 0 && !BesideTheShifter(control.device);
        }

        private GearShift Wanted()
        {
            return slot == ReverseSlot ? GearShift.Reverse : slot == None ? GearShift.Neutral : (GearShift)((int)GearShift.Gear1 + slot - 1);
        }

        /// <summary>Read from the devices themselves, so a stick that moved while a window was open is not missed.</summary>
        private int Slot(GearMode mode)
        {
            var controls = reverse.controls;
            for (int i = 0; i < controls.Count; i++)
            {
                if (controls[i].IsPressed() && HoldsReverse(controls[i]))
                {
                    return ReverseSlot;
                }
            }
            for (int g = 0; g < gears.Length && mode != GearMode.Automatic; g++)
            {
                controls = gears[g].controls;
                for (int i = 0; i < controls.Count; i++)
                {
                    if (!(controls[i].device is Keyboard) && controls[i].IsPressed() && !BesideTheShifter(controls[i].device))
                    {
                        return g + 1;
                    }
                }
            }
            return None;
        }

        /// <summary>
        /// The first button of a shifter is stored as "the first button of any joystick", so the same button on the wheel means first gear too.
        /// True for the wheel when another device has more of the gears: then that one is the shifter.
        /// </summary>
        private bool BesideTheShifter(InputDevice device)
        {
            if (device != VehicleWheelInput.Instance.Device)
            {
                return false;
            }
            int own = GearsOn(device);
            for (int g = 0; g < gears.Length; g++)
            {
                var controls = gears[g].controls;
                for (int i = 0; i < controls.Count; i++)
                {
                    InputDevice other = controls[i].device;
                    if (other != device && !(other is Keyboard) && !(other is Gamepad) && !(other is Pointer) && GearsOn(other) > own)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private int GearsOn(InputDevice device)
        {
            int count = 0;
            for (int g = 0; g < gears.Length; g++)
            {
                var controls = gears[g].controls;
                for (int i = 0; i < controls.Count; i++)
                {
                    if (controls[i].device == device)
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }
    }
}
