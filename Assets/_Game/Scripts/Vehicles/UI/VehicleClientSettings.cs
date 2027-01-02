using System;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What happens on this computer when a part comes off a car.</summary>
    public enum LoosePartsDetail
    {
        /// <summary>Parts stay on; only dents show.</summary>
        Off,
        /// <summary>The part disappears in a small puff.</summary>
        Low,
        /// <summary>The part falls on the road and lies there for a while.</summary>
        Full
    }

    /// <summary>
    /// The local player's own driving choices, saved with PlayerPrefs: handling level (1 arcade .. 5 realistic, the server may force a
    /// higher minimum), mirrors, steering sensitivity and reduced camera shake.
    /// </summary>
    public static partial class VehicleClientSettings
    {
        private const string KeyLevel = "vehicles.handlingLevel";
        private const string KeyMirrors = "vehicles.mirrors";
        private const string KeySteer = "vehicles.steerSensitivity";
        private const string KeyShake = "vehicles.reduceShake";
        private const string KeyOnlyDrives = "vehicles.padOnlyDrives";
        private const string KeyOnlyWheel = "vehicles.wheelIgnoresPads";

        private const string KeyParts = "vehicles.looseParts";

        // Read every frame by every car, so it is kept here.
        private static int partsChoice = -1;
        private static int mirrorsChoice = -1;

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
            get
            {
                if (mirrorsChoice < 0)
                {
                    mirrorsChoice = Mathf.Clamp(PlayerPrefs.GetInt(KeyMirrors, 0), 0, 2);
                }
                return mirrorsChoice;
            }
            set
            {
                mirrorsChoice = Mathf.Clamp(value, 0, 2);
                PlayerPrefs.SetInt(KeyMirrors, mirrorsChoice);
                Changed?.Invoke();
            }
        }

        public static MirrorQuality Mirrors => VehicleMirrors.For(QualityTier.Current, mirrorsChoice >= 0 ? mirrorsChoice : MirrorsChoice);

        /// <summary>0 = automatic (low on Low, full elsewhere), 1 = off, 2 = low, 3 = full.</summary>
        public static int PartsChoice
        {
            get
            {
                if (partsChoice < 0)
                {
                    partsChoice = Mathf.Clamp(PlayerPrefs.GetInt(KeyParts, 0), 0, 3);
                }
                return partsChoice;
            }
            set
            {
                partsChoice = Mathf.Clamp(value, 0, 3);
                PlayerPrefs.SetInt(KeyParts, partsChoice);
                Changed?.Invoke();
            }
        }

        public static LoosePartsDetail PartsDetail
        {
            get
            {
                int choice = PartsChoice;
                return choice > 0 ? (LoosePartsDetail)(choice - 1) : QualityTier.Current == GraphicsPreset.Low ? LoosePartsDetail.Low : LoosePartsDetail.Full;
            }
        }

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

        /// <summary>Controllers only work in a car and not on foot: for an analog keyboard that acts as a controller.</summary>
        public static bool ControllerOnlyDrives
        {
            get => PlayerPrefs.GetInt(KeyOnlyDrives, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyOnlyDrives, value ? 1 : 0);
                ControllerScope.Apply(VehicleControlsWindow.Controls, value);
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
