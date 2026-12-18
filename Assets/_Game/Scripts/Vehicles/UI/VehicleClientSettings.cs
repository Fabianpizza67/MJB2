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
        private const string KeyOnlyWheel = "vehicles.wheelIgnoresPads";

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

        /// <summary>0.5 .. 1.5, multiplies keyboard and controller steering. A wheel has its own (see WheelSettings).</summary>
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

        /// <summary>While a wheel is in use, controllers do not steer or brake (a drifting stick would fight the wheel). The keyboard still works.</summary>
        public static bool WheelIgnoresControllers
        {
            get => PlayerPrefs.GetInt(KeyOnlyWheel, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyOnlyWheel, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        public static string LevelName(int level)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            return level + " " + config.Level(level).name;
        }
    }
}
