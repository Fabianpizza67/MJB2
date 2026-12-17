using System;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The local player's own driving choices, saved with PlayerPrefs: handling level (1 arcade .. 5 realistic, the server may force a
    /// higher minimum), mirrors, steering sensitivity and reduced camera shake.
    /// </summary>
    public static class VehicleClientSettings
    {
        private const string KeyLevel = "vehicles.handlingLevel";
        private const string KeyMirrors = "vehicles.mirrors";
        private const string KeySteer = "vehicles.steerSensitivity";
        private const string KeyShake = "vehicles.reduceShake";

        /// <summary>Raised after any choice changed.</summary>
        public static event Action Changed;

        public static int HandlingLevel
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyLevel, 1), VehicleConfig.MinLevel, VehicleConfig.MaxLevel);
            set
            {
                PlayerPrefs.SetInt(KeyLevel, Mathf.Clamp(value, VehicleConfig.MinLevel, VehicleConfig.MaxLevel));
                Changed?.Invoke();
            }
        }

        /// <summary>0 = automatic (off on Low, on elsewhere), 1 = off, 2 = on.</summary>
        public static int MirrorsChoice
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyMirrors, 0), 0, 2);
            set
            {
                PlayerPrefs.SetInt(KeyMirrors, Mathf.Clamp(value, 0, 2));
                Changed?.Invoke();
            }
        }

        public static bool MirrorsOn => MirrorsChoice == 2 || (MirrorsChoice == 0 && QualityTier.Current != GraphicsPreset.Low);

        /// <summary>0.5 .. 1.5, multiplies stick and wheel steering.</summary>
        public static float SteerSensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KeySteer, 1f), 0.5f, 1.5f);
            set
            {
                PlayerPrefs.SetFloat(KeySteer, Mathf.Clamp(value, 0.5f, 1.5f));
                Changed?.Invoke();
            }
        }

        public static bool ReduceShake
        {
            get => PlayerPrefs.GetInt(KeyShake, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyShake, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        public static string LevelName(int level)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            return level + " " + config.Level(level).name;
        }
    }

    /// <summary>Turns raw pedals and steering into what the car gets: sensitivity and, for wheels, the calibration (see VehicleWheelInput).</summary>
    public static class VehicleInputProcessing
    {
        /// <summary>Set by the wheel support while a calibrated wheel is in use; replaces the raw values when it reports input.</summary>
        public static IVehicleInputSource ExtraSource { get; set; }

        public static void Apply(ref float throttle, ref float brake, ref float steer)
        {
            if (ExtraSource != null && ExtraSource.TryRead(out float wheelThrottle, out float wheelBrake, out float wheelSteer))
            {
                throttle = Mathf.Max(throttle, wheelThrottle);
                brake = Mathf.Max(brake, wheelBrake);
                if (Mathf.Abs(wheelSteer) > Mathf.Abs(steer))
                {
                    steer = wheelSteer;
                }
            }
            steer = Mathf.Clamp(steer * VehicleClientSettings.SteerSensitivity, -1f, 1f);
        }
    }

    /// <summary>A device that adds driving input outside the Input Actions (a calibrated steering wheel).</summary>
    public interface IVehicleInputSource
    {
        bool TryRead(out float throttle, out float brake, out float steer);
    }
}
