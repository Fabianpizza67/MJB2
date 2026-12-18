using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles
{
    /// <summary>Finds devices that can be a wheel or pedals, their axes and a name that stays the same when they are plugged in again.</summary>
    public static class WheelDevices
    {
        /// <summary>Joysticks, HID devices with axes and Xbox wheels. Ordinary gamepads have their own bindings and are left out.</summary>
        public static void Candidates(List<InputDevice> into)
        {
            into.Clear();
            for (int i = 0; i < InputSystem.devices.Count; i++)
            {
                InputDevice d = InputSystem.devices[i];
                if (d is Keyboard || d is Pointer)
                {
                    continue;
                }
                if (d is Gamepad ? WheelProfiles.IsXInputWheel(d) : d is Joystick || d.description.interfaceName == "HID" && HasAxes(d))
                {
                    into.Add(d);
                }
            }
        }

        private static bool HasAxes(InputDevice d)
        {
            for (int i = 0; i < d.allControls.Count; i++)
            {
                if (IsAxis(d.allControls[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsAxis(InputControl control)
        {
            return control is AxisControl && !control.synthetic && (!(control is ButtonControl) || control.device is Gamepad && control.name.EndsWith("Trigger"));
        }

        /// <summary>The device's axes (sticks are split into their x and y axes).</summary>
        public static void Axes(InputDevice d, List<AxisControl> into)
        {
            into.Clear();
            bool emptyStick = d != null && HasEmptyStick(d);
            for (int i = 0; d != null && i < d.allControls.Count; i++)
            {
                if (IsAxis(d.allControls[i]) && !(emptyStick && d.allControls[i].parent is StickControl))
                {
                    into.Add((AxisControl)d.allControls[i]);
                }
            }
        }

        /// <summary>Name under which the calibration is kept: USB ids plus product name.</summary>
        public static string KeyOf(InputDevice d)
        {
            string name = NameOf(d);
            return WheelProfiles.ReadIds(d, out int vendor, out int product) ? vendor.ToString("X4") + ":" + product.ToString("X4") + " " + name : name;
        }

        public static string NameOf(InputDevice d)
        {
            return string.IsNullOrEmpty(d.description.product) ? d.layout : d.description.product;
        }

        /// <summary>Path of an axis below its device, as the calibration keeps it.</summary>
        public static string PathOf(AxisControl axis)
        {
            return axis.path.Substring(axis.device.path.Length + 1);
        }

        /// <summary>
        /// An axis by its HID name. Unity puts x and y inside "stick" when the device has both. With only one of them the axis stands alone,
        /// and the stick every joystick layout has is then an empty one that must not be read.
        /// </summary>
        public static AxisControl FindAxis(InputDevice d, string hidName)
        {
            AxisControl alone = d.TryGetChildControl<AxisControl>(hidName);
            return alone != null || hidName != "x" && hidName != "y" || HasEmptyStick(d) ? alone : d.TryGetChildControl<AxisControl>("stick/" + hidName);
        }

        private static bool HasEmptyStick(InputDevice d)
        {
            return d is Joystick && (d.TryGetChildControl<AxisControl>("x") != null || d.TryGetChildControl<AxisControl>("y") != null);
        }

        /// <summary>
        /// False until the device sent something. Before that Unity shows the middle of every axis, which would be a half pressed pedal.
        /// </summary>
        public static bool HasReported(InputDevice d)
        {
            return d.lastUpdateTime > 0d;
        }

        /// <summary>A starting calibration from the known profile (or a plain guess), used until the player did the setup. Null when nothing fits.</summary>
        public static WheelCalibration Guess(InputDevice d)
        {
            WheelCalibration c = new WheelCalibration();
            WheelProfile profile = WheelProfiles.Find(d);
            float reported = WheelProfiles.ReportedRange(d);
            c.settings.range = reported > 0f ? reported : profile != null ? profile.range : WheelProfile.OtherRange;
            if (WheelProfiles.IsXInputWheel(d))
            {
                c.steerPath = "leftStick/x";
                c.throttle = new WheelPedal { path = "rightTrigger", rest = 0f, full = 1f };
                c.brake = new WheelPedal { path = "leftTrigger", rest = 0f, full = 1f };
                return c;
            }
            for (int i = 0; profile != null && i < profile.layouts.Length; i++)
            {
                WheelAxes axes = profile.layouts[i];
                AxisControl steer = FindAxis(d, axes.steer);
                AxisControl throttle = FindAxis(d, axes.throttle);
                AxisControl brake = FindAxis(d, axes.brake);
                if (steer != null && throttle != null && brake != null)
                {
                    c.steerPath = PathOf(steer);
                    c.throttle = GuessPedal(throttle, axes.throttle, axes.pedalsRestHigh);
                    c.brake = GuessPedal(brake, axes.brake, axes.pedalsRestHigh);
                    return c;
                }
            }
            AxisControl x = FindAxis(d, "x");
            if (x == null)
            {
                return null;
            }
            // An unknown wheel steers with X; its pedals wait for the setup, because a wrong guess could hold the throttle open.
            c.steerPath = PathOf(x);
            return c;
        }

        private static WheelPedal GuessPedal(AxisControl axis, string hidName, bool restsHigh)
        {
            // Unity turns the Y axes around ("invert" in its HID fallback), so high in the report is low here.
            bool turned = hidName == "y" || hidName == "ry";
            float rest = restsHigh != turned ? 1f : -1f;
            // What the pedal really does beats the list: at one end now means released there (nobody is pressing it yet).
            float now = axis.ReadUnprocessedValue();
            if (HasReported(axis.device) && UnityEngine.Mathf.Abs(now) > 0.9f)
            {
                rest = UnityEngine.Mathf.Sign(now);
            }
            return new WheelPedal { path = PathOf(axis), rest = rest, full = -rest };
        }
    }
}
