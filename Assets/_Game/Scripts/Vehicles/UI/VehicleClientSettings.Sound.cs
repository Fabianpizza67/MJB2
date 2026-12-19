using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How loud everything is, and the car sounds in three groups. Read every frame by every car, so the values are kept here.</summary>
    public static partial class VehicleClientSettings
    {
        private const string KeyMaster = "sound.master";
        private const string KeyEngineSound = "vehicles.sound.engine";
        private const string KeyRoadSound = "vehicles.sound.road";
        private const string KeyOtherSound = "vehicles.sound.other";

        private static float master = -1f;
        private static float engineSound = -1f;
        private static float roadSound = -1f;
        private static float otherSound = -1f;

        /// <summary>Everything the game plays, 0..1.</summary>
        public static float MasterVolume
        {
            get => Volume(ref master, KeyMaster);
            set
            {
                SetVolume(ref master, KeyMaster, value);
                ApplyMaster();
            }
        }

        /// <summary>Engines, motors, turbos and starting up.</summary>
        public static float EngineSound
        {
            get => Volume(ref engineSound, KeyEngineSound);
            set => SetVolume(ref engineSound, KeyEngineSound, value);
        }

        /// <summary>Tyres, the road and the wind.</summary>
        public static float RoadSound
        {
            get => Volume(ref roadSound, KeyRoadSound);
            set => SetVolume(ref roadSound, KeyRoadSound, value);
        }

        /// <summary>Crashes, horns, sirens, doors, indicators and buttons.</summary>
        public static float OtherCarSound
        {
            get => Volume(ref otherSound, KeyOtherSound);
            set => SetVolume(ref otherSound, KeyOtherSound, value);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyMaster()
        {
            if (!HeadlessMode.Active)
            {
                AudioListener.volume = MasterVolume;
            }
        }

        /// <summary>Forgets the cached values (tests change PlayerPrefs underneath).</summary>
        public static void ReloadSound()
        {
            master = engineSound = roadSound = otherSound = -1f;
            ApplyMaster();
        }

        private static float Volume(ref float cached, string key)
        {
            if (cached < 0f)
            {
                cached = Mathf.Clamp01(PlayerPrefs.GetFloat(key, 1f));
            }
            return cached;
        }

        private static void SetVolume(ref float cached, string key, float value)
        {
            value = Mathf.Clamp01(value);
            if (value == cached)
            {
                return;
            }
            cached = value;
            PlayerPrefs.SetFloat(key, cached);
            Changed?.Invoke();
        }
    }
}
