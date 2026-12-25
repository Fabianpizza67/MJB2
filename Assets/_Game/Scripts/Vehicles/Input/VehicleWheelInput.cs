using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The steering wheel in use. One device is the wheel: the one the player chose, or by itself the first calibrated or known wheel;
    /// every other joystick or wheel is ignored. Values are read without Unity's own processing (its HID fallback adds a 12.5 % deadzone to
    /// every axis) and turned into pedals and a wheel angle with the player's calibration, or the profile's typical values before the setup.
    /// </summary>
    public sealed class VehicleWheelInput : IVehicleInputSource
    {
        private const string KeyChoice = "vehicles.wheel.device";
        private const string Automatic = "";
        private const string Nothing = "none";
        private const float ReleasedBelow = 0.1f;

        private static VehicleWheelInput instance;

        private readonly List<InputDevice> candidates = new List<InputDevice>();
        private InputDevice device;
        private WheelCalibration calibration;
        private AxisControl steerAxis;
        private AxisControl throttleAxis;
        private AxisControl brakeAxis;
        private bool guessed;
        private bool guessWaits;
        private bool throttleSeenReleased;
        private bool brakeSeenReleased;
        private float smoothed;
        private bool hasSmoothed;

        /// <summary>Raised after another wheel (or none) came into use or its calibration changed.</summary>
        public event Action Changed;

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

        /// <summary>The wheel in use, or null.</summary>
        public InputDevice Device => steerAxis != null && device != null && device.added ? device : null;

        public WheelCalibration Calibration => calibration;

        /// <summary>True while the wheel runs on typical values: the game offers the setup then.</summary>
        public bool NeedsSetup => Device != null && !calibration.measured;

        /// <summary>Which device is the wheel: "" = choose by itself, "none" = no wheel, otherwise a device key.</summary>
        public string Choice
        {
            get => PlayerPrefs.GetString(KeyChoice, Automatic);
            private set
            {
                PlayerPrefs.SetString(KeyChoice, value);
                PlayerPrefs.Save();
                Attach();
            }
        }

        public bool IsOff => Choice == Nothing;
        public bool IsAutomatic => Choice == Automatic;

        public void ChooseAutomatic()
        {
            Choice = Automatic;
        }

        public void ChooseNone()
        {
            Choice = Nothing;
        }

        public void Choose(InputDevice d)
        {
            Choice = WheelDevices.KeyOf(d);
        }

        /// <summary>Saves a new calibration or settings and uses them at once.</summary>
        public void Use(InputDevice d, WheelCalibration result)
        {
            WheelCalibration.Save(WheelDevices.KeyOf(d), result);
            if (device != d && !IsAutomatic)
            {
                Choose(d);
                return;
            }
            device = d;
            Bind(result, false);
        }

        /// <summary>Writes changed sliders. An unmeasured wheel stays marked as needing its setup.</summary>
        public void SaveSettings()
        {
            if (Device != null)
            {
                WheelCalibration.Save(WheelDevices.KeyOf(device), calibration);
                guessed = false;
            }
        }

        public void Forget(InputDevice d)
        {
            WheelCalibration.Delete(WheelDevices.KeyOf(d));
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

        /// <summary>Finds the wheel again: after a device came or went, or after another choice.</summary>
        public void Attach()
        {
            WheelDevices.Candidates(candidates);
            string choice = Choice;
            InputDevice best = null;
            int bestScore = 0;
            for (int i = 0; i < candidates.Count && choice != Nothing; i++)
            {
                InputDevice d = candidates[i];
                int score;
                if (choice != Automatic)
                {
                    score = WheelDevices.KeyOf(d) == choice ? 1 : 0;
                }
                else
                {
                    bool measured = WheelCalibration.Load(WheelDevices.KeyOf(d)) is { measured: true };
                    bool wheel = WheelProfiles.LooksLikeWheel(d);
                    score = measured ? (wheel ? 3 : 2) : wheel ? 1 : 0;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = d;
                }
            }
            device = best;
            WheelCalibration saved = best != null ? WheelCalibration.Load(WheelDevices.KeyOf(best)) : null;
            guessWaits = best != null && saved == null && !WheelDevices.HasReported(best);
            Bind(saved ?? (best != null ? WheelDevices.Guess(best) : null), saved == null);
        }

        private void Bind(WheelCalibration result, bool isGuess)
        {
            calibration = result;
            guessed = isGuess;
            steerAxis = null;
            throttleAxis = null;
            brakeAxis = null;
            throttleSeenReleased = false;
            brakeSeenReleased = false;
            hasSmoothed = false;
            if (result != null && device != null)
            {
                steerAxis = device.TryGetChildControl<AxisControl>(result.steerPath);
                throttleAxis = PedalAxis(result.throttle);
                brakeAxis = PedalAxis(result.brake);
            }
            Changed?.Invoke();
        }

        private AxisControl PedalAxis(WheelPedal pedal)
        {
            if (!pedal.Used)
            {
                return null;
            }
            if (string.IsNullOrEmpty(pedal.device))
            {
                return device.TryGetChildControl<AxisControl>(pedal.path);
            }
            WheelDevices.Candidates(candidates);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (WheelDevices.KeyOf(candidates[i]) == pedal.device)
                {
                    return candidates[i].TryGetChildControl<AxisControl>(pedal.path);
                }
            }
            return null;
        }

        /// <summary>What the wheel said last in something that is not a car.</summary>
        public static WheelReading LastMix { get; private set; }

        /// <summary>For a boat or a bus: the pedals and the wheel count together with the keys, whichever does more.</summary>
        public static void Mix(ref float push, ref float turn)
        {
            if (!Instance.TryRead(Time.deltaTime, out WheelReading wheel))
            {
                return;
            }
            LastMix = wheel;
            float pedals = wheel.throttle - wheel.brake;
            push = Mathf.Abs(pedals) > Mathf.Abs(push) ? pedals : push;
            turn = Mathf.Abs(wheel.steer) > Mathf.Abs(turn) ? Mathf.Clamp(wheel.steer, -1f, 1f) : turn;
        }

        public bool TryRead(float deltaTime, out WheelReading reading)
        {
            reading = default;
            if (Device == null || !WheelDevices.HasReported(device))
            {
                return false;
            }
            if (guessed && guessWaits)
            {
                // The first report arrived: guess again, now that the pedals show where they rest.
                guessWaits = false;
                Bind(WheelDevices.Guess(device), true);
                if (steerAxis == null)
                {
                    return false;
                }
            }
            WheelCalibration c = calibration;
            WheelSettings s = c.settings;
            float steer = WheelMath.Deadzone(WheelMath.Steer(steerAxis.ReadUnprocessedValue(), c.steerLeft, c.steerCentre, c.steerRight), s.deadzone);
            if (s.smoothing > 0.001f && hasSmoothed)
            {
                steer = Mathf.Lerp(steer, smoothed, Mathf.Exp(-deltaTime / s.smoothing));
            }
            smoothed = steer;
            hasSmoothed = true;
            reading.angle = WheelMath.Angle(steer, s.range);
            reading.lockAngle = s.EffectiveCarRange * 0.5f / s.sensitivity;
            reading.steer = WheelMath.Lock(reading.angle, s);
            reading.speedLock = s.speedLock;
            reading.throttle = ReadPedal(throttleAxis, c.throttle, s.pedalDeadzone, s.throttleCurve, ref throttleSeenReleased);
            reading.brake = ReadPedal(brakeAxis, c.brake, s.pedalDeadzone, s.brakeCurve, ref brakeSeenReleased);
            return true;
        }

        /// <summary>A pedal counts only after it was seen released once, so a wrong profile or a silent device never drives off by itself.</summary>
        private static float ReadPedal(AxisControl axis, WheelPedal pedal, float zone, float curve, ref bool seenReleased)
        {
            if (axis == null || !axis.device.added || !WheelDevices.HasReported(axis.device))
            {
                return 0f;
            }
            float v = WheelMath.Pedal(axis.ReadUnprocessedValue(), pedal.rest, pedal.full, zone, 1f);
            seenReleased |= v < ReleasedBelow;
            return seenReleased ? WheelMath.Pedal(axis.ReadUnprocessedValue(), pedal.rest, pedal.full, zone, curve) : 0f;
        }
    }
}
