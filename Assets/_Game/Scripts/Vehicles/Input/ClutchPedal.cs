using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles
{
    /// <summary>
    /// An optional clutch pedal next to the steering wheel. It is set apart from the wheel's own setup, so that one stays as it is: choose
    /// "set", press the pedal to the floor once and let go. The axis that moved is remembered for that wheel.
    /// </summary>
    public static class ClutchPedal
    {
        private const string Key = "vehicles.clutch.";
        private const float MovedEnough = 0.35f;
        /// <summary>Taken off at both ends, so a pedal that does not quite come back is still released.</summary>
        private const float Zone = 0.04f;

        private static readonly List<AxisControl> Axes = new List<AxisControl>();
        private static readonly List<float> Rest = new List<float>();
        private static InputDevice boundTo;
        private static InputDevice learningOn;
        private static AxisControl axis;
        private static AxisControl candidate;
        private static float rest;
        private static float full;

        public static bool Learning => learningOn != null;

        /// <summary>The wheel in use has a clutch pedal that was set.</summary>
        public static bool IsSet
        {
            get
            {
                Bind();
                return axis != null;
            }
        }

        /// <summary>0 released .. 1 pressed; 0 without a pedal.</summary>
        public static float Read()
        {
            Bind();
            if (axis == null || !axis.device.added || !WheelDevices.HasReported(axis.device))
            {
                return 0f;
            }
            float raw = axis.ReadUnprocessedValue();
            if ((raw - rest) * (full - rest) > 0f && Mathf.Abs(raw - rest) > Mathf.Abs(full - rest))
            {
                // Pressed further than during the setup: that is the floor from now on, or the last part of the way would do nothing.
                full = raw;
            }
            return WheelMath.Pedal(raw, rest, full, Zone, 1f);
        }

        public static void StartLearning()
        {
            learningOn = VehicleWheelInput.Instance.Device;
            candidate = null;
            WheelDevices.Axes(learningOn, Axes);
            Rest.Clear();
        }

        public static void StopLearning()
        {
            learningOn = null;
        }

        public static void Forget()
        {
            InputDevice wheel = VehicleWheelInput.Instance.Device;
            if (wheel != null)
            {
                PlayerPrefs.DeleteKey(Key + WheelDevices.KeyOf(wheel));
            }
            boundTo = null;
            axis = null;
        }

        /// <summary>While learning, every frame. True when the pedal was found and saved.</summary>
        public static bool Learn()
        {
            if (learningOn == null)
            {
                return false;
            }
            if (!learningOn.added || learningOn != VehicleWheelInput.Instance.Device)
            {
                learningOn = null;
                return false;
            }
            if (!WheelDevices.HasReported(learningOn))
            {
                // Before its first report every axis says 0, which is halfway: a pedal at rest would look as if it had been pressed.
                return false;
            }
            if (Rest.Count != Axes.Count)
            {
                Rest.Clear();
                for (int i = 0; i < Axes.Count; i++)
                {
                    Rest.Add(Axes[i].ReadUnprocessedValue());
                }
                return false;
            }
            WheelCalibration used = VehicleWheelInput.Instance.Calibration;
            for (int i = 0; i < Axes.Count && candidate == null; i++)
            {
                string path = WheelDevices.PathOf(Axes[i]);
                bool taken = path == used.steerPath || path == used.throttle.path || path == used.brake.path;
                if (!taken && Mathf.Abs(Axes[i].ReadUnprocessedValue() - Rest[i]) > MovedEnough)
                {
                    candidate = Axes[i];
                    rest = Rest[i];
                    full = candidate.ReadUnprocessedValue();
                }
            }
            if (candidate == null)
            {
                return false;
            }
            float now = candidate.ReadUnprocessedValue();
            if (Mathf.Abs(now - rest) > Mathf.Abs(full - rest))
            {
                full = now;
            }
            if (Mathf.Abs(now - rest) > Mathf.Abs(full - rest) * 0.2f)
            {
                return false;
            }
            CultureInfo culture = CultureInfo.InvariantCulture;
            PlayerPrefs.SetString(Key + WheelDevices.KeyOf(learningOn), WheelDevices.PathOf(candidate) + "|" + rest.ToString("R", culture) + "|" + full.ToString("R", culture));
            PlayerPrefs.Save();
            learningOn = null;
            boundTo = null;
            return true;
        }

        private static void Bind()
        {
            InputDevice wheel = VehicleWheelInput.Instance.Device;
            if (wheel == boundTo)
            {
                return;
            }
            boundTo = wheel;
            axis = null;
            string[] saved = wheel != null ? PlayerPrefs.GetString(Key + WheelDevices.KeyOf(wheel), string.Empty).Split('|') : null;
            if (saved != null && saved.Length == 3 && TryNumber(saved[1], out rest) && TryNumber(saved[2], out full))
            {
                axis = wheel.TryGetChildControl<AxisControl>(saved[0]);
            }
        }

        private static bool TryNumber(string text, out float value)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
