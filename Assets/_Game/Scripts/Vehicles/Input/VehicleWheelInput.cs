using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Steering wheels and pedal sets. Most wheels show up in the Input System as a generic HID joystick whose axes differ per make, so
    /// instead of fixed bindings the player calibrates once (centre, full left, full right, throttle, brake) and the result is kept per
    /// device name. Known wheel makers are recognised by USB vendor id so the window can suggest calibrating. The wheel only adds to
    /// keyboard and controller input (the stronger input wins), so nothing breaks when it is unplugged.
    /// </summary>
    public sealed class VehicleWheelInput : IVehicleInputSource
    {
        private const float PedalDeadZone = 0.04f;
        private const float SteerDeadZone = 0.01f;

        // USB vendor ids of common wheel makers (Logitech, Thrustmaster, Moza, Fanatec), used only to recognise a wheel.
        private static readonly int[] WheelVendors = { 0x046D, 0x044F, 0x346E, 0x0EB7 };

        private static VehicleWheelInput instance;

        private InputDevice device;
        private WheelCalibration calibration;
        private AxisControl steerAxis;
        private AxisControl throttleAxis;
        private AxisControl brakeAxis;

        public static VehicleWheelInput Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = new VehicleWheelInput();
                    InputSystem.onDeviceChange += instance.OnDeviceChange;
                    instance.Attach();
                    VehicleInputProcessing.ExtraSource = instance;
                }
                return instance;
            }
        }

        /// <summary>The calibrated wheel in use, or null.</summary>
        public InputDevice Device => steerAxis != null ? device : null;

        public WheelCalibration Calibration => calibration;

        /// <summary>The joysticks and HID devices that could be a wheel (gamepads have their own bindings and are left out).</summary>
        public static void Candidates(List<InputDevice> into)
        {
            into.Clear();
            for (int i = 0; i < InputSystem.devices.Count; i++)
            {
                InputDevice d = InputSystem.devices[i];
                if (d is Joystick || d.description.interfaceName == "HID" && !(d is Gamepad) && !(d is Keyboard) && !(d is Mouse) && HasAxes(d))
                {
                    into.Add(d);
                }
            }
        }

        public static bool LooksLikeWheel(InputDevice d)
        {
            int vendor = VendorId(d);
            for (int i = 0; i < WheelVendors.Length; i++)
            {
                if (vendor == WheelVendors[i])
                {
                    return true;
                }
            }
            string product = d.description.product ?? string.Empty;
            return product.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0
                || product.IndexOf("racing", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int VendorId(InputDevice d)
        {
            string caps = d.description.capabilities;
            if (string.IsNullOrEmpty(caps))
            {
                return -1;
            }
            int at = caps.IndexOf("\"vendorId\":", System.StringComparison.Ordinal);
            if (at < 0)
            {
                return -1;
            }
            at += 11;
            int value = 0;
            bool any = false;
            while (at < caps.Length && char.IsDigit(caps[at]))
            {
                value = value * 10 + (caps[at] - '0');
                any = true;
                at++;
            }
            return any ? value : -1;
        }

        private static bool HasAxes(InputDevice d)
        {
            for (int i = 0; i < d.allControls.Count; i++)
            {
                if (d.allControls[i] is AxisControl && !(d.allControls[i] is ButtonControl))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The device's axes (sticks are split into their x/y axes), for calibration and the raw input view.</summary>
        public static void Axes(InputDevice d, List<AxisControl> into)
        {
            into.Clear();
            if (d == null)
            {
                return;
            }
            for (int i = 0; i < d.allControls.Count; i++)
            {
                if (d.allControls[i] is AxisControl axis && !(axis is ButtonControl) && !axis.synthetic)
                {
                    into.Add(axis);
                }
            }
        }

        public static string KeyOf(InputDevice d)
        {
            return string.IsNullOrEmpty(d.description.product) ? d.layout : d.description.product;
        }

        /// <summary>Saves a new calibration and uses it at once.</summary>
        public void Use(InputDevice d, WheelCalibration result)
        {
            WheelCalibration.Save(KeyOf(d), result);
            device = d;
            Bind(result);
        }

        public void Forget(InputDevice d)
        {
            WheelCalibration.Delete(KeyOf(d));
            if (device == d)
            {
                device = null;
                Bind(null);
            }
            Attach();
        }

        private void OnDeviceChange(InputDevice d, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Removed || change == InputDeviceChange.Reconnected
                || change == InputDeviceChange.Disconnected)
            {
                Attach();
            }
        }

        /// <summary>Uses the first connected device that has a saved calibration.</summary>
        private void Attach()
        {
            List<InputDevice> list = new List<InputDevice>();
            Candidates(list);
            for (int i = 0; i < list.Count; i++)
            {
                WheelCalibration saved = WheelCalibration.Load(KeyOf(list[i]));
                if (saved != null)
                {
                    device = list[i];
                    Bind(saved);
                    return;
                }
            }
            device = null;
            Bind(null);
        }

        private void Bind(WheelCalibration result)
        {
            calibration = result;
            steerAxis = null;
            throttleAxis = null;
            brakeAxis = null;
            if (result == null || device == null)
            {
                return;
            }
            steerAxis = device.TryGetChildControl<AxisControl>(result.steerPath);
            throttleAxis = string.IsNullOrEmpty(result.throttlePath) ? null : device.TryGetChildControl<AxisControl>(result.throttlePath);
            brakeAxis = string.IsNullOrEmpty(result.brakePath) ? null : device.TryGetChildControl<AxisControl>(result.brakePath);
        }

        public bool TryRead(out float throttle, out float brake, out float steer)
        {
            throttle = 0f;
            brake = 0f;
            steer = 0f;
            if (steerAxis == null || device == null || !device.added)
            {
                return false;
            }
            WheelCalibration c = calibration;
            float raw = steerAxis.ReadValue();
            // Works whichever way round the wheel reports: the side the calibration saw for "full left" is left.
            bool towardLeft = (raw - c.steerCentre) * (c.steerLeft - c.steerCentre) > 0f;
            steer = towardLeft ? -Mathf.InverseLerp(c.steerCentre, c.steerLeft, raw) : Mathf.InverseLerp(c.steerCentre, c.steerRight, raw);
            if (Mathf.Abs(steer) < SteerDeadZone)
            {
                steer = 0f;
            }
            throttle = Pedal(throttleAxis, c.throttleRest, c.throttleFull);
            brake = Pedal(brakeAxis, c.brakeRest, c.brakeFull);
            return true;
        }

        private static float Pedal(AxisControl axis, float rest, float full)
        {
            if (axis == null)
            {
                return 0f;
            }
            float v = Mathf.InverseLerp(rest, full, axis.ReadValue());
            return v < PedalDeadZone ? 0f : (v - PedalDeadZone) / (1f - PedalDeadZone);
        }
    }

    /// <summary>One wheel's calibration: which axes steer, accelerate and brake, and their end values. Kept in PlayerPrefs per device name.</summary>
    [System.Serializable]
    public sealed class WheelCalibration
    {
        public string steerPath;
        public float steerCentre;
        public float steerLeft;
        public float steerRight;
        public string throttlePath;
        public float throttleRest;
        public float throttleFull;
        public string brakePath;
        public float brakeRest;
        public float brakeFull;

        private static string Key(string device)
        {
            return "vehicles.wheel." + device;
        }

        public static WheelCalibration Load(string device)
        {
            string json = PlayerPrefs.GetString(Key(device), string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }
            try
            {
                WheelCalibration c = JsonUtility.FromJson<WheelCalibration>(json);
                return c != null && !string.IsNullOrEmpty(c.steerPath) ? c : null;
            }
            catch (System.ArgumentException)
            {
                return null;
            }
        }

        public static void Save(string device, WheelCalibration c)
        {
            PlayerPrefs.SetString(Key(device), JsonUtility.ToJson(c));
            PlayerPrefs.Save();
        }

        public static void Delete(string device)
        {
            PlayerPrefs.DeleteKey(Key(device));
            PlayerPrefs.Save();
        }
    }
}
