using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>What a calibrated steering wheel says right now.</summary>
    public struct WheelReading
    {
        public float throttle;
        public float brake;
        /// <summary>-1..1 of the car's steering lock, before the speed-dependent lock.</summary>
        public float steer;
        /// <summary>Degrees the real wheel is turned, right is positive.</summary>
        public float angle;
        /// <summary>The angle at which the car's steering stops; turning on from there changes nothing (soft lock).</summary>
        public float lockAngle;
        public float speedLock;
    }

    /// <summary>A device that adds driving input outside the Input Actions (a steering wheel).</summary>
    public interface IVehicleInputSource
    {
        bool TryRead(float deltaTime, out WheelReading reading);
    }

    /// <summary>The driver's input of one frame, ready for a <see cref="VehicleCommand"/>.</summary>
    public struct DrivingInput
    {
        public float throttle;
        public float brake;
        public float steer;
        public bool handbrake;
        /// <summary>The steering comes from a wheel: the front wheels follow it directly, without the keyboard's speed limit.</summary>
        public bool direct;
        /// <summary>The gear lever, once per press.</summary>
        public GearShift shift;
        public GearMode mode;
        /// <summary>0 released .. 1 pressed.</summary>
        public float clutch;
        /// <summary>ABS and traction control switched off (only in a car with that switch).</summary>
        public bool aidsOff;

        public VehicleCommand ToCommand(uint sequence, float seconds, GearShift once)
        {
            return new VehicleCommand(sequence, seconds, throttle, brake, steer, handbrake, direct, once, mode, clutch, aidsOff);
        }
    }

    /// <summary>
    /// Puts keyboard, controller and steering wheel together. A wheel goes straight through (only the optional smoothing the player chose);
    /// on/off keys get a short ramp on the pedals, because a key has no halfway. The steering ramp of keys and sticks is in the simulation.
    /// </summary>
    public static class VehicleInputProcessing
    {
        private const float KeyPressRate = 6f;
        private const float KeyReleaseRate = 10f;
        private const float KeySteerThreshold = 0.05f;

        private static float keyThrottle;
        private static float keyBrake;

        /// <summary>The steering wheel, set by the wheel support.</summary>
        public static IVehicleInputSource ExtraSource { get; set; }

        /// <summary>Angle of the real wheel in degrees while it steers the own car, otherwise NaN. The drawn steering wheel shows exactly this.</summary>
        public static float WheelAngle { get; private set; } = float.NaN;

        /// <summary>The last input that went to the car and the last wheel reading, for the telemetry and the debug view.</summary>
        public static DrivingInput Last { get; private set; }
        public static WheelReading LastWheel { get; private set; }

        public static void Forget()
        {
            keyThrottle = 0f;
            keyBrake = 0f;
            WheelAngle = float.NaN;
            Last = default;
            LastWheel = default;
        }

        /// <summary>The value of an action, or 0 when it comes from a device that does not count while a wheel is in use.</summary>
        public static float Read(InputAction action, out bool isKey)
        {
            isKey = false;
            InputControl control = action.activeControl;
            if (control == null)
            {
                return 0f;
            }
            isKey = control.device is Keyboard;
            if (!isKey && VehicleWheelInput.Instance.Device != null
                && (control.device == VehicleWheelInput.Instance.Device || VehicleClientSettings.WheelIgnoresControllers))
            {
                return 0f;
            }
            return action.ReadValue<float>();
        }

        /// <summary>Merges the keyboard or controller values with the wheel. The stronger pedal wins; steering keys beat the wheel.</summary>
        public static DrivingInput Merge(float throttle, bool throttleIsKey, float brake, bool brakeIsKey, float steer, float speed, float deltaTime)
        {
            keyThrottle = Ramp(keyThrottle, throttle, throttleIsKey, deltaTime);
            keyBrake = Ramp(keyBrake, brake, brakeIsKey, deltaTime);
            DrivingInput input = new DrivingInput
            {
                throttle = keyThrottle, brake = keyBrake, steer = Mathf.Clamp(steer * VehicleClientSettings.SteerSensitivity, -1f, 1f)
            };
            WheelAngle = float.NaN;
            LastWheel = default;
            if (ExtraSource != null && ExtraSource.TryRead(deltaTime, out WheelReading wheel))
            {
                LastWheel = wheel;
                WheelAngle = Mathf.Clamp(wheel.angle, -wheel.lockAngle, wheel.lockAngle);
                input.throttle = Mathf.Max(input.throttle, wheel.throttle);
                input.brake = Mathf.Max(input.brake, wheel.brake);
                if (Mathf.Abs(steer) < KeySteerThreshold)
                {
                    input.direct = true;
                    input.steer = wheel.steer * WheelMath.SpeedFactor(speed, wheel.speedLock);
                }
            }
            Last = input;
            return input;
        }

        /// <summary>Keys move the pedal in about a sixth of a second and let go faster; triggers are already gradual and pass at once.</summary>
        private static float Ramp(float now, float target, bool isKey, float deltaTime)
        {
            if (!isKey && target > 0f)
            {
                return target;
            }
            return Mathf.MoveTowards(now, target, (target > now ? KeyPressRate : KeyReleaseRate) * deltaTime);
        }
    }
}
