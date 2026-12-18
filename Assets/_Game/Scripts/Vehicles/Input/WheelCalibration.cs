using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>One pedal: which axis (and of which device, empty = the wheel itself) and its raw values released and fully pressed.</summary>
    [Serializable]
    public sealed class WheelPedal
    {
        public string device = string.Empty;
        public string path = string.Empty;
        public float rest = -1f;
        public float full = 1f;

        public bool Used => !string.IsNullOrEmpty(path);
    }

    /// <summary>How the wheel and pedals feel. Everything the player can change besides the calibration itself.</summary>
    [Serializable]
    public sealed class WheelSettings
    {
        public const float MinRange = 180f;
        public const float MaxRange = 2520f;
        public const float MaxDeadzone = 0.1f;
        public const float MaxSmoothing = 0.2f;

        /// <summary>Rotation of the real wheel from lock to lock, degrees (the same number as in the wheel's own driver).</summary>
        public float range = WheelProfile.OtherRange;
        /// <summary>Rotation of the car's steering from lock to lock; 0 = the same as the real wheel. Smaller gives a soft lock earlier.</summary>
        public float carRange;
        /// <summary>Part of the steering around the centre that does nothing, 0..0.1.</summary>
        public float deadzone = 0.005f;
        /// <summary>1 = straight line. Higher is calmer around the centre.</summary>
        public float steerCurve = 1f;
        public float sensitivity = 1f;
        /// <summary>Seconds of smoothing, 0 = off.</summary>
        public float smoothing;
        /// <summary>0 = the same lock at every speed, 1 = much less lock at high speed.</summary>
        public float speedLock = 0.5f;
        public float throttleCurve = 1f;
        /// <summary>A little above 1: the first part of the pedal brakes gently.</summary>
        public float brakeCurve = 1.2f;
        public float pedalDeadzone = 0.02f;

        public float EffectiveCarRange => carRange >= MinRange ? Mathf.Min(carRange, range) : range;

        /// <summary>Keeps every value inside its slider, also when the saved text was edited.</summary>
        public void Clamp()
        {
            range = Mathf.Clamp(range, MinRange, MaxRange);
            carRange = carRange < MinRange ? 0f : Mathf.Min(carRange, MaxRange);
            deadzone = Mathf.Clamp(deadzone, 0f, MaxDeadzone);
            steerCurve = Mathf.Clamp(steerCurve, 0.5f, 3f);
            sensitivity = Mathf.Clamp(sensitivity, 0.5f, 2f);
            smoothing = Mathf.Clamp(smoothing, 0f, MaxSmoothing);
            speedLock = Mathf.Clamp01(speedLock);
            throttleCurve = Mathf.Clamp(throttleCurve, 0.5f, 3f);
            brakeCurve = Mathf.Clamp(brakeCurve, 0.5f, 3f);
            pedalDeadzone = Mathf.Clamp(pedalDeadzone, 0f, MaxDeadzone);
        }
    }

    /// <summary>One wheel's axes, end values and feel. Kept in PlayerPrefs per device (USB ids and name).</summary>
    [Serializable]
    public sealed class WheelCalibration
    {
        /// <summary>Calibrations from before version 2 were measured through Unity's own deadzone and cannot be used.</summary>
        public const int CurrentVersion = 2;
        private const string Prefix = "vehicles.wheel2.";

        public int version = CurrentVersion;
        /// <summary>False while it is only the profile's guess: the game then offers the setup.</summary>
        public bool measured;
        public string steerPath = string.Empty;
        public float steerLeft = -1f;
        public float steerCentre;
        public float steerRight = 1f;
        public WheelPedal throttle = new WheelPedal();
        public WheelPedal brake = new WheelPedal();
        public WheelSettings settings = new WheelSettings();

        public bool Valid => version == CurrentVersion && !string.IsNullOrEmpty(steerPath) && throttle != null && brake != null && settings != null;

        public static WheelCalibration Load(string device)
        {
            return Parse(PlayerPrefs.GetString(Prefix + device, string.Empty));
        }

        public static WheelCalibration Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }
            try
            {
                WheelCalibration c = JsonUtility.FromJson<WheelCalibration>(json);
                if (c == null || !c.Valid)
                {
                    return null;
                }
                c.settings.Clamp();
                return c;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static void Save(string device, WheelCalibration c)
        {
            c.settings.Clamp();
            PlayerPrefs.SetString(Prefix + device, JsonUtility.ToJson(c));
            PlayerPrefs.Save();
        }

        public static void Delete(string device)
        {
            PlayerPrefs.DeleteKey(Prefix + device);
            PlayerPrefs.Save();
        }
    }

    /// <summary>The sums between a raw axis value and what the car gets. No state, so the self-tests can check every profile.</summary>
    public static class WheelMath
    {
        private const float LockStartSpeed = 60f / 3.6f;
        private const float LockFullSpeed = 250f / 3.6f;
        private const float MostLockLost = 0.6f;

        /// <summary>Raw steering value to -1 (full left) .. 1 (full right), whichever way round the axis runs.</summary>
        public static float Steer(float raw, float left, float centre, float right)
        {
            bool towardLeft = (raw - centre) * (left - centre) > 0f;
            return towardLeft ? -Mathf.InverseLerp(centre, left, raw) : Mathf.InverseLerp(centre, right, raw);
        }

        /// <summary>Takes the deadzone out and stretches the rest, so there is no jump at its edge and the ends stay at 1.</summary>
        public static float Deadzone(float value, float zone)
        {
            float size = Mathf.Abs(value);
            return size <= zone ? 0f : Mathf.Sign(value) * (size - zone) / (1f - zone);
        }

        /// <summary>Degrees of the real wheel (right is positive).</summary>
        public static float Angle(float steer, float range)
        {
            return steer * range * 0.5f;
        }

        /// <summary>Wheel angle to the share of the car's steering lock. Beyond the car's own range it stays at the end (soft lock).</summary>
        public static float Lock(float angle, WheelSettings settings)
        {
            float share = Mathf.Clamp(angle * settings.sensitivity / (settings.EffectiveCarRange * 0.5f), -1f, 1f);
            return Mathf.Approximately(settings.steerCurve, 1f) ? share : Mathf.Sign(share) * Mathf.Pow(Mathf.Abs(share), settings.steerCurve);
        }

        /// <summary>How much of the lock is left at a speed: all of it in town, at strength 0.5 about 70 % at 250 km/h.</summary>
        public static float SpeedFactor(float metresPerSecond, float strength)
        {
            float t = Mathf.Clamp01((Mathf.Abs(metresPerSecond) - LockStartSpeed) / (LockFullSpeed - LockStartSpeed));
            return 1f - Mathf.Clamp01(strength) * MostLockLost * t * t * (3f - 2f * t);
        }

        /// <summary>Raw pedal value to 0..1. The zone is taken off at both ends, so released is really 0 and fully pressed really 1.</summary>
        public static float Pedal(float raw, float rest, float full, float zone, float curve)
        {
            float v = Mathf.InverseLerp(rest, full, raw);
            v = Mathf.Clamp01((v - zone) / (1f - 2f * zone));
            return Mathf.Approximately(curve, 1f) ? v : Mathf.Pow(v, curve);
        }

        /// <summary>The rotation range that follows from how far the axis moved in a quarter turn, snapped to a common value when near.</summary>
        public static float RangeFromQuarterTurn(float steer)
        {
            float share = Mathf.Abs(steer);
            if (share < 0.02f)
            {
                return 0f;
            }
            float range = Mathf.Clamp(180f / share, WheelSettings.MinRange, WheelSettings.MaxRange);
            float best = range;
            float nearest = 0.06f;
            for (int i = 0; i < CommonRanges.Length; i++)
            {
                float off = Mathf.Abs(range / CommonRanges[i] - 1f);
                if (off < nearest)
                {
                    nearest = off;
                    best = CommonRanges[i];
                }
            }
            return Mathf.Round(best / 10f) * 10f;
        }

        public static readonly float[] CommonRanges = { 180f, 270f, 360f, 540f, 720f, 900f, 1080f, 1440f, 1800f, 2520f };
    }
}
