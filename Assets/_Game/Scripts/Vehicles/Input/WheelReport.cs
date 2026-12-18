using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.HID;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The short text about every wheel and joystick: name, USB ids, raw axes, pressed buttons, the HID axes the device describes and what
    /// the calibration makes of it. Meant to be copied into a message when something does not feel right.
    /// </summary>
    public static class WheelReport
    {
        private const int MostAxes = 12;

        private static readonly List<InputDevice> Devices = new List<InputDevice>();
        private static readonly List<AxisControl> Axes = new List<AxisControl>();
        private static readonly StringBuilder Text = new StringBuilder(1024);

        public static string Build()
        {
            Text.Length = 0;
            VehicleWheelInput wheel = VehicleWheelInput.Instance;
            WheelDevices.Candidates(Devices);
            if (Devices.Count == 0)
            {
                Text.Append("No wheel or joystick is connected.\n");
            }
            for (int i = 0; i < Devices.Count; i++)
            {
                Device(Devices[i], Devices[i] == wheel.Device);
            }
            if (wheel.Device != null)
            {
                Calibrated(wheel);
            }
            return Text.ToString();
        }

        private static void Device(InputDevice d, bool inUse)
        {
            Text.Append(WheelDevices.NameOf(d)).Append(inUse ? "  [the wheel in use]\n" : "  [ignored]\n");
            if (WheelProfiles.ReadIds(d, out int vendor, out int product))
            {
                WheelProfile profile = WheelProfiles.Find(vendor, product);
                Text.Append("  USB ").Append(vendor.ToString("X4")).Append(':').Append(product.ToString("X4")).Append("  profile: ")
                    .Append(profile != null ? profile.name : "none");
            }
            else
            {
                Text.Append("  no USB ids (").Append(d.description.interfaceName).Append(')');
            }
            Text.Append(WheelDevices.HasReported(d) ? "\n" : "  NOTHING RECEIVED YET\n");
            WheelDevices.Axes(d, Axes);
            for (int i = 0; i < Axes.Count && i < MostAxes; i++)
            {
                Text.Append("  ").Append(WheelDevices.PathOf(Axes[i])).Append(' ').Append(Number(Axes[i].ReadUnprocessedValue(), "0.000")).Append(i % 4 == 3 ? "\n" : "  ");
            }
            Text.Append("\n  buttons:");
            for (int i = 0; i < d.allControls.Count; i++)
            {
                if (d.allControls[i] is ButtonControl button && !button.synthetic && button.isPressed)
                {
                    Text.Append(' ').Append(button.name);
                }
            }
            Text.Append('\n');
            Descriptor(d);
        }

        /// <summary>Axes as the device describes them, also those Unity leaves out (other usage pages).</summary>
        private static void Descriptor(InputDevice d)
        {
            HID.HIDElementDescriptor[] elements = d.description.interfaceName == "HID" ? WheelProfiles.Elements(d) : null;
            if (elements == null)
            {
                return;
            }
            Text.Append("  hid:");
            int shown = 0;
            for (int i = 0; i < elements.Length && shown < MostAxes; i++)
            {
                HID.HIDElementDescriptor e = elements[i];
                if (e.reportType != HID.HIDReportType.Input || e.usagePage == HID.UsagePage.Button || (int)e.usagePage >= 0xFF00)
                {
                    continue;
                }
                shown++;
                Text.Append(' ').Append(((int)e.usagePage).ToString("X")).Append('/').Append(e.usage.ToString("X")).Append('=').Append(e.logicalMin).Append("..")
                    .Append(e.logicalMax);
                if (e.physicalMin != e.logicalMin || e.physicalMax != e.logicalMax)
                {
                    Text.Append('(').Append(e.physicalMin).Append("..").Append(e.physicalMax).Append(')');
                }
            }
            Text.Append('\n');
        }

        private static void Calibrated(VehicleWheelInput wheel)
        {
            WheelCalibration c = wheel.Calibration;
            WheelSettings s = c.settings;
            Text.Append(c.measured ? "Calibration (measured)\n" : "Calibration (typical values, setup not done)\n");
            Text.Append("  steer ").Append(c.steerPath).Append(' ').Append(Number(c.steerLeft, "0.000")).Append(" / ").Append(Number(c.steerCentre, "0.000"))
                .Append(" / ").Append(Number(c.steerRight, "0.000")).Append('\n');
            Pedal("throttle", c.throttle);
            Pedal("brake", c.brake);
            Text.Append("  range ").Append(Number(s.range, "0")).Append("  car ").Append(Number(s.EffectiveCarRange, "0")).Append("  deadzone ")
                .Append(Number(s.deadzone * 100f, "0.0")).Append("%  curve ").Append(Number(s.steerCurve, "0.00")).Append("  sens ").Append(Number(s.sensitivity, "0.00"))
                .Append("  smooth ").Append(Number(s.smoothing * 1000f, "0")).Append("ms  speed lock ").Append(Number(s.speedLock, "0.00")).Append("  brake curve ")
                .Append(Number(s.brakeCurve, "0.00")).Append('\n');
            if (wheel.TryRead(0f, out WheelReading now))
            {
                Text.Append("Now: wheel ").Append(Number(now.angle, "0.0")).Append(" deg = steer ").Append(Number(now.steer * 100f, "0.0")).Append("%  throttle ")
                    .Append(Number(now.throttle * 100f, "0")).Append("%  brake ").Append(Number(now.brake * 100f, "0")).Append("%\n");
            }
            Text.Append("Forces: ").Append(VehicleForceFeedback.Describe()).Append('\n');
        }

        private static void Pedal(string label, WheelPedal p)
        {
            Text.Append("  ").Append(label).Append(' ');
            if (!p.Used)
            {
                Text.Append("not set\n");
                return;
            }
            Text.Append(p.path).Append(' ').Append(Number(p.rest, "0.000")).Append(" -> ").Append(Number(p.full, "0.000"));
            Text.Append(string.IsNullOrEmpty(p.device) ? "\n" : "  on " + p.device + "\n");
        }

        private static string Number(float value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }
    }
}
