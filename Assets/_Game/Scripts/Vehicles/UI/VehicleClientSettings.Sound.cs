using CityGame.Audio;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The car sounds as the cars ask for them: the sliders of the Sound tab (<see cref="GameAudio"/>), with two finer sliders inside "Effects" for
    /// tyres and for crashes and horns. Read every frame by every car, so the values are kept here.
    /// </summary>
    public static partial class VehicleClientSettings
    {
        private const string KeyRoadSound = "vehicles.sound.road";
        private const string KeyOtherSound = "vehicles.sound.other";

        private static float roadSound = -1f;
        private static float otherSound = -1f;

        /// <summary>Engines, motors, turbos and starting up: the own car and the others have their own slider, and both go down while somebody
        /// talks when the player wants that.</summary>
        public static float EngineGain(bool own)
        {
            return GameAudio.Gain(own ? SoundGroup.OwnEngine : SoundGroup.OtherEngines) * EngineDucking.Current;
        }

        /// <summary>Tyres, road and wind as they are heard.</summary>
        public static float RoadGain => RoadSound * GameAudio.Gain(SoundGroup.Effects);

        /// <summary>Crashes, horns, doors and buttons as they are heard.</summary>
        public static float OtherGain => OtherCarSound * GameAudio.Gain(SoundGroup.Effects);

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

        /// <summary>Forgets the cached values (tests change PlayerPrefs underneath).</summary>
        public static void ReloadSound()
        {
            roadSound = otherSound = -1f;
            GameAudio.Reload();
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
